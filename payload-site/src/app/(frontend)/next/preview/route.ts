import { draftMode } from 'next/headers'
import { redirect } from 'next/navigation'
import { getPayload } from 'payload'
import config from '@payload-config'
import { isStaffUser } from '@/access/roles'

// Live Preview entry: only a logged-in admin or editor gets draft mode (drafts on the pages + live refresh).
export async function GET(req: Request) {
  const url = new URL(req.url)
  const raw = url.searchParams.get('path') || '/'
  const path = raw.startsWith('/') && !raw.startsWith('//') ? raw : '/'
  const payload = await getPayload({ config })
  const { user } = await payload.auth({ headers: req.headers })
  if (!isStaffUser(user as any)) return new Response('Log in to the admin to preview drafts.', { status: 403 })
  ;(await draftMode()).enable()
  redirect(path)
}
