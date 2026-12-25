// Characterization tests for the unified shape model (pure, no DOM).
import { test } from "node:test";
import assert from "node:assert/strict";

import { toRing, ellipseToRing, sampleBezierEdge, ringCentroid, toBounds, containsPoint, rectToPolygon, boundsOfShapes, translateShape, rotateShape, scaleShape, splitShape, snapShape, BEZIER_SAMPLES }
  from "../../src/PgmStudio.Client/wwwroot/js/studio/geometry/shape.js";

const r6 = (v) => Math.round(v * 1e6) / 1e6;   // tame float noise from cos/sin
const roundPts = (pts) => pts.map(([x, z]) => [r6(x), r6(z)]);

// ── toRing ────────────────────────────────────────────────────────────────────
test("toRing rectangle is a closed CW ring", () => {
  assert.deepEqual(toRing({ type: "rectangle", min_x: 0, min_z: 0, max_x: 4, max_z: 2 }),
    [[0, 0], [4, 0], [4, 2], [0, 2], [0, 0]]);
});

test("toRing polygon without controls closes back to the first vertex", () => {
  assert.deepEqual(toRing({ type: "polygon", vertices: [[0, 0], [4, 0], [4, 4]] }),
    [[0, 0], [4, 0], [4, 4], [0, 0]]);
});

test("toRing returns [] for a degenerate polygon/lasso", () => {
  assert.deepEqual(toRing({ type: "polygon", vertices: [[0, 0], [1, 1]] }), []);
  assert.deepEqual(toRing({ type: "polygon", vertices: null }), []);
});

test("toRing discretizes a Bézier edge (16 samples, endpoint excluded)", () => {
  const ring = toRing({ type: "polygon", vertices: [[0, 0], [10, 0], [10, 10]], controls: { "0": { out: [3, 0] } } });
  // edge0 (Bézier) → 16 pts, edge1 + edge2 straight → 1 pt each, + closing repeat = 19
  assert.equal(ring.length, BEZIER_SAMPLES + 1 + 1 + 1);
  assert.deepEqual(ring[0], [0, 0]);            // first Bézier sample is p0 (t=0)
  assert.deepEqual(ring[ring.length - 1], ring[0]); // closed
});

test("toRing throws on unknown type", () => {
  assert.throws(() => toRing({ type: "blob" }), /Unknown shape type/);
});

// ── ellipseToRing ───────────────────────────────────────────────────────────────
test("ellipseToRing rounds to block coords and closes", () => {
  assert.deepEqual(ellipseToRing({ center_x: 10, center_z: 10, radius: 5 }, 4),
    [[15, 10], [10, 15], [5, 10], [10, 5], [15, 10]]);
});

// ── sampleBezierEdge ──────────────────────────────────────────────────────────
test("sampleBezierEdge starts at p0 and excludes the endpoint", () => {
  const pts = sampleBezierEdge([0, 0], [0, 10], [10, 10], [10, 0]);
  assert.equal(pts.length, BEZIER_SAMPLES);
  assert.deepEqual(pts[0], [0, 0]);
  assert.notDeepEqual(pts[pts.length - 1], [10, 0]); // endpoint not included
});

// ── ringCentroid ──────────────────────────────────────────────────────────────
test("ringCentroid ignores the closing repeat", () => {
  assert.deepEqual(ringCentroid([[0, 0], [4, 0], [4, 4], [0, 4], [0, 0]]), [2, 2]);
});

// ── toBounds ────────────────────────────────────────────────────────────────────
test("toBounds per type", () => {
  assert.deepEqual(toBounds({ type: "rectangle", min_x: 1, min_z: 2, max_x: 3, max_z: 4 }),
    { min_x: 1, min_z: 2, max_x: 3, max_z: 4 });
  assert.deepEqual(toBounds({ type: "ellipse", center_x: 0, center_z: 0, radius: 3 }),
    { min_x: -3, min_z: -3, max_x: 3, max_z: 3 });
  assert.deepEqual(toBounds({ type: "polygon", vertices: [[0, 0], [4, 0], [2, 5]] }),
    { min_x: 0, min_z: 0, max_x: 4, max_z: 5 });
  assert.equal(toBounds({ type: "polygon", vertices: [] }), null);
});

