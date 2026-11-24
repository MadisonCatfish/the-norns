'use client'
// One WebGL renderer for the whole page. Every 3D figure is a <div> placeholder; each frame the hub draws
// the figure's scene into that div's rectangle (viewport + scissor) of one fixed, transparent canvas.
// One context instead of one per figure: less memory, one shader cache, and nothing is drawn off screen.
import React, { createContext, useContext, useEffect, useRef } from 'react'
import * as THREE from 'three'

export type View = {
  scene: THREE.Scene
  camera: THREE.Camera
  update: (t: number, w: number, h: number) => void
  resize?: (w: number, h: number) => void
  dispose?: () => void
}
export type ViewFactory = () => View
type Entry = { el: HTMLElement; view: View; w: number; h: number }
type Hub = { add: (el: HTMLElement, f: ViewFactory) => () => void }

const Ctx = createContext<Hub | null>(null)

export function SceneHub({ children }: { children: React.ReactNode }) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  const entries = useRef<Entry[]>([])
  const pending = useRef<{ el: HTMLElement; f: ViewFactory; done: (r: () => void) => void }[]>([])
  const hubRef = useRef<Hub | null>(null)

  if (!hubRef.current) {
    hubRef.current = {
      add(el, f) {
        const view = f()
        const e: Entry = { el, view, w: 0, h: 0 }
        entries.current.push(e)
        return () => {
          entries.current = entries.current.filter((x) => x !== e)
          view.dispose?.()
          view.scene.traverse((o) => {
            const m = o as THREE.Mesh
            m.geometry?.dispose?.()
            const mat = m.material as THREE.Material | THREE.Material[] | undefined
            if (Array.isArray(mat)) mat.forEach((x) => x.dispose())
            else mat?.dispose?.()
          })
        }
      },
    }
  }

  useEffect(() => {
    const canvas = canvasRef.current!
    const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: true, powerPreference: 'low-power' })
    renderer.setClearColor(0x000000, 0)
    renderer.setScissorTest(true)
    const reduce = window.matchMedia('(prefers-reduced-motion: reduce)').matches
    let raf = 0
    const t0 = performance.now()

    const size = () => {
      renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2))
      renderer.setSize(window.innerWidth, window.innerHeight, false)
    }
    size()
    window.addEventListener('resize', size)

    const frame = () => {
      raf = requestAnimationFrame(frame)
      const vw = window.innerWidth, vh = window.innerHeight
      const t = reduce ? 4 : (performance.now() - t0) / 1000
      // the canvas is fixed: clear it whole, then draw each visible figure into its rectangle
      renderer.setScissor(0, 0, vw, vh)
      renderer.clear()
      for (const e of entries.current) {
        const r = e.el.getBoundingClientRect()
        if (r.bottom < 0 || r.top > vh || r.right < 0 || r.left > vw || r.width < 2) continue
        const w = Math.round(r.width), h = Math.round(r.height)
        if (w !== e.w || h !== e.h) { e.w = w; e.h = h; e.view.resize?.(w, h) }
        const y = vh - r.bottom
        renderer.setViewport(r.left, y, w, h)
        renderer.setScissor(r.left, y, w, h)
        e.view.update(t, w, h)
        renderer.render(e.view.scene, e.view.camera)
      }
    }
    frame()
    return () => {
      cancelAnimationFrame(raf)
      window.removeEventListener('resize', size)
      renderer.dispose()
    }
  }, [])

  return (
    <Ctx.Provider value={hubRef.current}>
      <canvas ref={canvasRef} className="scene-canvas" aria-hidden />
      {children}
    </Ctx.Provider>
  )
}

/** A div whose rectangle the hub fills with the factory's scene. */
export function SceneView({ factory, className, children }: { factory: ViewFactory; className?: string; children?: React.ReactNode }) {
  const hub = useContext(Ctx)
  const ref = useRef<HTMLDivElement>(null)
  useEffect(() => {
    if (!hub || !ref.current) return
    return hub.add(ref.current, factory)
    // the factory is a module-level function: one view per mount
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [hub])
  return (
    <div ref={ref} className={'scene-view ' + (className ?? '')}>
      {children}
    </div>
  )
}
