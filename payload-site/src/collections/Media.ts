import type { CollectionConfig } from 'payload'
import { contentAccess } from '../access/roles'

// Images and clips for the site, sorted into folders (Media → Folders).
// Files are kept by the storage adapter in payload.config.ts (Vercel Blob when BLOB_READ_WRITE_TOKEN is set);
// without it they go to ./media, which works locally but not on Vercel.
export const Media: CollectionConfig = {
  slug: 'media',
  labels: { singular: 'Media file', plural: 'Media' },
  admin: {
    group: 'Releases & Media',
    defaultColumns: ['filename', 'alt', 'mimeType', 'filesize', 'updatedAt'],
  },
  access: contentAccess,
  folders: true,
  fields: [
    {
      name: 'alt',
      type: 'text',
      label: 'Alt text (what the picture shows)',
      required: false,
    },
  ],
  upload: {
    mimeTypes: ['image/*', 'video/mp4', 'video/webm'],
    focalPoint: true,
  },
}
