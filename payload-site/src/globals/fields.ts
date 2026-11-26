import type { Field } from 'payload'
import { rich, richRows } from './editors'

// Small builders so the page globals read like the page. Every field starts with the site's current text.
export const text = (name: string, label: string, defaultValue?: string, description?: string): Field => ({
  name, type: 'text', label, defaultValue, ...(description ? { admin: { description } } : {}),
})
export const area = (name: string, label: string, defaultValue?: string, description?: string): Field => ({
  name, type: 'textarea', label, defaultValue, ...(description ? { admin: { description } } : {}),
})
export const check = (name: string, label: string, defaultValue = false): Field => ({ name, type: 'checkbox', label, defaultValue })

/** A list of plain strings, kept as rows with one `text` field. */
export const list = (name: string, label: string, items: string[], singular = 'Item'): Field => ({
  name,
  type: 'array',
  label,
  labels: { singular, plural: label },
  defaultValue: items.map((t) => ({ text: t })),
  fields: [{ name: 'text', type: 'text', required: true, label: 'Text' }],
})

/** Title + text cards (steps, alarm cards, passive cards). */
export const cards = (name: string, label: string, items: { title: string; text: string }[], note?: string): Field => ({
  name,
  type: 'array',
  label,
  labels: { singular: 'Card', plural: label },
  defaultValue: richRows(items, ['text']),
  ...(note ? { admin: { description: note } } : {}),
  fields: [
    { name: 'title', type: 'text', required: true, label: 'Title' },
    rich('text', 'Text', undefined, { required: true, kind: 'inline' }),
  ],
})

export const seo = (d: { title: string; description: string }): Field => ({
  name: 'seo',
  type: 'group',
  label: 'SEO (browser tab and search results)',
  fields: [text('title', 'Page title', d.title), area('description', 'Meta description', d.description)],
})

export const VERSION_NOTE = '{version} is replaced with the latest release version.'
