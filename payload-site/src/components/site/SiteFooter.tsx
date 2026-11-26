import { Brand } from './ui'
import { FooterECG } from '@/app/(frontend)/FooterECG'
import { fill, getFooter, getHeader, getLatestRelease } from '@/lib/siteData'
import { Rich } from './Rich'

/** The one footer of every page (Footer global); its graph is the live site's FooterECG, unchanged. */
export async function SiteFooter() {
  const [f, h, rel] = await Promise.all([getFooter(), getHeader(), getLatestRelease()])
  return (
    <footer className="footer js-footer-ecg">
      <FooterECG />
      <div className="wrap">
        <div className="footer-top">
          <div className="footer-brand"><Brand name={h.brandName} jp={h.brandKatakana} logo={h.logoUrl} /><Rich value={f.tagline} /></div>
          {f.columns.map((c) => (
            <div key={c.title} className="footer-col">
              <span className="label">{c.title}</span>
              {c.links.map((l) => <a key={l.label} href={fill(l.url, rel)} {...(l.newTab ? { target: '_blank', rel: 'noopener' } : {})}>{l.label}</a>)}
            </div>
          ))}
        </div>
        <Rich value={f.copyrightNotice} className="footer-meta" />
        <Rich value={f.ccpDisclaimer} className="footer-meta dim" />
      </div>
    </footer>
  )
}
