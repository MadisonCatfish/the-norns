// LOCAL SQLite ONLY: the site content for release 1.8.1 (PvP mode; 1.8.0-beta was a GitHub pre-release only), for the local preview and the owner's review.
// 1. DDL: the new Home → Modes card 2.3 columns (home_page + _home_page_v). SQLite has no enums, so the new 'pvp'
//    options of hero showcase "kind" and guide section "figure" need nothing here (prod: publish/prod-ddl-site-1.8.0.sql).
// 2. Content through Payload's local API (main doc + a new published version, as the admin would do it):
//    home, guide, footer, source page, FAQ, roadmap rows, the v1.8.1 release row (NOT latest, no date, until the GitHub release is live).
// It refuses to run against anything but a file: SQLite DB. Never run Payload's local API against prod.
// Usage (from payload-site): npx tsx src/scripts/site180Local.ts
import 'dotenv/config'
import { createClient } from '@libsql/client'
if (!String(process.env.DATABASE_URI || '').startsWith('file:')) {
  console.error('DATABASE_URI is not a local SQLite file: abort')
  process.exit(1)
}

// 1. DDL
const db = createClient({ url: String(process.env.DATABASE_URI) })
const NEW_COLS: [string, string][] = [
  ['modes_pvp_title', 'text'], ['modes_pvp_module', 'text'], ['modes_pvp_text', 'text'],
  ['modes_pvp_limits', 'text'], ['modes_pvp_link_label', 'text'], ['modes_pvp_link_url', 'text'],
]
for (const [table, prefix] of [['home_page', ''], ['_home_page_v', 'version_']]) {
  const have = new Set((await db.execute(`pragma table_info(${table})`)).rows.map((r: any) => r.name))
  for (const [col, type] of NEW_COLS) {
    if (have.has(prefix + col)) continue
    await db.execute(`alter table ${table} add column ${prefix + col} ${type}`)
    console.log(`DDL: ${table}.${prefix + col}`)
  }
}
db.close()

// 2. Content
const { getPayload } = await import('payload')
const config = (await import('../payload.config')).default
const { HOME, FOOTER } = await import('../content/defaults')
const { GUIDE } = await import('../content/guide')
const { toLexical } = await import('../lib/lexical')
const p = await getPayload({ config })
const L = toLexical
const VER = '1.8.1'

// HOME
{
  const h: any = await p.findGlobal({ slug: 'home-page', depth: 0 })
  h.seo.description = HOME.seo.description
  h.hero.meta = HOME.hero.meta
  const pvpFrame = HOME.hero.showcase.find((x) => x.kind === 'pvp')!
  const i = h.hero.showcase.findIndex((x: any) => x.kind === 'tuning')
  if (i >= 0) h.hero.showcase[i] = { ...h.hero.showcase[i], kind: 'pvp', label: pvpFrame.label, accent: true, caption: L(pvpFrame.caption) }
  for (const x of h.hero.showcase) if (x.kind === 'pvp') x.label = pvpFrame.label
  h.modes.title = HOME.modes.title
  h.modes.body = L(HOME.modes.body)
  h.modes.pvpTitle = HOME.modes.pvpTitle
  h.modes.pvpModule = HOME.modes.pvpModule
  h.modes.pvpText = L(HOME.modes.pvpText)
  h.modes.pvpLimits = L(HOME.modes.pvpLimits)
  h.modes.pvpLinkLabel = HOME.modes.pvpLinkLabel
  h.modes.pvpLinkUrl = HOME.modes.pvpLinkUrl
  h.modes.plus = HOME.modes.plus.map((text) => ({ text }))
  h.passive.cards[2].text = L(HOME.passive.cards[2].text)
  const tun = h.more.tabs.find((x: any) => x.name === 'Tuning')
  if (tun) tun.label = 'SINCE 1.7.0'
  if (!h.changelog.items.some((x: any) => String(x.title).startsWith('1.8.'))) {
    const n = HOME.changelog.items[0]
    h.changelog.items = [{ title: n.title, text: L(n.text), date: n.date }, ...h.changelog.items].slice(0, 4).map(({ id, ...x }: any) => x)
  } else {
    const it = h.changelog.items.find((x: any) => String(x.title).startsWith('1.8.'))
    it.title = HOME.changelog.items[0].title
    it.text = L(HOME.changelog.items[0].text)
    it.date = HOME.changelog.items[0].date
  }
  h.changelog.linkUrl = '/releases'
  const { id, updatedAt, createdAt, globalType, ...data } = h
  await p.updateGlobal({ slug: 'home-page', data, depth: 0 })
  console.log('home-page: updated')
}

