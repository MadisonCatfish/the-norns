'use client'
// /guide: the side index (lights the section on screen), the figures G.1–G.8 (low-fi motion, as in the Figma
// page "Guide": CSS for the UI, the Three.js mode figures for G.3) and the warp starfield of the download block.
import React, { useEffect, useState } from 'react'
import { SceneView } from './SceneHub'
import { warpView } from './scenes/warp'
import { FigStandard, FigCompetition } from './ui'

const v = (o: Record<string, string | number>) => o as React.CSSProperties

/* ---------- side index ---------- */
export function GuideIndex({ title, items, extra }: { title: string; items: { anchor: string; name: string }[]; extra: { label: string; url: string }[] }) {
  const [on, setOn] = useState(items[0]?.anchor ?? '')
  useEffect(() => {
    const els = items.map((i) => document.getElementById(i.anchor)).filter(Boolean) as HTMLElement[]
    const pick = () => {
      let cur = els[0]?.id ?? ''
      for (const e of els) if (e.getBoundingClientRect().top < window.innerHeight * 0.35) cur = e.id
      setOn(cur)
    }
    pick()
    window.addEventListener('scroll', pick, { passive: true })
    return () => window.removeEventListener('scroll', pick)
  }, [items])
  return (
    <nav className="g-index" aria-label={title}>
      <span className="label">{title}</span>
      {items.map((x, i) => (
        <a key={x.anchor} href={'#' + x.anchor} className={on === x.anchor ? 'on' : ''}><i /><em>{String(i + 1).padStart(2, '0')}</em>{x.name}</a>
      ))}
      <hr />
      {extra.map((x) => <a key={x.url} href={x.url} className="plain">{x.label}</a>)}
    </nav>
  )
}

/* ---------- download block background: the app's Warp ---------- */
export const WarpField = () => <SceneView factory={warpView} className="warp-field" />

/* ---------- G.1 Log: lines scroll, one lights, flies along READ, lands as a number on the hull ---------- */
const LOG = [
  '[18:41:07]  (combat) 412 to Sleepless Warden - Large Vorton Pr…',
  '[18:41:07]  (combat) 398 to Sleepless Warden - Large Vorton Pr…',
  '[18:41:07]  (combat) 183 to Core Grand Admiral - Graviton Smar…',
  '[18:41:08]  (bounty) 29 250 ISK added to next bounty payout…',
  '[18:41:08]  (combat) 96 from Corelatis High Captain - Hits…',
  '[18:41:08]  (combat) 405 to Sleepless Escort - Large Vorton Pr…',
  '[18:41:09]  (combat) 176 to Core Grand Admiral - Graviton Smar…',
  '[18:41:09]  (bounty) 31 400 ISK added to next bounty payout…',
]
function FigLog() {
  const [dps, setDps] = useState(2418)
  useEffect(() => {
    const id = setInterval(() => setDps((d) => 2300 + ((d * 7 + 131) % 260)), 2000)
    return () => clearInterval(id)
  }, [])
  return (
    <div className="gf gf-log">
      <div className="gl-file">
        <span className="gl-name">GAMELOGS / 20261120_182044.txt</span>
        <div className="gl-run"><div className="gl-roll">{[...LOG, ...LOG].map((l, i) => <div key={i} className={'gl-ln' + (i % 8 === 5 ? ' lit' : '')}>{l}</div>)}</div></div>
      </div>
      <div className="gl-read"><span className="label accent">READ</span><i /><b /></div>
      <div className="g-hull gl-hull">
        <div className="g-glass">
          <span className="g-cap">EFF. DPS · VORTON</span>
          <strong>{dps.toLocaleString('en').replace(',', ' ')}</strong>
          <svg viewBox="0 0 140 30" preserveAspectRatio="none"><path d="M0 24 L18 19 L36 21 L54 12 L72 15 L90 6 L108 9 L126 3 L140 5" /></svg>
        </div>
        <span className="g-lamp"><i />LOG</span>
        <div className="g-kv"><span>ISK SITE</span><b>31.4M</b></div>
        <div className="g-kv"><span>SESSION</span><b>4.52B</b></div>
      </div>
    </div>
  )
}

