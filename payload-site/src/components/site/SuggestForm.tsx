'use client'
import { useState } from 'react'


/** "Suggest a feature". The site is static, so for now the form opens the visitor's mail app with the text filled in
 *  (mailto). On the live site it will post to a backend (for example Payload's Form Builder with an email adapter). */
export function SuggestForm({ to = 'thenorns.support@proton.me' }: { to?: string }) {
  const [name, setName] = useState('')
  const [email, setEmail] = useState('')
  const [idea, setIdea] = useState('')
  const [sent, setSent] = useState(false)
  const submit = (e: React.FormEvent) => {
    e.preventDefault()
    if (!idea.trim()) return
    const body = `${idea.trim()}\n\n— ${name.trim() || 'anonymous'}${email.trim() ? ` <${email.trim()}>` : ''}`
    window.location.href = `mailto:${to}?subject=${encodeURIComponent('Feature idea for The Norns')}&body=${encodeURIComponent(body)}`
    setSent(true)
  }
  return (
    <form className="form" onSubmit={submit}>
      <div className="form-row">
        <label><span className="label">NAME OR EVE CHARACTER</span><input value={name} onChange={(e) => setName(e.target.value)} placeholder="Optional" /></label>
        <label><span className="label">EMAIL FOR A REPLY</span><input type="email" value={email} onChange={(e) => setEmail(e.target.value)} placeholder="Optional" /></label>
      </div>
      <label><span className="label">YOUR IDEA</span><textarea required rows={5} value={idea} onChange={(e) => setIdea(e.target.value)} placeholder="What should The Norns do, and when would you use it in a site?" /></label>
      <div className="form-send">
        <span className="small">{sent ? 'Your mail app should open with the message. Thank you!' : 'Used only to answer you. No account, no newsletter.'}</span>
        <button type="submit" className="key key-lit">
          <svg width="14" height="14" viewBox="0 0 14 14" aria-hidden><path d="M2 7h9.5M7.5 3l4 4-4 4" fill="none" stroke="currentColor" strokeWidth="1.4" /></svg>
          Send suggestion
        </button>
      </div>
    </form>
  )
}
