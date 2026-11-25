import { sqliteAdapter } from '@payloadcms/db-sqlite'
import { postgresAdapter } from '@payloadcms/db-postgres'
import { lexicalEditor } from '@payloadcms/richtext-lexical'
import path from 'path'
import { buildConfig } from 'payload'
import { fileURLToPath } from 'url'

import { Users } from './collections/Users'
import { Media } from './collections/Media'
import { Releases } from './collections/Releases'
import { FAQ } from './collections/FAQ'
import { Roadmap } from './collections/Roadmap'
import { SiteSettings } from './globals/SiteSettings'
import { Footer } from './globals/Footer'
import { Header } from './globals/Header'
import { SourcePage } from './globals/SourcePage'
import { HomePage } from './globals/HomePage'
import { RoadmapPage } from './globals/RoadmapPage'
import { GuidePage } from './globals/GuidePage'
import { vercelBlobStorage } from '@payloadcms/storage-vercel-blob'
import { withDeployHook, withGlobalDeployHook } from './hooks/triggerCloudflareDeploy'

const filename = fileURLToPath(import.meta.url)
const dirname = path.dirname(filename)
const rootDir = path.resolve(dirname, '..')

const PREVIEW_PATHS: Record<string, string> = {
  'home-page': '/',
  'roadmap-page': '/roadmap',
  'guide-page': '/guide',
  'source-page': '/source',
  header: '/',
  footer: '/',
  faq: '/#faq',
  roadmap: '/roadmap',
  releases: '/',
}

export default buildConfig({
  admin: {
    user: Users.slug,
    importMap: {
      baseDir: path.resolve(dirname),
    },
    components: {
      graphics: {
        Logo: './components/admin/AdminLogo#AdminLogo',
        Icon: './components/admin/AdminIcon#AdminIcon',
      },
    },
    // Live Preview: the page opens beside the form and reloads on every autosave. The URL goes through
    // /next/preview, which checks the admin login and turns on Next draft mode (drafts are shown only then).
    livePreview: {
      url: ({ collectionConfig, globalConfig }) => {
        const slug = globalConfig?.slug || collectionConfig?.slug || ''
        const path = PREVIEW_PATHS[slug] ?? '/'
        return `/next/preview?path=${encodeURIComponent(path)}`
      },
      globals: ['home-page', 'guide-page', 'roadmap-page', 'source-page', 'header', 'footer'],
      collections: ['faq', 'roadmap', 'releases'],
      breakpoints: [
        { label: 'Desktop', name: 'desktop', width: 1440, height: 900 },
        { label: 'Laptop', name: 'laptop', width: 1280, height: 800 },
        { label: 'Tablet', name: 'tablet', width: 768, height: 1024 },
        { label: 'Mobile', name: 'mobile', width: 390, height: 844 },
      ],
    },
    meta: {
      titleSuffix: '· The Norns Admin',
      icons: [{ url: '/assets/favicon.ico' }],
    },
  },
  // Publishing site content starts a site build when "Auto-Deploy" is on in Site Settings
  collections: [Users, ...[Media, Releases, FAQ, Roadmap].map(withDeployHook)],
  globals: [HomePage, GuidePage, RoadmapPage, SourcePage, Header, Footer, SiteSettings].map(withGlobalDeployHook),
  editor: lexicalEditor(),
  // Media files: Vercel Blob when its token is set (needed on Vercel, whose disk is read-only);
  // direct public URLs, so the static copy on Cloudflare can load them too. Without a token: ./media.
  plugins: [
    vercelBlobStorage({
      enabled: Boolean(process.env.BLOB_READ_WRITE_TOKEN),
      collections: { media: { disablePayloadAccessControl: true } },
      token: process.env.BLOB_READ_WRITE_TOKEN || '',
    }),
  ],
  secret: process.env.PAYLOAD_SECRET || 'the-norns-telemetry-payload-secret-key-super-secure-2026',
  typescript: {
    outputFile: path.resolve(dirname, 'payload-types.ts'),
  },
  db: process.env.DATABASE_URI?.startsWith('postgres')
    ? postgresAdapter({
        // Never push the schema to Postgres (prod): schema changes go in as reviewed SQL (src/scripts/schemaDiff.cjs).
        push: false,
        pool: {
          connectionString: process.env.DATABASE_URI,
        },
      })
    : sqliteAdapter({
        // Local SQLite: dev push on, unless PAYLOAD_DISABLE_PUSH=true (a push that needs a table rebuild waits on a hidden prompt).
        push: process.env.PAYLOAD_DISABLE_PUSH !== 'true',
        client: {
          url: process.env.DATABASE_URI || `file:${path.resolve(rootDir, 'payload.db')}`,
        },
      }),
})
