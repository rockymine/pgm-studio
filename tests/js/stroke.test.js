// The band a drawn line stands for (geometry/stroke.js) — and, above all, that it is the same band the C#
// side builds. The two implementations exist because the canvas redraws a path's outline on every pointer
// move and a round trip per frame is not a preview; the moment they disagree, the route an author drags
// stops matching the route the map paves. browser-geometry.test.js holds the two to the same answers.
import { test } from "node:test";
import assert from "node:assert/strict";

import { strokeRing, strokeCenterline, SMOOTH_SAMPLES }
  from "../../src/PgmStudio.Client/wwwroot/js/studio/geometry/stroke.js";

const line = (radius, extra = {}) => ({ points: [[0, 0], [40, 0]], radius, ...extra });
const bent = (extra = {}) => ({ points: [[0, 0], [20, 0], [30, 20], [50, 24]], radius: 5, ...extra });

// ── the band ──────────────────────────────────────────────────────────────────
test("a straight line becomes a closed band of the width asked for", () => {
  const ring = strokeRing(line(4));
  assert.ok(ring.length > 3);
  assert.deepEqual(ring[0], ring[ring.length - 1]);          // closed, the toRing convention
  assert.equal(Math.min(...ring.map(([, z]) => z)), -4);
  assert.equal(Math.max(...ring.map(([, z]) => z)), 4);
  assert.equal(Math.min(...ring.map(([x]) => x)), 0);        // square ends, not round caps
  assert.equal(Math.max(...ring.map(([x]) => x)), 40);
});

test("a round-ended line closes each end with a half circle of its half-width", () => {
  const ring = strokeRing(line(4, { ends: "round" }));
  assert.deepEqual(ring[0], ring[ring.length - 1]);
  assert.ok(Math.abs(Math.min(...ring.map(([x]) => x)) + 4) < 1e-9);
  assert.ok(Math.abs(Math.max(...ring.map(([x]) => x)) - 44) < 1e-9);
  assert.ok(ring.every(([x, z]) => Math.hypot(x - Math.min(Math.max(x, 0), 40), z) <= 4 + 1e-9));
});

test("a line with nowhere to go is no band", () => {
  assert.deepEqual(strokeRing({ points: [[5, 5]], radius: 3 }), []);
  assert.deepEqual(strokeRing(line(0)), []);
});

test("two drawn points are densified along the line they drew", () => {
  // No curve to sample, but a varying width needs somewhere to vary — and the endpoints must not move.
  const curve = strokeCenterline([[0, 0], [40, 0]]);
  assert.equal(curve.length, SMOOTH_SAMPLES + 1);
  assert.deepEqual(curve[0], [0, 0]);
  assert.deepEqual(curve[curve.length - 1], [40, 0]);
  assert.ok(curve.every(([, z]) => z === 0));
});

test("three drawn points smooth into SMOOTH_SAMPLES per segment", () => {
  const curve = strokeCenterline([[0, 0], [20, 0], [30, 20]]);
  assert.equal(curve.length, 2 * SMOOTH_SAMPLES + 1);        // two segments sampled, plus the final point
});

// ── edges ─────────────────────────────────────────────────────────────────────
const widthAcross = (ring, x) => {
  const at = ring.filter(([px]) => Math.abs(px - x) < 0.5).map(([, z]) => z);
  return at.length < 2 ? 0 : Math.max(...at) - Math.min(...at);
};

test("a tapered path is widest in the middle and thinnest at its ends", () => {
  const ring = strokeRing(line(6, { ends: "tapered" }));
  assert.ok(widthAcross(ring, 20) > widthAcross(ring, 2));
  assert.ok(widthAcross(ring, 20) > widthAcross(ring, 38));
  assert.ok(Math.abs(widthAcross(ring, 20) - 12) < 0.2);
});

test("a bend does not pinch the band", () => {
  const ring = strokeRing(bent());
  for (const [px, pz] of strokeCenterline(bent().points)) {
    const nearest = Math.min(...ring.map(([x, z]) => Math.hypot(x - px, z - pz)));
    assert.ok(nearest > 4, `pinched to ${nearest} at ${px},${pz}`);
  }
});
