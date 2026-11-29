// Data for the public pages, read from Payload with safe fallbacks (the page still renders if the DB is down).
// In Next draft mode (only via /next/preview, after the admin login) the pages read drafts, for Live Preview.
import { draftMode } from 'next/headers'
import { cache } from 'react'
import { getPayload } from 'payload'
import config from '@payload-config'
import { FOOTER, HEADER, HOME, ROADMAP_PAGE, SOURCE_EXTRA } from '@/content/defaults'
import { GUIDE } from '@/content/guide'
import { isEmptyRich, isLexical } from '@/lib/lexical'

export type Release = { version: string; installerUrl: string; portableUrl: string; githubUrl: string }
const FALLBACK: Release = {
  version: '1.8.1',
  installerUrl: 'https://github.com/MadisonCatfish/the-norns/releases/download/v1.8.1/TheNorns-Setup-1.8.1.exe',
  portableUrl: 'https://github.com/MadisonCatfish/the-norns/releases/download/v1.8.1/TheNorns-1.8.1-portable.zip',
  githubUrl: 'https://github.com/MadisonCatfish/the-norns/releases/tag/v1.8.1',
}

async function payload() {
  return getPayload({ config })
}

export const isDraft = cache(async (): Promise<boolean> => {
  try {
    return (await draftMode()).isEnabled
  } catch {
    return false
  }
})

/** Shapes Payload data like `def`. A stored value wins, also an empty string or an empty list (the owner cleared it);
 *  only a missing value (null / undefined: no row, failed read, new column) takes the default.
 *  A string[] default reads Payload list rows ({ text }). Extra keys from Payload (id, …) are dropped. */
export function merge<T>(def: T, val: any): T {
  if (Array.isArray(def)) {
    if (!Array.isArray(val)) return def
    if (typeof def[0] === 'string') return val.map((r) => (typeof r === 'string' ? r : r?.text)).filter(Boolean) as T
    const blank = (o: any): any => Object.fromEntries(Object.entries(o).map(([k, v]) => [k, typeof v === 'boolean' ? false : typeof v === 'string' ? '' : v]))
    return val.map((r, i) => merge((def[i] ?? blank(def[0])) as any, r)) as T
  }
  if (def && typeof def === 'object') {
    const out: any = {}
    for (const k of Object.keys(def as any)) out[k] = merge((def as any)[k], val?.[k])
    return out
  }
  if (typeof def === 'boolean') return (typeof val === 'boolean' ? val : def) as T
  // A rich text field (Lexical JSON) stands in for a string default; the page renders both with <Rich>.
  if (typeof def === 'string') return (typeof val === 'string' || isLexical(val) ? val : def) as T
  return (val ?? def) as T
}

/** {version}, {installer}, {portable} in admin text. */
export const fill = (s: string, rel: Release) =>
  s.replace(/\{version\}/g, rel.version).replace(/\{installer\}/g, rel.installerUrl).replace(/\{portable\}/g, rel.portableUrl)

/** Public reads see published documents only; draft mode (Live Preview) sees drafts too. */
const live = (draft: boolean, where: any = {}) => (draft ? where : { and: [where, { _status: { equals: 'published' } }] })
const fail = (what: string, e: unknown) => console.error(`[siteData] ${what}:`, (e as Error)?.message)

const getGlobal = cache(async (slug: string): Promise<any | null> => {
  try {
    const p = await payload()
    const draft = await isDraft()
    return await p.findGlobal({ slug: slug as any, draft, overrideAccess: draft, depth: 0 })
  } catch (e) {
    console.error(`[siteData] global ${slug}:`, (e as Error).message)
    return null
  }
})

export const getLatestRelease = cache(async (): Promise<Release> => {
  try {
    const p = await payload()
    const draft = await isDraft()
    const r = (await p.find({ collection: 'releases', where: live(draft, { isLatest: { equals: true } }), limit: 1, draft, overrideAccess: draft, depth: 0 })).docs[0] as any
    if (!r) return FALLBACK
    return {
      version: String(r.version || FALLBACK.version).replace(/^v/, ''),
      installerUrl: r.installerUrl || FALLBACK.installerUrl,
      portableUrl: r.portableUrl || FALLBACK.portableUrl,
      githubUrl: r.githubReleaseUrl || FALLBACK.githubUrl,
    }
  } catch (e) {
    fail('releases', e)
    return FALLBACK
  }
})

