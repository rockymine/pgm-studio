/**
 * Unified primitive-shape model — the one vocabulary for rectangle / ellipse / polygon / polyline,
 * used by the sketch tool. (The world canvas hit-tests and renders regions via AABB + `polygon_2d`,
 * not this shape model.) Pure math, NO DOM.
 *
 * A *shape* is `{ type, …params }`: rectangle `{min_x,min_z,max_x,max_z}`, ellipse
 * `{center_x,center_z,radius,radius_z?,turn?}` (one radius is a circle), polygon `{vertices:[[x,z],…], controls?}`, path
 * `{vertices:[[x,z],…], radius, stroke_edge?, stroke_seed?, stroke_ends?}`. Region/sketch metadata (category/color,
 * operation/override) lives on top — not in the geometry.
 *
 * A solid (box, cylinder, sphere) stands in the block grid and is drawn as the footprint of the kind it reads —
 * a box a rectangle's bounds, a cylinder and a sphere an ellipse — with `turn` swinging a rectangle's footprint about its middle. Every function below that
 * switches on a shape's kind switches on {@link footprintOf}, so a solid moves, scales and hit-tests as the
 * footprint it is drawn as.
 *
 * A path is the one shape stored as something other than its own outline: its `vertices` are an **open**
 * centerline and `radius` its half-width, and the band those imply is derived (`path.js`) wherever a ring
 * is wanted. That is what keeps a polyline editable as the line it was drawn as while every consumer below
 * still sees a ring.
 *
 * Bézier model (lock-step with render/svg.js `ringToPath` and the C# rasterizer): `controls` is a
 * dict keyed by the *stringified vertex index* (`"0"`,`"1"`,…), each `{ in?:[x,z], out?:[x,z] }`;
 * for edge i→j the cubic is `(p_i, controls[i].out, controls[j].in, p_j)`, a missing handle falling
 * back to its endpoint.
 */

import { pointInRing } from "./polygon.js";
import { splitPiece } from "./decompose-cut.js";
import { strokeRing } from "./stroke.js";
import { ellipseRing, radians } from "./turn.js";

// Parity constants — must match the C# rasterizer / export (docs/tools/sketch.md, the rasterizer table).
export const ELLIPSE_POINTS = 64;   // vertices approximating an ellipse
export const BEZIER_SAMPLES = 16;   // points sampled per curved edge (endpoint excluded)

/** The kind each solid is drawn as. Mirrors `PgmStudio.Vocabulary.ShapeKinds.Footprint`. */
export const SOLID_FOOTPRINTS = {
  box: "rectangle", cylinder: "ellipse", sphere: "ellipse",
};

/** Whether the shape stands in the block grid. */
export const isSolid = (shape) => Object.hasOwn(SOLID_FOOTPRINTS, shape?.type);

/** The kind of outline a shape is drawn with: a solid's footprint, or the shape's own kind. */
export const footprintOf = (shape) => (isSolid(shape) ? SOLID_FOOTPRINTS[shape.type] : shape?.type);

/** The plain kind a solid's footprint is, and the solids a footprint can be read as. */
export const SOLIDS_OF = {
  rectangle: ["box", "cylinder", "sphere"],
  ellipse: ["box", "cylinder", "sphere"],
};

/** The solid fields a shape drops when it stops being one. */
const SOLID_FIELDS = ["turn", "tilt", "sunk"];

/**
 * The shape read as the solid `kind`, or as the plain footprint it stands on when `kind` is empty. A rectangle
 * and an ellipse convert into each other (a circle's radius is half the shorter side), so a box drawn with the
 * rectangle tool can become a sphere in place. Anything else, and a kind the
 * footprint cannot be, is returned as it came. Pure — id, operation, heights and paint ride through.
 */
