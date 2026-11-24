// Hero background, as in Figma ("BG · dot grid (loop)"): a flat grid of round dots, 24 px apart, 5 px across,
// white at three opacities (0.035 / 0.075 and 0.16 at 6 px), under a radial fade (centre 50 % / 75 %, radii
// 67 % x 83 %, 25 % -> 100 % dark) and a bottom fade (55 % -> 100 %). The loop: the brighter dots drift to other
// cells with a slow cross-fade, so the grid lives without pulling the eye.
import * as THREE from 'three'
import type { View } from '../SceneHub'

const STEP = 24, AREA_H = 1300

export function dotGridView(): View {
  const scene = new THREE.Scene()
  const camera = new THREE.OrthographicCamera(0, 1440, 0, -AREA_H, -1, 1)
  const COLS = 120, ROWS = Math.ceil(AREA_H / STEP) + 1 // up to 2880 px wide
  const pos = new Float32Array(COLS * ROWS * 3)
  const cell = new Float32Array(COLS * ROWS * 2)
  let k = 0
  for (let r = 0; r < ROWS; r++)
    for (let c = 0; c < COLS; c++) {
      pos[k * 3] = c; pos[k * 3 + 1] = r; pos[k * 3 + 2] = 0
      cell[k * 2] = c; cell[k * 2 + 1] = r
      k++
    }
  const g = new THREE.BufferGeometry()
  g.setAttribute('position', new THREE.BufferAttribute(pos, 3))
  g.setAttribute('aCell', new THREE.BufferAttribute(cell, 2))
  const mat = new THREE.ShaderMaterial({
    transparent: true,
    depthWrite: false,
    uniforms: { uT: { value: 0 }, uPx: { value: 1 }, uSize: { value: new THREE.Vector2(1440, AREA_H) }, uX0: { value: 12 } },
    vertexShader: `uniform float uT; uniform float uPx; uniform vec2 uSize; uniform float uX0; attribute vec2 aCell;
      varying float vA; varying float vR;
      float h(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
      // the tone of a cell in one "era" of the loop: 80 % dim, 11.5 % mid, 8.5 % bright, as in the Figma grid
      float tone(vec2 c, float era){ float r = h(c + era * 17.13); return r < 0.085 ? 0.16 : (r < 0.20 ? 0.075 : 0.035); }
      void main(){
        vec2 px = vec2(uX0 + aCell.x * ${STEP}.0, 12.0 + aCell.y * ${STEP}.0);
        // each cell changes on its own clock, a slow cross-fade between two eras
        float t = uT / 9.0 + h(aCell) ;
        float era = floor(t), f = smoothstep(0.75, 1.0, fract(t));
        float a = mix(tone(aCell, era), tone(aCell, era + 1.0), f);
        vR = a > 0.12 ? 3.0 : 2.5;
        vec2 uv = px / uSize;
        float rad = clamp(length((uv - vec2(0.5, 0.75)) / vec2(0.667, 0.833)) , 0.0, 1.0);
        float shade = mix(0.25, 1.0, rad);
        float bottom = clamp((uv.y - 0.55) / 0.45, 0.0, 1.0);
        vA = a * (1.0 - shade) * (1.0 - bottom);
        gl_Position = projectionMatrix * modelViewMatrix * vec4(px.x, -px.y, 0.0, 1.0);
        gl_PointSize = uPx * vR * 2.0 + 1.0;
      }`,
    fragmentShader: `varying float vA; varying float vR;
      void main(){ float d = length(gl_PointCoord - 0.5) * 2.0; if (d > 1.0) discard;
        gl_FragColor = vec4(1.0, 1.0, 1.0, vA * (1.0 - smoothstep(0.8, 1.0, d))); }`,
  })
  scene.add(new THREE.Points(g, mat))
  return {
    scene,
    camera,
    resize(w, h) {
      camera.right = w; camera.bottom = -h
      camera.updateProjectionMatrix()
      mat.uniforms.uPx.value = Math.min(window.devicePixelRatio, 2)
      mat.uniforms.uSize.value.set(w, AREA_H)
      // keep the grid on the same 24 px lattice as the 1440 design, centred on the page
      mat.uniforms.uX0.value = (((12 + (w - 1440) / 2) % STEP) + STEP) % STEP
    },
    update(t) { mat.uniforms.uT.value = t },
  }
}
