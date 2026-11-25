import { Header } from './ui'
import { fill, getHeader, getLatestRelease } from '@/lib/siteData'

/** Server wrapper: the Header global + latest release, rendered by the client Header. */
export async function SiteHeader({ active }: { active?: string }) {
  const [h, rel] = await Promise.all([getHeader(), getLatestRelease()])
  return <Header active={active} data={h} ctaHref={h.ctaUrl || rel.installerUrl} ctaText={fill(h.ctaLabel, rel)} />
}
