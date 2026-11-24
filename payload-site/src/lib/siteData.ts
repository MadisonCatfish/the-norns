// Data for the public pages, read from Payload with safe fallbacks (the page still renders if the DB is down).
import { getPayload } from 'payload'
import config from '@payload-config'

export type Release = { version: string; installerUrl: string; portableUrl: string; githubUrl: string }
const FALLBACK: Release = {
  version: '1.7.0',
  installerUrl: 'https://github.com/MadisonCatfish/the-norns/releases/download/v1.7.0/TheNorns-Setup-1.7.0.exe',
  portableUrl: 'https://github.com/MadisonCatfish/the-norns/releases/download/v1.7.0/TheNorns-1.7.0-portable.zip',
  githubUrl: 'https://github.com/MadisonCatfish/the-norns/releases/tag/v1.7.0',
}

async function payload() {
  return getPayload({ config })
}

export async function getLatestRelease(): Promise<Release> {
  try {
    const p = await payload()
    const r = (await p.find({ collection: 'releases', where: { isLatest: { equals: true } }, limit: 1 })).docs[0] as any
    if (!r) return FALLBACK
    return {
      version: String(r.version || FALLBACK.version).replace(/^v/, ''),
      installerUrl: r.installerUrl || FALLBACK.installerUrl,
      portableUrl: r.portableUrl || FALLBACK.portableUrl,
      githubUrl: r.githubReleaseUrl || FALLBACK.githubUrl,
    }
  } catch {
    return FALLBACK
  }
}

export async function getFaq(fallback: [string, string][]): Promise<[string, string][]> {
  try {
    const p = await payload()
    const docs = (await p.find({ collection: 'faq', sort: 'order', limit: 100 })).docs as any[]
    const items = docs.filter((d) => d.question && d.answer).map((d) => [String(d.question), String(d.answer)] as [string, string])
    return items.length ? items : fallback
  } catch {
    return fallback
  }
}

export type RoadmapLists = { released: [string, string][]; planned: [string, string][]; cancelled: [string, string][] }
/** The roadmap collection reduced to features: release rows are skipped, the "NN · " number is dropped,
 *  done / wip count as released (owner: a shipped feature is released even with small follow-ups open). */
export async function getRoadmap(fallback: RoadmapLists): Promise<RoadmapLists> {
  try {
    const p = await payload()
    const docs = (await p.find({ collection: 'roadmap', sort: 'order', limit: 200 })).docs as any[]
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
  } catch {
    return fallback
  }
}

export async function getSourcePage(): Promise<any | null> {
  try {
    const p = await payload()
    return await p.findGlobal({ slug: 'source-page' })
  } catch {
    return null
  }
}
