import type { CollectionConfig } from 'payload'
import { contentAccess } from '../access/roles'
import { bodyEditor } from '../globals/editors'

export const FAQ: CollectionConfig = {
  slug: 'faq',
  labels: {
    singular: 'FAQ Item',
    plural: 'FAQ Items',
  },
  admin: {
    group: 'Pages',
    useAsTitle: 'question',
    defaultColumns: ['order', 'question', '_status'],
  },
  access: contentAccess,
  versions: {
    drafts: { autosave: { interval: 800 } },
    maxPerDoc: 20,
  },
  fields: [
    {
      name: 'question',
      type: 'text',
      required: true,
      label: 'Question',
    },
    {
      name: 'answer',
      type: 'richText',
      editor: bodyEditor,
      required: true,
      label: 'Answer',
    },
    {
      name: 'order',
      type: 'number',
      defaultValue: 10,
      label: 'Sort Order (lower numbers appear first)',
    },
  ],
}
