import type { GlobalConfig } from 'payload'
import { HOME as H } from '../content/defaults'
import { area, cards, check, list, seo, text, VERSION_NOTE } from './fields'
import { globalContentAccess } from '../access/roles'
import { rich, richRows } from './editors'

// Every text block of the home page, one tab per section (in page order). The figures themselves
// (Three.js scenes, SVG art, the three clips) stay in code.
export const HomePage: GlobalConfig = {
  slug: 'home-page',
  label: 'Home Page',
  admin: {
    group: 'Pages',
    description: 'Text of every home page section. Live Preview shows the change before you publish.',
  },
  access: globalContentAccess,
  versions: { drafts: { autosave: { interval: 800 } }, max: 30 },
  fields: [
    {
      type: 'tabs',
      tabs: [
        {
          name: 'hero',
          label: 'Hero',
          fields: [
            text('label', 'Small label above the title', H.hero.label),
            text('title', 'Title (white part)', H.hero.title),
            area('titleAccent', 'Title (grey part)', H.hero.titleAccent),
            {
              type: 'row',
              fields: [
                text('primaryLabel', 'Download key text', H.hero.primaryLabel, VERSION_NOTE),
                text('secondaryLabel', 'Second key text', H.hero.secondaryLabel),
                text('secondaryUrl', 'Second key URL', H.hero.secondaryUrl),
              ],
            },
            text('meta', 'Line beside the keys', H.hero.meta),
            {
              name: 'showcase',
              type: 'array',
              label: 'Showcase (3 frames under the hero)',
              labels: { singular: 'Frame', plural: 'Frames' },
              defaultValue: richRows(H.hero.showcase, ['caption']),
              fields: [
                {
                  type: 'row',
                  fields: [
                    {
                      name: 'kind',
                      type: 'select',
                      label: 'Picture',
                      required: true,
                      defaultValue: 'live',
                      options: [
                        { label: 'Clip: Standard (live)', value: 'live' },
                        { label: 'Clip: Competition', value: 'competition' },
                        { label: 'Tuning sketch', value: 'tuning' },
                        { label: 'PvP HUD picture', value: 'pvp' },
                      ],
                    },
                    text('label', 'Label'),
                    check('accent', 'Yellow label'),
                  ],
                },
                rich('caption', 'Caption', undefined, { kind: 'inline' }),
              ],
            },
          ],
        },
        {
          name: 'telemetry',
          label: '01 Telemetry',
          fields: [
            text('label', 'Section label', H.telemetry.label),
            text('title', 'Title', H.telemetry.title),
            rich('body', 'Text', H.telemetry.body),
            { type: 'row', fields: [text('linkLabel', 'Link text', H.telemetry.linkLabel), text('linkUrl', 'Link URL', H.telemetry.linkUrl)] },
          ],
        },
        {
          name: 'modes',
          label: '02 Modes',
          fields: [
            text('label', 'Section label', H.modes.label),
            text('title', 'Title', H.modes.title),
            rich('body', 'Text', H.modes.body),
            { type: 'row', fields: [text('linkLabel', 'Link text', H.modes.linkLabel), text('linkUrl', 'Link URL', H.modes.linkUrl)] },
            { type: 'row', fields: [text('standardTitle', 'Card 2.1 title', H.modes.standardTitle), text('standardModule', 'Card 2.1 module label', H.modes.standardModule)] },
            { type: 'row', fields: [text('competitionTitle', 'Card 2.2 title', H.modes.competitionTitle), text('competitionModule', 'Card 2.2 module label', H.modes.competitionModule)] },
            { type: 'row', fields: [text('pvpTitle', 'Card 2.3 (PvP) title', H.modes.pvpTitle), text('pvpModule', 'Card 2.3 recap label', H.modes.pvpModule)] },
            rich('pvpText', 'Card 2.3 text', H.modes.pvpText),
            rich('pvpLimits', 'Card 2.3 "not on the HUD" line', H.modes.pvpLimits),
            { type: 'row', fields: [text('pvpLinkLabel', 'Card 2.3 link text', H.modes.pvpLinkLabel), text('pvpLinkUrl', 'Card 2.3 link URL', H.modes.pvpLinkUrl)] },
            text('plusTitle', '"+" list title', H.modes.plusTitle),
            list('plus', '"+" list', H.modes.plus),
          ],
        },
        {
          name: 'statistics',
          label: '03 Statistics',
          fields: [
            text('label', 'Section label', H.statistics.label),
            text('title', 'Title (dark part)', H.statistics.title),
            area('titleAccent', 'Title (grey part)', H.statistics.titleAccent),
            cards('steps', 'Steps', H.statistics.steps, 'Shown as 01, 02, 03.'),
            text('plusTitle', '"+" list title', H.statistics.plusTitle),
            list('plus', '"+" list', H.statistics.plus),
          ],
        },
        {
          name: 'alarms',
          label: '04 Alarms',
          fields: [
            text('label', 'Section label', H.alarms.label),
            text('title', 'Title (white part)', H.alarms.title),
            area('titleAccent', 'Title (grey part)', H.alarms.titleAccent),
            cards('cards', 'Cards', H.alarms.cards, 'Order matters: 1 = titan (red), 2 = dreadnought (yellow), 3 = faction commander (★).'),
          ],
        },
        {
          name: 'passive',
          label: '05 Passive',
          fields: [
            text('label', 'Section label', H.passive.label),
            text('title', 'Title (white part)', H.passive.title),
            area('titleAccent', 'Title (grey part)', H.passive.titleAccent),
            cards('cards', 'Cards', H.passive.cards, 'Order matters: 1 = log art, 2 = keys art, 3 = chip art.'),
          ],
        },
        {
          name: 'more',
          label: '06 More',
          fields: [
            text('label', 'Section label', H.more.label),
            text('title', 'Title (white part)', H.more.title),
            area('titleAccent', 'Title (grey part)', H.more.titleAccent),
            {
              name: 'tabs',
              type: 'array',
              label: 'Tabs',
              labels: { singular: 'Tab', plural: 'Tabs' },
              defaultValue: richRows(H.more.tabs, ['text']),
              admin: { description: 'Order matters: 1 = Tuning art, 2 = Warp display, 3 = Carousel art, 4 = Compact art.' },
              fields: [
                { type: 'row', fields: [text('name', 'Tab name'), text('label', 'Small label'), check('accent', 'Yellow label')] },
                rich('text', 'Text', undefined, { kind: 'inline' }),
              ],
            },
            text('plusTitle', '"+" list title', H.more.plusTitle),
            list('plus', '"+" list', H.more.plus),
          ],
        },
        {
          name: 'changelog',
          label: '07 Changelog',
          fields: [
            text('title', 'Title', H.changelog.title),
            { type: 'row', fields: [text('linkLabel', 'Link text', H.changelog.linkLabel), text('linkUrl', 'Link URL', H.changelog.linkUrl)] },
            {
              name: 'items',
              type: 'array',
              label: 'Entries (newest first; the first one is lit)',
              labels: { singular: 'Entry', plural: 'Entries' },
              defaultValue: richRows(H.changelog.items, ['text']),
              fields: [
                { type: 'row', fields: [text('title', 'Title'), text('date', 'Date (dd.mm.yyyy)')] },
                rich('text', 'Text', undefined, { kind: 'inline' }),
              ],
            },
          ],
        },
        {
          name: 'faq',
          label: 'FAQ',
          description: 'The questions themselves are in the FAQ collection.',
          fields: [
            text('label', 'Section label', H.faq.label),
            text('title', 'Title', H.faq.title),
            rich('intro', 'Line under the title', H.faq.intro, { kind: 'inline' }),
            { type: 'row', fields: [text('linkLabel', 'Link text', H.faq.linkLabel), text('linkUrl', 'Link URL', H.faq.linkUrl)] },
          ],
        },
        {
          name: 'cta',
          label: 'Final CTA',
          fields: [
            text('title', 'Title', H.cta.title),
            { type: 'row', fields: [text('primaryLabel', 'Download key text', H.cta.primaryLabel, VERSION_NOTE), text('secondaryLabel', 'Portable key text', H.cta.secondaryLabel)] },
            text('meta', 'Line under the keys', H.cta.meta),
          ],
        },
        { label: 'SEO', fields: [seo(H.seo)] },
      ],
    },
  ],
}
