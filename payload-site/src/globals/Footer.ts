import type { GlobalConfig } from 'payload'
import { FOOTER as D } from '../content/defaults'
import { globalContentAccess } from '../access/roles'

// The one footer of every page (its ECG graph is in code). Field names are the old ones (same DB columns).
export const Footer: GlobalConfig = {
  slug: 'footer',
  label: 'Footer Navigation',
  admin: {
    group: 'Site & Navigation',
    description: 'The footer of every page. In a link URL, {installer} and {portable} become the latest release downloads.',
  },
  access: globalContentAccess,
  versions: {
    drafts: { autosave: { interval: 800 } },
    max: 30,
  },
  fields: [
    { name: 'tagline', type: 'textarea', label: 'Brand Tagline', defaultValue: D.tagline },
    {
      type: 'row',
      fields: [
        { name: 'githubUrl', type: 'text', label: 'GitHub URL (not used)', defaultValue: 'https://github.com/MadisonCatfish/the-norns', admin: { width: '50%', hidden: true } },
        { name: 'releasesUrl', type: 'text', label: 'Releases URL (not used)', defaultValue: 'https://github.com/MadisonCatfish/the-norns/releases', admin: { width: '50%', hidden: true } },
      ],
    },
    {
      name: 'columns',
      type: 'array',
      label: 'Navigation Columns',
      labels: { singular: 'Column', plural: 'Columns' },
      defaultValue: D.columns,
      fields: [
        { name: 'title', type: 'text', label: 'Column Title', required: true },
        {
          name: 'links',
          type: 'array',
          label: 'Links',
          labels: { singular: 'Link', plural: 'Links' },
          fields: [
            {
              type: 'row',
              fields: [
                { name: 'label', type: 'text', label: 'Link Label', required: true, admin: { width: '40%' } },
                { name: 'url', type: 'text', label: 'URL, anchor, {installer} or {portable}', required: true, admin: { width: '40%' } },
                { name: 'newTab', type: 'checkbox', label: 'Open in new tab', defaultValue: false, admin: { width: '20%' } },
              ],
            },
          ],
        },
      ],
    },
    { name: 'copyrightNotice', type: 'text', label: 'Copyright Notice', defaultValue: D.copyrightNotice },
    { name: 'ccpDisclaimer', type: 'textarea', label: 'CCP Disclaimer', defaultValue: D.ccpDisclaimer },
  ],
}
