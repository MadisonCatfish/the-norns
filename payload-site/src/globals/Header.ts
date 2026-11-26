import type { GlobalConfig } from 'payload'
import { HEADER as D } from '../content/defaults'
import { globalContentAccess } from '../access/roles'

// The one header of every page. Field names are the old ones (same DB columns); defaults are the current site.
export const Header: GlobalConfig = {
  slug: 'header',
  label: 'Header & Navigation',
  admin: {
    group: 'Site & Navigation',
    description: 'The header of every page. A link whose URL is the current page (/roadmap, /source) is lit.',
  },
  access: globalContentAccess,
  versions: {
    drafts: { autosave: { interval: 800 } },
    max: 30,
  },
  fields: [
    {
      type: 'row',
      fields: [
        { name: 'brandName', type: 'text', label: 'Brand Name', defaultValue: D.brandName, required: true, admin: { width: '34%' } },
        { name: 'brandKatakana', type: 'text', label: 'Katakana Subtitle', defaultValue: D.brandKatakana, admin: { width: '33%' } },
        { name: 'logoUrl', type: 'text', label: 'Logo Image URL', defaultValue: D.logoUrl, admin: { width: '33%' } },
      ],
    },
    {
      name: 'links',
      type: 'array',
      label: 'Navigation Links',
      labels: { singular: 'Link', plural: 'Links' },
      defaultValue: D.links,
      fields: [
        {
          type: 'row',
          fields: [
            { name: 'label', type: 'text', label: 'Label', required: true, admin: { width: '30%' } },
            { name: 'url', type: 'text', label: 'URL or Anchor (e.g. /#faq)', required: true, admin: { width: '35%' } },
            { name: 'sectionId', type: 'text', label: 'Section ID (not used)', admin: { width: '20%', hidden: true } },
            { name: 'newTab', type: 'checkbox', label: 'New Tab', defaultValue: false, admin: { width: '15%' } },
          ],
        },
      ],
    },
    {
      type: 'row',
      fields: [
        { name: 'githubLabel', type: 'text', label: 'Right link text', defaultValue: D.githubLabel, admin: { width: '30%' } },
        { name: 'githubUrl', type: 'text', label: 'Right link URL', defaultValue: D.githubUrl, admin: { width: '70%' } },
      ],
    },
    {
      type: 'row',
      fields: [
        { name: 'showCta', type: 'checkbox', label: 'Show the download key', defaultValue: D.showCta, admin: { width: '30%' } },
        { name: 'ctaLabel', type: 'text', label: 'Download key text ({version} = latest version)', defaultValue: D.ctaLabel, admin: { width: '35%' } },
        { name: 'ctaUrl', type: 'text', label: 'Download key URL (empty = latest installer)', admin: { width: '35%' } },
      ],
    },
  ],
}