// ── rectToPolygon ─────────────────────────────────────────────────────────────
test("rectToPolygon keeps id/operation/override and the 4 corners CW", () => {
  const poly = rectToPolygon({ id: "r1", type: "rectangle", operation: "subtract", override: true, min_x: 0, min_z: 0, max_x: 4, max_z: 2 });
  assert.equal(poly.id, "r1");
  assert.equal(poly.type, "polygon");
  assert.equal(poly.operation, "subtract");
  assert.equal(poly.override, true);
  assert.deepEqual(poly.vertices, [[0, 0], [4, 0], [4, 2], [0, 2]]);
});

test("rectToPolygon carries the height fields (S15 — no reset to the default)", () => {
  const poly = rectToPolygon({
    id: "r1", type: "rectangle", operation: "add", override: false,
    min_x: 0, min_z: 0, max_x: 4, max_z: 4, height: 12, floor: 3,
  });
  assert.equal(poly.height, 12);
  assert.equal(poly.floor, 3);
});

test("rectToPolygon omits height fields that were never set", () => {
  const poly = rectToPolygon({ id: "r1", type: "rectangle", operation: "add", min_x: 0, min_z: 0, max_x: 4, max_z: 4 });
  assert.equal("height" in poly, false);
  assert.equal("floor" in poly, false);
  assert.equal("anchor_heights" in poly, false);
});

// ── translateShape ────────────────────────────────────────────────────────────
test("translateShape moves rectangle / circle / polygon coords", () => {
  assert.deepEqual(translateShape({ type: "rectangle", min_x: 0, min_z: 0, max_x: 4, max_z: 4 }, 5, -2),
    { type: "rectangle", min_x: 5, min_z: -2, max_x: 9, max_z: 2 });
  assert.deepEqual(translateShape({ type: "ellipse", center_x: 1, center_z: 1, radius: 3 }, 5, -2),
    { type: "ellipse", center_x: 6, center_z: -1, radius: 3 });
  assert.deepEqual(translateShape({ type: "polygon", vertices: [[0, 0], [4, 0], [2, 5]] }, 5, -2).vertices,
    [[5, -2], [9, -2], [7, 3]]);
});

test("translateShape carries Bézier control points with the vertices (curve doesn't distort)", () => {
  const shape = { type: "polygon", vertices: [[0, 0], [10, 0], [10, 10]], controls: { "0": { out: [3, 0] }, "1": { in: [7, -4], out: [12, 2] } } };
  const moved = translateShape(shape, 5, -2);
  assert.deepEqual(moved.controls, { "0": { out: [8, -2] }, "1": { in: [12, -6], out: [17, 0] } });
  // pure — the source's controls are untouched
  assert.deepEqual(shape.controls, { "0": { out: [3, 0] }, "1": { in: [7, -4], out: [12, 2] } });
});

// ── rotateShape ───────────────────────────────────────────────────────────────
test("rotateShape rotates polygon vertices + Bézier controls 90° CW about a pivot", () => {
  // 90° CW in (x, z-down): rot(x,z) = (-z, x) about origin.
  const shape = { type: "polygon", operation: "add", vertices: [[0, 0], [2, 0], [0, 2]], controls: { "1": { out: [3, 0] } } };
  const out = rotateShape(shape, Math.PI / 2, [0, 0]);
  assert.deepEqual(roundPts(out.vertices), [[0, 0], [0, 2], [-2, 0]]);
  assert.deepEqual([r6(out.controls["1"].out[0]), r6(out.controls["1"].out[1])], [0, 3]);
  assert.equal(out.operation, "add");
});

test("rotateShape orbits a circle's centre and keeps its radius", () => {
  const out = rotateShape({ type: "ellipse", center_x: 2, center_z: 0, radius: 5 }, Math.PI / 2, [0, 0]);
  assert.deepEqual([r6(out.center_x), r6(out.center_z)], [0, 2]);
  assert.equal(out.radius, 5);
});

test("rotateShape turns an ellipse of two radii, and a circle states no turn", () => {
  const flat = { type: "ellipse", center_x: 2, center_z: 0, radius: 5, radius_z: 3, turn: 300 };
  assert.equal(r6(rotateShape(flat, Math.PI / 2, [0, 0]).turn), 30);
  assert.equal(rotateShape({ type: "ellipse", center_x: 2, center_z: 0, radius: 5 }, 1, [0, 0]).turn, undefined);
});

