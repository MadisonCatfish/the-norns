'use client'
import React, { useEffect, useRef, useState } from 'react'
import { SceneView } from './SceneHub'
import { dotGridView } from './scenes/dotgrid'
import { standardView, competitionView } from './scenes/modes'
import { platesView } from './scenes/plates'
import { tuningSvg, logSvg, keysSvg, chipSvg } from './svg'

/* ---------- Header: transparent at the top, glass once the page scrolls ---------- */
export function Header({ active, version = '1.7.0', installerUrl = '#' }: { active?: 'roadmap' | 'source'; version?: string; installerUrl?: string }) {
  const [scrolled, setScrolled] = useState(false)
  useEffect(() => {
    const on = () => setScrolled(window.scrollY > 8)
    on()
    window.addEventListener('scroll', on, { passive: true })
    return () => window.removeEventListener('scroll', on)
  }, [])
  return (
    <header className={'header' + (scrolled ? ' is-scrolled' : '')}>
      <div className="wrap header-row">
        <Brand />
        <nav className="nav">
          <a href="/#telemetry">Telemetry</a>
          <a href="/#modes">Modes</a>
          <a href="/#statistics">Statistics</a>
          <a href="/#alarms">Alarms</a>
          <a href="/#faq">FAQ</a>
          <a href="/roadmap" className={active === 'roadmap' ? 'on' : ''}>Roadmap</a>
          <a href="/source" className={active === 'source' ? 'on' : ''}>Source</a>
        </nav>
        <div className="header-actions">
          <a className="nav-link" href="https://github.com/MadisonCatfish/the-norns">GitHub</a>
          <Key primary icon="down" href={installerUrl}>Download {version}</Key>
        </div>
      </div>
    </header>
  )
}

export function Brand() {
  return (
    <a className="brand" href="/">
      <img src="/assets/logo-64.webp" width={28} height={28} alt="" />
      <span className="brand-name">THE NORNS</span>
      <span className="brand-jp">ノルン</span>
    </a>
  )
}

/* ---------- Key: the app's WideKey (radius 3, smoothing, face gradient, rim, lit label) ---------- */
export function Key({ children, primary, icon, href = '#' }: { children: React.ReactNode; primary?: boolean; icon?: 'down' | 'arrow'; href?: string }) {
  return (
    <a className={'key' + (primary ? ' key-lit' : '')} href={href}>
      {icon === 'down' && (
        <svg width="14" height="14" viewBox="0 0 14 14" aria-hidden><path d="M7 1.5v8M3.5 6.5 7 10l3.5-3.5M2 12.5h10" fill="none" stroke="currentColor" strokeWidth="1.4" /></svg>
      )}
      {icon === 'arrow' && (
        <svg width="14" height="14" viewBox="0 0 14 14" aria-hidden><path d="M2 7h9.5M7.5 3l4 4-4 4" fill="none" stroke="currentColor" strokeWidth="1.4" /></svg>
      )}
      {children}
    </a>
  )
}

/* ---------- Clip: one of the three real-interface recordings; loads and plays only on screen ---------- */
export function Clip({ name, label }: { name: string; label: string }) {
  const ref = useRef<HTMLVideoElement>(null)
  useEffect(() => {
    const v = ref.current!
    const io = new IntersectionObserver(([e]) => {
      if (e.isIntersecting) { if (v.preload !== 'auto') { v.preload = 'auto'; v.load() } v.play().catch(() => {}) }
      else v.pause()
    }, { rootMargin: '200px' })
    io.observe(v)
    return () => io.disconnect()
  }, [])
  return (
    <video ref={ref} className="clip" muted loop playsInline preload="none" poster={`/assets/clips/${name}-poster.webp`} aria-label={label}>
      <source src={`/assets/clips/${name}.webm`} type="video/webm" />
      <source src={`/assets/clips/${name}.mp4`} type="video/mp4" />
    </video>
  )
}