// GUIDE
{
  const g: any = await p.findGlobal({ slug: 'guide-page', depth: 0 })
  g.seo.description = GUIDE.seo.description
  g.lead = L(GUIDE.lead)
  if (g.meta?.[0]) g.meta[0].text = GUIDE.meta[0]
  const sec = (a: string) => g.sections.find((s: any) => s.anchor === a)
  const def = (a: string) => GUIDE.sections.find((s) => s.anchor === a)!
  const net = sec('log')?.facts.find((f: any) => f.key === 'NETWORK')
  if (net) net.text = L(def('log').facts.find((f) => f.key === 'NETWORK')!.text)
  const m = sec('modes')
  if (m) {
    m.title = def('modes').title
    m.lead = L(def('modes').lead)
    if (!m.facts.some((f: any) => f.key === 'PVP')) m.facts.push({ key: 'PVP', text: L(def('modes').facts.find((f) => f.key === 'PVP')!.text) })
    m.plus = def('modes').plus.map((text) => ({ text }))
  }
  const t = sec('tuning')
  if (t) {
    t.tag = def('tuning').tag
    t.facts = def('tuning').facts.map((f) => ({ key: f.key, text: L(f.text) }))
  }
  if (!sec('pvp')) {
    const s = def('pvp')
    g.sections.push({ ...s, lead: L(s.lead), facts: s.facts.map((f) => ({ key: f.key, text: L(f.text) })), plus: s.plus.map((text) => ({ text })) })
  } else {
    const s = def('pvp'), cur = sec('pvp')
    cur.tag = s.tag
    cur.facts = s.facts.map((f) => ({ key: f.key, text: L(f.text) }))
    cur.plus = s.plus.map((text) => ({ text }))
  }
  for (const term of ['Point, scram', 'Neut', 'EFT fit', 'Applied']) {
    if (g.glossary.some((x: any) => x.term === term)) continue
    g.glossary.push({ term, text: L(GUIDE.glossary.find((x) => x.term === term)!.text) })
  }
  const { id, updatedAt, createdAt, globalType, ...data } = g
  await p.updateGlobal({ slug: 'guide-page', data, depth: 0 })
  console.log('guide-page: updated')
}

// FOOTER: Changelog (GitHub CHANGELOG.md) → Releases (/releases)
{
  const f: any = await p.findGlobal({ slug: 'footer', depth: 0 })
  for (const col of f.columns || []) for (const l of col.links || []) if (l.label === 'Changelog') { l.label = 'Releases'; l.url = '/releases' }
  const { id, updatedAt, createdAt, globalType, ...data } = f
  await p.updateGlobal({ slug: 'footer', data, depth: 0 })
  console.log('footer: updated')
  void FOOTER
}

// SOURCE PAGE: the NETWORK card
{
  const s: any = await p.findGlobal({ slug: 'source-page', depth: 0 })
  const card = (s.securityCards || []).find((c: any) => c.pill === 'NETWORK')
  if (card) {
    card.status = '✓ NO ANALYTICS'
    card.title = 'Network: updates and the EVE login'
    card.description = L("No account of ours, no analytics. At start it checks GitHub Releases for a newer version (a switch turns it off). One-click update downloads the installer from GitHub and checks its SHA-256. Only in PvP mode, and only if you log in, it reads your skills, implants and killmails from EVE's servers.")
    card.codeCallout = 'github.com/MadisonCatfish/the-norns/releases · login.eveonline.com · esi.evetech.net'
  }
  const { id, updatedAt, createdAt, globalType, ...data } = s
  await p.updateGlobal({ slug: 'source-page', data, depth: 0 })
  console.log('source-page: updated')
}