export function asSolid(shape, kind) {
  const from = footprintOf(shape);
  if (kind && !(SOLIDS_OF[from] ?? []).includes(kind)) return shape;
  if (!kind && !isSolid(shape)) return shape;
  const to = kind ? SOLID_FOOTPRINTS[kind] : from;
  const next = { ...shape, type: kind || from };
  if (from === "rectangle" && to === "ellipse") {
    const radius = Math.max(1, Math.round(Math.min(shape.max_x - shape.min_x, shape.max_z - shape.min_z) / 2));
    next.center_x = (shape.min_x + shape.max_x) / 2;
    next.center_z = (shape.min_z + shape.max_z) / 2;
    next.radius = radius;
    for (const key of ["min_x", "max_x", "min_z", "max_z"]) delete next[key];
  } else if (from === "ellipse" && to === "rectangle") {
    const { radius, radiusZ } = radiiOf(shape);
    next.min_x = shape.center_x - radius;  next.max_x = shape.center_x + radius;
    next.min_z = shape.center_z - radiusZ; next.max_z = shape.center_z + radiusZ;
    for (const key of ["center_x", "center_z", "radius", "radius_z"]) delete next[key];
  } else if (kind && from === "ellipse") {
    next.radius = Math.min(...Object.values(radiiOf(shape)));
    delete next.radius_z;
  }
  if (!kind) for (const key of SOLID_FIELDS) delete next[key];
  return next;
}

/** An ellipse's two radii: the second is the first where the shape states one. */
export const radiiOf = ({ radius, radius_z }) => ({ radius, radiusZ: radius_z ?? radius });

/** A rectangle whose sides run along the axes: the footprint a resize grip can move. */
export const isAxisRect = (shape) => footprintOf(shape) === "rectangle" && !shape.turn;

/** The four corners of a rectangle's bounds, swung `turn` degrees clockwise about its middle. */
function turnedCorners({ min_x, max_x, min_z, max_z, turn }) {
  const corners = [[min_x, min_z], [max_x, min_z], [max_x, max_z], [min_x, max_z]];
  if (!turn) return corners;
  const angle = turn * Math.PI / 180, cos = Math.cos(angle), sin = Math.sin(angle);
  const mx = (min_x + max_x) / 2, mz = (min_z + max_z) / 2;
  return corners.map(([x, z]) => [mx + (x - mx) * cos - (z - mz) * sin, mz + (x - mx) * sin + (z - mz) * cos]);
}

/**
 * Convert a shape to a **closed** coordinate ring `[[x,z],…]` (last point equals the first — the
 * polygon-clipping convention). Returns `[]` for a degenerate polygon (< 3 vertices).
 */
export function toRing(shape) {
  switch (footprintOf(shape)) {
    case "rectangle": {
      const corners = turnedCorners(shape);
      return [...corners, corners[0]];
    }
    case "ellipse":
      return ellipseToRing(shape);
    case "polygon": {
      const verts = shape.vertices;
      if (!verts || verts.length < 3) return [];
      const controls = shape.controls || {};
      if (!Object.keys(controls).length) {
        const ring = verts.map(([x, z]) => [x, z]);
        ring.push(ring[0]);
        return ring;
      }
      // Discretize Bézier edges into a dense straight-segment ring.
      const n = verts.length;
      const ring = [];
      for (let i = 0; i < n; i++) {
        const j     = (i + 1) % n;
        const p0    = verts[i], p3 = verts[j];
        const cpOut = controls[String(i)]?.out;
        const cpIn  = controls[String(j)]?.in;
        if (cpOut || cpIn) {
          ring.push(...sampleBezierEdge(p0, cpOut ?? p0, cpIn ?? p3, p3));
        } else {
          ring.push([p0[0], p0[1]]);
        }
      }
      ring.push(ring[0]);
      return ring;
    }
    case "polyline":
      return strokeRingOf(shape);
    default:
      throw new Error(`Unknown shape type: ${shape.type}`);
  }
}

/** A path shape's band, in the field names a shape uses. The band itself is `path.js` — shared with the
 *  dressing prop, which spells the same three things `points`/`style`/`seed`. */