/* ---------- G.2 Telemetry: pilot lines draw, smartbomb bars refill, ISK cells heat ---------- */
const HEAT = [3, 4, 6, 4, 2, 5, 5, 3, 2, 6, 4, 2, 1, 7, 5, 3, 5, 4, 4, 2, 4, 8, 3, 5]
function FigTelemetry() {
  const lines = ['M0 120 L45 112 L90 128 L135 92 L180 106 L225 84 L270 96 L320 74', 'M0 155 L45 143 L90 149 L135 128 L180 134 L225 124 L270 114 L320 120', 'M0 182 L45 168 L90 172 L135 162 L180 152 L225 158 L270 146 L320 142']
  return (
    <div className="gf gf-tel">
      <div className="gt-graph">
        <span className="g-cap">EFF. DPS · VORTON PROJECTOR · LAST 60 S</span>
        <svg viewBox="0 0 380 210" preserveAspectRatio="none">
          <path className="gt-top" d="M0 40 H320" />
          {[80, 128, 172, 214].map((y) => <path key={y} className="gt-grid" d={`M0 ${y} H320`} />)}
          {lines.map((d, i) => <path key={i} className="gt-line" style={v({ '--i': i })} d={d} />)}
          {['PILOT-1', 'PILOT-2', 'PILOT-3'].map((p, i) => <text key={p} x="326" y={[76, 122, 144][i]}>{p}</text>)}
        </svg>
        <span className="gt-fleet">FLEET 6 204 DPS · 10 S</span>
      </div>
      <div className="gt-side">
        <span className="g-cap">SMARTBOMBS · CYCLE</span>
        <div className="gt-bars">{[0.9, 0.74, 1, 0.62].map((x, i) => <i key={i} className={i === 2 ? 'best' : ''} style={v({ '--v': x, '--i': i })} />)}</div>
        <span className="g-cap">ISK GRID · BOUNTIES</span>
        <div className="gt-heat">{HEAT.map((h, i) => <i key={i} style={v({ '--h': h / 8, '--i': (i * 7) % 24 })} />)}</div>
        <span className="g-cap">SITE 31.4M · SESSION 4.52B</span>
      </div>
    </div>
  )
}

/* ---------- G.3 Modes: the home page's two Three.js figures ---------- */
const pct = (x: number, y: number) => ({ left: `${(x / 560) * 100}%`, top: `${(y / 280) * 100}%` })
function FigModes() {
  return (
    <div className="gf gf-modes">
      <div className="mode-card">
        <div className="mode-top"><span className="label">STANDARD</span><span className="label">SMARTBOMBS</span></div>
        <div className="glass"><FigStandard><span className="tag" style={pct(410, 222)}>ANCHOR · SMARTBOMBS</span><span className="tag" style={pct(88, 236)}>THUNDER PACK</span></FigStandard></div>
      </div>
      <div className="mode-card">
        <div className="mode-top"><span className="label">COMPETITION</span><span className="label">LIGHTNING ROD</span></div>
        <div className="glass"><FigCompetition><span className="tag red" style={pct(440, 166)}>SPAWN</span><span className="tag accent" style={pct(352, 140)}>RUNNER</span><span className="tag" style={pct(88, 236)}>THUNDER PACK</span></FigCompetition></div>
      </div>
    </div>
  )
}

/* ---------- G.4 Statistics: WARP → SITE → WARP, the clear time runs, +1 drops into the session ---------- */
function FigStatistics() {
  const [s, setS] = useState(0)
  useEffect(() => {
    const id = setInterval(() => setS((x) => (x + 1) % 12), 1000)
    return () => clearInterval(id)
  }, [])
  const secs = 269 + Math.min(s, 8) * 1
  const done = s >= 8
  return (
    <div className="gf gf-stat">
      <span className="g-cap">ANOMALY TIMER · WARP TO WARP</span>
      <div className="gs-track">
        <i className="gs-line" />
        {[['WARP', 0], ['WARP IN', 25], ['WARP OUT', 62], ['WARP', 90]].map(([l, x], i) => <span key={i} className="gs-tick" style={v({ left: `${x}%` })}><b>{l}</b></span>)}
        <span className="gs-site">SITE 07</span>
        <span className="gs-dot" />
        <span className="gs-rewarp"><b>RE-WARP · NOT COUNTED</b></span>
      </div>
      <div className="gs-nums">
        <div><strong>{String(Math.floor(secs / 60)).padStart(2, '0')}:{String(secs % 60).padStart(2, '0')}</strong><span>CLEAR TIME</span></div>
        <div className={'gs-plus' + (done ? ' on' : '')}><strong>+1</strong><span>ANOM → SESSION</span></div>
      </div>
      <table className="gs-table">
        <thead><tr><th>DATE</th><th>LENGTH</th><th>SITES</th><th>PER SITE</th><th>★</th><th>ISK</th></tr></thead>
        <tbody>
          <tr className={done ? 'bump' : ''}><td>25.11</td><td>3:12</td><td>{done ? 39 : 38}</td><td>4:41</td><td>2</td><td>7.18B</td></tr>
          <tr><td>24.11</td><td>2:05</td><td>24</td><td>4:58</td><td>1</td><td>4.52B</td></tr>
        </tbody>
      </table>
    </div>
  )
}

