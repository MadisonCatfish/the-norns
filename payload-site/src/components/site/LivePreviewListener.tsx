'use client'
import { RefreshRouteOnSave } from '@payloadcms/live-preview-react'
import { useRouter } from 'next/navigation'

/** In draft mode only: re-renders the server page each time the admin autosaves, and shows a small band. */
export function LivePreviewListener() {
  const router = useRouter()
  return (
    <>
      <RefreshRouteOnSave refresh={() => router.refresh()} serverURL={typeof window !== 'undefined' ? window.location.origin : ''} />
      <a className="preview-band" href="/next/exit-preview">DRAFT PREVIEW · exit</a>
    </>
  )
}