function strokeRingOf(shape) {
  return strokeRing({ points: shape.vertices, radius: shape.radius,
                    style: shape.stroke_edge, seed: shape.stroke_seed, ends: shape.stroke_ends });
}

/**
 * Promote a rectangle shape to an equivalent **polygon** — its 4 corners as open vertices
 * (clockwise from min,min), keeping id/operation/override **and the height fields**
 * (height/floor/anchor_heights). Lets the author then drag corners off-axis, insert midpoints,
 * or curve edges (none of which a rectangle can represent). Identity geometry, so the footprint and
 * column are unchanged; only the editing affordances open up.
 */
export function rectToPolygon(shape) {
  const { min_x, min_z, max_x, max_z } = shape;
  const poly = {
    id: shape.id, type: "polygon", operation: shape.operation, override: !!shape.override,
    vertices: [[min_x, min_z], [max_x, min_z], [max_x, max_z], [min_x, max_z]],
  };
  // Carry the column through — a promoted rectangle must keep its height, not reset to the default.
  if (shape.height    !== undefined) poly.height    = shape.height;
  if (shape.floor          !== undefined) poly.floor          = shape.floor;
  if (shape.anchor_heights !== undefined) poly.anchor_heights = shape.anchor_heights;
  return poly;
}

/** Translate an AABB `{min_x,min_z,max_x,max_z}` by (dx,dz), returning a new bounds (the editor's region
 *  model — the shared translate for body-drag/nudge, so no canvas keeps an inline copy). */
export function translateBounds(b, dx, dz) {
  return { min_x: b.min_x + dx, min_z: b.min_z + dz, max_x: b.max_x + dx, max_z: b.max_z + dz };
}

/** Translate a shape by (dx,dz), returning a new shape (pure — used for ghost preview + drop placement). */
export function translateShape(shape, dx, dz) {
  if (footprintOf(shape) === "rectangle")
    return { ...shape, min_x: shape.min_x + dx, max_x: shape.max_x + dx, min_z: shape.min_z + dz, max_z: shape.max_z + dz };
  if (footprintOf(shape) === "ellipse")
    return { ...shape, center_x: shape.center_x + dx, center_z: shape.center_z + dz };
  if (shape.vertices) {
    const moved = { ...shape, vertices: shape.vertices.map(([x, z]) => [x + dx, z + dz]) };
    // Bézier handles are absolute coords — move them with the vertices, else the curve distorts and the
    // handles stay behind (freshly built so translate stays pure — no mutating the source's controls).
    if (shape.controls) moved.controls = translateControls(shape.controls, dx, dz);
    return moved;
  }
  return { ...shape };
}

/** Translate a Bézier `controls` dict (`{ "i": { in?, out? } }`, absolute coords) by (dx,dz) — new object. */
function translateControls(controls, dx, dz) {
  const out = {};
  for (const [k, c] of Object.entries(controls)) {
    const nc = {};
    if (c.in)  nc.in  = [c.in[0]  + dx, c.in[1]  + dz];
    if (c.out) nc.out = [c.out[0] + dx, c.out[1] + dz];
    out[k] = nc;
  }
  return out;
}

/**
 * Rotate a shape by `angleRad` about `pivot` `[px,pz]`, **baking** the rotation into the geometry (there is
 * no stored angle — groups/mirror/rasterizer just see the moved coords). Positive angle turns clockwise on
 * the canvas (x right, z down). A **rectangle** can't hold a non-axis angle, so it's promoted via
 * `rectToPolygon` first (which carries its height fields); an **ellipse** keeps its radii, its centre orbits and
 * one with two radii takes the angle up in `turn`; a **polygon** rotates their vertices + Bézier control handles. Pure — id / operation / override /
 * height / floor / anchor_heights ride through untouched (height is X/Z-invariant).
 */