/* ---------- G.5 Alarms: heat rises red, then yellow; a ★ pops into the counter ---------- */
function FigAlarms() {
  const cards: [string, string, string, string][] = [['red', 'TITAN ON GRID', '!', 'ALIGN OUT'], ['amber', 'DREADNOUGHT', '!', 'FIGHT OR LEAVE'], ['star', 'FACTION COMMANDER', '★ 3', 'LOOT IT']]
  return (
    <div className="gf gf-alarm">
      <div className="ga-row">
        {cards.map(([k, t, s, c]) => (
          <figure key={k} className={'ga ga-' + k}>
            <div className="g-hull"><div className="g-glass"><span className="g-cap">{t}</span><strong>{s}</strong></div></div>
            <figcaption className="label">{c}</figcaption>
          </figure>
        ))}
      </div>
      <p className="ga-note">Within seconds of the first shot on the spawn. Sound: three pulses (titan / dread), off by default.</p>
    </div>
  )
}

/* ---------- G.6 Settings: the scale key steps 100 → 125 → 150 %; the full hull folds into Compact ---------- */
function FigSettings() {
  const [k, setK] = useState(1)
  useEffect(() => {
    const id = setInterval(() => setK((x) => (x + 1) % 3), 1600)
    return () => clearInterval(id)
  }, [])
  return (
    <div className="gf gf-set">
      <div className="g-hull gset-panel">
        <div className="g-glass">
          <div className="gset-tabs"><span>GENERAL</span><span className="on">DISPLAY</span><span>MODES</span><span>CAROUSEL</span></div>
          {[['Power display', 'Warp'], ['Eye comfort', 'on'], ['Hull tone', 'Steel']].map(([a, b]) => <div key={a} className="gset-row"><span>{a}</span><b>{b}</b></div>)}
          <span className="gset-l">UI scale</span>
          <div className="gset-keys">{['100%', '125%', '150%'].map((x, i) => <span key={x} className={i === k ? 'on' : ''}>{x}</span>)}</div>
          <span className="gset-potato">Potato mode · 5 fps, ~3.5 % CPU</span>
        </div>
      </div>
      <div className="gset-fold">
        <div className="g-hull gset-full"><div className="g-glass" /></div>
        <span className="label">FULL</span>
        <i className="gset-arrow">↓</i>
        <div className="g-hull gset-compact"><div className="g-glass" /></div>
        <span className="label">COMPACT</span>
      </div>
    </div>
  )
}

/* ---------- G.7 Tuning: a slider leaves its default tick, the value and TUNED light, reset snaps it back ---------- */
const FLASK = 'M19.8 18.4L14 10.67V6.5l1.35-1.69c.26-.33.03-.81-.39-.81H9.04c-.42 0-.65.48-.39.81L10 6.5v4.17L4.2 18.4c-.49.66-.02 1.6.8 1.6h14c.82 0 1.29-.94.8-1.6z'
function FigTuning() {
  const reset = <svg viewBox="0 0 12 12" className="gtn-reset" aria-hidden><path d="M3 4.5A3.8 3.8 0 1 1 2.3 7M3 1.5v3h3" /></svg>
  return (
    <div className="gf gf-tune">
      <div className="g-hull gtn-panel">
        <div className="g-glass">
          <span className="g-cap">TUNING · ANOMALY TIMER</span>
          <div className="gtn-row"><span>Re-warp window</span><b>120 s</b><div className="gtn-sl" style={v({ '--p': 0.5 })}><i /><u /></div>{reset}</div>
          <div className="gtn-row live"><span>Combat gap</span><b><em>5 s</em><em>8 s</em></b><div className="gtn-sl" style={v({ '--p': 0.42 })}><i /><s /><u /></div>{reset}</div>
          <div className="gtn-row"><span>Min. site damage</span><b>1 500</b><div className="gtn-sl" style={v({ '--p': 0.3 })}><i /><u /></div>{reset}</div>
        </div>
        <div className="gtn-band">TUNED</div>
      </div>
      <div className="gtn-flask">
        <div className="g-hull"><svg viewBox="0 0 24 24" aria-hidden><path d={FLASK} /></svg></div>
        <span className="label">THE FLASK BREATHES<br />WHILE TUNED</span>
      </div>
    </div>
  )
}

