import type { GlobalConfig } from 'payload'
import { ROADMAP_PAGE as R } from '../content/defaults'
import { area, seo, text } from './fields'
import { globalContentAccess } from '../access/roles'
import { rich } from './editors'

// The page text around the roadmap list. The features themselves are the Roadmap Items collection.
export const RoadmapPage: GlobalConfig = {
  slug: 'roadmap-page',
  label: 'Roadmap Page',
  admin: {
    group: 'Pages',
    description: 'Page text. The list comes from Roadmap Items: Completed / In Progress = Released, Planned / Needs Research = Planned, Cancelled = Cancelled. Items titled "Release x.y.z" are not shown.',
  },
  access: globalContentAccess,
  versions: { drafts: { autosave: { interval: 800 } }, max: 30 },
  fields: [
    text('label', 'Small label', R.label),
    text('title', 'Title', R.title),
    rich('lead', 'Text under the title', R.lead),
    {
      type: 'collapsible',
      label: 'Suggest a feature',
      fields: [
        text('suggestLabel', 'Small label', R.suggestLabel),
        text('suggestTitle', 'Title', R.suggestTitle),
        rich('suggestText', 'Text', R.suggestText),
        text('email', 'E-mail (the form opens a mail to it)', R.email),
      ],
    },
    seo(R.seo),
  ],
}
