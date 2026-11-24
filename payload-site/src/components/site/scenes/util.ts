import * as THREE from 'three'

export const C = {
  bg: 0x080808,
  fg: 0xf0f0f0,
  grey: 0x6e6e6e,
  accent: 0xf7ff14,
  red: 0xec1c30,
  amber: 0xff9818,
  cyan: 0x4fd1e8,
  smartbomb: 0x3d2bff,
  fleet: 0xafa6ff,
  hull: 0x3b4250,
  hullEdge: 0x586174,
  hullDeep: 0x2c323d,
}

/** Seeded random, so a figure looks the same on every load. */
export function rng(seed: number) {
  let s = seed % 2147483647
  if (s <= 0) s += 2147483646
  return () => (s = (s * 16807) % 2147483647) / 2147483647
}

/** Jagged lightning path from a to b. */
export function jag(a: [number, number], b: [number, number], seg: number, amp: number, r: () => number): number[] {
  const out: number[] = []
  const dx = b[0] - a[0], dy = b[1] - a[1], L = Math.hypot(dx, dy) || 1
  const nx = -dy / L, ny = dx / L
  for (let i = 0; i <= seg; i++) {
    const t = i / seg
    const o = i === 0 || i === seg ? 0 : (r() * 2 - 1) * amp
    out.push(a[0] + dx * t + nx * o, a[1] + dy * t + ny * o)
  }
  return out
}

/** A 2D figure: an orthographic camera over a design box (w x h, y down), fitted to the view. */
export function figureCamera(W: number, H: number) {
  const cam = new THREE.OrthographicCamera(0, W, 0, -H, -10, 10)
  const resize = (w: number, h: number) => {
    const s = Math.max(W / w, H / h)
    const vw = w * s, vh = h * s
    cam.left = (W - vw) / 2
    cam.right = cam.left + vw
    cam.top = -(H - vh) / 2
    cam.bottom = cam.top - vh
    cam.updateProjectionMatrix()
  }
  return { cam, resize }
}

/** A line in design coordinates (y down); returns the object and a setter for new points. */
export function line(pts: number[], color: number, opacity = 1, max = 64) {
  const g = new THREE.BufferGeometry()
  const pos = new Float32Array(max * 3)
  g.setAttribute('position', new THREE.BufferAttribute(pos, 3))
  const m = new THREE.LineBasicMaterial({ color, transparent: true, opacity })
  const l = new THREE.Line(g, m)
  const set = (p: number[]) => {
    const n = Math.min(p.length / 2, max)
    for (let i = 0; i < n; i++) { pos[i * 3] = p[i * 2]; pos[i * 3 + 1] = -p[i * 2 + 1]; pos[i * 3 + 2] = 0 }
    g.setDrawRange(0, n)
    g.attributes.position.needsUpdate = true
    g.computeBoundingSphere()
  }
  set(pts)
  return { obj: l, set, mat: m }
}

export const closed = (p: number[]) => [...p, p[0], p[1]]

/** Triangle icon: down for NPCs, up for the anchor / runner. */
export function tri(cx: number, cy: number, w: number, h: number, up: boolean) {
  return up
    ? closed([cx, cy - h / 2, cx + w / 2, cy + h / 2, cx - w / 2, cy + h / 2])
    : closed([cx - w / 2, cy - h / 2, cx + w / 2, cy - h / 2, cx, cy + h / 2])
}

/** A soft radial disc (glow), additive. */
export function glowDisc(radius: number, color: number, alpha: number) {
  const m = new THREE.ShaderMaterial({
    transparent: true,
    depthWrite: false,
    blending: THREE.AdditiveBlending,
    uniforms: { uColor: { value: new THREE.Color(color) }, uAlpha: { value: alpha } },
    vertexShader: 'varying vec2 vUv; void main(){ vUv = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.0); }',
    fragmentShader:
      'uniform vec3 uColor; uniform float uAlpha; varying vec2 vUv; void main(){ float d = length(vUv-0.5)*2.0; float a = smoothstep(1.0,0.0,d); gl_FragColor = vec4(uColor, a*a*uAlpha); }',
  })
  return new THREE.Mesh(new THREE.PlaneGeometry(radius * 2, radius * 2), m)
}