// FAQ
{
  const ACC = "No. It runs locally, with no account of ours and no server component. It goes online to check for updates (a switch turns it off), to download the installer from GitHub when you click Update and, only if you use Log in with EVE in PvP mode, to read your skills, implants and killmails from EVE's servers."
  const LOGIN_Q = 'What does Log in with EVE read?'
  const LOGIN = "Only your skills, your active clone's implants and your killmails: three read-only scopes. You log in on the official EVE login page, so The Norns never sees your password. The token stays on your PC, encrypted for your Windows user. The game log has no kill line, so the fight recap takes your kills from your killmails only. Without a login, PvP mode counts all skills at V and no implants, and the recap shows \"Kill unknown\"."
  const all = (await p.find({ collection: 'faq', sort: 'order', limit: 100, depth: 0 })).docs as any[]
  const acc = all.find((x) => x.question === 'Does it need a server or an account?')
  if (acc) {
    await p.update({ collection: 'faq', id: acc.id, data: { answer: L(ACC), _status: 'published' } as any })
    const lg = all.find((x) => x.question === LOGIN_Q)
    if (lg) {
      await p.update({ collection: 'faq', id: lg.id, data: { answer: L(LOGIN), _status: 'published' } as any })
    } else {
      for (const x of all.filter((x) => x.order > acc.order)) await p.update({ collection: 'faq', id: x.id, data: { order: x.order + 1, _status: 'published' } as any })
      await p.create({ collection: 'faq', data: { question: LOGIN_Q, answer: L(LOGIN), order: acc.order + 1, _status: 'published' } as any })
    }
    console.log('faq: updated')
  }
}

// ROADMAP: the release row (top) and two feature rows (end). Numbers 28 / 29 and the date wait for the owner.
{
  const REL_TEXT = 'PvP mode: the PvP HUD, EWAR pods, drones bar, fight recap, past fights, Applied % and target resists, Log in with EVE.'
  const R28 = 'The third mode: a compact PvP HUD from your own combat log and your pasted fit, EWAR pods, a drones bar, a fight recap and the recaps of past fights.'
  const R29 = { title: '29 · Log in with EVE: skills, implants, killmails', text: "Read-only EVE login for PvP mode: your skills, your active clone's implants and your killmails (the kills in the fight recap); the token stays on the PC, encrypted for the Windows user." }
  const all = (await p.find({ collection: 'roadmap', sort: 'order', limit: 200, depth: 0 })).docs as any[]
  const rel = all.find((x) => /^Release 1\.8\.\d$/.test(String(x.title)))
  if (!rel) {
    for (const x of all) await p.update({ collection: 'roadmap', id: x.id, data: { order: x.order + 1, _status: 'published' } as any })
    await p.create({ collection: 'roadmap', data: { order: 1, title: 'Release ' + VER, itemStatus: 'done', statusLabel: VER, description: L(REL_TEXT), _status: 'published' } as any })
    const max = all.length + 1
    await p.create({ collection: 'roadmap', data: { order: max + 1, title: '28 · PvP mode', itemStatus: 'done', statusLabel: VER, description: L(R28), _status: 'published' } as any })
    await p.create({ collection: 'roadmap', data: { order: max + 2, title: R29.title, itemStatus: 'done', statusLabel: VER, description: L(R29.text), _status: 'published' } as any })
    console.log('roadmap: +3 rows')
  } else {
    await p.update({ collection: 'roadmap', id: rel.id, data: { title: 'Release ' + VER, statusLabel: VER, description: L(REL_TEXT), _status: 'published' } as any })
    const r28 = all.find((x) => String(x.title).startsWith('28 · PvP mode'))
    if (r28) await p.update({ collection: 'roadmap', id: r28.id, data: { statusLabel: VER, description: L(R28), _status: 'published' } as any })
    const r = all.find((x) => String(x.title).startsWith('29 · Log in with EVE'))
    if (r) await p.update({ collection: 'roadmap', id: r.id, data: { title: R29.title, statusLabel: VER, description: L(R29.text), _status: 'published' } as any })
    console.log('roadmap: release, 28, 29 refreshed to ' + VER)
  }
}