export async function getHome() {
  return merge(HOME, await getGlobal('home-page'))
}
export async function getGuide() {
  return merge(GUIDE, await getGlobal('guide-page'))
}
export async function getRoadmapPage() {
  return merge(ROADMAP_PAGE, await getGlobal('roadmap-page'))
}
export async function getHeader() {
  const h = await getGlobal('header')
  return { ...merge(HEADER, h), ctaUrl: typeof h?.ctaUrl === 'string' ? h.ctaUrl : '' }
}
export async function getFooter() {
  return merge(FOOTER, await getGlobal('footer'))
}
export async function getSourcePage(): Promise<any | null> {
  return getGlobal('source-page')
}
export function sourceExtra(sp: any) {
  return merge(SOURCE_EXTRA, sp)
}

export async function getFaq(fallback: [string, string][]): Promise<[string, unknown][]> {
  try {
    const p = await payload()
    const draft = await isDraft()
    const docs = (await p.find({ collection: 'faq', where: live(draft), sort: 'order', limit: 100, draft, overrideAccess: draft, depth: 0 })).docs as any[]
    const items = docs.filter((d) => d.question && !isEmptyRich(d.answer)).map((d) => [String(d.question), d.answer] as [string, unknown])
    return items.length ? items : fallback
  } catch (e) {
    fail('faq', e)
    return fallback
  }
}

export type ReleaseNote = { version: string; date: string | null; githubUrl: string; installerUrl: string; changelog: unknown; latest: boolean }
/** /releases: every published release, newest version first. */
export async function getReleases(): Promise<ReleaseNote[]> {
  try {
    const p = await payload()
    const draft = await isDraft()
    const docs = (await p.find({ collection: 'releases', where: live(draft), limit: 200, draft, overrideAccess: draft, depth: 0 })).docs as any[]
    const v = (s: string) => s.replace(/^v/, '').split('.').map((x) => x.padStart(3, '0')).join('.')
    return docs
      .filter((d) => d.version)
      .map((d) => ({
        version: String(d.version).replace(/^v/, ''),
        date: d.publishedAt || null,
        githubUrl: d.githubReleaseUrl || '',
        installerUrl: d.installerUrl || '',
        changelog: d.changelog,
        latest: !!d.isLatest,
      }))
      .sort((a, b) => v(b.version).localeCompare(v(a.version)))
  } catch (e) {
    fail('releases list', e)
    return []
  }
}

export type RoadmapLists = { released: [string, string][]; planned: [string, string][]; cancelled: [string, string][] }
/** The roadmap collection reduced to features: release rows are skipped, the "NN · " number is dropped,
 *  done / wip count as released (owner: a shipped feature is released even with small follow-ups open). */
export async function getRoadmap(fallback: RoadmapLists): Promise<RoadmapLists> {
  try {
    const p = await payload()
    const draft = await isDraft()
    const docs = (await p.find({ collection: 'roadmap', where: live(draft), sort: 'order', limit: 200, draft, overrideAccess: draft, depth: 0 })).docs as any[]
    const out: RoadmapLists = { released: [], planned: [], cancelled: [] }
    for (const d of docs) {
      const title = String(d.title || '').replace(/^\s*\d+\s*·\s*/, '').trim()
      if (!title || /^release\s+\d/i.test(title)) continue
      const status = String(d.itemStatus || '')
      const ver = (String(d.statusLabel || '').match(/\d+\.\d+\.\d+/) || [''])[0]
      if (status === 'done' || status === 'wip') out.released.push([title, ver])
      else if (status === 'cancelled') out.cancelled.push([title, 'CANCELLED'])
      else out.planned.push([title, status === 'todo' ? 'NEXT' : 'PLANNED'])
    }
    const v = (s: string) => s.split('.').map((x) => x.padStart(3, '0')).join('.')
    out.released.sort((a, b) => v(b[1]).localeCompare(v(a[1])))
    return out.released.length ? out : fallback
  } catch (e) {
    fail('roadmap', e)
    return fallback
  }
}
