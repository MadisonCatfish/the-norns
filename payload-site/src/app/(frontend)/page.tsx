import type React from 'react'
import type { Metadata } from 'next'
import { SiteHeader } from '@/components/site/SiteHeader'
import { SceneHub } from '@/components/site/SceneHub'
import { SiteFooter } from '@/components/site/SiteFooter'
import { getLatestRelease, getFaq, getHome, fill } from '@/lib/siteData'
import {
  Key, Clip, HeroGrid, FigStandard, FigCompetition, Plates,
  TuningSketch, LogCode, SiteCounter, MoreTabs, PassiveArt,
} from '@/components/site/ui'
import { Rich } from '@/components/site/Rich'

const FAQ_FALLBACK: [string, string][] = [
  ['Which Windows versions does it run on?', 'Windows 10 and 11. It needs .NET Framework 4.8, which Windows 10 and 11 already include.'],
  ['Does it need a server or an account?', "No. It runs locally, with no account of ours and no server component. It goes online to check for updates (a switch turns it off), to download the installer from GitHub when you click Update and, only if you use Log in with EVE in PvP mode, to read your skills, implants and killmails from EVE's servers."],
  ['What does Log in with EVE read?', "Only your skills, your active clone's implants and your killmails: three read-only scopes. You log in on the official EVE login page, so The Norns never sees your password. The token stays on your PC, encrypted for your Windows user. The game log has no kill line, so the fight recap takes your kills from your killmails only. Without a login, PvP mode counts all skills at V and no implants, and the recap shows \"Kill unknown\"."],
  ['What does the update check send?', 'It asks GitHub Releases for the latest version. It sends nothing about you or your game clients, beyond the normal request to GitHub.'],
  ['How do I turn the update check off?', 'Settings → General, or the "Check for updates at start" switch in the installer.'],
  ['Does it send keystrokes or clicks to the game?', 'No. The optional Carousel module (off by default) can bring a client window to the front and switch between clients with hotkeys. Nothing else sends input.'],
  ['Does it read game memory or inject code?', 'No. It reads the text logs in Documents\EVE\logs\Gamelogs and the titles of the EVE windows. It does not inject DLLs or read process memory.'],
  ['Where are my settings and session data kept?', 'In %LOCALAPPDATA%\The Norns. Installing or updating the app keeps them.'],
  ['Is it allowed on the official servers?', "The app does not connect to any game server. We cannot promise how CCP treats third-party tools, so read CCP's current policies before you use any tool."],
  ['Is it affiliated with CCP?', 'No. The Norns is a free, open-source, fan-made tool under the MIT license.'],
  ['Can I see the source code?', 'Yes. The code is on GitHub, and Source & Build shows how to build it yourself.'],
  ['Which languages does it support?', 'English, Ukrainian, Spanish, German, Italian, French and Chinese (Simplified). Settings → General switches the language.'],
]

const Plus = ({ title, items }: { title: string; items: string[] }) => (
  <div className="plus">
    <span className="plus-title">{title}</span>
    <ul>{items.map((i) => <li key={i}>{i} <i>+</i></li>)}</ul>
  </div>
)

const pct = (x: number, y: number) => ({ left: `${(x / 560) * 100}%`, top: `${(y / 280) * 100}%` })

export async function generateMetadata(): Promise<Metadata> {
  const h = await getHome()
  return { title: h.seo.title, description: h.seo.description }
}

// PvP pictures: 1:1 renders of the app (build pvp41 self-test). /assets is cached immutable: a new picture = a new name.
const PVP = { hud: '/assets/pvp/pvp-hud.webp', drones: '/assets/pvp/pvp-drones.webp', recap: '/assets/pvp/pvp-recap.webp' }

const CLIP_LABEL: Record<string, string> = { live: 'The Norns in Standard mode', competition: 'The Norns in Competition mode' }

export const dynamic = 'force-dynamic'
export const revalidate = 0

