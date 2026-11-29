import type { Metadata } from 'next'
import { SceneHub } from '@/components/site/SceneHub'
import { SiteHeader } from '@/components/site/SiteHeader'
import { SiteFooter } from '@/components/site/SiteFooter'
import { SuggestForm } from '@/components/site/SuggestForm'
import { getLatestRelease, getRoadmap, getRoadmapPage } from '@/lib/siteData'
import { Rich } from '@/components/site/Rich'

export async function generateMetadata(): Promise<Metadata> {
  const t = await getRoadmapPage()
  return { title: t.seo.title, description: t.seo.description }
}
export const dynamic = 'force-dynamic'
export const revalidate = 0

// Features only, no task details (owner, 24.11.2026). A feature that shipped is Released even if small follow-ups
// stayed open in the old roadmap.
const RELEASED_FB: [string, string][] = [
  ['PvP mode', '1.8.1'], ['Log in with EVE: skills, implants, killmails', '1.8.1'], ['Tuning', '1.7.0'], ['Warp on the power display', '1.7.0'], ['Eye comfort and hull tones', '1.6.0'], ['Alert sounds', '1.6.0'],
  ['Seven languages', '1.6.0'], ['Minimize to the tray', '1.5.1'], ['Compact / full mode key', '1.5.1'], ['Power display animations', '1.5.1'],
  ['Read logs: spawns from old sessions', '1.5.1'], ['Client preview and switching (Carousel)', '1.5.0'], ['Settings typography and structure', '1.5.0'],
  ['Updates in one click', '1.5.0'], ['Statistics and the calendar', '1.5.0'], ['Formula card animation', '1.5.0'], ['Chinese (zh)', '1.5.0'],
  ['Update check on start', '1.4.0'], ['Competition mode', '1.4.0'], ['Compact mode', '1.4.0'], ['Potato mode', '1.4.0'],
  ['Dreadnought spawn alert', '1.3.0'], ['Faction spawn statistics', '1.3.0'], ['No-client alarm on the power display', '1.3.0'], ['Anomaly timer', '1.2.0'],
]
const PLANNED_FB: [string, string][] = [['ESS share: in hand against the bank', 'NEXT'], ['Classic mode: smartbomb fleets without EDENCOM', 'PLANNED'], ['Code signing', 'PLANNED']]
const CANCELLED_FB: [string, string][] = [['ESS escrow payment', 'CANCELLED'], ['Settings: room for more pages', 'CANCELLED']]

function Rows({ items, kind }: { items: [string, string][]; kind: 'rel' | 'plan' | 'can' }) {
  return (
    <ul className="rm-col">
      {items.map(([n, v]) => (
        <li key={n} className={'rm-row ' + kind}>
          <i />
          <span>{n}</span>
          <b className={v === 'NEXT' ? 'next' : ''}>{v}</b>
        </li>
      ))}
    </ul>
  )
}

export default async function Roadmap() {
  const rel = await getLatestRelease()
  const t = await getRoadmapPage()
  const { released: RELEASED, planned: PLANNED, cancelled: CANCELLED } = await getRoadmap({ released: RELEASED_FB, planned: PLANNED_FB, cancelled: CANCELLED_FB })
  const total = RELEASED.length + PLANNED.length
  const pct = Math.round((RELEASED.length / total) * 100)
  const half = Math.ceil(RELEASED.length / 2)
  return (
    <SceneHub>
      <SiteHeader active="/roadmap" />
      <main>
        <section className="page-head">
          <div className="wrap">
            <span className="label">{t.label}</span>
            <h1 className="display-l">{t.title}</h1>
            <Rich value={t.lead} className="lead" />
            <div className="progress">
              <div className="progress-top"><span className="title">{RELEASED.length} of {total} planned features released</span><b>{pct} %</b></div>
              <div className="bar"><i style={{ width: `${pct}%` }} /></div>
              <div className="progress-keys">
                <div>
                  <span className="label"><i className="sq rel" />RELEASED {RELEASED.length}</span>
                  <span className="label"><i className="sq plan" />PLANNED {PLANNED.length}</span>
                  <span className="label"><i className="sq can" />CANCELLED {CANCELLED.length}</span>
                </div>
                <span className="label">{rel.version} PUBLISHED</span>
              </div>
            </div>
          </div>
        </section>
        <section className="rm-lists">
          <div className="wrap">
            <span className="label">RELEASED · {RELEASED.length}</span>
            <div className="rm-grid"><Rows items={RELEASED.slice(0, half)} kind="rel" /><Rows items={RELEASED.slice(half)} kind="rel" /></div>
            <div className="rm-grid rm-gap">
              <div><span className="label">PLANNED · {PLANNED.length}</span><Rows items={PLANNED} kind="plan" /></div>
              <div><span className="label">CANCELLED · {CANCELLED.length}</span><Rows items={CANCELLED} kind="can" /></div>
            </div>
          </div>
        </section>
        <section className="suggest" id="suggest">
          <div className="wrap suggest-grid">
            <div className="suggest-head">
              <span className="label">{t.suggestLabel}</span>
              <h2 className="display-m">{t.suggestTitle}</h2>
              <Rich value={t.suggestText} />
              <p className="mailto"><span className="label">OR WRITE TO</span><a href={`mailto:${t.email}`}>{t.email}</a></p>
            </div>
            <SuggestForm to={t.email} />
          </div>
        </section>
      </main>
      <SiteFooter />
    </SceneHub>
  )
}
