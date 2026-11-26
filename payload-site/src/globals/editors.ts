import {
  BlockquoteFeature,
  BoldFeature,
  FixedToolbarFeature,
  HeadingFeature,
  InlineCodeFeature,
  InlineToolbarFeature,
  ItalicFeature,
  LinkFeature,
  OrderedListFeature,
  ParagraphFeature,
  StrikethroughFeature,
  UnderlineFeature,
  UnorderedListFeature,
  UploadFeature,
  lexicalEditor,
} from '@payloadcms/richtext-lexical'
import type { Field } from 'payload'
import { toLexical } from '../lib/lexical'

// Links: a URL, a page path (/guide#log) or an anchor (#faq); "Open in new tab" is in the link dialog.
const base = () => [
  ParagraphFeature(),
  BoldFeature(),
  ItalicFeature(),
  UnderlineFeature(),
  StrikethroughFeature(),
  InlineCodeFeature(),
  LinkFeature({ enabledCollections: [] }),
  FixedToolbarFeature(),
  InlineToolbarFeature(),
]

/** Body text: paragraphs, bold, italic, underline, strikethrough, inline code, links. */
export const inlineEditor = lexicalEditor({ features: () => base() })
/** Body text with lists. */
export const bodyEditor = lexicalEditor({ features: () => [...base(), UnorderedListFeature(), OrderedListFeature()] })
/** Long text (release notes, future articles): also headings, quotes and pictures. */
export const articleEditor = lexicalEditor({
  features: () => [
    ...base(),
    UnorderedListFeature(),
    OrderedListFeature(),
    HeadingFeature({ enabledHeadingSizes: ['h2', 'h3', 'h4'] }),
    BlockquoteFeature(),
    UploadFeature(),
  ],
})

type Kind = 'inline' | 'body' | 'article'
const editors = { inline: inlineEditor, body: bodyEditor, article: articleEditor }

/** Array defaults: turns the named plain-string keys of each row into Lexical. */
export const richRows = <T extends Record<string, any>>(rows: T[], keys: string[]): T[] =>
  rows.map((r) => Object.fromEntries(Object.entries(r).map(([k, v]) => [k, keys.includes(k) && typeof v === 'string' ? toLexical(v) : v])) as T)

/** A rich text field whose default is the site's current plain text. */
export const rich = (
  name: string,
  label: string,
  defaultValue?: string,
  opts: { kind?: Kind; required?: boolean; description?: string } = {},
): Field => ({
  name,
  type: 'richText',
  label,
  editor: editors[opts.kind ?? 'body'],
  ...(defaultValue !== undefined ? { defaultValue: toLexical(defaultValue) } : {}),
  ...(opts.required ? { required: true } : {}),
  ...(opts.description ? { admin: { description: opts.description } } : {}),
})