export function rotateShape(shape, angleRad, pivot) {
  const [px, pz] = pivot;
  const cos = Math.cos(angleRad), sin = Math.sin(angleRad);
  const rot = (x, z) => [px + (x - px) * cos - (z - pz) * sin, pz + (x - px) * sin + (z - pz) * cos];
  // A solid's footprint keeps its kind: its middle orbits the pivot and the turn it states takes up the angle.
  if (isSolid(shape) && footprintOf(shape) !== "polyline") {
    const turn = turnedBy(shape.turn, angleRad);
    if (footprintOf(shape) === "ellipse") {
      const [cx, cz] = rot(shape.center_x, shape.center_z);
      return { ...shape, center_x: cx, center_z: cz, turn };
    }
    const [cx, cz] = rot((shape.min_x + shape.max_x) / 2, (shape.min_z + shape.max_z) / 2);
    const halfX = (shape.max_x - shape.min_x) / 2, halfZ = (shape.max_z - shape.min_z) / 2;
    return { ...shape, min_x: cx - halfX, max_x: cx + halfX, min_z: cz - halfZ, max_z: cz + halfZ, turn };
  }
  if (shape.type === "ellipse") {
    const [cx, cz] = rot(shape.center_x, shape.center_z);
    const turned = { ...shape, center_x: cx, center_z: cz };
    if (shape.radius_z != null) turned.turn = turnedBy(shape.turn, angleRad);
    return turned;
  }
  let s = shape;
  if (s.type === "rectangle") s = rectToPolygon(s);   // one-way promote (an AABB can't hold a free angle)
  if (!s.vertices) return { ...s };
  const moved = { ...s, vertices: s.vertices.map(([x, z]) => rot(x, z)) };
  if (s.controls) moved.controls = rotateControls(s.controls, rot);
  return moved;
}

/** A stated `turn` in degrees after a further turn in radians, from 0 to 360. */
const turnedBy = (turn, angleRad) => ((((turn ?? 0) + angleRad * 180 / Math.PI) % 360) + 360) % 360;

/** Rotate a Bézier `controls` dict's absolute in/out points with `rot` (a `(x,z) => [x,z]` transform). */
function rotateControls(controls, rot) {
  const out = {};
  for (const [k, c] of Object.entries(controls)) {
    const nc = {};
    if (c.in)  nc.in  = rot(c.in[0],  c.in[1]);
    if (c.out) nc.out = rot(c.out[0], c.out[1]);
    out[k] = nc;
  }
  return out;
}

/**
 * Scale a shape by (sx, sz) about `anchor` `[ax,az]`, **baking** into geometry. Axis-aligned, so a
 * **rectangle stays a rectangle** (min/max scaled + normalised — no promotion needed, unlike rotation);
 * an **ellipse** along the axes scales each radius, and a turned one, a cylinder and a sphere scale by the
 * geometric mean of |sx|·|sz|; a **polygon** scales its vertices + Bézier controls. Pure —
 * id / operation / override / height / floor / anchor_heights ride through untouched.
 */
export function scaleShape(shape, sx, sz, anchor) {
  const [ax, az] = anchor;
  const sc = (x, z) => [ax + (x - ax) * sx, az + (z - az) * sz];
  if (footprintOf(shape) === "rectangle") {
    const [x0, z0] = sc(shape.min_x, shape.min_z);
    const [x1, z1] = sc(shape.max_x, shape.max_z);
    return { ...shape, min_x: Math.min(x0, x1), max_x: Math.max(x0, x1), min_z: Math.min(z0, z1), max_z: Math.max(z0, z1) };
  }
  if (footprintOf(shape) === "ellipse") {
    const [cx, cz] = sc(shape.center_x, shape.center_z);
    const mean = Math.sqrt(Math.abs(sx * sz));
    const [alongX, alongZ] = isSolid(shape) || shape.turn ? [mean, mean] : [Math.abs(sx), Math.abs(sz)];
    const { radius, radiusZ } = radiiOf(shape);
    const scaled = { ...shape, center_x: cx, center_z: cz, radius: radius * alongX };
    if (shape.radius_z != null || alongX !== alongZ) scaled.radius_z = radiusZ * alongZ;
    return scaled;
  }
  if (!shape.vertices) return { ...shape };
  const moved = { ...shape, vertices: shape.vertices.map(([x, z]) => sc(x, z)) };
  if (shape.controls) moved.controls = scaleControls(shape.controls, sc);
  return moved;
}