/* ---------- 3D figures (all drawn by the one SceneHub renderer) ---------- */
export const HeroGrid = () => <SceneView factory={dotGridView} className="hero-grid" />
export const FigStandard = ({ children }: { children?: React.ReactNode }) => <SceneView factory={standardView} className="fig-scene">{children}</SceneView>
export const FigCompetition = ({ children }: { children?: React.ReactNode }) => <SceneView factory={competitionView} className="fig-scene">{children}</SceneView>
const titan = platesView('titan'), dread = platesView('dread'), commander = platesView('commander')
export const Plates = ({ kind, children }: { kind: 'titan' | 'dread' | 'commander'; children?: React.ReactNode }) => (
  <SceneView factory={kind === 'titan' ? titan : kind === 'dread' ? dread : commander} className="plates-scene">{children}</SceneView>
)

/* ---------- Tuning: the Figma sketch itself (vector, text outlined); CSS moves the knob, fill and cursor ---------- */
export function TuningSketch() {
  return <div className="tune-svg" dangerouslySetInnerHTML={{ __html: tuningSvg }} />
}

/* ---------- 05 Passive by design: the three Figma drawings ---------- */
export const PassiveArt = ({ kind }: { kind: 'log' | 'keys' | 'chip' }) => (
  <div className={'passive-art passive-' + kind} dangerouslySetInnerHTML={{ __html: kind === 'log' ? logSvg : kind === 'keys' ? keysSvg : chipSvg }} />
)

/* ---------- Telemetry: the raw log runs past as code ---------- */
const HITS = [
  ['412', 'to', 'Sleepless Warden', 'Large Vorton Projector II', 'Hits'],
  ['398', 'to', 'Sleepless Warden', 'Large Vorton Projector II', 'Hits'],
  ['183', 'to', 'Core Grand Admiral', 'Caldari Navy Large Graviton Smartbomb', 'Hits'],
  ['$29 250 ISK', '', '', '', ''],
  ['96', 'from', 'Corelatis High Captain', '', 'Hits'],
  ['405', 'to', 'Sleepless Escort', 'Large Vorton Projector II', 'Hits'],
  ['176', 'to', 'Core Grand Admiral', 'Caldari Navy Large Graviton Smartbomb', 'Hits'],
  ['421', 'to', 'Sleepless Warden', 'Large Vorton Projector II', 'Smashes'],
  ['61', 'from', 'Sleepless Escort', '', 'Glances Off'],
  ['$31 400 ISK', '', '', '', ''],
]
function LogLine({ n, h, s }: { n: number; h: (typeof HITS)[number]; s: number }) {
  const ts = `[ 2026.11.20 18:41:${String(7 + Math.floor(s / 3)).padStart(2, '0')} ]`
  if (h[0].startsWith('$'))
    return (
      <div className="ln"><em>{String(n).padStart(2, ' ')}</em><span className="t-ts">{ts}</span> <span className="t-kind">(bounty)</span> <span className="t-tag">&lt;font size=12&gt;&lt;b&gt;&lt;color=0xff00aa00&gt;</span><span className="t-isk">{h[0].slice(1)}</span><span className="t-tag">&lt;/color&gt;&lt;/b&gt;</span> added to next bounty payout</div>
    )
  const inc = h[1] === 'from'
  return (
    <div className="ln"><em>{String(n).padStart(2, ' ')}</em><span className="t-ts">{ts}</span> <span className="t-kind">(combat)</span> <span className="t-tag">&lt;color={inc ? '0xffcc0000' : '0xff00ffff'}&gt;&lt;b&gt;</span><span className={inc ? 't-in' : 't-dmg'}>{h[0]}</span><span className="t-tag">&lt;/b&gt; &lt;color=0x77ffffff&gt;&lt;font size=10&gt;</span>{h[1]}<span className="t-tag">&lt;/font&gt; &lt;b&gt;&lt;color=0xffffffff&gt;</span><span className="t-npc">{h[2]}</span><span className="t-tag">&lt;/b&gt;&lt;font size=10&gt;&lt;color=0x77ffffff&gt;</span>{h[3] ? ` - ${h[3]}` : ''} - {h[4]}</div>
  )
}
export function LogCode() {
  const lines = [...HITS, ...HITS, ...HITS]
  return (
    <div className="log">
      <div className="log-file">20261120_182044_1234567.txt</div>
      <div className="log-head">
        <div className="ln"><em> 1</em>------------------------------------------------------------</div>
        <div className="ln"><em> 2</em>  Gamelog</div>
        <div className="ln"><em> 3</em>  Listener: Pilot-1</div>
        <div className="ln"><em> 4</em>  Session Started: 2026.11.20 18:20:44</div>
        <div className="ln"><em> 5</em>------------------------------------------------------------</div>
      </div>
      <div className="log-run">
        <div className="log-roll">{lines.map((h, i) => <LogLine key={i} n={6 + (i % (HITS.length * 2))} h={h} s={i % HITS.length} />)}</div>
      </div>
    </div>
  )
}