test("rotateShape promotes a rectangle to a polygon, carrying its height fields", () => {
  const out = rotateShape({ type: "rectangle", id: "r", operation: "add", min_x: 0, min_z: 0, max_x: 4, max_z: 2, height: 12, floor: 3 }, Math.PI / 2, [0, 0]);
  assert.equal(out.type, "polygon");
  assert.equal(out.height, 12);
  assert.equal(out.floor, 3);
  assert.equal(out.vertices.length, 4);
});

test("rotateShape is pure (source vertices/controls untouched)", () => {
  const shape = { type: "polygon", vertices: [[1, 1]], controls: { "0": { out: [2, 2] } } };
  rotateShape(shape, Math.PI / 3, [0, 0]);
  assert.deepEqual(shape.vertices, [[1, 1]]);
  assert.deepEqual(shape.controls, { "0": { out: [2, 2] } });
});

// ── scaleShape ────────────────────────────────────────────────────────────────
test("scaleShape scales polygon vertices + Bézier controls about an anchor", () => {
  const shape = { type: "polygon", operation: "add", vertices: [[0, 0], [2, 0], [0, 2]], controls: { "1": { out: [3, 0] } } };
  const out = scaleShape(shape, 2, 3, [0, 0]);
  assert.deepEqual(out.vertices, [[0, 0], [4, 0], [0, 6]]);
  assert.deepEqual(out.controls["1"].out, [6, 0]);
});

test("scaleShape keeps a rectangle axis-aligned (min/max scaled + normalised)", () => {
  const out = scaleShape({ type: "rectangle", min_x: 0, min_z: 0, max_x: 4, max_z: 2 }, 2, 1, [0, 0]);
  assert.deepEqual([out.min_x, out.min_z, out.max_x, out.max_z], [0, 0, 8, 2]);
  assert.equal(out.type, "rectangle");
});

test("scaleShape keeps a circle round — centre moves, radius by the geometric mean", () => {
  const out = scaleShape({ type: "ellipse", center_x: 2, center_z: 0, radius: 5 }, 2, 2, [0, 0]);
  assert.deepEqual([out.center_x, out.center_z], [4, 0]);
  assert.equal(out.radius, 10);   // 5 · sqrt(2·2)
});

test("scaleShape stretches a circle into an ellipse, and a turned one by the geometric mean", () => {
  const circle = { type: "ellipse", center_x: 2, center_z: 0, radius: 5 };
  const wide = scaleShape(circle, 3, 1, [0, 0]);
  assert.deepEqual([wide.radius, wide.radius_z], [15, 5]);
  const turned = scaleShape({ ...circle, radius_z: 4, turn: 30 }, 4, 1, [0, 0]);
  assert.deepEqual([turned.radius, turned.radius_z, turned.turn], [10, 8, 30]);
  assert.equal(scaleShape({ ...circle, type: "cylinder" }, 4, 1, [0, 0]).radius_z, undefined);
});

test("toBounds boxes a turned ellipse", () => {
  const b = toBounds({ type: "ellipse", center_x: 0, center_z: 0, radius: 5, radius_z: 3, turn: 90 });
  assert.deepEqual([r6(b.max_x), r6(b.max_z)], [3, 5]);
});

test("scaleShape is pure (source untouched)", () => {
  const shape = { type: "polygon", vertices: [[1, 1]], controls: { "0": { in: [2, 2] } } };
  scaleShape(shape, 2, 2, [0, 0]);
  assert.deepEqual(shape.vertices, [[1, 1]]);
  assert.deepEqual(shape.controls, { "0": { in: [2, 2] } });
});

// ── splitShape ────────────────────────────────────────────────────────────────
const SQUARE = () => ({ type: "polygon", operation: "add", vertices: [[0, 0], [10, 0], [10, 10], [0, 10]] });
const hasPt = (h, x, z) => h.vertices.some(v => v[0] === x && v[1] === z);

test("splitShape cuts a polygon in two along a slice line (both halves share the two cut points)", () => {
  const halves = splitShape(SQUARE(), [-1, 5], [11, 5]);   // horizontal slice through the middle
  assert.equal(halves.length, 2);
  assert.ok(halves.every(h => h.type === "polygon" && h.vertices.length === 4));
  assert.ok(halves.every(h => hasPt(h, 0, 5) && hasPt(h, 10, 5)));   // both carry the cut nodes
  assert.equal(halves.filter(h => hasPt(h, 0, 0)).length, 1);        // one half has the bottom
  assert.equal(halves.filter(h => hasPt(h, 0, 10)).length, 1);       // the other the top
});

