import type { GlobalConfig } from 'payload'
import { GUIDE as G, GUIDE_FIGURES } from '../content/guide'
import { area, list, seo, text, VERSION_NOTE } from './fields'
import { globalContentAccess } from '../access/roles'
import { rich, richRows } from './editors'
import { toLexical } from '../lib/lexical'

// /guide: how the app works, one section per module. Each section's picture is chosen by `figure`.
export const GuidePage: GlobalConfig = {
  slug: 'guide-page',
  label: 'Guide Page',
  admin: {
    group: 'Pages',
    description: 'The /guide page. Anchor = the link target (/guide#anchor), used by the home page links.',
  },
  access: globalContentAccess,
  versions: { drafts: { autosave: { interval: 800 } }, max: 30 },
  fields: [
    {
      type: 'tabs',
      tabs: [
        {
          label: 'Head',
          fields: [
            text('label', 'Small label', G.label),
            text('title', 'Title', G.title),
            rich('lead', 'Text under the title', G.lead),
            { ...list('meta', 'Meta line', G.meta, 'Meta item'), admin: { description: VERSION_NOTE } } as any,
            text('indexTitle', 'Index title (side menu)', G.indexTitle),
          ],
        },
        {
          label: 'Sections',
          fields: [
            {
              name: 'sections',
              type: 'array',
              label: 'Sections',
              labels: { singular: 'Section', plural: 'Sections' },
              defaultValue: G.sections.map((s) => ({ ...s, lead: toLexical(s.lead), facts: richRows(s.facts, ['text']), plus: s.plus.map((t) => ({ text: t })) })),
              admin: { initCollapsed: true },
              fields: [
                {
                  type: 'row',
                  fields: [
                    text('anchor', 'Anchor (no #)'),
                    {
                      name: 'figure',
                      type: 'select',
                      label: 'Picture',
                      options: GUIDE_FIGURES.map((f) => ({ label: f, value: f })),
                    },
                  ],
                },
                {
                  type: 'row',
                  fields: [text('label', 'Small label'), text('tag', 'Tag (empty = none)')],
                },
                text('title', 'Title'),
                rich('lead', 'Lead'),
                {
                  name: 'facts',
                  type: 'array',
                  label: 'Facts',
                  labels: { singular: 'Fact', plural: 'Facts' },
                  fields: [
                    { name: 'key', type: 'text', label: 'Key', required: true },
                    rich('text', 'Text', undefined, { required: true, kind: 'inline' }),
                  ],
                },
                list('plus', 'In this module', []),
              ],
            },
          ],
        },
        {
          label: 'Glossary',
          fields: [
            text('glossaryLabel', 'Small label', G.glossaryLabel),
            text('glossaryTitle', 'Title', G.glossaryTitle),
            {
              name: 'glossary',
              type: 'array',
              label: 'Terms',
              labels: { singular: 'Term', plural: 'Terms' },
              defaultValue: richRows(G.glossary, ['text']),
              fields: [
                { name: 'term', type: 'text', label: 'Term', required: true },
                rich('text', 'Meaning', undefined, { required: true, kind: 'inline' }),
              ],
            },
          ],
        },
        {
          label: 'Download block',
          fields: [
            {
              name: 'cta',
              type: 'group',
              label: 'Download block (warp starfield behind it)',
              admin: { description: VERSION_NOTE },
              fields: [
                text('title', 'Title', G.cta.title),
                text('primaryLabel', 'Download key', G.cta.primaryLabel),
                text('secondaryLabel', 'Second key', G.cta.secondaryLabel),
                text('secondaryUrl', 'Second key link', G.cta.secondaryUrl),
                text('meta', 'Small line', G.cta.meta),
              ],
            },
          ],
        },
        { label: 'SEO', fields: [seo(G.seo)] },
      ],
    },
  ],
}