// RELEASES: v1.8.1 is live on GitHub (29.11.2026): it becomes the latest release, with its date; the others lose isLatest.
// A v1.8.0 row from the earlier preparation becomes v1.8.1. Notes: CHANGELOG.md, the 1.8.1 block then the 1.8.0-beta block, word for word.
{
  const notes = [
    "- Past fights from your EVE logs (local logs only, nothing is sent): Settings → Modes → PvP has a \"Show last fight recap\" key and a calendar. Days with fights have a dot; a click shows that day's last fight. The bottom row shows the recap of the last 1.5 h, 1 h or 30 min, or Today; From / To fields (hh:mm, EVE time) show the recap of any time up to 6 h.",
    "- Fight recap: the timeline scrolls with the mouse wheel and the saved picture holds all of it; keys go to the fight before or after and to the calendar. New timeline rows: fleet warp (with the pilot you followed), gate jump (from → to) and the first hit on the next grid.",
    "- MY SHIP says \"Not this fit\" when the fit pasted in Settings is not the ship in the log.",
    "- Fight boundaries, the same live and in past fights: a gate jump or a fleet warp ends a fight at once; else a fight ends after max(30 s, 3 × the slowest weapon cycle) with no line. Grid tackle keeps a fight going; remote reps do not start or keep one. Hits on structures and deployables, and smartbomb or Vorton hits on fleet mates, make no fight. Tuning: \"New fight after\" (30 s, was 60 s) and the new \"Or weapon cycles\" (3).",
    "- Battles: fights joined by fleet warps within 300 s (Tuning \"Battle joins grids within\") make one battle with one recap (\"· 2 grids\"); a gate jump ends it. The live HUD still shows one recap per grid.",
    "- The Compact / Full key is dark and does nothing (tooltip \"No compact view on this screen\", the tray item greyed) where Compact changes nothing: over Settings, the PvP log pick, a past fight's recap and while the ship database loads.",
    "- PvP mode: the third mode in Settings → Modes, beside Standard and Competition. The body becomes a compact PvP HUD built from your own combat log: one EVE window, one log, the character picked when the mode starts. It reads the log only and sends nothing into the game.",
    "- Your ship from a pasted fit (EFT text, any client language): resists, HP, EHP (also with the Assault Damage Control on) and capacitor as the Fitting window shows them. One database from CCP's static data covers every ship, weapon, charge, drone and module, Fractured Skies included.",
    "- The HUD: CAP (the enemy neut pressure against your peak recharge, and a clear \"capacitor empty\"), DPS by each weapon's own cycle, reps and spool-up; TARGET with its weak damage type and SHOOT; APPLICATION, the hit quality of each weapon over the last 20 s; an optional drones bar for your drones and the enemy's; EWAR pods beside the body for disruptors, scramblers, neuts and nosferatu on you, with the pilots. MY SHIP, the fight lines and the drones bar can be turned off. After 30 s with no combat line the modules go back to their placeholders.",
    "- Fight recap after a fight: the outcome (from EVE killmails only), damage dealt, peak DPS, hit quality for weapons and drones apart, a timeline from the enemy's landing, a table per weapon and the neuts on you. Copy it as text or save a picture to Pictures\\The Norns. Every value has a tooltip.",
    "- Applied % and the target's resists: with a fit, the app works out each weapon's full damage (ship bonuses, damage modules, skills, implants) and compares it with your log. The recap shows how much of it reached the target, and TARGET shows the resists your hits point to (≈).",
    "- Log in with EVE (Modes → PvP → Skills) to use your real skills and implants, and to see your kills in the recap from your killmails (the game log has no kill line, so without a login the kill is unknown): read only, the token stays on your PC, encrypted for your Windows user. Without a login: all skills at V, no implants.",
    "- The recap also shows your own ship destroyed, from your own killmail (red, with its time in the timeline).",
    "- Tuning has three new pages for PvP mode: PvP HUD, PvP damage and EVE login. The Inspector shows the PvP fight and each EVE character.",
    "- A running EVE client's log can be picked even after more than 30 minutes without a line.",
  ].join('\n')
  const tag = 'v' + VER
  const gh = 'https://github.com/MadisonCatfish/the-norns/releases'
  const urls = {
    installerUrl: `${gh}/download/${tag}/TheNorns-Setup-${VER}.exe`,
    portableUrl: `${gh}/download/${tag}/TheNorns-${VER}-portable.zip`,
    githubReleaseUrl: `${gh}/tag/${tag}`,
  }
  const rows = (await p.find({ collection: 'releases', where: { version: { in: ['v1.8.0', tag] } }, limit: 5, depth: 0 })).docs as any[]
  const row = rows.find((x) => x.version === tag) || rows[0]
  if (row) {
    await p.update({ collection: 'releases', id: row.id, data: { version: tag, isLatest: true, publishedAt: '2026-11-29T12:00:00.000Z', ...urls, changelog: L(notes), _status: 'published' } as any })
    console.log(`releases: ${row.version} → ${tag}, notes refreshed`)
  } else {
    await p.create({ collection: 'releases', data: { version: tag, isLatest: true, publishedAt: '2026-11-29T12:00:00.000Z', ...urls, changelog: L(notes), _status: 'published' } as any })
    console.log(`releases: + ${tag} (not latest, no date)`)
  }
  for (const x of (await p.find({ collection: 'releases', where: { and: [{ isLatest: { equals: true } }, { version: { not_equals: tag } }] }, limit: 20, depth: 0 })).docs as any[])
    await p.update({ collection: 'releases', id: x.id, data: { isLatest: false, _status: 'published' } as any })
}
process.exit(0)
