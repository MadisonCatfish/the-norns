import type { Metadata } from 'next'
import './guide.css'
import { SceneHub } from '@/components/site/SceneHub'
import { SiteHeader } from '@/components/site/SiteHeader'
import { SiteFooter } from '@/components/site/SiteFooter'
import { HeroGrid, Key } from '@/components/site/ui'
import { GuideFigure, GuideIndex, WarpField } from '@/components/site/guide'
import { fill, getGuide, getLatestRelease } from '@/lib/siteData'
import { Rich } from '@/components/site/Rich'

export async function generateMetadata(): Promise<Metadata> {
  const g = await getGuide()
  return { title: g.seo.title, description: g.seo.description }
}
export const dynamic = 'force-dynamic'
export const revalidate = 0

/** "01 · LOG" → "Log" (the index name), "LOG" (the figure caption). */
const shortName = (label: string) => {
  const s = label.replace(/^\s*\d+\s*·\s*/, '').trim()
  if (s === 'PVP') return 'PvP'
  return s.charAt(0) + s.slice(1).toLowerCase()
}

export default async function Guide() {
  const rel = await getLatestRelease()
  const g = await getGuide()
  const f = (x: string) => fill(x, rel)
  const sections = g.sections.filter((s) => s.anchor && s.title)
  return (
    <SceneHub>
      <SiteHeader active="/guide" />
      <main>
        <section className="hero g-hero">
          <HeroGrid />
          <div className="wrap hero-content">
            <span className="label">{g.label}</span>
            <h1 className="display-l g-title">{g.title}</h1>
            <Rich value={g.lead} className="lead" />
            <div className="g-meta">{g.meta.map((m) => <span key={m} className="label">{f(m)}</span>)}</div>
          </div>
        </section>

        <div className="wrap g-body">
          <GuideIndex
            title={g.indexTitle}
            items={sections.map((s) => ({ anchor: s.anchor, name: shortName(s.label) }))}
            extra={[{ label: 'Glossary', url: '#glossary' }, ...(g.cta.secondaryUrl ? [{ label: 'FAQ →', url: g.cta.secondaryUrl }] : [])]}
          />
          <div className="g-sections">
            {sections.map((s, i) => (
              <article key={s.anchor + i} id={s.anchor} className="g-sec">
                <div className="g-head">
                  <div className="g-label"><span className="label">{s.label}</span>{s.tag && <span className="label accent g-tag">{s.tag}</span>}</div>
                  <h2 className="g-h2">{s.title}</h2>
                  <Rich value={s.lead} className="g-lead" />
                </div>
                <GuideFigure kind={s.figure} n={i + 1} caption={shortName(s.label).toUpperCase()} />
                {s.facts.length > 0 && (
                  <dl className="g-facts">
                    {s.facts.map((x, j) => <div key={x.key + j}><dt className="label">{x.key}</dt><Rich value={x.text} as="dd" /></div>)}
                  </dl>
                )}
                {s.plus.length > 0 && (
                  <div className="g-plus"><span>In the app</span>{s.plus.map((p) => <span key={p}>{p} <i>+</i></span>)}</div>
                )}
              </article>
            ))}

            <section id="glossary" className="g-sec g-gloss">
              <span className="label">{g.glossaryLabel}</span>
              <h2 className="g-h2">{g.glossaryTitle}</h2>
              <dl>
                {g.glossary.map((x) => <div key={x.term}><dt>{x.term}</dt><Rich value={x.text} as="dd" /></div>)}
              </dl>
            </section>
          </div>
        </div>

        <section className="section cta g-cta">
          <WarpField />
          <div className="wrap">
            <h2 className="display-xl">{g.cta.title}</h2>
            <div className="keys">
              <Key primary icon="down" href={rel.installerUrl}>{f(g.cta.primaryLabel)}</Key>
              {g.cta.secondaryLabel && <Key href={g.cta.secondaryUrl}>{g.cta.secondaryLabel}</Key>}
            </div>
            <span className="label dim">{g.cta.meta}</span>
          </div>
        </section>
      </main>
      <SiteFooter />
    </SceneHub>
  )
}
