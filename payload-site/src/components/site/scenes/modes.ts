// FIG 2.1 Standard and FIG 2.2 Competition: low-fi EVE-like scenes in one design box of 560 x 280.
// The Thunder pack (4 battleship brackets) fires Vorton lightning into the anchor (Standard, inside the smartbomb
// sphere) or into the runner (Competition, next to the spawn); from there it arcs on to the NPCs.
import * as THREE from 'three'
import type { View } from '../SceneHub'
import { C, rng, jag, figureCamera, line, tri, closed, glowDisc } from './util'

const W = 560, H = 280
const PACK: [number, number][] = [[74, 186], [100, 198], [78, 212], [104, 174]]

function bracket(g: THREE.Group, cx: number, cy: number) {
  const w = 20, h = 13
  g.add(line(closed([cx - w / 2, cy - h / 2, cx + w / 2, cy - h / 2, cx + w / 2, cy + h / 2, cx - w / 2, cy + h / 2]), C.fleet, 0.9).obj)
  g.add(line([cx - 5.5, cy - 2, cx + 5.5, cy - 2], C.fleet, 0.9).obj)
  g.add(line([cx - 5.5, cy + 2, cx + 5.5, cy + 2], C.fleet, 0.9).obj)
}

type Npc = { x: number; y: number; cruiser: boolean; flash: number; mat: THREE.LineBasicMaterial }
function npcs(g: THREE.Group, list: [number, number, boolean][]): Npc[] {
  return list.map(([x, y, cruiser]) => {
    const l = line(tri(x, y, 12, 10, false), C.red, 1)
    g.add(l.obj)
    if (cruiser) g.add(line([x - 6, y - 9, x + 6, y - 9], C.red, 1).obj)
    return { x, y, cruiser, flash: 0, mat: l.mat }
  })
}

/** Lightning pool: lines that are re-shaped while alive and fade out. */
function bolts(g: THREE.Group, n: number, color: number) {
  const pool = Array.from({ length: n }, () => {
    const l = line([0, 0, 0, 0], color, 0, 48)
    g.add(l.obj)
    return { ...l, life: 0, a: [0, 0] as [number, number], b: [0, 0] as [number, number], seg: 8, amp: 6 }
  })
  const r = rng(11)
  return {
    fire(a: [number, number], b: [number, number], seg: number, amp: number, life: number) {
      const p = pool.find((x) => x.life <= 0)
      if (!p) return
      Object.assign(p, { a, b, seg, amp, life })
      p.set(jag(a, b, seg, amp, r))
    },
    step(dt: number, reshape: boolean) {
      for (const p of pool) {
        if (p.life <= 0) { p.mat.opacity = 0; continue }
        p.life -= dt
        if (reshape) p.set(jag(p.a, p.b, p.seg, p.amp, r))
        p.mat.opacity = Math.max(0, Math.min(1, p.life * 5)) * (0.75 + Math.random() * 0.25)
      }
    },
  }
}

function base(): { scene: THREE.Scene; g: THREE.Group; cam: THREE.OrthographicCamera; resize: (w: number, h: number) => void } {
  const scene = new THREE.Scene()
  const g = new THREE.Group()
  scene.add(g)
  const { cam, resize } = figureCamera(W, H)
  PACK.forEach(([x, y]) => bracket(g, x, y))
  return { scene, g, cam, resize }
}