/** Scale a Bézier `controls` dict's absolute in/out points with `sc` (a `(x,z) => [x,z]` transform). */
function scaleControls(controls, sc) {
  const out = {};
  for (const [k, c] of Object.entries(controls)) {
    const nc = {};
    if (c.in)  nc.in  = sc(c.in[0],  c.in[1]);
    if (c.out) nc.out = sc(c.out[0], c.out[1]);
    out[k] = nc;
  }
  return out;
}

/**
 * Snap every coordinate of a shape to the block grid — the invariant that keeps the sketch
 * block-accurate: a placed point lands on a grid intersection, never between blocks, so what the author
 * draws is exactly what rasterizes (the same integer cells the C# `SketchRasterizer` and the export
 * consume). Pure — returns a new shape; id / operation / override / height fields ride through untouched
 * (heights own their own rounding). Rectangles keep a ≥1 extent, ellipses ≥1 radii. Bézier control
 * handles snap too, so the *whole* stored shape is integer; the curve still samples smoothly between them.
 */
export function snapShape(shape) {
  const rnd = (v) => Math.round(v);
  if (footprintOf(shape) === "rectangle") {
    let min_x = rnd(shape.min_x), max_x = rnd(shape.max_x), min_z = rnd(shape.min_z), max_z = rnd(shape.max_z);
    if (max_x <= min_x) max_x = min_x + 1;
    if (max_z <= min_z) max_z = min_z + 1;
    return { ...shape, min_x, max_x, min_z, max_z };
  }
  if (footprintOf(shape) === "ellipse")
    return { ...shape, center_x: rnd(shape.center_x), center_z: rnd(shape.center_z), radius: Math.max(1, rnd(shape.radius)),
             ...(shape.radius_z == null ? {} : { radius_z: Math.max(1, rnd(shape.radius_z)) }) };
  if (shape.vertices) {
    const snapped = { ...shape, vertices: shape.vertices.map(([x, z]) => [rnd(x), rnd(z)]) };
    if (shape.controls) snapped.controls = snapControls(shape.controls, rnd);
    return snapped;
  }
  return { ...shape };
}

/** Snap a Bézier `controls` dict's absolute in/out points to the grid (new object). */
function snapControls(controls, rnd) {
  const out = {};
  for (const [k, c] of Object.entries(controls)) {
    const nc = {};
    if (c.in)  nc.in  = [rnd(c.in[0]),  rnd(c.in[1])];
    if (c.out) nc.out = [rnd(c.out[0]), rnd(c.out[1])];
    out[k] = nc;
  }
  return out;
}

/** Intersection of segment a→b with edge p→q, or null. Returns the crossing `point`, `tAB` (param along
 *  a→b, for ordering the crossings) and `tPQ` (param along the edge, for the ring-split seam). */
function segCross(a, b, p, q) {
  const rx = b[0] - a[0], rz = b[1] - a[1], sx = q[0] - p[0], sz = q[1] - p[1];
  const den = rx * sz - rz * sx;
  if (Math.abs(den) < 1e-12) return null;                    // parallel
  const tAB = ((p[0] - a[0]) * sz - (p[1] - a[1]) * sx) / den;
  const tPQ = ((p[0] - a[0]) * rz - (p[1] - a[1]) * rx) / den;
  if (tAB < 0 || tAB > 1 || tPQ < 0 || tPQ > 1) return null; // outside either segment
  return { point: [p[0] + tPQ * sx, p[1] + tPQ * sz], tAB, tPQ };
}

