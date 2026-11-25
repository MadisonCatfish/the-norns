import React from 'react'
import type { Metadata } from 'next'
import { draftMode } from 'next/headers'
import { LivePreviewListener } from '@/components/site/LivePreviewListener'
import './styles.css'

export const metadata: Metadata = {
  metadataBase: new URL('https://the-norns.com'),
  title: 'The Norns · Passive DPS meter for EVE Online',
  description: "Dedicated telemetry companion for EVE Online EDENCOM & Smartbomb ratting fleets. Real-time Vorton bounce DPS, warp-to-warp anomaly timer, and instant dread/titan alarms. Passive: it reads the game's logs and sends no input.",
  openGraph: {
    title: 'The Norns · Elite Fleet HUD for EVE Online',
    description: 'Dedicated telemetry companion for EVE Online EDENCOM & Smartbomb ratting fleets. Passive: reads local logs only, sends no input, no DLL injection, no memory reading.',
    url: 'https://the-norns.com',
    siteName: 'The Norns',
    images: [
      {
        url: '/assets/the-norns-competition-poster.jpg',
        width: 1200,
        height: 630,
        alt: 'The Norns Telemetry Companion HUD',
      },
    ],
    locale: 'en_US',
    type: 'website',
  },
  twitter: {
    card: 'summary_large_image',
    title: 'The Norns · Elite Fleet HUD for EVE Online',
    description: 'Dedicated telemetry companion for EVE Online EDENCOM & Smartbomb ratting fleets. Passive: reads local logs only, sends no input, no DLL injection, no memory reading.',
    images: ['/assets/the-norns-competition-poster.jpg'],
  },
  icons: {
    icon: [
      { url: '/favicon.ico' },
      { url: '/assets/logo-32.png', sizes: '32x32', type: 'image/png' },
      { url: '/assets/logo-64.png', sizes: '64x64', type: 'image/png' },
    ],
    apple: '/assets/logo.png',
  },
}

export default async function RootLayout({ children }: { children: React.ReactNode }) {
  const { isEnabled: preview } = await draftMode()
  return (
    <html lang="en">
      <head>
        <link rel="preload" href="/assets/fonts/NotoSans.woff2" as="font" type="font/woff2" crossOrigin="anonymous" />
        <link rel="preload" href="/assets/fonts/JetBrainsMono-Regular.woff2" as="font" type="font/woff2" crossOrigin="anonymous" />
      </head>
      <body>
        {children}
        {preview && <LivePreviewListener />}
      </body>
    </html>
  )
}
