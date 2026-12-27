import * as THREE from 'three';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';

/**
 * Generates a 1024x1024 procedural CanvasTexture atlas for the truck's flame paint job.
 * - Top half  (y: 0..512,   v: 0.5..1.0): Side flame sweep (hood side -> cab door)
 * - Bottom half (y: 512..1024, v: 0.0..0.5): Symmetrical hood top twin flames
 *
 * Uses an opaque canvas matching the truck body color so no alpha blending or
 * extra decal meshes (zero Z-fighting, zero overdraw) are needed.
 *
 * @param {'classic'|'blue'|'none'} style
 * @param {string} bodyHex
 * @returns {THREE.CanvasTexture}
 */
export function createFlameTexture(style = 'classic', bodyHex = '#c94b1d') {
  const size = 1024;
  const canvas = document.createElement('canvas');
  canvas.width = size;
  canvas.height = size;
  const ctx = canvas.getContext('2d');

  // Solid base paint color seamlessly matching plain body panels
  ctx.fillStyle = bodyHex;
  ctx.fillRect(0, 0, size, size);

  if (style !== 'none') {
    const palettes = {
      classic: {
        outline: '#5a0e00',
        outerStart: '#ff3b00',
        outerEnd: '#ff7b00',
        midStart: '#ff9d00',
        midEnd: '#ffdf2b',
        coreStart: '#fff8b0',
        coreEnd: '#ffea55',
      },
      blue: {
        outline: '#091f4d',
        outerStart: '#0048ff',
        outerEnd: '#00a6ff',
        midStart: '#00c3ff',
        midEnd: '#5cf2ff',
        coreStart: '#ffffff',
        coreEnd: '#b8f7ff',
      },
    };
    const pal = palettes[style] || palettes.classic;

    // ------------------------------------------------------------------
    // 1. TOP HALF (y: 0..512): SIDE FLAMES (Hood Front x=0 -> Door x=1024)
    // ------------------------------------------------------------------
    ctx.save();
    ctx.beginPath();
    ctx.rect(0, 0, size, 512);
    ctx.clip();

    const drawSideFlameShape = (scaleX = 1, insetY = 0, shiftX = 0) => {
      const sx = (x) => x * scaleX + shiftX;
      ctx.beginPath();
      ctx.moveTo(-20, 12 + insetY);
      ctx.lineTo(sx(180), 14 + insetY);

      // Tongue 1 (upper sweeping along hood top crease onto upper door)
      ctx.bezierCurveTo(sx(340), 18 + insetY, sx(520), 6 + insetY, sx(790), 58 + insetY * 0.5);
      ctx.bezierCurveTo(sx(640), 74, sx(520), 92, sx(420), 108);

      // Tongue 2 (long dominant middle flame licking deep onto cab door)
      ctx.bezierCurveTo(sx(580), 112, sx(770), 94, sx(950), 165);
      ctx.bezierCurveTo(sx(770), 185, sx(620), 210, sx(470), 226);

      // Tongue 3 (mid-lower sweeping S-curve)
      ctx.bezierCurveTo(sx(640), 232, sx(790), 238, sx(885), 298);
      ctx.bezierCurveTo(sx(715), 312, sx(565), 322, sx(410), 332);

      // Tongue 4 (lower licking above side step)
      ctx.bezierCurveTo(sx(560), 355, sx(675), 372, sx(765), 426);
      ctx.bezierCurveTo(sx(600), 432, sx(450), 425, sx(310), 438);

      // Lower-front base curve
      ctx.bezierCurveTo(sx(220), 462, sx(115), 488 - insetY, -20, 496 - insetY);
      ctx.closePath();
    };

    // Pass 1: Bold dark outline for strong readability against orange paint
    drawSideFlameShape(1.01, -4, 4);
    ctx.fillStyle = pal.outline;
    ctx.fill();

    // Pass 2: Outer flame layer
    const outerGrad = ctx.createLinearGradient(0, 256, 950, 256);
    outerGrad.addColorStop(0, pal.outerStart);
    outerGrad.addColorStop(1, pal.outerEnd);
    drawSideFlameShape(1.0, 0, 0);
    ctx.fillStyle = outerGrad;
    ctx.fill();

    // Pass 3: Bright golden/cyan mid-flame
    const midGrad = ctx.createLinearGradient(0, 256, 780, 256);
    midGrad.addColorStop(0, pal.midStart);
    midGrad.addColorStop(1, pal.midEnd);
    drawSideFlameShape(0.83, 18, -6);
    ctx.fillStyle = midGrad;
    ctx.fill();

    // Pass 4: Incandescent inner core
    const coreGrad = ctx.createLinearGradient(0, 256, 520, 256);
    coreGrad.addColorStop(0, pal.coreStart);
    coreGrad.addColorStop(1, pal.coreEnd);
    drawSideFlameShape(0.56, 44, -12);
    ctx.fillStyle = coreGrad;
    ctx.fill();

    // Stylized detached flame licks near rear door tips
    const licks = [
      [815, 76, 895, 62, 855, 92],
      [915, 224, 990, 212, 945, 244],
      [795, 365, 862, 355, 825, 386],
    ];
    for (const [x1, y1, x2, y2, x3, y3] of licks) {
      ctx.beginPath();
      ctx.moveTo(x1, y1);
      ctx.quadraticCurveTo(x2, y2, x2 + 12, y2 + 10);
      ctx.quadraticCurveTo(x3, y3, x1, y1);
      ctx.closePath();
      ctx.fillStyle = pal.outline;
      ctx.lineWidth = 6;
      ctx.strokeStyle = pal.outline;
      ctx.stroke();
      ctx.fillStyle = pal.midEnd;
      ctx.fill();
    }

    // Subtle crisp panel accent line at very top edge
    ctx.fillStyle = pal.outline;
    ctx.fillRect(0, 0, size, 6);
    ctx.restore();

    // ------------------------------------------------------------------
    // 2. BOTTOM HALF (y: 512..1024): SYMMETRICAL HOOD TOP TWIN FLAMES
    // ------------------------------------------------------------------
    ctx.save();
    ctx.beginPath();
    ctx.rect(0, 512, size, 512);
    ctx.clip();

    const drawHoodHalf = (mirrorY, scaleX, inset, shiftX) => {
      const cy = 768;
      const sy = (dy) => cy + (mirrorY ? -dy : dy);
      const sx = (x) => x * scaleX + shiftX;

      ctx.beginPath();
      ctx.moveTo(-20, sy(0));
      ctx.lineTo(sx(145), sy(0));

      // Inner center lick leading right up to the blower scoop
      ctx.bezierCurveTo(sx(240), sy(10), sx(320), sy(26), sx(410), sy(52 - inset * 0.2));
      ctx.bezierCurveTo(sx(315), sy(64), sx(250), sy(72), sx(210), sy(86));

      // Main flanking hood tongue sweeping alongside the blower scoop
      ctx.bezierCurveTo(sx(410), sy(90), sx(635), sy(102), sx(865), sy(154 - inset * 0.25));
      ctx.bezierCurveTo(sx(680), sy(172), sx(530), sy(178), sx(395), sy(188));

      // Outer hood edge tongue
      ctx.bezierCurveTo(sx(560), sy(204), sx(690), sy(216), sx(765), sy(242 - inset * 0.2));
      ctx.bezierCurveTo(sx(540), sy(248 - inset), sx(280), sy(246 - inset), -20, sy(248 - inset));
      ctx.closePath();
    };

    const hoodOuterGrad = ctx.createLinearGradient(0, 768, 880, 768);
    hoodOuterGrad.addColorStop(0, pal.outerStart);
    hoodOuterGrad.addColorStop(1, pal.outerEnd);

    const hoodMidGrad = ctx.createLinearGradient(0, 768, 700, 768);
    hoodMidGrad.addColorStop(0, pal.midStart);
    hoodMidGrad.addColorStop(1, pal.midEnd);

    const hoodCoreGrad = ctx.createLinearGradient(0, 768, 450, 768);
    hoodCoreGrad.addColorStop(0, pal.coreStart);
    hoodCoreGrad.addColorStop(1, pal.coreEnd);

    for (const mirror of [false, true]) {
      drawHoodHalf(mirror, 1.015, -4, 4);
      ctx.fillStyle = pal.outline;
      ctx.fill();

      drawHoodHalf(mirror, 1.0, 0, 0);
      ctx.fillStyle = hoodOuterGrad;
      ctx.fill();

      drawHoodHalf(mirror, 0.82, 16, -6);
      ctx.fillStyle = hoodMidGrad;
      ctx.fill();

      drawHoodHalf(mirror, 0.54, 34, -10);
      ctx.fillStyle = hoodCoreGrad;
      ctx.fill();
    }
    ctx.restore();
  }

  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  texture.anisotropy = 8;
  texture.needsUpdate = true;
  return texture;
}