/**
 * Split a shape into **two** polygons along the slice segment a→b (the cut tool). The segment must
 * cross the shape's outline at least twice; the cut runs between the first and last crossing along a→b
 * (for a concave >2-crossing shape this takes the outermost pair). A rectangle is promoted via
 * {@link rectToPolygon} first; ellipses are unsupported. Returns `[shapeA, shapeB]` (plain polygons that
 * keep the source's operation / override / height / floor — Bézier controls and per-vertex
 * anchor_heights are dropped on a cut), or `null` if the segment doesn't make a clean two-way cut. Pure.
 */
export function splitShape(shape, a, b) {
  let s = shape;
  if (s.type === "rectangle") s = rectToPolygon(s);
  if (s.type !== "polygon" || !s.vertices || s.vertices.length < 3) return null;
  const ring = s.vertices;
  const crossings = [];
  for (let i = 0; i < ring.length; i++) {
    const hit = segCross(a, b, ring[i], ring[(i + 1) % ring.length]);
    if (hit) crossings.push({ edge: i, t: hit.tPQ, point: hit.point, tAB: hit.tAB });
  }
  if (crossings.length < 2) return null;
  crossings.sort((x, y) => x.tAB - y.tAB);
  const c0 = crossings[0], c1 = crossings[crossings.length - 1];
  if (c0.edge === c1.edge) return null;   // grazes a single edge — no two-way cut
  const seamA = { kind: "marker", edge: c0.edge, t: c0.t, point: c0.point, key: "s0" };
  const seamB = { kind: "marker", edge: c1.edge, t: c1.t, point: c1.point, key: "s1" };
  const res = splitPiece({ exterior: ring, holes: [] }, seamA, seamB, c0.point);
  if (!res) return null;
  const carry = { operation: shape.operation ?? "add", override: !!shape.override };
  if (shape.height !== undefined) carry.height = shape.height;
  if (shape.floor !== undefined) carry.floor = shape.floor;
  return res.map(p => ({ type: "polygon", ...carry, vertices: p.exterior }));
}

/** Approximate an ellipse as a closed polygon ring, vertices rounded to the nearest block. */
export function ellipseToRing(shape, nPoints = ELLIPSE_POINTS) {
  const { radius, radiusZ } = radiiOf(shape);
  const pts = ellipseRing(shape.center_x, shape.center_z, radius, radiusZ, ellipseTurn(shape), nPoints).map(([x, z]) => [Math.round(x), Math.round(z)]);
  pts.push(pts[0]);
  return pts;
}

/**
 * Sample BEZIER_SAMPLES points along a cubic Bézier edge p0→p3 (endpoint excluded).
 * c1 = out-control of p0, c2 = in-control of p3.
 */
export function sampleBezierEdge(p0, c1, c2, p3) {
  const pts = [];
  for (let k = 0; k < BEZIER_SAMPLES; k++) {
    const t = k / BEZIER_SAMPLES, u = 1 - t;
    pts.push([
      u*u*u*p0[0] + 3*u*u*t*c1[0] + 3*u*t*t*c2[0] + t*t*t*p3[0],
      u*u*u*p0[1] + 3*u*u*t*c1[1] + 3*u*t*t*c2[1] + t*t*t*p3[1],
    ]);
  }
  return pts;
}

/** Centroid `[x,z]` of a closed ring (last point == first). */
export function ringCentroid(ring) {
  const n = ring.length - 1; // exclude the closing repeat
  let sumX = 0, sumZ = 0;
  for (let i = 0; i < n; i++) { sumX += ring[i][0]; sumZ += ring[i][1]; }
  return [sumX / n, sumZ / n];
}

/** The turn an ellipse is drawn with; a cylinder's and a sphere's leaves their footprint as it is. */
const ellipseTurn = (shape) => (isSolid(shape) ? 0 : shape.turn ?? 0);

