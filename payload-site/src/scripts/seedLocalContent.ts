// LOCAL SQLite ONLY: makes the local DB a copy of the live site's content, for testing the admin and Live Preview.
// - Header, Footer, Source page requirements: the current site text (src/content/defaults.ts)
// - FAQ, Roadmap, Releases, Source page: copied from prod with READ-ONLY SELECTs (URI from .env.production.local)
// - a local test admin from PAYLOAD_ADMIN_EMAIL / PAYLOAD_ADMIN_PASSWORD in .env
// It refuses to run against anything but a file: SQLite DB. Never run Payload's local API against prod.
import 'dotenv/config'
import fs from 'fs'
import path from 'path'
import pg from 'pg'
if (!String(process.env.DATABASE_URI || '').startsWith('file:')) {
  console.error('DATABASE_URI is not a local SQLite file: abort')
  process.exit(1)
}
const prodUri = (fs.readFileSync(path.resolve('.env.production.local'), 'utf8').match(/^DATABASE_URI=["']?([^"'\r\n]+)/m) || [])[1]
const { getPayload } = await import('payload')
const config = (await import('../payload.config')).default
const { HEADER, FOOTER, SOURCE_EXTRA } = await import('../content/defaults')
const p = await getPayload({ config })

// read prod (SELECT only)
const c = new pg.Client({ connectionString: prodUri, ssl: { rejectUnauthorized: false } })
await c.connect()
const sel = async (s: string) => (await c.query(s)).rows
const faq = await sel('select question, answer, "order" from faq order by "order"')
const roadmap = await sel('select id, "order", title, item_status, status_label, description from roadmap order by "order"')
const checklist = await sel('select _parent_id, _order, text, note, completed from roadmap_checklist order by _parent_id, _order')
const releases = await sel('select version, is_latest, published_at, installer_url, portable_url, github_release_url, changelog from releases order by published_at')
const sp = (await sel('select * from source_page where id = 1'))[0]
const spArr = async (t: string, cols: string) => sel(`select ${cols} from source_page_${t} where _parent_id = 1 order by _order`)
const cards = await spArr('security_cards', 'pill, status, title, description, code_callout')
const modules = await spArr('modules', 'module_name, source_file, functionality')
const steps = await spArr('build_steps', 'comment, command')
await c.end()

const wipe = async (collection: any) => { await p.delete({ collection, where: { id: { exists: true } } }) }
await wipe('faq'); await wipe('roadmap'); await wipe('releases')
for (const f of faq) await p.create({ collection: 'faq', data: { question: f.question, answer: f.answer, order: f.order, _status: 'published' } as any })
for (const r of roadmap) {
  await p.create({
    collection: 'roadmap',
    data: {
      order: r.order, title: r.title, itemStatus: r.item_status, statusLabel: r.status_label, description: r.description || '-', _status: 'published',
      checklist: checklist.filter((x) => x._parent_id === r.id).map((x) => ({ text: x.text, note: x.note, completed: x.completed })),
    } as any,
  })
}
for (const r of releases) {
  await p.create({
    collection: 'releases',
    data: { version: r.version, isLatest: r.is_latest, publishedAt: r.published_at, installerUrl: r.installer_url, portableUrl: r.portable_url, githubReleaseUrl: r.github_release_url, changelog: r.changelog, _status: 'published' } as any,
  })
}
const camel = (s: string) => s.replace(/_([a-z])/g, (_, x) => x.toUpperCase())
const spData: any = {}
for (const [k, v] of Object.entries(sp)) if (!['id', 'created_at', 'updated_at', '_status'].includes(k) && v !== null) spData[camel(k)] = v
await p.updateGlobal({
  slug: 'source-page',
  data: {
    ...spData,
    securityCards: cards.map((x) => ({ pill: x.pill, status: x.status, title: x.title, description: x.description, codeCallout: x.code_callout })),
    modules: modules.map((x) => ({ moduleName: x.module_name, sourceFile: x.source_file, functionality: x.functionality })),
    buildSteps: steps.map((x) => ({ comment: x.comment, command: x.command })),
    requirements: SOURCE_EXTRA.requirements.map((text) => ({ text })),
    _status: 'published',
  } as any,
})
await p.updateGlobal({ slug: 'header', data: { ...HEADER, ctaUrl: '', _status: 'published' } as any })
await p.updateGlobal({ slug: 'footer', data: { ...FOOTER, _status: 'published' } as any })

const email = process.env.PAYLOAD_ADMIN_EMAIL, password = process.env.PAYLOAD_ADMIN_PASSWORD
if (email && password && !(await p.find({ collection: 'users', where: { email: { equals: email } } })).docs.length) {
  await p.create({ collection: 'users', data: { email, password, role: 'admin' } as any })
  console.log('local test admin created (see .env)')
}
console.log(`local content: faq ${faq.length}, roadmap ${roadmap.length}, releases ${releases.length}, source page + header + footer`)
process.exit(0)