/* ---------- G.8 Carousel: the lit square steps down; the display swaps to that pilot ---------- */
function FigCarousel() {
  const [k, setK] = useState(2)
  useEffect(() => {
    const id = setInterval(() => setK((x) => (x + 1) % 6), 1800)
    return () => clearInterval(id)
  }, [])
  return (
    <div className="gf gf-car">
      <div className="g-hull gc-hull">
        <div className="g-glass">
          <div className="gc-scan" />
          <strong key={k}>PILOT-{k + 1}</strong>
          <span className="g-cap">LIVE · EVE · Pilot-{k + 1}</span>
        </div>
      </div>
      <ul className="gc-list">
        {[0, 1, 2, 3, 4, 5].map((i) => <li key={i} className={i === k ? 'on' : ''}><i />Pilot-{i + 1}{i === k && <b> · ACTIVE</b>}</li>)}
      </ul>
      <div className="gc-keys">
        <span className="label">NEXT / PREV HOTKEY</span>
        <span className="label">WHEEL OVER DISPLAY</span>
        <span className="label">CLICK A SQUARE</span>
        <span className="label accent">NO INPUT TO<br />THE GAME</span>
      </div>
    </div>
  )
}

/* ---------- G.9 PvP: 1:1 pictures of the app (build pvp41 self-test), in the order you meet them ---------- */
const PVP_SHOTS: [string, string, number, number, string][] = [
  ['pvp-pick', '1 · PICK YOUR LOG', 538, 297, 'PvP mode asks which character to read: one EVE window, one log'],
  ['pvp-fit', '2 · PASTE YOUR FIT', 538, 617, 'Modes → PvP after a pasted fit: resists, HP, capacitor and EHP of a Wolf'],
  ['pvp-skills', '3 · LOG IN WITH EVE', 538, 617, 'Modes → PvP → Skills: two characters, one logged in, the Log in with EVE key and the HUD switches'],
  ['pvp-hud', '4 · THE HUD · EWAR PODS', 719, 422, 'The PvP HUD in a fight, a neut pod beside the hull'],
  ['pvp-recap', '5 · FIGHT RECAP', 538, 493, 'The fight recap card: timeline, table per weapon, neuts on you'],
  ['pvp-calendar', '6 · PAST FIGHTS', 691, 784, 'The Fights calendar: a dot on a day with fights, From / To in EVE time, and the 1.5 h, 1 h, 30 min and Today keys'],
  ['pvp-battle', '7 · A BATTLE OF 2 GRIDS', 538, 425, 'The recap of a past battle: a fleet warp and the first hit on the next grid, 2 grids in one recap'],
  ['pvp-range', '8 · A TIME YOU TYPE', 538, 506, 'The recap of a typed time span, 19:50 to 20:04 EVE time'],
]
function FigPvp() {
  return (
    <div className="gf gf-pvp">
      {PVP_SHOTS.map(([f, cap, w, h, alt]) => (
        <figure key={f} className={'gp gp-' + f}>
          <img src={`/assets/pvp/${f}.webp`} width={w} height={h} alt={alt} loading="lazy" />
          <span className="g-cap">{cap}</span>
        </figure>
      ))}
    </div>
  )
}

const FIGS: Record<string, () => React.ReactElement> = {
  log: FigLog, telemetry: FigTelemetry, modes: FigModes, statistics: FigStatistics,
  alarms: FigAlarms, settings: FigSettings, tuning: FigTuning, carousel: FigCarousel, pvp: FigPvp,
}
export function GuideFigure({ kind, n, caption }: { kind: string; n: number; caption: string }) {
  const F = FIGS[kind]
  if (!F) return null
  return (
    <figure className="g-fig">
      <div className="g-stage"><F /></div>
      <figcaption><span className="label">FIG G.{n}</span><span className="label">{caption}</span></figcaption>
    </figure>
  )
}