/** Axis-aligned bounds `{min_x,min_z,max_x,max_z}` of a shape (null for a degenerate polygon). */
export function toBounds(shape) {
  switch (footprintOf(shape)) {
    case "rectangle": {
      if (shape.turn) {
        const corners = turnedCorners(shape);
        const xs = corners.map(([x]) => x), zs = corners.map(([, z]) => z);
        return { min_x: Math.min(...xs), min_z: Math.min(...zs), max_x: Math.max(...xs), max_z: Math.max(...zs) };
      }
      const { min_x, min_z, max_x, max_z } = shape;
      return { min_x, min_z, max_x, max_z };
    }
    case "ellipse": {
      const { center_x, center_z } = shape, { radius, radiusZ } = radiiOf(shape);
      const turn = radians(ellipseTurn(shape)), cos = Math.cos(turn), sin = Math.sin(turn);
      const acrossX = Math.hypot(radius * cos, radiusZ * sin), acrossZ = Math.hypot(radius * sin, radiusZ * cos);
      return { min_x: center_x - acrossX, min_z: center_z - acrossZ,
               max_x: center_x + acrossX, max_z: center_z + acrossZ };
    }
    case "polygon": {
      const verts = shape.vertices;
      if (!verts || !verts.length) return null;
      const xs = verts.map(([x]) => x), zs = verts.map(([, z]) => z);
      return { min_x: Math.min(...xs), min_z: Math.min(...zs),
               max_x: Math.max(...xs), max_z: Math.max(...zs) };
    }
    case "polyline": {
      // The band, not the centerline — a wide path reaches its radius past the line the author clicked, and
      // a fit that stopped at the line would crop it.
      const ring = strokeRingOf(shape);
      if (!ring.length) return null;
      const xs = ring.map(([x]) => x), zs = ring.map(([, z]) => z);
      return { min_x: Math.min(...xs), min_z: Math.min(...zs),
               max_x: Math.max(...xs), max_z: Math.max(...zs) };
    }
    default:
      return null;
  }
}

/** Union AABB `{min_x,min_z,max_x,max_z}` of several shapes' bounds (the group bbox); null if none has
 *  bounds. Degenerate polygons (no vertices) are skipped. */
export function boundsOfShapes(shapes) {
  let b = null;
  for (const s of shapes) {
    const sb = toBounds(s);
    if (!sb) continue;
    b = b ? { min_x: Math.min(b.min_x, sb.min_x), min_z: Math.min(b.min_z, sb.min_z),
              max_x: Math.max(b.max_x, sb.max_x), max_z: Math.max(b.max_z, sb.max_z) }
          : { ...sb };
  }
  return b;
}

/**
 * True if `(x,z)` is inside the shape. Per-type: rectangle = bounds, ellipse = its radii, polygon/path =
 * ray-cast over the **same closed ring that is rendered** (`toRing`, so Bézier curve bulge and a polyline's band
 * are both included — the hit shape matches the drawn outline). A degenerate polygon (< 3 vertices),
 * or a polyline of fewer than two points, contains nothing.
 */
export function containsPoint(shape, x, z) {
  switch (footprintOf(shape)) {
    case "rectangle":
      if (shape.turn) return pointInRing(x, z, toRing(shape));
      return x >= shape.min_x && x <= shape.max_x && z >= shape.min_z && z <= shape.max_z;
    case "ellipse": {
      const fromX = x - shape.center_x, fromZ = z - shape.center_z, { radius, radiusZ } = radiiOf(shape);
      if (radius === radiusZ) return Math.hypot(fromX, fromZ) <= radius;
      const turn = radians(ellipseTurn(shape)), cos = Math.cos(turn), sin = Math.sin(turn);
      return Math.hypot((fromX * cos + fromZ * sin) / radius, (fromZ * cos - fromX * sin) / radiusZ) <= 1;
    }
    case "polygon":
    case "polyline": {
      const ring = toRing(shape);
      return ring.length >= 4 && pointInRing(x, z, ring);
    }
    default:
      return false;
  }
}