/**
 * Normalizes a BufferGeometry for safe merging (non-indexed, normals, UVs).
 */
function prepareGeom(geom, matrix = null) {
  const g = geom.index ? geom.toNonIndexed() : geom.clone();
  if (matrix) g.applyMatrix4(matrix);
  if (g.attributes.color) g.deleteAttribute('color');
  if (!g.attributes.uv) {
    const count = g.attributes.position.count;
    g.setAttribute('uv', new THREE.BufferAttribute(new Float32Array(count * 2), 2));
  }
  g.computeVertexNormals();
  geom.dispose();
  return g;
}

/**
 * Helper to create a positioned BoxGeometry and push it into a material bucket.
 */
function addBox(bucket, w, h, d, x, y, z, rx = 0, ry = 0, rz = 0) {
  const g = new THREE.BoxGeometry(w, h, d);
  const m = new THREE.Matrix4();
  const q = new THREE.Quaternion().setFromEuler(new THREE.Euler(rx, ry, rz));
  m.compose(new THREE.Vector3(x, y, z), q, new THREE.Vector3(1, 1, 1));
  bucket.push(prepareGeom(g, m));
}

/**
 * Helper to create a positioned CylinderGeometry and push it into a bucket.
 */
function addCylinder(bucket, rt, rb, h, segs, x, y, z, rx = 0, ry = 0, rz = 0) {
  const g = new THREE.CylinderGeometry(rt, rb, h, segs, 1, false);
  const m = new THREE.Matrix4();
  const q = new THREE.Quaternion().setFromEuler(new THREE.Euler(rx, ry, rz));
  m.compose(new THREE.Vector3(x, y, z), q, new THREE.Vector3(1, 1, 1));
  bucket.push(prepareGeom(g, m));
}

/**
 * Helper to create a custom UV-mapped quad (two triangles) for flame-painted panels.
 * Vertices p0..p3 must be wound counter-clockwise when viewed from outside.
 */
function addUVQuad(bucket, p0, p1, p2, p3, uv0, uv1, uv2, uv3) {
  const positions = new Float32Array([
    ...p0, ...p1, ...p2,
    ...p0, ...p2, ...p3,
  ]);
  const uvs = new Float32Array([
    ...uv0, ...uv1, ...uv2,
    ...uv0, ...uv2, ...uv3,
  ]);
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(positions, 3));
  g.setAttribute('uv', new THREE.BufferAttribute(uvs, 2));
  g.computeVertexNormals();
  bucket.push(g);
}

