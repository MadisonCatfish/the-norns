import { draftMode } from 'next/headers'
import { redirect } from 'next/navigation'

// Leave draft mode: the pages show only published content again.
export async function GET() {
  ;(await draftMode()).disable()
  redirect('/')
}
