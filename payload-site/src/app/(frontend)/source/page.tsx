import type { Metadata } from 'next'
import { SceneHub } from '@/components/site/SceneHub'
import { Key } from '@/components/site/ui'
import { SiteHeader } from '@/components/site/SiteHeader'
import { SiteFooter } from '@/components/site/SiteFooter'
import { fill, getLatestRelease, getSourcePage, sourceExtra } from '@/lib/siteData'
import { Rich } from '@/components/site/Rich'
import { isLexical } from '@/lib/lexical'

export async function generateMetadata(): Promise<Metadata> {
  const x = sourceExtra(await getSourcePage())
  return { title: x.seo.title, description: x.seo.description }
}
export const dynamic = 'force-dynamic'
export const revalidate = 0

const strip = (h?: string | null) => (h ? h.replace(/<br\s*\/?>/gi, ' ').replace(/<[^>]+>/g, '').replace(/\s+/g, ' ').trim() : '')
// A stored list wins, also an empty one; only a missing list (no data) takes the fallback.
const pick = <T,>(arr: any[] | null | undefined, map: (x: any) => T, fb: T[]): T[] => (Array.isArray(arr) ? arr.map(map) : fb)

// Every claim checked against the code on 24.11.2026 (FileAccess.Read; OpenProcess with
// PROCESS_QUERY_LIMITED_INFORMATION only; no SendInput / keybd_event / mouse_event; network = GitHub Releases).
const CARDS = [
  ['Reads local logs only', 'It opens the plain-text combat logs that EVE writes, for reading only. It never writes to them.', 'new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)'],
  ['Stays out of the game client', 'No DLL injection, no memory reading. To tell an EVE window from others, it asks Windows only for the exe path.', 'OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION) · no VM access'],
  ['Sends no input', 'No simulated keys or clicks. The Carousel module (off by default) brings a client window to the front when you pick it.', 'SendInput · keybd_event · mouse_event: not used'],
  ['Network: updates and the EVE login', "No account of ours, no analytics. At start it checks GitHub Releases for a newer version (a switch turns it off). One-click update downloads the installer from GitHub and checks its SHA-256. Only in PvP mode, and only if you log in, it reads your skills, implants and killmails from EVE's servers.", 'github.com/MadisonCatfish/the-norns/releases · login.eveonline.com · esi.evetech.net'],
]
const MODULES = [
  ['Log reading', 'DpsGraph.cs · LogScan.cs', 'Follows the combat logs: hits, bounties, fleet warps. Read logs adds old sessions.'],
  ['Body', 'Body.cs · Ui.cs · Controls.cs · Glass.cs', 'The hull, its keys and displays, drawn with GDI+.'],
  ['Modes and modules', 'Modes.cs · Rod.cs · Formula.cs', 'Standard and Competition, Lightning rod, the formula card.'],
  ['Statistics', 'Statistics.cs', 'Sessions, anomalies, clear times, ISK, the calendar.'],
  ['Fleet and Carousel', 'Fleet.cs · EveO.cs · Dock.cs · SwitchName.cs', 'Finds EVE clients by window; live preview and switching.'],
  ['Power display', 'PowerAnims.cs', 'Warp, Cube wave, ノルン, Working.'],
  ['Alerts', 'SpawnSounds.cs · Volume.cs', 'Titan, dreadnought and faction alerts, sounds, volume.'],
  ['Tuning', 'Tune.cs · TuneWindow.cs · TuneWarn.cs', "The logic's values with sliders, limits and reset."],
  ['Updates and tray', 'Update.cs · Tray.cs', 'Update check, one-click update, the tray icon.'],
  ['Settings and languages', 'Core.cs · Settings.cs · Palette.cs · Loc.cs · lang/', 'Config in %LOCALAPPDATA%, colours, 7 languages.'],
  ['Installer', 'setup/Setup.cs', 'The installer, with the privacy text and its switches.'],
  ['Build', 'build.ps1', 'Compiles the exe and the installer with csc.exe.'],
]
const MIT = `MIT License

Copyright (c) 2026 The Norns contributors

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.`

const BUILD_STEPS: [string, string][] = [
  ['# 1. Get the source', 'git clone https://github.com/MadisonCatfish/the-norns.git\ncd the-norns'],
  ['# 2. Build the app (bin\\TheNorns.exe)', 'powershell -ExecutionPolicy Bypass -File native\\build.ps1 -Out bin'],
  ['# 3. Optional: the installer and the portable zip', 'powershell -ExecutionPolicy Bypass -File native\\build.ps1 -Out release -Setup'],
  ['# 4. Optional: run the self-tests', 'bin\\TheNorns.exe --selftest-dps selftest_output'],
]

function Terminal({ title, badge, steps }: { title: string; badge: string; steps: [string, string][] }) {
  return (
    <div className="term">
      <div className="term-bar"><span className="label">{title}</span><span className="label">{badge}</span></div>
      <div className="term-body">
        {steps.map(([c, cmd]) => (
          <div key={c}><span className="c">{c}</span><code>{cmd}</code></div>
        ))}
      </div>
    </div>
  )
}

