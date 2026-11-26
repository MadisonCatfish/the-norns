// Plain string ↔ Lexical JSON (Payload richText). Shared by the field defaults, the pages and the DB scripts.
// A plain string becomes one paragraph per blank-line block; a single newline becomes a linebreak node.
// The same shape is built in SQL by publish/db_richtext.cjs: keep both in step.

export type LexNode = { type: string; children?: LexNode[]; text?: string; format?: number | string; [k: string]: any }
export type LexRoot = { type: 'root'; children: (LexNode & { version: number })[]; direction: 'ltr' | 'rtl' | null; format: ''; indent: number; version: number }
export type Lexical = { root: LexNode }

const textNode = (text: string): LexNode => ({ type: 'text', detail: 0, format: 0, mode: 'normal', style: '', text, version: 1 })
const paragraph = (children: LexNode[]): LexNode & { version: number } => ({
  type: 'paragraph', children, direction: 'ltr', format: '', indent: 0, version: 1, textFormat: 0, textStyle: '',
})

export function toLexical(s: string | null | undefined): { root: LexRoot } {
  const blocks = String(s ?? '').split(/\r?\n\s*\r?\n/).filter((b) => b !== '')
  const children = (blocks.length ? blocks : ['']).map((b) => {
    const lines = b.split(/\r?\n/)
    const kids: LexNode[] = []
    lines.forEach((l, i) => {
      if (i) kids.push({ type: 'linebreak', version: 1 })
      if (l) kids.push(textNode(l))
    })
    return paragraph(kids)
  })
  return { root: { type: 'root', children, direction: 'ltr', format: '', indent: 0, version: 1 } }
}

export const isLexical = (v: unknown): v is Lexical =>
  !!v && typeof v === 'object' && !!(v as any).root && Array.isArray((v as any).root.children)

/** Visible text only (meta tags, keys, fallbacks). Blocks are joined with a space. */
export function lexicalToPlain(v: unknown): string {
  if (typeof v === 'string') return v
  if (!isLexical(v)) return ''
  const walk = (n: LexNode): string =>
    n.type === 'text' ? n.text || '' : n.type === 'linebreak' ? ' ' : (n.children || []).map(walk).join('')
  return v.root.children!.map(walk).filter(Boolean).join(' ').replace(/\s+/g, ' ').trim()
}

/** Replaces text inside every text node (for {version}, {installer}, {portable}). Returns a new value. */
export function mapText<T>(v: T, fn: (s: string) => string): T {
  if (typeof v === 'string') return fn(v) as any
  if (!isLexical(v)) return v
  const walk = (n: LexNode): LexNode => ({
    ...n,
    ...(n.type === 'text' && typeof n.text === 'string' ? { text: fn(n.text) } : {}),
    ...(n.type === 'link' && typeof n.fields?.url === 'string' ? { fields: { ...n.fields, url: fn(n.fields.url) } } : {}),
    ...(n.children ? { children: n.children.map(walk) } : {}),
  })
  return { ...(v as any), root: walk((v as any).root) }
}

/** True when the value shows nothing (empty string, no text in any node). */
export const isEmptyRich = (v: unknown) => lexicalToPlain(v) === '' && !(isLexical(v) && JSON.stringify(v).includes('"type":"upload"'))
