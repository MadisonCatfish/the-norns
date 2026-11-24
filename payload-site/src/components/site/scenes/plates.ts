// FIG 4.1-4.3: the hull as four stacked plates in isometric view. Real 3D: rounded squares (the hull's radius,
// 14.4 / 287 of the side) extruded, flat hull colour, outlined edges. The top plate heats red (titan) or amber
// (dreadnought); for a faction commander a star drops onto the stack.
import * as THREE from 'three'
import type { View } from '../SceneHub'
import { C, glowDisc } from './util'

export type Alarm = 'titan' | 'dread' | 'commander'

function roundedSquare(s: number, r: number) {
  const h = s / 2, sh = new THREE.Shape()
  sh.moveTo(-h + r, -h)
  sh.lineTo(h - r, -h); sh.quadraticCurveTo(h, -h, h, -h + r)
  sh.lineTo(h, h - r); sh.quadraticCurveTo(h, h, h - r, h)
  sh.lineTo(-h + r, h); sh.quadraticCurveTo(-h, h, -h, h - r)
  sh.lineTo(-h, -h + r); sh.quadraticCurveTo(-h, -h, -h + r, -h)
  return sh
}

function star(r1: number, r2: number) {
  const s = new THREE.Shape()
  for (let i = 0; i < 10; i++) {
    const a = (i / 10) * Math.PI * 2 - Math.PI / 2, r = i % 2 ? r2 : r1
    i ? s.lineTo(Math.cos(a) * r, Math.sin(a) * r) : s.moveTo(Math.cos(a) * r, Math.sin(a) * r)
  }
  return s
}

export function platesView(kind: Alarm): () => View {
  return () => {
    const scene = new THREE.Scene()
    const camera = new THREE.OrthographicCamera(-1, 1, 1, -1, -20, 20)
    // elevation so the top diamond is 0.55 as high as wide (as in the Figma figures)
    const e = Math.asin(0.55)
    camera.position.set(Math.cos(e) * Math.SQRT1_2 * 10, Math.sin(e) * 10, Math.cos(e) * Math.SQRT1_2 * 10)
    camera.lookAt(0, 0.75, 0)
    const heat = kind === 'titan' ? C.red : kind === 'dread' ? C.amber : C.accent
    const side = 2, thick = 0.08, gap = 0.26
    const geo = new THREE.ExtrudeGeometry(roundedSquare(side, side * (14.4 / 287)), { depth: thick, bevelEnabled: false, curveSegments: 6 })
    geo.rotateX(-Math.PI / 2)
    const edges = new THREE.EdgesGeometry(geo, 20)
    const plates: { cap: THREE.MeshBasicMaterial; edge: THREE.LineBasicMaterial; mesh: THREE.Mesh }[] = []
    for (let i = 0; i < 4; i++) {
      const cap = new THREE.MeshBasicMaterial({ color: C.hull, transparent: true, opacity: 1 - (3 - i) * 0.12 })
      const sideM = new THREE.MeshBasicMaterial({ color: C.hullDeep })
      const mesh = new THREE.Mesh(geo, [cap, sideM])
      mesh.position.y = i * gap
      const edge = new THREE.LineBasicMaterial({ color: 0x8a8f99, transparent: true, opacity: 0.25 + i * 0.12 })
      mesh.add(new THREE.LineSegments(edges, edge))
      scene.add(mesh)
      plates.push({ cap, edge, mesh })
    }
    const top = plates[3]
    const topY = 3 * gap + thick
    // the heat: a wide glow behind the stack
    const glow = glowDisc(1.85, heat, 0)
    glow.lookAt(camera.position)
    glow.position.set(0, 0.1, 0)
    glow.renderOrder = -1
    scene.add(glow)
    // lamp and pulse rings on the top plate
    const lamp = new THREE.Mesh(new THREE.CircleGeometry(0.06, 24), new THREE.MeshBasicMaterial({ color: heat }))
    lamp.rotation.x = -Math.PI / 2
    lamp.position.y = topY + 0.002
    const rings = [0, 1].map(() => {
      const m = new THREE.Mesh(new THREE.RingGeometry(0.96, 1, 48), new THREE.MeshBasicMaterial({ color: heat, transparent: true, opacity: 0 }))
      m.rotation.x = -Math.PI / 2
      m.position.y = topY + 0.003
      scene.add(m)
      return m
    })
    if (kind !== 'commander') scene.add(lamp)
    const starM = new THREE.Mesh(new THREE.ShapeGeometry(star(0.16, 0.07)), new THREE.MeshBasicMaterial({ color: C.accent, transparent: true }))
    starM.lookAt(camera.position)
    if (kind === 'commander') scene.add(starM)
    const hull = new THREE.Color(C.hull), hot = new THREE.Color(heat)
    return {
      scene,
      camera,
      resize(w, h) {
        const a = w / h, s = 1.62
        camera.left = -s * a; camera.right = s * a; camera.top = s; camera.bottom = -s
        camera.updateProjectionMatrix()
      },
      update(t) {
        if (kind === 'commander') {
          // the star hangs above the stack and floats: a slow bob and a slight sway
          starM.position.set(0, topY + 1.2 + Math.sin(t * 1.4) * 0.08, 0)
          starM.lookAt(camera.position)
          starM.rotateZ(Math.sin(t * 0.9) * 0.12)
          const p = 0.5 + 0.5 * Math.sin(t * 1.4)
          top.edge.color.set(C.accent); top.edge.opacity = 0.35 + 0.25 * p
          ;(glow.material as THREE.ShaderMaterial).uniforms.uAlpha.value = 0.08 + 0.06 * p
          return
        }
        // heat: titans pulse faster than dreadnoughts
        const f = kind === 'titan' ? 1.6 : 0.9
        const p = 0.5 + 0.5 * Math.sin(t * Math.PI * f)
        ;(glow.material as THREE.ShaderMaterial).uniforms.uAlpha.value = 0.22 + 0.2 * p
        top.cap.color.copy(hull).lerp(hot, 0.18 + 0.14 * p)
        top.edge.color.set(heat); top.edge.opacity = 1
        plates[2].edge.color.copy(new THREE.Color(0x8a8f99)).lerp(hot, 0.5 * p)
        rings.forEach((r, i) => {
          const c = ((t * f * 0.5 + i * 0.5) % 1)
          r.scale.setScalar(0.08 + c * 0.42)
          ;(r.material as THREE.MeshBasicMaterial).opacity = (1 - c) * 0.9
        })
      },
    }
  }
}