export default async function Source() {
  const rel = await getLatestRelease()
  const sp = await getSourcePage()
  const t = (k: string, fb: string) => (typeof sp?.[k] === 'string' ? strip(sp[k]) : fb)
  // Rich text fields: a stored Lexical value wins; an old plain string is stripped of HTML as before.
  const r = (k: string, fb: string): unknown => (isLexical(sp?.[k]) ? sp[k] : t(k, fb))
  const cards = pick(sp?.securityCards, (c) => [c.title, c.description, c.codeCallout || ''], CARDS)
  const modules = pick(sp?.modules, (m) => [m.moduleName, m.sourceFile, m.functionality], MODULES)
  const steps = pick<[string, string]>(sp?.buildSteps, (b) => [b.comment, b.command], BUILD_STEPS)
  const license = sp?.licenseText || MIT
  const x = sourceExtra(sp)
  const show = (k: string, fb = true) => (typeof sp?.[k] === 'boolean' ? sp[k] : fb)
  return (
    <SceneHub>
      <SiteHeader active="/source" />
      <main>
        <section className="page-head">
          <div className="wrap">
            <span className="label">{t('heroBadge', 'SOURCE & BUILD')}</span>
            <h1 className="display-l">{t('heroTitle', 'Read the code. Build it yourself.')}</h1>
            <Rich className="lead" value={r('heroSubtitle', 'The Norns is open source under the MIT License: C# for Windows with no third-party packages. See what it does, build the exe on your own PC, or compare a download with the SHA-256 in the release notes.')} />
            <div className="keys">
              {show('heroPrimaryShow') && <Key primary icon="arrow" href={sp?.heroPrimaryUrl || sp?.githubRepoUrl || 'https://github.com/MadisonCatfish/the-norns'}>{t('heroPrimaryLabel', 'GitHub repository')}</Key>}
              {show('heroSecondaryShow') && <Key icon="down" href={sp?.heroSecondaryUrl || rel.installerUrl}>{fill(t('heroSecondaryLabel', 'Download {version}'), rel)}</Key>}
              {show('heroTertiaryShow', false) && sp?.heroTertiaryLabel && <Key href={sp?.heroTertiaryUrl || '#'}>{sp.heroTertiaryLabel}</Key>}
            </div>
          </div>
        </section>

        <section className="section">
          <div className="wrap">
            <div className="head"><span className="label">{t('securityTag', '01 · WHAT IT DOES AND DOES NOT DO')}</span><h2 className="display-m">{t('securityTitle', 'Passive by design. Every line can be checked.')}</h2></div>
            <div className="src-cards">
              {cards.map(([ct, d, code]) => (
                <div key={ct} className="src-card"><b className="tick">✓</b><h3>{ct}</h3><Rich value={d} />{code && <code>{code}</code>}</div>
              ))}
            </div>
          </div>
        </section>

        <section className="section">
          <div className="wrap">
            <div className="head"><span className="label">{t('archTag', '02 · CODE')}</span><h2 className="display-m">{t('archTitle', 'One small C# codebase. No packages.')}</h2><Rich value={r('archDesc', 'C# 7.3 on .NET Framework 4.8, built with the Roslyn compiler. The only references are .NET Framework assemblies.')} /></div>
            <table className="src-table">
              <thead><tr><th>AREA</th><th>FILES</th><th>WHAT IT DOES</th></tr></thead>
              <tbody>{modules.map(([a, f, d]) => <tr key={a}><td>{a}</td><td className="files">{f}</td><Rich value={d} as="td" /></tr>)}</tbody>
            </table>
          </div>
        </section>

        <section className="section" id="build">
          <div className="wrap two-col">
            <div>
              <div className="head"><span className="label">{t('buildTag', '03 · BUILD IT YOURSELF')}</span><h2 className="display-m">{t('buildTitle', 'Your own exe in two commands.')}</h2></div>
              <ul className="reqs">{x.requirements.map((r) => <li key={r}>{r}</li>)}</ul>
            </div>
            <div className="terms">
              <Terminal title={t('buildTerminalTitle', 'BUILD')} badge={t('buildBadge', 'POWERSHELL 5.1+')} steps={steps} />
              <Terminal title={x.checkTitle} badge={t('buildBadge', 'POWERSHELL 5.1+')} steps={[[x.checkComment, fill(x.checkCommand, rel)]]} />
            </div>
          </div>
        </section>

        <section className="section" id="license">
          <div className="wrap two-col">
            <div className="head"><span className="label">{t('licenseTag', '04 · LICENSE')}</span><h2 className="display-m">{t('licenseTitle', 'MIT License.')}</h2><Rich value={r('licenseDesc', 'Use, read, change, fork and share it, also in your own tools. Keep the copyright notice. The software comes with no warranty.')} /></div>
            <pre className="license">{license}</pre>
          </div>
        </section>
      </main>
      <SiteFooter />
    </SceneHub>
  )
}