test("splitShape carries operation / override / height to both halves (controls dropped)", () => {
  const src = { ...SQUARE(), operation: "subtract", override: true, height: 12, floor: 3, controls: { "0": { out: [3, 0] } } };
  const halves = splitShape(src, [-1, 5], [11, 5]);
  assert.ok(halves.every(h => h.operation === "subtract" && h.override === true && h.height === 12 && h.floor === 3));
  assert.ok(halves.every(h => h.controls === undefined));
});

test("splitShape promotes a rectangle then cuts it", () => {
  const halves = splitShape({ type: "rectangle", operation: "add", min_x: 0, min_z: 0, max_x: 10, max_z: 10 }, [5, -1], [5, 11]);
  assert.equal(halves.length, 2);
  assert.ok(halves.every(h => h.type === "polygon"));
});

test("splitShape returns null when the line doesn't cross twice, or for a circle", () => {
  assert.equal(splitShape(SQUARE(), [20, 20], [30, 30]), null);           // misses the shape
  assert.equal(splitShape({ type: "ellipse", center_x: 0, center_z: 0, radius: 5 }, [-9, 0], [9, 0]), null);
});

// ── boundsOfShapes ────────────────────────────────────────────────────────────
test("boundsOfShapes unions member bounds (the group bbox)", () => {
  const b = boundsOfShapes([
    { type: "rectangle", min_x: 0, min_z: 0, max_x: 4, max_z: 4 },
    { type: "ellipse", center_x: 20, center_z: 10, radius: 5 },   // 15..25 x, 5..15 z
  ]);
  assert.deepEqual(b, { min_x: 0, min_z: 0, max_x: 25, max_z: 15 });
});

test("boundsOfShapes skips degenerate shapes, null when nothing has bounds", () => {
  assert.deepEqual(
    boundsOfShapes([{ type: "polygon", vertices: [] }, { type: "rectangle", min_x: 1, min_z: 2, max_x: 3, max_z: 4 }]),
    { min_x: 1, min_z: 2, max_x: 3, max_z: 4 });
  assert.equal(boundsOfShapes([{ type: "polygon", vertices: [] }]), null);
  assert.equal(boundsOfShapes([]), null);
});

// ── containsPoint ─────────────────────────────────────────────────────────────
test("containsPoint per type", () => {
  const rect = { type: "rectangle", min_x: 0, min_z: 0, max_x: 10, max_z: 10 };
  assert.equal(containsPoint(rect, 5, 5), true);
  assert.equal(containsPoint(rect, 15, 5), false);

  const circ = { type: "ellipse", center_x: 0, center_z: 0, radius: 5 };
  assert.equal(containsPoint(circ, 3, 4), true);   // hypot = 5
  assert.equal(containsPoint(circ, 4, 4), false);  // hypot ≈ 5.66

  const poly = { type: "polygon", vertices: [[0, 0], [10, 0], [10, 10], [0, 10]] };
  assert.equal(containsPoint(poly, 5, 5), true);
  assert.equal(containsPoint(poly, 15, 5), false);
});

test("containsPoint includes the Bézier curve bulge (hit shape matches the drawn outline)", () => {
  // Bottom edge v0→v1 bows outward to negative z (the cubic reaches ≈ z=-3 at its midpoint).
  const curved = {
    type: "polygon",
    vertices: [[0, 0], [10, 0], [10, 10], [0, 10]],
    controls: { "0": { out: [3, -4] }, "1": { in: [7, -4] } },
  };
  assert.equal(containsPoint(curved, 5, 5), true);    // main body
  assert.equal(containsPoint(curved, 5, -2), true);   // inside the bulge — outside the raw vertex hull
  assert.equal(containsPoint(curved, 5, -5), false);  // beyond the bulge
});

// ── snapShape (grid-align) ──────────────────────────────────────────────────
test("snapShape rounds polygon vertices + Bézier controls to the block grid", () => {
  const s = snapShape({
    type: "polygon", id: "p", operation: "add", override: false,
    vertices: [[0.4, 0.6], [10.5, 1.4], [3.2, 8.9]],
    controls: { "0": { out: [2.7, 1.1], in: [-1.4, -1.6] } },
  });
  assert.deepEqual(s.vertices, [[0, 1], [11, 1], [3, 9]]);   // .5 rounds toward +∞ (Math.round)
  assert.deepEqual(s.controls["0"], { out: [3, 1], in: [-1, -2] });
  assert.equal(s.id, "p");            // identity + metadata ride through
  assert.equal(s.operation, "add");
});

