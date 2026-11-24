import { Brand } from './ui'
import { FooterECG } from '@/app/(frontend)/FooterECG'

type Link = [string, string]
/** The one footer of every page; its graph is the live site's FooterECG, unchanged. */
export function SiteFooter({ installerUrl, portableUrl }: { installerUrl: string; portableUrl: string }) {
  const cols: [string, Link[]][] = [
    ['PRODUCT', [['Telemetry', '/#telemetry'], ['Modes', '/#modes'], ['Statistics', '/#statistics'], ['Alarms', '/#alarms'], ['FAQ', '/#faq']]],
    ['ENGINEERING', [['Source & Build', '/source'], ['Roadmap', '/roadmap'], ['Changelog', 'https://github.com/MadisonCatfish/the-norns/blob/main/CHANGELOG.md']]],
    ['DISTRIBUTION', [['Installer (.exe)', installerUrl], ['Portable (.zip)', portableUrl], ['GitHub', 'https://github.com/MadisonCatfish/the-norns']]],
    ['LEGAL', [['EULA', '/eula.txt'], ['MIT License', '/source#license']]],
  ]
  return (
    <footer className="footer js-footer-ecg">
      <FooterECG />
      <div className="wrap">
        <div className="footer-top">
          <div className="footer-brand"><Brand /><p>Dedicated telemetry companion for EVE Online EDENCOM &amp; Smartbomb ratting fleets. Passive, read-only, zero injection.</p></div>
          {cols.map(([h, links]) => (
            <div key={h} className="footer-col"><span className="label">{h}</span>{links.map(([x, u]) => <a key={x} href={u}>{x}</a>)}</div>
          ))}
        </div>
        <p className="footer-meta">© 2026 The Norns (ノルン). Independent open-source companion under the MIT License.</p>
        <p className="footer-meta dim">The Norns is an independent fan-made tool, not affiliated with or endorsed by CCP hf. EVE, EVE Online and CCP are trademarks or registered trademarks of CCP hf.</p>
      </div>
    </footer>
  )
}
