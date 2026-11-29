import type { Metadata } from 'next'
import { SceneHub } from '@/components/site/SceneHub'
import { SiteHeader } from '@/components/site/SiteHeader'
import { SiteFooter } from '@/components/site/SiteFooter'
import { getReleases } from '@/lib/siteData'
import { isLexical, type LexNode } from '@/lib/lexical'
import { Rich } from '@/components/site/Rich'

export const metadata: Metadata = {
  title: 'The Norns · Releases',
  description: 'Release notes of every version of The Norns: what changed, when, and where to download it.',
}
export const dynamic = 'force-dynamic'
export const revalidate = 0

/** A changelog stored as "- point" lines (one paragraph, linebreaks) → the points; null when it is other rich text. */
function points(v: unknown): string[] | null {
  if (!isLexical(v)) return typeof v === 'string' && v.trim() ? v.split(/\r?\n/).filter((l) => l.trim()) : null
  const lines: string[] = []
  for (const block of v.root.children || []) {
    if (block.type !== 'paragraph') return null
    let cur = ''
    for (const n of (block.children || []) as LexNode[]) {
      if (n.type === 'linebreak') { lines.push(cur); cur = '' }
      else if (n.type === 'text') cur += n.text || ''
      else return null
    }
    lines.push(cur)
  }
  const out = lines.map((l) => l.trim()).filter(Boolean)
  return out.length && out.every((l) => l.startsWith('- ')) ? out.map((l) => l.slice(2)) : null
}

const day = (iso: string | null) => {
  if (!iso) return 'DATE TO BE ANNOUNCED'
  const d = new Date(iso)
  return `${String(d.getUTCDate()).padStart(2, '0')}.${String(d.getUTCMonth() + 1).padStart(2, '0')}.${d.getUTCFullYear()}`
}

export default async function Releases() {
  const list = await getReleases()
  return (
    <SceneHub>
      <SiteHeader active="/releases" />
      <main>
        <section className="page-head">
          <div className="wrap">
            <span className="label">RELEASES</span>
            <h1 className="display-l">What changed, version by version.</h1>
            <p className="lead">The release notes of The Norns. Each version links to its GitHub release, with the installer, the portable zip and their SHA-256.</p>
          </div>
        </section>
        <section className="rn-list">
          <div className="wrap">
            {list.map((r) => {
              const pts = points(r.changelog)
              return (
                <article key={r.version} id={'v' + r.version} className={'rn' + (r.latest ? ' latest' : '')}>
                  <div className="rn-side">
                    <h2 className="rn-ver">{r.version}</h2>
                    <span className="label">{day(r.date)}</span>
                    {r.latest && <span className="label accent">LATEST</span>}
                    {r.githubUrl && <a className="more-link" href={r.githubUrl}>GitHub release →</a>}
                  </div>
                  <div className="rn-body">
                    {pts ? <ul>{pts.map((p, i) => <li key={i}>{p}</li>)}</ul> : <Rich value={r.changelog} className="body" />}
                  </div>
                </article>
              )
            })}
          </div>
        </section>
      </main>
      <SiteFooter />
    </SceneHub>
  )
}