test("snapShape rounds a rectangle and keeps a ≥1 extent", () => {
  const s = snapShape({ type: "rectangle", min_x: 1.2, max_x: 5.8, min_z: 3.4, max_z: 3.4 });
  assert.deepEqual([s.min_x, s.max_x, s.min_z, s.max_z], [1, 6, 3, 4]);   // z collapsed → forced +1
});

test("snapShape floors both radii of an ellipse at 1", () => {
  const s = snapShape({ type: "ellipse", center_x: 0, center_z: 0, radius: 4.6, radius_z: 0.2 });
  assert.deepEqual([s.radius, s.radius_z], [5, 1]);
});

test("snapShape rounds a circle centre and floors the radius at 1", () => {
  const s = snapShape({ type: "ellipse", center_x: 2.6, center_z: -1.4, radius: 0.3 });
  assert.deepEqual([s.center_x, s.center_z, s.radius], [3, -1, 1]);
});

test("snapShape carries height fields untouched", () => {
  const s = snapShape({ type: "polygon", vertices: [[0, 0], [4, 0], [4, 4]], height: 3, anchor_heights: [1, 2, 3], floor: 5 });
  assert.equal(s.height, 3);
  assert.deepEqual(s.anchor_heights, [1, 2, 3]);
  assert.equal(s.floor, 5);
});

test("an edit keeps the points a mesh was read with", () => {
  const points = [[1.5, 1.5, 6], [3.5, 2.5, 9]];
  const mesh = { type: "polygon", vertices: [[0, 0], [8, 0], [8, 8], [0, 8]], floor: 2, points };
  for (const edit of [s => translateShape(s, 3, 1), s => snapShape(s), s => scaleShape(s, 2, 2, [0, 0]), s => rotateShape(s, 90, [0, 0])])
    assert.deepEqual(edit(mesh).points, points);
});

test("an edit keeps the frames and the sides a shape was read with", () => {
  const frames = [[[1, 1, 4], [3, 1, 4], [3, 3, 4]]];
  const sides = { left: { setback: [3, 5], rise: [1, 3] } };
  const lofted = { type: "polygon", vertices: [[0, 0], [4, 0], [4, 4]], anchor_heights: [1, 2, 3], frames };
  const sided = { type: "polyline", vertices: [[0, 0], [8, 0]], radius: 2, sides };
  for (const edit of [s => translateShape(s, 1, 0), s => snapShape(s), s => scaleShape(s, 1, 1, [0, 0]), s => rotateShape(s, 0, [0, 0])]) {
    assert.deepEqual(edit(lofted).frames, frames);
    assert.deepEqual(edit(sided).sides, sides);
  }
});

// ── path (an open centerline + a half-width; the band is derived) ──────────────
const road = { type: "polyline", vertices: [[10, 40], [40, 40], [70, 40]], radius: 3 };

test("toRing polyline is the band around the centerline, closed", () => {
  const ring = toRing(road);
  assert.ok(ring.length > 4, "a band is more than the line it was drawn from");
  assert.deepEqual(ring[0], ring[ring.length - 1]);
  // Both long edges sit a radius off the line, so the band spans 2r across.
  const zs = ring.map(([, z]) => z);
  assert.equal(r6(Math.min(...zs)), 37);
  assert.equal(r6(Math.max(...zs)), 43);
});

test("toRing returns [] for a polyline with nowhere to go", () => {
  assert.deepEqual(toRing({ type: "polyline", vertices: [[10, 10]], radius: 3 }), []);
  assert.deepEqual(toRing({ type: "polyline", vertices: [[0, 0], [9, 0]], radius: 0 }), []);
});

test("toBounds polyline reaches the band, not the line", () => {
  // A fit that stopped at the clicked line would crop a wide path by its radius on both sides.
  const b = toBounds(road);
  assert.equal(r6(b.min_z), 37);
  assert.equal(r6(b.max_z), 43);
});

test("containsPoint polyline hits inside the band and misses outside it", () => {
  assert.equal(containsPoint(road, 40, 40), true);
  assert.equal(containsPoint(road, 40, 42), true);
  assert.equal(containsPoint(road, 40, 46), false);
  assert.equal(containsPoint(road, 5, 40), false);
});