/**
 * Builds an extruded 2D shape in the Z-Y plane (side profile), centered on X.
 */
function addSideProfile(bucket, points2D, widthX, centerX = 0) {
  const shape = new THREE.Shape();
  shape.moveTo(points2D[0][0], points2D[0][1]);
  for (let i = 1; i < points2D.length; i++) {
    shape.lineTo(points2D[i][0], points2D[i][1]);
  }
  shape.closePath();

  const extrude = new THREE.ExtrudeGeometry(shape, {
    depth: widthX,
    bevelEnabled: false,
    curveSegments: 1,
  });
  // ExtrudeGeometry extrudes along +Z with shape in X-Y.
  // Rotate +90deg around Y so shape X -> -Z, extrude Z -> +X.
  // Wait: simpler — map shape X = Z_world, shape Y = Y_world, then rotateY(-PI/2) maps X->+Z, Z->-X!
  // Let's do an explicit clean coordinate transform:
  // Original: (sx, sy, sz in [0..widthX]) -> World: (centerX + sz - widthX/2, sy, sx)
  const g = extrude.index ? extrude.toNonIndexed() : extrude;
  if (extrude.index) extrude.dispose();
  const pos = g.attributes.position;
  const uv = g.attributes.uv;
  for (let i = 0; i < pos.count; i++) {
    const sx = pos.getX(i);
    const sy = pos.getY(i);
    const sz = pos.getZ(i);
    pos.setXYZ(i, centerX + sz - widthX * 0.5, sy, sx);
  }
  // Flip triangle winding because (X,Y,Z)->(Z,Y,X) has determinant -1
  for (let i = 0; i < pos.count; i += 3) {
    const x1 = pos.getX(i + 1), y1 = pos.getY(i + 1), z1 = pos.getZ(i + 1);
    const x2 = pos.getX(i + 2), y2 = pos.getY(i + 2), z2 = pos.getZ(i + 2);
    pos.setXYZ(i + 1, x2, y2, z2);
    pos.setXYZ(i + 2, x1, y1, z1);
    if (uv) {
      const u1 = uv.getX(i + 1), v1 = uv.getY(i + 1);
      const u2 = uv.getX(i + 2), v2 = uv.getY(i + 2);
      uv.setXY(i + 1, u2, v2);
      uv.setXY(i + 2, u1, v1);
    }
  }
  if (!uv) {
    g.setAttribute('uv', new THREE.BufferAttribute(new Float32Array(pos.count * 2), 2));
  }
  g.computeVertexNormals();
  bucket.push(g);
}

/**
 * Builds a single low-poly stylized wheel geometry with baked vertex colors:
 * - Dark rubber tire (14 radial facets)
 * - Recessed cool-grey metallic dish rim
 * - Light warm-grey octagonal center hubcap
 * Oriented with axle along X so it can be instanced for all 6 wheels (1 draw call!).
 */
function createOptimizedWheelGeometry() {
  const segs = 14;
  const parts = [];

  const colorize = (geom, hex) => {
    const g = geom.index ? geom.toNonIndexed() : geom.clone();
    const count = g.attributes.position.count;
    const c = new THREE.Color(hex);
    const colors = new Float32Array(count * 3);
    for (let i = 0; i < count; i++) {
      colors[i * 3] = c.r;
      colors[i * 3 + 1] = c.g;
      colors[i * 3 + 2] = c.b;
    }
    g.setAttribute('color', new THREE.BufferAttribute(colors, 3));
    if (!g.attributes.uv) {
      g.setAttribute('uv', new THREE.BufferAttribute(new Float32Array(count * 2), 2));
    }
    g.computeVertexNormals();
    geom.dispose();
    return g;
  };

  // 1. Tire rubber carcass (LatheGeometry around Y, then rotated to X axle)
  // Radius = 0.64, Width = 0.44 (y in [-0.22..+0.22] before rotation -> x in [-0.22..+0.22])
  // Outer face is +Y before rotation (becomes +X after rotateZ(-PI/2)).
  const tirePts = [
    new THREE.Vector2(0.36, -0.21),
    new THREE.Vector2(0.56, -0.22),
    new THREE.Vector2(0.64, -0.17),
    new THREE.Vector2(0.64,  0.17),
    new THREE.Vector2(0.56,  0.22),
    new THREE.Vector2(0.41,  0.20),
    new THREE.Vector2(0.38,  0.15),
  ];
  const tireLathe = new THREE.LatheGeometry(tirePts, segs);
  tireLathe.rotateZ(-Math.PI / 2);
  parts.push(colorize(tireLathe, 0x222326));

  // Inner tire backing plate (closes the backside cleanly)
  const backDisc = new THREE.CylinderGeometry(0.40, 0.40, 0.05, segs);
  backDisc.rotateZ(Math.PI / 2);
  backDisc.translate(-0.18, 0, 0);
  parts.push(colorize(backDisc, 0x1c1d20));

  // 2. Outer metallic rim flange (light cool grey)
  const rimOuterPts = [
    new THREE.Vector2(0.39, 0.15),
    new THREE.Vector2(0.38, 0.195),
    new THREE.Vector2(0.30, 0.195),
    new THREE.Vector2(0.28, 0.16),
  ];
  const rimOuter = new THREE.LatheGeometry(rimOuterPts, segs);
  rimOuter.rotateZ(-Math.PI / 2);
  parts.push(colorize(rimOuter, 0x787e85));

  // 3. Recessed darker inner rim dish (gives crisp stylized depth)
  const rimDishPts = [
    new THREE.Vector2(0.28, 0.16),
    new THREE.Vector2(0.22, 0.075),
    new THREE.Vector2(0.01, 0.075),
  ];
  const rimDish = new THREE.LatheGeometry(rimDishPts, segs);
  rimDish.rotateZ(-Math.PI / 2);
  parts.push(colorize(rimDish, 0x3b3f45));

  // 4. Raised octagonal light-grey center hubcap
  const hubCap = new THREE.CylinderGeometry(0.14, 0.165, 0.115, 8);
  hubCap.rotateZ(-Math.PI / 2);
  hubCap.translate(0.135, 0, 0);
  parts.push(colorize(hubCap, 0xc4bcb3));

  const merged = mergeGeometries(parts, false);
  parts.forEach((p) => p.dispose());
  merged.computeVertexNormals();
  return merged;
}