export function standardView(): View {
  const { scene, g, cam, resize } = base()
  const S: [number, number] = [410, 118], R = 92
  // the smartbomb sphere: a lit shell, brighter at the rim
  const sphere = new THREE.Mesh(
    new THREE.CircleGeometry(R, 96),
    new THREE.ShaderMaterial({
      transparent: true,
      depthWrite: false,
      uniforms: { uT: { value: 0 }, uC: { value: new THREE.Color(C.smartbomb) } },
      vertexShader: 'varying vec2 vP; void main(){ vP = position.xy; gl_Position = projectionMatrix*modelViewMatrix*vec4(position,1.0); }',
      fragmentShader: `uniform float uT; uniform vec3 uC; varying vec2 vP;
        void main(){ float d = length(vP)/${R}.0; float rim = pow(d, 3.0);
          float pulse = 0.5 + 0.5*sin(uT*2.6);
          vec3 col = mix(vec3(0.72,0.70,1.0), uC, rim);
          gl_FragColor = vec4(col, 0.05 + rim*(0.42+0.12*pulse)); }`,
    }),
  )
  sphere.position.set(S[0], -S[1], -1)
  g.add(sphere)
  const halo = glowDisc(R * 1.5, C.smartbomb, 0.22)
  halo.position.set(S[0], -S[1], -2)
  g.add(halo)
  // the smartbomb wave: a ring that runs out to the edge on each cycle
  const wave = new THREE.Mesh(new THREE.RingGeometry(0.97, 1, 96), new THREE.MeshBasicMaterial({ color: 0xbdb5ff, transparent: true, opacity: 0 }))
  wave.position.set(S[0], -S[1], 0)
  g.add(wave)
  const list = npcs(g, [[370, 73, false], [402, 59, true], [446, 71, false], [462, 105, false], [352, 119, false], [448, 151, true], [384, 169, false], [420, 179, false], [468, 135, false], [360, 151, true]])
  g.add(line(tri(S[0], S[1], 14, 13, true), C.accent, 1).obj)
  const vorton = bolts(g, 10, C.cyan)
  const arcs = bolts(g, 16, C.accent)
  const sm = (sphere.material as THREE.ShaderMaterial).uniforms
  let last = 0, nextVolley = 0.4, acc = 0
  return {
    scene, camera: cam, resize,
    update(t) {
      const dt = Math.min(0.05, t - last); last = t
      sm.uT.value = t
      // wave: 2.4 s cycle
      const c = (t % 2.4) / 2.4
      wave.scale.setScalar(Math.max(0.01, c * R))
      ;(wave.material as THREE.MeshBasicMaterial).opacity = (1 - c) * 0.6
      if (t > nextVolley) {
        nextVolley = t + 0.9 + Math.random() * 0.5
        PACK.forEach((p, i) => setTimeout(() => vorton.fire([p[0] + 10, p[1]], [S[0] - 7, S[1] + 2], 10, 9, 0.35), i * 60))
        setTimeout(() => {
          const hit = [...list].sort(() => Math.random() - 0.5).slice(0, 5)
          hit.forEach((n) => { arcs.fire(S, [n.x, n.y], 5, 4, 0.3); n.flash = 1 })
          const a = hit[0], b = list.find((x) => x !== a && Math.hypot(x.x - a.x, x.y - a.y) < 50)
          if (b) arcs.fire([a.x, a.y], [b.x, b.y], 3, 3, 0.25)
        }, 260)
      }
      acc += dt
      const reshape = acc > 0.06
      if (reshape) acc = 0
      vorton.step(dt, reshape)
      arcs.step(dt, reshape)
      for (const n of list) {
        n.flash = Math.max(0, n.flash - dt * 3)
        n.mat.color.setHex(C.red).lerp(new THREE.Color(0xffffff), n.flash * 0.7)
      }
    },
  }
}

export function competitionView(): View {
  const { scene, g, cam, resize } = base()
  const SP: [number, number] = [440, 104], RUN: [number, number] = [352, 120]
  // the spawn: a dashed ellipse that turns slowly
  const ring = new THREE.Group()
  const pts: number[] = []
  for (let i = 0; i <= 96; i++) { const a = (i / 96) * Math.PI * 2; pts.push(Math.cos(a) * 60, Math.sin(a) * 48) }
  const geo = new THREE.BufferGeometry().setFromPoints(Array.from({ length: pts.length / 2 }, (_, i) => new THREE.Vector3(pts[i * 2], pts[i * 2 + 1], 0)))
  const dashed = new THREE.Line(geo, new THREE.LineDashedMaterial({ color: C.red, dashSize: 4, gapSize: 5, transparent: true, opacity: 0.45 }))
  dashed.computeLineDistances()
  ring.add(dashed)
  ring.position.set(SP[0], -SP[1], 0)
  g.add(ring)
  const glow = glowDisc(90, C.red, 0.12)
  glow.position.set(SP[0], -SP[1], -1)
  g.add(glow)
  const list = npcs(g, [[414, 87, false], [438, 71, true], [466, 83, false], [480, 109, false], [452, 125, false], [422, 119, true], [470, 141, false]])
  const runner = line(tri(RUN[0], RUN[1], 14, 13, true), C.accent, 1)
  g.add(runner.obj)
  const rg = glowDisc(26, C.accent, 0)
  rg.position.set(RUN[0], -RUN[1], -1)
  g.add(rg)
  const vorton = bolts(g, 10, C.cyan)
  const arcs = bolts(g, 14, C.accent)
  let last = 0, nextVolley = 0.4, acc = 0, charge = 0
  return {
    scene, camera: cam, resize,
    update(t) {
      const dt = Math.min(0.05, t - last); last = t
      ring.rotation.z = t * 0.08
      if (t > nextVolley) {
        nextVolley = t + 0.8 + Math.random() * 0.5
        PACK.forEach((p, i) => setTimeout(() => vorton.fire([p[0] + 10, p[1]], [RUN[0] - 6, RUN[1] + 2], 9, 8, 0.32), i * 50))
        setTimeout(() => {
          charge = 1
          const hit = [...list].sort(() => Math.random() - 0.5).slice(0, 4)
          hit.forEach((n) => { arcs.fire(RUN, [n.x, n.y], 5, 4, 0.3); n.flash = 1 })
        }, 220)
      }
      acc += dt
      const reshape = acc > 0.06
      if (reshape) acc = 0
      vorton.step(dt, reshape)
      arcs.step(dt, reshape)
      charge = Math.max(0, charge - dt * 2.5)
      ;(rg.material as THREE.ShaderMaterial).uniforms.uAlpha.value = charge * 0.8
      for (const n of list) {
        n.flash = Math.max(0, n.flash - dt * 3)
        n.mat.color.setHex(C.red).lerp(new THREE.Color(0xffffff), n.flash * 0.7)
      }
    },
  }
}