/* ---------- Statistics: the running clear time and ISK ---------- */
export function SiteCounter() {
  const [s, setS] = useState(222)
  useEffect(() => {
    const id = setInterval(() => setS((x) => (x >= 262 ? 200 : x + 1)), 1000)
    return () => clearInterval(id)
  }, [])
  const isk = 186.4 + (s - 222) * 0.83
  return (
    <div className="stat-nums">
      <div><b>{String(Math.floor(s / 60)).padStart(2, '0')}:{String(s % 60).padStart(2, '0')}</b><span>CLEAR TIME · RUNNING</span></div>
      <div><b>{isk.toFixed(1)}M</b><span>ISK · THIS SITE</span></div>
    </div>
  )
}

/* ---------- More: tabs ---------- */
export function MoreTabs() {
  const tabs = ['Tuning', 'Power display', 'Carousel', 'Compact & Potato'] as const
  const [tab, setTab] = useState<(typeof tabs)[number]>('Tuning')
  return (
    <div className="more">
      <div className="tabs" role="tablist">
        {tabs.map((t) => (
          <button key={t} role="tab" aria-selected={tab === t} className={tab === t ? 'on' : ''} onClick={() => setTab(t)}>{t}</button>
        ))}
      </div>
      <div className="more-pane">
        <div className="more-text">
          {tab === 'Tuning' && (<><span className="label accent">NEW IN 1.7.0</span><p>The numbers behind the logic, open to you. One page per module, every value with a slider, its limits, its default and a reset key. Changed values are lit and the band says TUNED.</p></>)}
          {tab === 'Power display' && (<><span className="label">FOUR ANIMATIONS</span><p>Warp, Cube wave, ノルン and Working on the small display. Warp runs in step with the fleet&apos;s warp, read from the combat log.</p></>)}
          {tab === 'Carousel' && (<><span className="label">OFF BY DEFAULT</span><p>A square per client beside the hull, the active one lit. Pick one and that client comes to the front; its pilot&apos;s name shows on the display.</p></>)}
          {tab === 'Compact & Potato' && (<><span className="label">FOR BIG FLEETS</span><p>Compact keeps the key numbers on a short hull. Potato mode drops frames, glow and animation: about 3.5 % CPU with 10+ clients.</p></>)}
        </div>
        <div className="more-art">
          {tab === 'Tuning' && <TuningSketch />}
          {tab === 'Power display' && <WarpDisplay />}
          {tab === 'Carousel' && <CarouselArt />}
          {tab === 'Compact & Potato' && <CompactArt />}
        </div>
      </div>
    </div>
  )
}
function WarpDisplay() {
  return (
    <div className="warp">
      {Array.from({ length: 40 }, (_, i) => (
        <i key={i} style={{ ['--a' as string]: `${(i * 137.5) % 360}deg`, ['--d' as string]: `${(i * 0.173) % 1.6}s` } as React.CSSProperties} />
      ))}
      <span>WARP</span>
    </div>
  )
}
function CarouselArt() {
  return (
    <div className="carousel">
      <div className="lf-hull small"><span>Pilot-3</span></div>
      <div className="squares">{[0, 1, 2, 3, 4, 5].map((i) => <i key={i} style={{ ['--i' as string]: i } as React.CSSProperties} />)}</div>
    </div>
  )
}
function CompactArt() {
  return (
    <div className="compact">
      <div className="lf-hull tall"><span>FULL</span></div>
      <div className="lf-hull short"><span>COMPACT</span></div>
      <b className="cpu">3.5 % CPU</b>
    </div>
  )
}