export default async function Home() {
  const rel = await getLatestRelease()
  const FAQ = await getFaq(FAQ_FALLBACK)
  const h = await getHome()
  const f = (x: string) => fill(x, rel)
  return (
    <SceneHub>
      <SiteHeader />
      <main>
        {/* HERO */}
        <section className="hero">
          <HeroGrid />
          <div className="wrap hero-content">
            <span className="label">{h.hero.label}</span>
            <h1 className="display-l two-tone hero-title">{h.hero.title} <span>{h.hero.titleAccent}</span></h1>
            <div className="hero-actions">
              <Key primary icon="down" href={rel.installerUrl}>{f(h.hero.primaryLabel)}</Key>
              <Key icon="arrow" href={h.hero.secondaryUrl}>{h.hero.secondaryLabel}</Key>
              <span className="meta">{h.hero.meta}</span>
            </div>
          </div>
          <div className="wrap showcase">
            {h.hero.showcase.map((x, i) => (
              <figure key={i}>
                {x.kind === 'tuning'
                  ? <div className="render render-sketch"><TuningSketch /></div>
                  : x.kind === 'pvp'
                    ? <div className="render render-shot"><img src={PVP.drones} width={538} height={468} alt="The Norns PvP HUD in a fight: my ship, the target and its weakest resist, hit quality, the drones bar" loading="lazy" /></div>
                    : <div className="render"><Clip name={x.kind} label={CLIP_LABEL[x.kind] || x.label} /></div>}
                <figcaption><span className={'label' + (x.accent ? ' accent' : '')}>{x.label}</span><Rich value={x.caption} inline /></figcaption>
              </figure>
            ))}
          </div>
        </section>

        {/* 01 TELEMETRY */}
        <section className="section" id="telemetry">
          <div className="wrap">
            <div className="head split">
              <div><span className="label">{h.telemetry.label}</span><h2 className="display-l">{h.telemetry.title}</h2></div>
              <div><Rich value={h.telemetry.body} className="body" />{h.telemetry.linkLabel && <a className="more-link" href={h.telemetry.linkUrl}>{h.telemetry.linkLabel}</a>}</div>
            </div>
            <div className="telemetry">
              <LogCode />
              <div className="read-arrow"><span className="label">READ</span><i /></div>
              <div className="telemetry-body"><Clip name="live" label="The same moment on the hull" /></div>
            </div>
          </div>
        </section>

        {/* 02 MODES */}
        <section className="section" id="modes">
          <div className="wrap">
            <div className="head split">
              <div><span className="label">{h.modes.label}</span><h2 className="display-l">{h.modes.title}</h2></div>
              <div><Rich value={h.modes.body} className="body" />{h.modes.linkLabel && <a className="more-link" href={h.modes.linkUrl}>{h.modes.linkLabel}</a>}</div>
            </div>
            <div className="modes">
              <div className="mode-card">
                <div className="mode-top"><span className="label">FIG 2.1</span><span className="label strong">{h.modes.standardTitle}</span></div>
                <div className="glass">
                  <FigStandard>
                    <span className="tag" style={pct(410, 222)}>ANCHOR · SMARTBOMBS</span>
                    <span className="tag" style={pct(88, 236)}>THUNDER PACK</span>
                  </FigStandard>
                </div>
                <div className="module">
                  <span className="label">{h.modes.standardModule}</span>
                  <div className="sb-bars">{[0.92, 0.78, 1, 0.64, 0.86, 0.71].map((v, i) => <i key={i} style={{ ['--v' as string]: v, ['--i' as string]: i } as React.CSSProperties} />)}</div>
                </div>
              </div>
              <div className="mode-card">
                <div className="mode-top"><span className="label">FIG 2.2</span><span className="label strong">{h.modes.competitionTitle}</span></div>
                <div className="glass">
                  <FigCompetition>
                    <span className="tag red" style={pct(440, 166)}>SPAWN</span>
                    <span className="tag accent" style={pct(352, 140)}>RUNNER</span>
                    <span className="tag" style={pct(88, 236)}>THUNDER PACK</span>
                  </FigCompetition>
                </div>
                <div className="module">
                  <span className="label">{h.modes.competitionModule}</span>
                  <svg className="ecg" viewBox="0 0 400 60" preserveAspectRatio="none" aria-hidden>
                    <path className="ecg-in" d="M0 40 L40 40 L48 12 L56 52 L64 40 L120 40 L128 8 L136 54 L144 40 L210 40 L218 16 L226 50 L234 40 L300 40 L308 10 L316 52 L324 40 L400 40" />
                    <path className="ecg-rep" d="M0 46 C60 44 100 47 160 45 S260 46 400 44" />
                  </svg>
                  <div className="ecg-keys"><span className="label"><i className="dot y" />INTAKE</span><span className="label"><i className="dot w" />REPAIR</span></div>
                </div>
              </div>
              <div className="mode-card mode-pvp">
                <div className="mode-top"><span className="label">FIG 2.3</span><span className="label strong">{h.modes.pvpTitle}</span></div>
                <div className="pvp-shots">
                  <div className="glass pvp-shot"><img src={PVP.hud} width={719} height={422} alt="The PvP HUD: my ship and capacitor, the target and its weakest resist, hit quality, and the EWAR pods window beside the hull" loading="lazy" /></div>
                  <div className="module pvp-recap">
                    <span className="label">{h.modes.pvpModule}</span>
                    <img src={PVP.recap} width={538} height={493} alt="The fight recap card: damage dealt, peak DPS, hit quality, a timeline and a table per weapon" loading="lazy" />
                  </div>
                </div>
                <div className="pvp-text">
                  <Rich value={h.modes.pvpText} className="body" />
                  <div><Rich value={h.modes.pvpLimits} className="pvp-limits" />{h.modes.pvpLinkLabel && <a className="more-link" href={h.modes.pvpLinkUrl}>{h.modes.pvpLinkLabel}</a>}</div>
                </div>
              </div>
            </div>
            <Plus title={h.modes.plusTitle} items={h.modes.plus} />
          </div>
        </section>

        {/* 03 STATISTICS (inverse) */}
        <section className="section inverse" id="statistics">
          <div className="wrap">
            <div className="head">
              <span className="label">{h.statistics.label}</span>
              <h2 className="display-l two-tone">{h.statistics.title} <span>{h.statistics.titleAccent}</span></h2>
            </div>
            <div className="stats">
              <ol className="steps">
                {h.statistics.steps.map((x, i) => (
                  <li key={i} className={i === 0 ? 'on' : ''}><em>{String(i + 1).padStart(2, '0')}</em><div><b>{x.title}</b><Rich value={x.text} /></div></li>
                ))}
              </ol>
              <div className="stat-scene">
                <span className="label">FIG 3.1 · WARP IN</span>
                <div className="warp-track"><i /><span className="label l">WARP</span><span className="label m">SITE 07</span><span className="label r">WARP</span></div>
                <SiteCounter />
                <table className="sessions">
                  <thead><tr><th>DATE</th><th>LENGTH</th><th>SITES</th><th>PER SITE</th><th>★</th><th>ISK</th></tr></thead>
                  <tbody>
                    {[['24.11', '3:12', '38', '4:41', '2', '7.18B'], ['23.11', '2:05', '24', '4:58', '1', '4.52B'], ['21.11', '4:40', '57', '4:33', '3', '10.9B'], ['20.11', '1:18', '15', '5:06', '0', '2.77B']].map((r) => (
                      <tr key={r[0]}>{r.map((c, i) => <td key={i}>{c}</td>)}</tr>
                    ))}
                  </tbody>
                </table>
                <div className="cal"><span className="label">NOVEMBER</span><div>{Array.from({ length: 30 }, (_, i) => <i key={i} className={i === 23 ? 'today' : [1, 3, 6, 7, 9, 12, 14, 16, 17, 19, 20, 22].includes(i) ? 'had' : ''} />)}</div></div>
              </div>
            </div>
            <Plus title={h.statistics.plusTitle} items={h.statistics.plus} />
          </div>
        </section>

        {/* 04 ALARMS */}
        <section className="section" id="alarms">
          <div className="wrap">
            <div className="head">
              <span className="label">{h.alarms.label}</span>
              <h2 className="display-l two-tone">{h.alarms.title} <span>{h.alarms.titleAccent}</span></h2>
            </div>
            <div className="alarms">
              {h.alarms.cards.slice(0, 3).map((x, i) => (
                <figure key={i}>
                  <span className="label">FIG 4.{i + 1}</span>
                  {i === 0 && <Plates kind="titan" />}
                  {i === 1 && <Plates kind="dread" />}
                  {i === 2 && <Plates kind="commander"><span className="badge">★ 3</span></Plates>}
                  <h3>{x.title}</h3><Rich value={x.text} />
                </figure>
              ))}
            </div>
          </div>
        </section>

        {/* 05 PASSIVE */}
        <section className="section">
          <div className="wrap">
            <div className="head">
              <span className="label">{h.passive.label}</span>
              <h2 className="display-l two-tone">{h.passive.title} <span>{h.passive.titleAccent}</span></h2>
            </div>
            <div className="trust">
              {h.passive.cards.slice(0, 3).map((x, i) => (
                <div key={i}><PassiveArt kind={(['log', 'keys', 'chip'] as const)[i]} /><h3>{x.title}</h3><Rich value={x.text} /></div>
              ))}
            </div>
          </div>
        </section>

        {/* 06 MORE */}
        <section className="section">
          <div className="wrap">
            <div className="head">
              <span className="label">{h.more.label}</span>
              <h2 className="display-l two-tone">{h.more.title} <span>{h.more.titleAccent}</span></h2>
            </div>
            <MoreTabs tabs={h.more.tabs} />
            <div className="plus">
              <span className="plus-title">{h.more.plusTitle}</span>
              <ul className="cols-2">{h.more.plus.map((i) => <li key={i}>{i} <i>+</i></li>)}</ul>
            </div>
          </div>
        </section>

        {/* 07 CHANGELOG */}
        <section className="section">
          <div className="wrap">
            <div className="head row"><h2 className="display-l">{h.changelog.title}</h2>{h.changelog.linkLabel && <a className="more-link" href={h.changelog.linkUrl}>{h.changelog.linkLabel}</a>}</div>
            <ol className="timeline">
              {h.changelog.items.map((x, i) => (
                <li key={x.title + i} className={i === 0 ? 'on' : ''}><i /><b>{x.title}</b><Rich value={x.text} /><span className="label">{x.date}</span></li>
              ))}
            </ol>
          </div>
        </section>

        {/* FAQ (the live site's questions; the network answers brought up to date with one-click update) */}
        <section className="section" id="faq">
          <div className="wrap faq-wrap">
            <div className="head"><span className="label">{h.faq.label}</span><h2 className="display-l">{h.faq.title}</h2><p><Rich value={h.faq.intro} inline /> {h.faq.linkLabel && <a className="more-link inline" href={h.faq.linkUrl}>{h.faq.linkLabel}</a>}</p></div>
            <div className="faq">
              {FAQ.map(([q, a], i) => (
                <details key={q} open={i === 0}><summary>{q}<i /></summary><Rich value={a} /></details>
              ))}
            </div>
          </div>
        </section>

        {/* 08 CTA */}
        <section className="section cta">
          <div className="wrap">
            <h2 className="display-xl">{h.cta.title}</h2>
            <div className="keys"><Key primary icon="down" href={rel.installerUrl}>{f(h.cta.primaryLabel)}</Key><Key href={rel.portableUrl}>{h.cta.secondaryLabel}</Key></div>
            <span className="label dim">{h.cta.meta}</span>
          </div>
        </section>
      </main>

      <SiteFooter />
    </SceneHub>
  )
}
