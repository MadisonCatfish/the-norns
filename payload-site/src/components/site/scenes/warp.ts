// The app's Warp power-display animation (native/PowerAnims.cs, Warp), for the /guide download block:
// stars fly at the viewer; every few seconds the view spools up into a warp (0.8 s, eased in), holds 2.4 s,
// and slows back to cruise (1.2 s, eased out), the stars stretching into streaks while the view rolls.
// Same constants as the app (cruise 55, streaks 15 %, roll 80 %, no rim glow); the field is widened to the block.
import * as THREE from 'three'
import type { View } from '../SceneHub'

const N = 520, FAR = 1400, SPREAD = 260, CRUISE = 55, STREAK = 0.15, ROLL = 0.8, EVERY = 9
const hash = (x: number) => { const s = Math.sin(x * 12.9898) * 43758.5453; return s - Math.floor(s) }

export function warpView(): View {
  const scene = new THREE.Scene()
  const camera = new THREE.OrthographicCamera(0, 1, 0, -1, -1, 1)
  let W = 1440, H = 620, aspect = W / H
  const X = new Float64Array(N), Y = new Float64Array(N), Z = new Float64Array(N), TW = new Float64Array(N)
  const place = (i: number, anywhere: boolean, seed: number) => {
    let x = 0, y = 0, n = 0
    const sx = SPREAD * Math.max(1, aspect * 0.8)
    do { x = (hash(seed + i * 1.7 + n) * 2 - 1) * sx; y = (hash(seed * 1.3 + i * 2.9 + n) * 2 - 1) * SPREAD; n++ } while (Math.hypot(x, y) < 14 && n < 8)
    X[i] = x; Y[i] = y; Z[i] = anywhere ? -hash(seed + i * 3.7) * FAR : -FAR + hash(seed + i * 4.1) * 60; TW[i] = hash(i * 7.3) * 6.28
  }
  for (let i = 0; i < N; i++) place(i, true, 0.5)

  // streaks: 2 segments per star (bright head half, dim tail half), white with vertex alpha, additive.
  // Every shader writes its real alpha: an alpha of 1 would paint the transparent page canvas black.
  const lPos = new Float32Array(N * 4 * 3), lCol = new Float32Array(N * 4 * 4)
  const lg = new THREE.BufferGeometry()
  lg.setAttribute('position', new THREE.BufferAttribute(lPos, 3))
  lg.setAttribute('color', new THREE.BufferAttribute(lCol, 4))
  const lines = new THREE.LineSegments(lg, new THREE.LineBasicMaterial({ vertexColors: true, transparent: true, blending: THREE.AdditiveBlending, depthWrite: false }))
  // stars: round points, per-point size and brightness
  const pPos = new Float32Array(N * 3), pSize = new Float32Array(N), pB = new Float32Array(N)
  const pg = new THREE.BufferGeometry()
  pg.setAttribute('position', new THREE.BufferAttribute(pPos, 3))
  pg.setAttribute('aSize', new THREE.BufferAttribute(pSize, 1))
  pg.setAttribute('aB', new THREE.BufferAttribute(pB, 1))
  const pm = new THREE.ShaderMaterial({
    transparent: true, depthWrite: false, blending: THREE.AdditiveBlending,
    uniforms: { uPx: { value: 1 } },
    vertexShader: `attribute float aSize; attribute float aB; uniform float uPx; varying float vB;
      void main(){ vB = aB; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); gl_PointSize = max(1.0, aSize * uPx); }`,
    fragmentShader: `varying float vB; void main(){ float d = length(gl_PointCoord - 0.5) * 2.0; if (d > 1.0) discard;
      gl_FragColor = vec4(vec3(0.94), vB * (1.0 - smoothstep(0.55, 1.0, d))); }`,
  })
  const points = new THREE.Points(pg, pm)
  // ahead, a faint haze where the ship flies to (the site accent, very low)
  const haze = new THREE.Mesh(new THREE.PlaneGeometry(2, 2), new THREE.ShaderMaterial({
    transparent: true, depthWrite: false, blending: THREE.AdditiveBlending,
    uniforms: { uA: { value: 0.08 } },
    vertexShader: 'varying vec2 vUv; void main(){ vUv = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.0); }',
    fragmentShader: 'uniform float uA; varying vec2 vUv; void main(){ float d = length(vUv-0.5)*2.0; float a = smoothstep(1.0,0.0,d); gl_FragColor = vec4(vec3(0.97,1.0,0.08), a*a*uA); }',
  }))
  scene.add(haze, lines, points)
  lines.frustumCulled = false; points.frustumCulled = false

  let last = NaN, level = 0, roll = 0, rising = false, since = EVERY - 2.2 // the first warp comes soon after the block shows
  return {
    scene,
    camera,
    resize(w, h) {
      W = w; H = h; aspect = w / h
      camera.right = w; camera.bottom = -h
      camera.updateProjectionMatrix()
      pm.uniforms.uPx.value = Math.min(window.devicePixelRatio, 2)
      const r = h * 0.9
      haze.scale.set(r, r, 1); haze.position.set(w / 2, -h / 2, 0)
      for (let i = 0; i < N; i++) place(i, true, 0.5 + i * 0.001)
    },
    update(t) {
      const dt = Number.isNaN(last) ? 0 : Math.min(Math.max(t - last, 0), 0.1)
      last = t
      since += dt
      const ph = since % (EVERY + 3.6)
      const inWarp = ph >= EVERY && ph < EVERY + 2.4
      if (inWarp) { rising = true; level = Math.min(1, level + dt / 0.8) } else { rising = false; level = Math.max(0, level - dt / 1.2) }
      const lv = level, wf = rising ? lv * lv * lv : lv * lv * (3 - 2 * lv)
      const speed = CRUISE + wf * 1400, streakK = STREAK * (0.06 + wf * 0.22)
      roll += ROLL * 0.5 * wf * dt
      const fov = ((70 + wf * 14) * Math.PI) / 180, proj = H / 2 / Math.tan(fov / 2)
      const cx = W / 2, cy = H / 2, cr = Math.cos(roll), sr = Math.sin(roll)
      const shx = Math.sin(t * 37) * 0.25 * wf, shy = Math.cos(t * 41) * 0.25 * wf
      const k = 1.3, edge = H * 0.2
      ;(haze.material as THREE.ShaderMaterial).uniforms.uA.value = 0.1 * (0.6 + 0.4 * wf)
      const sideMax = SPREAD * Math.max(1, aspect * 0.8)
      lPos.fill(0); lCol.fill(0)
      for (let i = 0; i < N; i++) {
        Z[i] += speed * dt
        if (Z[i] > -2) place(i, false, t + i * 0.01)
        const x = X[i] - shx, y = Y[i] - shy, z = Z[i]
        const near = 1 - -z / FAR, side = Math.min(1, Math.hypot(X[i] / (sideMax / SPREAD), Y[i]) / SPREAD)
        let b = Math.min(1, near * near * (0.55 + 0.45 * side) * 1.6) * (0.82 + 0.18 * Math.sin(t * 3 + TW[i]) * (1 - wf))
        const hx = (x / -z) * proj, hy = (y / -z) * proj
        const sx = cx + hx * cr - hy * sr, sy = cy + hx * sr + hy * cr
        // fade at the block's top and bottom edges, so the field has no hard border
        b *= Math.min(1, Math.max(0, Math.min(sy, H - sy) / edge))
        pB[i] = 0
        if (b < 0.02 || sx < -4 || sx > W + 4 || sy < -4 || sy > H + 4) continue
        const len = speed * streakK * (0.6 + side)
        const lb = b * Math.min(1, 0.25 + wf * 1.2 + streakK * 2)
        if (len > 0.5 && lb > 0.03) {
          const zt = z - len, tx = (x / -zt) * proj, ty = (y / -zt) * proj
          const ex = cx + tx * cr - ty * sr, ey = cy + tx * sr + ty * cr
          if (Math.abs(ex - sx) + Math.abs(ey - sy) > 0.6) {
            const mx = (sx + ex) / 2, my = (sy + ey) / 2
            const a1 = Math.min(1, lb * 0.85) * 0.94, a2 = Math.min(1, lb * 0.35) * 0.94
            const o = i * 12, w = 0.94
            lPos.set([sx, -sy, 0, mx, -my, 0, mx, -my, 0, ex, -ey, 0], o)
            lCol.set([w, w, w, a1, w, w, w, a1, w, w, w, a2, w, w, w, 0], i * 16)
          }
        }
        const r = Math.min(Math.max(((4.2 / -z) * proj * 0.5 * 0.6), 0.25 * k), 1.6 * k)
        pPos[i * 3] = sx; pPos[i * 3 + 1] = -sy; pPos[i * 3 + 2] = 0
        pSize[i] = Math.max(0.6, r * 2) * 1.6
        pB[i] = b
      }
      lg.attributes.position.needsUpdate = true
      lg.attributes.color.needsUpdate = true
      pg.attributes.position.needsUpdate = true
      pg.attributes.aSize.needsUpdate = true
      pg.attributes.aB.needsUpdate = true
    },
  }
}