/**
 * Builds the optimized low-poly semi-truck model inspired by the reference image,
 * complete with procedural flame artwork, merged static geometry by material,
 * and a single InstancedMesh for all 6 wheels.
 *
 * Facing: +Z forward, +Y up, +X left. Ground plane at y = 0.
 *
 * @param {object} [options]
 * @param {'classic'|'blue'|'none'} [options.flameStyle='classic']
 * @param {string} [options.bodyColor='#c94b1d']
 * @param {boolean} [options.castShadow=true]
 * @param {boolean} [options.receiveShadow=true]
 * @returns {THREE.Group}
 */
export function createTruckModel(options = {}) {
  const {
    flameStyle = 'classic',
    bodyColor = '#c94b1d',
    castShadow = true,
    receiveShadow = true,
  } = options;

  const root = new THREE.Group();
  root.name = 'FlameSemiTruck';

  // Material geometry buckets (each bucket becomes 1 single draw call!)
  const buckets = {
    bodyPlain: [],
    bodyFlames: [],
    metalDark: [],
    metalGrey: [],
    chrome: [],
    glass: [],
    lights: [],
  };

  // =========================================================================
  // 1. FRONT BUMPER (Dark Charcoal)
  // =========================================================================
  // Full-width heavy front bumper + side wraps
  addBox(buckets.metalDark, 2.46, 0.62, 0.42, 0, 0.66, 3.36);
  // Side wrap extensions back to front wheel arches
  addBox(buckets.metalDark, 0.22, 0.58, 0.44,  1.12, 0.65, 2.98);
  addBox(buckets.metalDark, 0.22, 0.58, 0.44, -1.12, 0.65, 2.98);
  // Subtle under-bumper chin valance
  addBox(buckets.metalDark, 1.80, 0.14, 0.30, 0, 0.36, 3.22);

  // =========================================================================
  // 2. FRONT GRILLE ASSEMBLY (Metallic Grey Frame + 4x7 Grid Louvers)
  // =========================================================================
  const gW = 1.46;
  const gH = 1.18;
  const gY = 1.50;
  const gZ = 3.40;
  const frameT = 0.10;
  const frameD = 0.22;

  // Outer frame (top, bottom, left, right)
  addBox(buckets.metalGrey, gW, frameT, frameD, 0, gY + gH / 2 - frameT / 2, gZ);
  addBox(buckets.metalGrey, gW, frameT, frameD, 0, gY - gH / 2 + frameT / 2, gZ);
  addBox(buckets.metalGrey, frameT, gH - frameT * 2, frameD,  gW / 2 - frameT / 2, gY, gZ);
  addBox(buckets.metalGrey, frameT, gH - frameT * 2, frameD, -gW / 2 + frameT / 2, gY, gZ);

  // Dark recessed backing inside grille
  addBox(buckets.metalDark, gW - frameT * 1.6, gH - frameT * 1.6, 0.08, 0, gY, gZ - 0.05);

  // 3 Vertical inner slats -> 4 columns
  const innerW = gW - frameT * 2;
  const innerH = gH - frameT * 2;
  for (let i = 1; i <= 3; i++) {
    const sx = -innerW / 2 + (innerW * i) / 4;
    addBox(buckets.metalGrey, 0.065, innerH, 0.11, sx, gY, gZ + 0.02);
  }
  // 6 Horizontal inner slats -> 7 rows
  for (let j = 1; j <= 6; j++) {
    const sy = gY - innerH / 2 + (innerH * j) / 7;
    addBox(buckets.metalGrey, innerW, 0.052, 0.10, 0, sy, gZ + 0.01);
  }

  // =========================================================================
  // 3. LONG HOOD + CAB LOWER SIDES (Flame-Painted UV Panels + Plain Core)
  // =========================================================================
  const hoodX = 0.82;      // half-width (total 1.64)
  const hoodZFront = 3.34;
  const hoodZBack = 0.96;
  const hoodYBot = 0.96;
  const hoodYTop = 2.08;

  const cabX = 0.86;       // slightly wider than hood (total 1.72)
  const cabZBack = -0.68;
  const totalSideLen = hoodZFront - cabZBack; // 4.02
  const uSeam = (hoodZFront - hoodZBack) / totalSideLen; // ~0.592

  // Plain front & underside hood closure (behind grille & under engine bay)
  addBox(buckets.bodyPlain, hoodX * 2 - 0.02, hoodYTop - hoodYBot - 0.02, 0.20, 0, (hoodYTop + hoodYBot) / 2, hoodZFront - 0.11);
  addBox(buckets.metalDark, hoodX * 1.7, 0.14, hoodZFront - hoodZBack, 0, hoodYBot - 0.04, (hoodZFront + hoodZBack) / 2);

  // Hood Left Side (+X) - flame textured (u: 0 -> uSeam, v: 0.5 -> 1.0)
  addUVQuad(
    buckets.bodyFlames,
    [hoodX, hoodYBot, hoodZFront],
    [hoodX, hoodYBot, hoodZBack],
    [hoodX, hoodYTop, hoodZBack],
    [hoodX, hoodYTop, hoodZFront],
    [0.0, 0.5], [uSeam, 0.5], [uSeam, 1.0], [0.0, 1.0]
  );

  // Hood Right Side (-X) - flame textured (outward normal -X)
  addUVQuad(
    buckets.bodyFlames,
    [-hoodX, hoodYBot, hoodZFront],
    [-hoodX, hoodYTop, hoodZFront],
    [-hoodX, hoodYTop, hoodZBack],
    [-hoodX, hoodYBot, hoodZBack],
    [0.0, 0.5], [0.0, 1.0], [uSeam, 1.0], [uSeam, 0.5]
  );

  // Hood Top (+Y) - symmetrical twin flame atlas (v: 0.0 -> 0.5)
  addUVQuad(
    buckets.bodyFlames,
    [-hoodX, hoodYTop, hoodZFront],
    [ hoodX, hoodYTop, hoodZFront],
    [ hoodX, hoodYTop, hoodZBack],
    [-hoodX, hoodYTop, hoodZBack],
    [0.0, 0.0], [0.0, 0.5], [1.0, 0.5], [1.0, 0.0]
  );

  // Subtle hood-to-cab cowl step strips (plain orange)
  addBox(buckets.bodyPlain, cabX * 2, hoodYTop - hoodYBot, 0.08, 0, (hoodYTop + hoodYBot) / 2, hoodZBack - 0.02);

  // Lower Cab Doors Left (+X) & Right (-X) - seamless flame continuation (u: uSeam -> 1.0)
  addUVQuad(
    buckets.bodyFlames,
    [cabX, hoodYBot, hoodZBack],
    [cabX, hoodYBot, cabZBack],
    [cabX, hoodYTop, cabZBack],
    [cabX, hoodYTop, hoodZBack],
    [uSeam, 0.5], [1.0, 0.5], [1.0, 1.0], [uSeam, 1.0]
  );
  addUVQuad(
    buckets.bodyFlames,
    [-cabX, hoodYBot, hoodZBack],
    [-cabX, hoodYTop, hoodZBack],
    [-cabX, hoodYTop, cabZBack],
    [-cabX, hoodYBot, cabZBack],
    [uSeam, 0.5], [uSeam, 1.0], [1.0, 1.0], [1.0, 0.5]
  );

  // Lower cab floor, back wall, and lower rocker skirt (plain orange)
  addBox(buckets.bodyPlain, cabX * 2 - 0.02, 0.16, hoodZBack - cabZBack, 0, hoodYBot - 0.06, (hoodZBack + cabZBack) / 2);
  addBox(buckets.bodyPlain, cabX * 2, hoodYTop - hoodYBot + 0.12, 0.12, 0, (hoodYTop + hoodYBot) / 2 - 0.04, cabZBack + 0.06);

  // Door handles (small horizontal dark grey bars on both doors)
  addBox(buckets.metalDark, 0.05, 0.055, 0.16,  cabX + 0.02, 1.56, 0.06);
  addBox(buckets.metalDark, 0.05, 0.055, 0.16, -cabX - 0.02, 1.56, 0.06);

  // =========================================================================
  // 4. HOOD SUPERCHARGER / AIR INTAKE SCOOP (3 Circular Holes)
  // =========================================================================
  // Tapered orange scoop housing on top of the hood
  addSideProfile(
    buckets.bodyPlain,
    [
      [2.38, 2.08],
      [2.38, 2.34],
      [1.92, 2.34],
      [1.36, 2.08],
    ],
    0.64,
    0
  );
  // Dark recessed intake faceplate on the front of the scoop
  addBox(buckets.metalDark, 0.54, 0.18, 0.04, 0, 2.21, 2.385);
  // 3 circular intake rings/barrels
  for (const ix of [-0.17, 0, 0.17]) {
    addCylinder(buckets.metalGrey, 0.064, 0.064, 0.05, 10, ix, 2.21, 2.39, Math.PI / 2, 0, 0);
    addCylinder(buckets.metalDark, 0.045, 0.045, 0.055, 10, ix, 2.21, 2.395, Math.PI / 2, 0, 0);
  }

  // =========================================================================
  // 5. FRONT FENDERS, HEADLIGHTS & FENDER MARKER LIGHTS
  // =========================================================================
  // Angular trapezoidal wheel arch fender matching the reference silhouette
  const fenderProfile = [
    [3.42, 0.96],
    [3.42, 1.12],
    [2.82, 1.16],
    [2.42, 1.52],
    [1.64, 1.52],
    [1.18, 1.18],
    [1.18, 0.96],
    [1.32, 0.96],
    [1.62, 1.36],
    [2.44, 1.36],
    [2.78, 0.96],
  ];
  for (const side of [-1, 1]) {
    const fx = side * 1.02;
    addSideProfile(buckets.bodyPlain, fenderProfile, 0.44, fx);

    // Dark inner wheel-well splash shield inboard of the front tire (zero tire clipping)
    addBox(buckets.metalDark, 0.22, 0.56, 1.44, side * 0.68, 1.06, 2.04);

    // Front dual-style yellow-amber headlight block on front of fender
    addBox(buckets.lights, 0.34, 0.21, 0.20, side * 1.03, 1.18, 3.30);
    // Crisp dark divider & bezel around headlight
    addBox(buckets.metalDark, 0.03, 0.22, 0.215, side * 1.03, 1.18, 3.30);
    addBox(buckets.metalDark, 0.36, 0.03, 0.21, side * 1.03, 1.07, 3.30);

    // Fender top marker / mirror block on short dark stalk
    addBox(buckets.metalDark, 0.06, 0.14, 0.06, side * 0.91, 1.54, 2.40);
    addBox(buckets.lights, 0.13, 0.20, 0.13, side * 0.91, 1.69, 2.40);
  }

  // =========================================================================
  // 6. UPPER CAB, RAKED WINDSHIELD, SIDE WINDOWS, VISOR & ROOF FAIRING
  // =========================================================================
  // Raked cab greenhouse side pillars + roof crown
  // Windshield rakes from (z=0.96, y=2.08) up to (z=0.62, y=2.98)
  const cabTopYFront = 2.98;
  const cabTopYBack = 3.20;
  const cabZRoofFront = 0.62;

  // Solid recessed interior dark cab block (prevents seeing through windows to empty space)
  addSideProfile(
    buckets.metalDark,
    [
      [0.86, 2.08],
      [0.56, 2.92],
      [-0.60, 2.96],
      [-0.60, 2.08],
    ],
    cabX * 2 - 0.14,
    0
  );

  // Rear solid sleeper/cab back & upper roof section
  addSideProfile(
    buckets.bodyPlain,
    [
      [-0.22, 2.08],
      [-0.22, 3.16],
      [-0.70, 3.20],
      [-0.78, 3.20],
      [-0.72, 3.06],
      [-0.72, 2.08],
    ],
    cabX * 2,
    0
  );

  // Roof cap spanning from windshield top back to the aero crown lip
  addSideProfile(
    buckets.bodyPlain,
    [
      [cabZRoofFront + 0.04, cabTopYFront - 0.06],
      [cabZRoofFront + 0.02, cabTopYFront + 0.04],
      [-0.36, 3.18],
      [-0.82, 3.22],
      [-0.72, 3.08],
      [-0.20, 3.04],
      [cabZRoofFront, cabTopYFront - 0.06],
    ],
    cabX * 2 + 0.02,
    0
  );

  // Left & Right A-pillars (raked along windshield edge) & B-pillars
  const aPillarProfile = [
    [0.97, 2.08],
    [0.64, 2.98],
    [0.51, 2.98],
    [0.84, 2.08],
  ];
  const bPillarProfile = [
    [-0.14, 2.08],
    [-0.14, 3.06],
    [-0.26, 3.06],
    [-0.26, 2.08],
  ];
  for (const side of [-1, 1]) {
    addSideProfile(buckets.bodyPlain, aPillarProfile, 0.11, side * (cabX - 0.055));
    addSideProfile(buckets.bodyPlain, bPillarProfile, 0.11, side * (cabX - 0.055));
  }

  // Windshield glass (angled pane matching A-pillar rake)
  const wsDx = 0.96 - 0.62;
  const wsDy = 2.98 - 2.08;
  const wsLen = Math.hypot(wsDx, wsDy);
  const wsAngle = Math.atan2(wsDx, wsDy); // tilt backward from vertical
  addBox(
    buckets.glass,
    cabX * 2 - 0.18,
    wsLen - 0.06,
    0.06,
    0,
    (2.08 + 2.98) / 2,
    (0.96 + 0.62) / 2 - 0.02,
    -wsAngle,
    0,
    0
  );

  // Side window glass panes (trapezoids tucked cleanly between A and B pillars)
  const sideWinProfile = [
    [0.82, 2.12],
    [0.52, 2.92],
    [-0.15, 2.95],
    [-0.15, 2.12],
  ];
  for (const side of [-1, 1]) {
    addSideProfile(buckets.glass, sideWinProfile, 0.05, side * (cabX - 0.04));
  }

  // Sun Visor (cool grey angled brow above windshield)
  addSideProfile(
    buckets.metalGrey,
    [
      [0.92, 2.92],
      [0.94, 3.02],
      [0.62, 3.06],
      [0.60, 2.94],
    ],
    cabX * 2 + 0.04,
    0
  );

  // 5 Roof Clearance Marker Lights along the top edge of the visor
  for (let i = -2; i <= 2; i++) {
    addBox(buckets.lights, 0.095, 0.08, 0.09, i * 0.31, 3.08, 0.80);
  }

  // =========================================================================
  // 7. DUAL VERTICAL EXHAUST STACKS (With Muffler Shields & Slash-Cut Tips)
  // =========================================================================
  for (const side of [-1, 1]) {
    const sx = side * 0.98;
    const sz = -0.58;

    // Main tall chrome stack pipe with authentic diagonal slash-cut top
    const pipeGeom = new THREE.CylinderGeometry(0.075, 0.075, 3.16, 10, 1, false);
    const pPos = pipeGeom.attributes.position;
    for (let i = 0; i < pPos.count; i++) {
      const py = pPos.getY(i);
      if (py > 1.5) {
        const px = pPos.getX(i);
        // Higher on the inner side, beveled downward outward/backward
        pPos.setY(i, py - px * side * 0.95);
      }
    }
    const pipeMat = new THREE.Matrix4().makeTranslation(sx, 2.64, sz);
    buckets.chrome.push(prepareGeom(pipeGeom, pipeMat));

    // Lower elbow bend connecting pipe inward to chassis under cab
    addCylinder(buckets.chrome, 0.072, 0.072, 0.32, 8, side * 0.84, 1.06, sz, 0, 0, Math.PI / 2);
    addBox(buckets.chrome, 0.14, 0.14, 0.14, sx, 1.07, sz);

    // Thicker dark-grey muffler / heat shield guard alongside cab
    addBox(buckets.metalGrey, 0.22, 1.18, 0.22, sx, 2.08, sz);
    // Top/bottom bevel caps on heat shield
    addBox(buckets.metalDark, 0.20, 0.06, 0.20, sx, 2.68, sz);
    addBox(buckets.metalDark, 0.20, 0.06, 0.20, sx, 1.48, sz);
  }

  // =========================================================================
  // 8. SIDE STEPS & FUEL TANKS (Both Sides)
  // =========================================================================
  for (const side of [-1, 1]) {
    // Two-tier side step under cab door
    addBox(buckets.metalGrey, 0.16, 0.12, 0.88, side * 0.90, 0.86, 0.42); // upper rail
    addBox(buckets.metalGrey, 0.26, 0.08, 0.82, side * 0.96, 0.56, 0.42); // lower tread plate
    // Vertical step end brackets
    addBox(buckets.metalDark, 0.16, 0.34, 0.06, side * 0.90, 0.71, 0.82);
    addBox(buckets.metalDark, 0.16, 0.34, 0.06, side * 0.90, 0.71, 0.02);

    // Boxy grey fuel tank behind side step
    addBox(buckets.metalGrey, 0.44, 0.48, 0.84, side * 0.92, 0.76, -0.48);
    // Straps on fuel tank
    addBox(buckets.metalDark, 0.46, 0.50, 0.05, side * 0.92, 0.76, -0.22);
    addBox(buckets.metalDark, 0.46, 0.50, 0.05, side * 0.92, 0.76, -0.74);
    // Small metallic fuel cap
    addCylinder(buckets.chrome, 0.06, 0.06, 0.06, 8, side * 1.02, 1.02, -0.72);
  }

  // =========================================================================
  // 9. REAR CHASSIS, FIFTH-WHEEL DECK & TAIL DETAILS
  // =========================================================================
  // Main structural frame rails running full length under cab & rear deck
  addBox(buckets.metalDark, 0.22, 0.34, 6.20,  0.48, 0.82, -0.45);
  addBox(buckets.metalDark, 0.22, 0.34, 6.20, -0.48, 0.82, -0.45);

  // Rear tandem axles
  addCylinder(buckets.metalDark, 0.10, 0.10, 1.95, 8, 0, 0.56, -1.66, 0, 0, Math.PI / 2);
  addCylinder(buckets.metalDark, 0.10, 0.10, 1.95, 8, 0, 0.56, -2.86, 0, 0, Math.PI / 2);
  // Front steer axle
  addCylinder(buckets.metalDark, 0.09, 0.09, 2.02, 8, 0, 0.64, 2.05, 0, 0, Math.PI / 2);

  // Flat medium-grey rear deck over tandem axles (matches reference clean slab)
  addBox(buckets.metalGrey, 2.16, 0.20, 2.86, 0, 1.28, -2.14);
  // Subtle dark side skirt under rear deck between cab & rear wheels (clears inner tire faces)
  addBox(buckets.metalDark, 1.42, 0.24, 2.74, 0, 1.08, -2.14);

  // Stylized low-poly fifth-wheel hitch plate on top of rear deck
  addCylinder(buckets.metalDark, 0.46, 0.50, 0.09, 10, 0, 1.42, -2.26);
  addBox(buckets.metalGrey, 0.16, 0.08, 0.42, 0, 1.43, -2.48);

  // Rear bumper bar & tail lights (keeps back view clean & detailed)
  addBox(buckets.metalDark, 2.12, 0.20, 0.14, 0, 1.08, -3.56);
  addBox(buckets.lights, 0.26, 0.12, 0.06,  0.76, 1.08, -3.63);
  addBox(buckets.lights, 0.26, 0.12, 0.06, -0.76, 1.08, -3.63);

  // =========================================================================
  // 10. CREATE SHARED MATERIALS & MERGE STATIC GEOMETRIES (7 DRAW CALLS!)
  // =========================================================================
  let flameTexture = createFlameTexture(flameStyle, bodyColor);

  const materials = {
    bodyPlain: new THREE.MeshStandardMaterial({
      color: new THREE.Color(bodyColor),
      roughness: 0.56,
      metalness: 0.06,
      flatShading: true,
    }),
    bodyFlames: new THREE.MeshStandardMaterial({
      map: flameTexture,
      roughness: 0.52,
      metalness: 0.08,
      flatShading: true,
    }),
    metalDark: new THREE.MeshStandardMaterial({
      color: 0x3c3a37,
      roughness: 0.78,
      metalness: 0.18,
      flatShading: true,
    }),
    metalGrey: new THREE.MeshStandardMaterial({
      color: 0x767470,
      roughness: 0.55,
      metalness: 0.28,
      flatShading: true,
    }),
    chrome: new THREE.MeshStandardMaterial({
      color: 0xaab0b6,
      roughness: 0.30,
      metalness: 0.68,
      flatShading: true,
    }),
    glass: new THREE.MeshStandardMaterial({
      color: 0x7790a4,
      roughness: 0.16,
      metalness: 0.42,
      flatShading: false,
    }),
    lights: new THREE.MeshStandardMaterial({
      color: 0xd4c66a,
      emissive: 0x6b5c14,
      emissiveIntensity: 0.45,
      roughness: 0.35,
      metalness: 0.1,
      flatShading: true,
    }),
    wheels: new THREE.MeshStandardMaterial({
      vertexColors: true,
      roughness: 0.72,
      metalness: 0.14,
      flatShading: true,
    }),
  };

  const mergedMeshes = [];
  for (const [key, list] of Object.entries(buckets)) {
    if (list.length === 0) continue;
    const mergedGeom = mergeGeometries(list, false);
    list.forEach((g) => g.dispose());
    const mesh = new THREE.Mesh(mergedGeom, materials[key]);
    mesh.name = `truck_${key}`;
    mesh.castShadow = castShadow;
    mesh.receiveShadow = receiveShadow;
    root.add(mesh);
    mergedMeshes.push(mesh);
  }

  // =========================================================================
  // 11. INSTANCED WHEELS (ALL 6 WHEELS IN 1 SINGLE DRAW CALL!)
  // =========================================================================
  const wheelGeom = createOptimizedWheelGeometry();
  const wheelSpecs = [
    // Front steer axle (larger prominent wheels, radius 0.64)
    { pos: [ 1.06, 0.64,  2.05], side:  1, scale: [1.0,  1.0,  1.0],  isFront: true },
    { pos: [-1.06, 0.64,  2.05], side: -1, scale: [1.0,  1.0,  1.0],  isFront: true },
    // Rear tandem axle 1 (slightly more compact, radius ~0.56)
    { pos: [ 1.00, 0.56, -1.66], side:  1, scale: [1.04, 0.875, 0.875], isFront: false },
    { pos: [-1.00, 0.56, -1.66], side: -1, scale: [1.04, 0.875, 0.875], isFront: false },
    // Rear tandem axle 2
    { pos: [ 1.00, 0.56, -2.86], side:  1, scale: [1.04, 0.875, 0.875], isFront: false },
    { pos: [-1.00, 0.56, -2.86], side: -1, scale: [1.04, 0.875, 0.875], isFront: false },
  ];

  const wheelsMesh = new THREE.InstancedMesh(wheelGeom, materials.wheels, wheelSpecs.length);
  wheelsMesh.name = 'truck_wheels_instanced';
  wheelsMesh.castShadow = castShadow;
  wheelsMesh.receiveShadow = receiveShadow;

  // Pre-allocated scratch objects for zero-GC animation updates
  const _dummyPos = new THREE.Vector3();
  const _dummyQuat = new THREE.Quaternion();
  const _dummyScale = new THREE.Vector3();
  const _dummyMat = new THREE.Matrix4();
  const _steerQuat = new THREE.Quaternion();
  const _flipQuat = new THREE.Quaternion();
  const _spinQuat = new THREE.Quaternion();
  const _axisX = new THREE.Vector3(1, 0, 0);
  const _axisY = new THREE.Vector3(0, 1, 0);

  const updateWheels = (spinAngle = 0, steerAngle = 0) => {
    for (let i = 0; i < wheelSpecs.length; i++) {
      const w = wheelSpecs[i];
      _dummyPos.set(w.pos[0], w.pos[1], w.pos[2]);
      _dummyScale.set(w.scale[0], w.scale[1], w.scale[2]);

      // Base flip: outer hub faces +X for left side (+1), -X (180deg Y) for right side (-1)
      const baseYaw = w.side === 1 ? 0 : Math.PI;
      const steer = w.isFront ? steerAngle : 0;
      _steerQuat.setFromAxisAngle(_axisY, steer);
      _flipQuat.setFromAxisAngle(_axisY, baseYaw);

      // Spin forward (+Z travel rotates around +X; compensate for 180deg flip on right side)
      const localSpin = w.side === 1 ? spinAngle : -spinAngle;
      _spinQuat.setFromAxisAngle(_axisX, localSpin);

      _dummyQuat.copy(_steerQuat).multiply(_flipQuat).multiply(_spinQuat);
      _dummyMat.compose(_dummyPos, _dummyQuat, _dummyScale);
      wheelsMesh.setMatrixAt(i, _dummyMat);
    }
    wheelsMesh.instanceMatrix.needsUpdate = true;
  };

  updateWheels(0, 0);
  root.add(wheelsMesh);

  // =========================================================================
  // 12. PUBLIC HELPERS ON userData (Flame Switch, Stats, Dispose)
  // =========================================================================
  const setFlameStyle = (newStyle) => {
    const nextTex = createFlameTexture(newStyle, bodyColor);
    materials.bodyFlames.map = nextTex;
    materials.bodyFlames.needsUpdate = true;
    flameTexture.dispose();
    flameTexture = nextTex;
  };

  const setWireframe = (enabled) => {
    Object.values(materials).forEach((m) => {
      m.wireframe = enabled;
    });
  };

  const getStats = () => {
    let triangles = 0;
    let vertices = 0;
    let drawCalls = 0;

    for (const m of mergedMeshes) {
      const posCount = m.geometry.attributes.position.count;
      const triCount = m.geometry.index ? m.geometry.index.count / 3 : posCount / 3;
      triangles += triCount;
      vertices += posCount;
      drawCalls += 1;
    }

    const wPos = wheelGeom.attributes.position.count;
    const wTri = wheelGeom.index ? wheelGeom.index.count / 3 : wPos / 3;
    triangles += wTri * wheelSpecs.length;
    vertices += wPos; // Shared GPU vertex buffer!
    drawCalls += 1;   // Single InstancedMesh draw call!

    return {
      drawCalls,
      triangles: Math.round(triangles),
      uniqueVertices: vertices,
      wheelInstances: wheelSpecs.length,
    };
  };

  const dispose = () => {
    mergedMeshes.forEach((m) => m.geometry.dispose());
    wheelGeom.dispose();
    flameTexture.dispose();
    Object.values(materials).forEach((m) => m.dispose());
  };

  root.userData = {
    updateWheels,
    setFlameStyle,
    setWireframe,
    getStats,
    dispose,
  };

  return root;
}
