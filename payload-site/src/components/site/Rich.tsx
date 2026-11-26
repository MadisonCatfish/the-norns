import React from 'react'
import { isLexical, mapText, type LexNode } from '@/lib/lexical'

// One renderer for every rich text field (Payload Lexical JSON) and for the plain-string defaults.
// A value with one paragraph renders exactly like the old plain text: the same host element, inline content only.
// A value with more blocks (paragraphs, lists, headings) renders as a block flow (.rt) in place of a host <p>.
// Server- and client-safe: no server imports (MoreTabs is a client component).

type Tag = 'p' | 'dd' | 'td' | 'div' | 'span'
type Props = { value: unknown; as?: Tag; className?: string; inline?: boolean; fill?: (s: string) => string }

const FORMAT: [number, string][] = [[16, 'code'], [1, 'strong'], [2, 'em'], [8, 'u'], [4, 's'], [32, 'sub'], [64, 'sup']]

function textNode(n: LexNode, key: React.Key): React.ReactNode {
  let out: React.ReactNode = n.text ?? ''
  const f = typeof n.format === 'number' ? n.format : 0
  for (const [bit, tag] of FORMAT) if (f & bit) out = React.createElement(tag, tag === 'code' ? { className: 'rt-code' } : null, out)
  return <React.Fragment key={key}>{out}</React.Fragment>
}

function linkProps(n: LexNode) {
  const fl = n.fields || {}
  let href = typeof fl.url === 'string' && fl.url ? fl.url : '#'
  if (fl.linkType === 'internal' && fl.doc?.value?.slug) href = `/${fl.doc.value.slug}`
  return { href, ...(fl.newTab ? { target: '_blank', rel: 'noopener noreferrer' } : {}) }
}

function inlineNodes(nodes: LexNode[] = []): React.ReactNode[] {
  return nodes.map((n, i) => {
    switch (n.type) {
      case 'text': return textNode(n, i)
      case 'linebreak': return <br key={i} />
      case 'tab': return <React.Fragment key={i}>{'\t'}</React.Fragment>
      case 'link':
      case 'autolink': return <a key={i} className="rt-link" {...linkProps(n)}>{inlineNodes(n.children)}</a>
      default: return n.children ? <React.Fragment key={i}>{inlineNodes(n.children)}</React.Fragment> : null
    }
  })
}

function listItems(n: LexNode): React.ReactNode[] {
  return (n.children || []).map((li, i) => {
    const nested = (li.children || []).filter((c) => c.type === 'list')
    const inline = (li.children || []).filter((c) => c.type !== 'list')
    return <li key={i}>{inlineNodes(inline)}{nested.map((l, j) => <React.Fragment key={j}>{block(l, j)}</React.Fragment>)}</li>
  })
}

function block(n: LexNode, key: React.Key): React.ReactNode {
  switch (n.type) {
    case 'paragraph': return <p key={key}>{inlineNodes(n.children)}</p>
    case 'heading': return React.createElement(/^h[1-6]$/.test(n.tag) ? n.tag : 'h3', { key }, inlineNodes(n.children))
    case 'quote': return <blockquote key={key}>{inlineNodes(n.children)}</blockquote>
    case 'list': return n.listType === 'number' ? <ol key={key}>{listItems(n)}</ol> : <ul key={key}>{listItems(n)}</ul>
    case 'upload': {
      const v = n.value
      return v && typeof v === 'object' && v.url ? <img key={key} src={v.url} alt={v.alt || ''} loading="lazy" /> : null
    }
    case 'horizontalrule': return <hr key={key} />
    default: return n.children ? <p key={key}>{inlineNodes(n.children)}</p> : null
  }
}

export function Rich({ value, as = 'p', className, inline, fill }: Props) {
  const v = fill ? mapText(value, fill) : value
  if (!isLexical(v)) {
    const s = typeof v === 'string' ? v : ''
    return inline ? <>{s}</> : React.createElement(as, { className }, s)
  }
  const blocks = v.root.children || []
  const onlyParagraphs = blocks.every((b) => b.type === 'paragraph')
  if (inline) {
    // Inline hosts (a caption after a label, a line before a link): paragraphs joined by line breaks.
    return <>{blocks.map((b, i) => <React.Fragment key={i}>{i > 0 && <br />}{inlineNodes(b.children)}</React.Fragment>)}</>
  }
  if (onlyParagraphs && blocks.length <= 1) return React.createElement(as, { className }, inlineNodes(blocks[0]?.children))
  // Several blocks: a <p> host cannot hold them, so the flow takes a <div> with the same class.
  const host = as === 'p' || as === 'span' ? 'div' : as
  return React.createElement(host, { className: ['rt', className].filter(Boolean).join(' ') }, blocks.map((b, i) => block(b, i)))
}
