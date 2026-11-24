import type React from 'react'
import { SceneHub } from '@/components/site/SceneHub'
import { SiteFooter } from '@/components/site/SiteFooter'
import { getLatestRelease, getFaq } from '@/lib/siteData'
import {
  Header, Brand, Key, Clip, HeroGrid, FigStandard, FigCompetition, Plates,
  TuningSketch, LogCode, SiteCounter, MoreTabs, PassiveArt,
} from '@/components/site/ui'

const FAQ_FALLBACK: [string, string][] = [
  ['Which Windows versions does it run on?', 'Windows 10 and 11. It needs .NET Framework 4.8, which Windows 10 and 11 already include.'],
  ['Does it need a server or an account?', 'No. It runs locally, with no account and no server component. It goes online only to check for updates (a switch turns it off) and, when you click Update, to download the installer from GitHub.'],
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

const Plus = ({ items }: { items: string[] }) => (
  <div className="plus">
    <span className="plus-title">In this module</span>
    <ul>{items.map((i) => <li key={i}>{i} <i>+</i></li>)}</ul>
  </div>
)

const pct = (x: number, y: number) => ({ left: `${(x / 560) * 100}%`, top: `${(y / 280) * 100}%` })

export const dynamic = 'force-dynamic'
export const revalidate = 0

export default async function Home() {
  const rel = await getLatestRelease()
  const FAQ = await getFaq(FAQ_FALLBACK)
  return (
    <SceneHub>
      <Header version={rel.version} installerUrl={rel.installerUrl} />
      <main>
        {/* HERO */}
        <section className="hero">
          <HeroGrid />
          <div className="wrap hero-content">
            <span className="label">PASSIVE DPS METER &amp; FLEET TELEMETRY HUD · EVE ONLINE</span>
            <h1 className="display-l two-tone hero-title">The combat log, turned into telemetry. <span>See how hard your pack hits, what each site paid and what just landed on grid.</span></h1>
            <div className="hero-actions">
              <Key primary icon="down" href={rel.installerUrl}>Download {rel.version}</Key>
              <Key icon="arrow" href="https://github.com/MadisonCatfish/the-norns">Source on GitHub</Key>
              <span className="meta">Windows 10 / 11 · free · MIT · reads local logs only</span>
            </div>
          </div>
          <div className="wrap showcase">
            <figure>
              <div className="render"><Clip name="live" label="The Norns in Standard mode" /></div>
              <figcaption><span className="label">STANDARD</span>A smartbombing anchor with its gunboats: Vorton DPS, smartbomb cycles, the ISK grid.</figcaption>
            </figure>
            <figure>
              <div className="render"><Clip name="competition" label="The Norns in Competition mode" /></div>
              <figcaption><span className="label">COMPETITION</span>A frigate runner carries the lightning: the Smartbombs module becomes Lightning rod.</figcaption>
            </figure>
            <figure>
              <div className="render render-sketch"><TuningSketch /></div>
              <figcaption><span className="label accent">TUNING · NEW IN 1.7.0</span>The numbers behind the logic, open to you: a slider, its limits, its default and a reset key.</figcaption>
            </figure>
          </div>
        </section>

        {/* 01 TELEMETRY */}
        <section className="section" id="telemetry">
          <div className="wrap">
            <div className="head split">
              <div><span className="label">01 · TELEMETRY</span><h2 className="display-l">From log lines to a number you trust</h2></div>
              <div><p className="body">Every hit in the combat log becomes clean data: each pilot&apos;s DPS, each smartbomb&apos;s cycle, the damage you take. One look tells you how well your Smartbomb pack or Thunder pack is working.</p><a className="more-link" href="#">How it works →</a></div>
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
              <div><span className="label">02 · MODES</span><h2 className="display-l">One app for the way your pack flies</h2></div>
              <div><p className="body">Havens are run by different packs. Standard reads a smartbombing anchor with its gunboats. Competition reads a fast frigate runner that carries the lightning, and turns the Smartbombs module into Lightning rod.</p><a className="more-link" href="#">Settings → Modes →</a></div>
            </div>
            <div className="modes">
              <div className="mode-card">
                <div className="mode-top"><span className="label">FIG 2.1</span><span className="label strong">STANDARD</span></div>
                <div className="glass">
                  <FigStandard>
                    <span className="tag" style={pct(410, 222)}>ANCHOR · SMARTBOMBS</span>
                    <span className="tag" style={pct(88, 236)}>THUNDER PACK</span>
                  </FigStandard>
                </div>
                <div className="module">
                  <span className="label">SMARTBOMBS · CYCLE</span>
                  <div className="sb-bars">{[0.92, 0.78, 1, 0.64, 0.86, 0.71].map((v, i) => <i key={i} style={{ ['--v' as string]: v, ['--i' as string]: i } as React.CSSProperties} />)}</div>
                </div>
              </div>
              <div className="mode-card">
                <div className="mode-top"><span className="label">FIG 2.2</span><span className="label strong">COMPETITION</span></div>
                <div className="glass">
                  <FigCompetition>
                    <span className="tag red" style={pct(440, 166)}>SPAWN</span>
                    <span className="tag accent" style={pct(352, 140)}>RUNNER</span>
                    <span className="tag" style={pct(88, 236)}>THUNDER PACK</span>
                  </FigCompetition>
                </div>
                <div className="module">
                  <span className="label">LIGHTNING ROD · RUNNER</span>
                  <svg className="ecg" viewBox="0 0 400 60" preserveAspectRatio="none" aria-hidden>
                    <path className="ecg-in" d="M0 40 L40 40 L48 12 L56 52 L64 40 L120 40 L128 8 L136 54 L144 40 L210 40 L218 16 L226 50 L234 40 L300 40 L308 10 L316 52 L324 40 L400 40" />
                    <path className="ecg-rep" d="M0 46 C60 44 100 47 160 45 S260 46 400 44" />
                  </svg>
                  <div className="ecg-keys"><span className="label"><i className="dot y" />INTAKE</span><span className="label"><i className="dot w" />REPAIR</span></div>
                </div>
              </div>
            </div>
            <Plus items={['Standard mode', 'Smartbombs module', 'Competition mode', 'Lightning rod ECG']} />
          </div>
        </section>

        {/* 03 STATISTICS (inverse) */}
        <section className="section inverse" id="statistics">
          <div className="wrap">
            <div className="head">
              <span className="label">03 · STATISTICS</span>
              <h2 className="display-l two-tone">Every site counted. Every ISK kept. <span>Anomalies, clear times and bounties add up on their own, and every session stays on your PC.</span></h2>
            </div>
            <div className="stats">
              <ol className="steps">
                <li className="on"><em>01</em><div><b>Warp in</b><p>The timer starts at the fleet&apos;s warp. Bounties begin to fill this site&apos;s ISK.</p></div></li>
                <li><em>02</em><div><b>Clear</b><p>Every client&apos;s bounties light the ISK grid; a faction spawn adds ★.</p></div></li>
                <li><em>03</em><div><b>Warp out</b><p>+1 anomaly, its clear time and its ISK go into the session. A warp with no damage is not counted.</p></div></li>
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
            <Plus items={['Anomaly timer', 'Re-warp detection', 'ISK grid', 'Session statistics', 'Calendar', 'Read logs']} />
          </div>
        </section>

        {/* 04 ALARMS */}
        <section className="section" id="alarms">
          <div className="wrap">
            <div className="head">
              <span className="label">04 · ALARMS</span>
              <h2 className="display-l two-tone">Save the fleet. Take the loot. <span>The hull itself tells you what just landed on grid, within seconds of the first shot.</span></h2>
            </div>
            <div className="alarms">
              <figure><span className="label">FIG 4.1</span><Plates kind="titan" /><h3>Titan on grid</h3><p>The whole hull heats red. Time to align out and save the ships.</p></figure>
              <figure><span className="label">FIG 4.2</span><Plates kind="dread" /><h3>Pirate dreadnought</h3><p>The hull heats yellow. You decide: fight or leave.</p></figure>
              <figure><span className="label">FIG 4.3</span><Plates kind="commander"><span className="badge">★ 3</span></Plates><h3>Faction commander</h3><p>A ★ in the counter, so the battleship&apos;s loot is not left behind.</p></figure>
            </div>
          </div>
        </section>

        {/* 05 PASSIVE */}
        <section className="section">
          <div className="wrap">
            <div className="head">
              <span className="label">05 · PASSIVE BY DESIGN</span>
              <h2 className="display-l two-tone">It only reads. <span>The Norns reads the text logs EVE already writes on your PC. Nothing else.</span></h2>
            </div>
            <div className="trust">
              <div><PassiveArt kind="log" /><h3>Reads local logs only</h3><p>The combat and game logs in your Documents folder. Read-only.</p></div>
              <div><PassiveArt kind="keys" /><h3>Sends no input</h3><p>No keystrokes, no clicks, nothing goes into the game client.</p></div>
              <div><PassiveArt kind="chip" /><h3>No injection, no memory reading</h3><p>No DLL injection, no memory scraping. Nothing about you leaves the PC.</p></div>
            </div>
          </div>
        </section>

        {/* 06 MORE */}
        <section className="section">
          <div className="wrap">
            <div className="head">
              <span className="label">06 · MORE</span>
              <h2 className="display-l two-tone">Made to sit next to the game. <span>Small, quiet, and yours to adjust.</span></h2>
            </div>
            <MoreTabs />
            <div className="plus">
              <span className="plus-title">Also in the app</span>
              <ul className="cols-2">{['Tray icon with DPS and ISK', 'One-click update, SHA-256 checked', 'Eye comfort and hull colours', 'Alert sounds, one volume', 'No-client alarm', 'UI scale 100 / 125 / 150 %', '7 languages', 'Potato mode: ~3.5 % CPU'].map((i) => <li key={i}>{i} <i>+</i></li>)}</ul>
            </div>
          </div>
        </section>

        {/* 07 CHANGELOG */}
        <section className="section">
          <div className="wrap">
            <div className="head row"><h2 className="display-l">Changelog</h2><a className="more-link" href="#">All releases →</a></div>
            <ol className="timeline">
              {[['1.7.0 · Tuning and Warp', "The logic's numbers open to the player; the power display warps with the fleet.", '24.11.2026'], ["1.6.1 · What's new scrolls", 'A scroll bar in About; the installer text fits larger Windows text.', '12.11.2026'], ['1.6.0 · Eye comfort, carousel focus', "Hull tone and Eye comfort; the pilot's name when you switch clients; alert sounds.", '12.11.2026'], ['1.5.3 · Fixes', 'Smaller fixes after 1.5.2.', '06.11.2026']].map(([t, d, date], i) => (
                <li key={t} className={i === 0 ? 'on' : ''}><i /><b>{t}</b><p>{d}</p><span className="label">{date}</span></li>
              ))}
            </ol>
          </div>
        </section>

        {/* FAQ (the live site's questions; the network answers brought up to date with one-click update) */}
        <section className="section" id="faq">
          <div className="wrap faq-wrap">
            <div className="head"><span className="label">FAQ</span><h2 className="display-l">Questions, answered.</h2><p>Still missing something? <a className="more-link inline" href="/roadmap#suggest">Ask or suggest a feature →</a></p></div>
            <div className="faq">
              {FAQ.map(([q, a], i) => (
                <details key={q} open={i === 0}><summary>{q}<i /></summary><p>{a}</p></details>
              ))}
            </div>
          </div>
        </section>

        {/* 08 CTA */}
        <section className="section cta">
          <div className="wrap">
            <h2 className="display-xl">Your next site, read at a glance.</h2>
            <div className="keys"><Key primary icon="down" href={rel.installerUrl}>Download {rel.version}</Key><Key href={rel.portableUrl}>Portable .zip</Key></div>
            <span className="label dim">Windows 10 / 11 · free · MIT · SHA-256 in the release notes</span>
          </div>
        </section>
      </main>

      <SiteFooter installerUrl={rel.installerUrl} portableUrl={rel.portableUrl} />
    </SceneHub>
  )
}
