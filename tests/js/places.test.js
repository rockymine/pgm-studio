// The places over the sketch canvas (render/sketch-render.js): which one a click picks, and what each outline is drawn with.
import { test } from "node:test";
import assert from "node:assert/strict";
import { paintPlaces, placeAt } from "../../src/PgmStudio.Client/wwwroot/js/studio/render/sketch-render.js";

const PLACES = [
  { id: "yard", name: "Yard", outline: { type: "rectangle", min_x: 0, min_z: 0, max_x: 20, max_z: 20 } },
  { id: "pond", name: "Pond", outline: { type: "ellipse", center_x: 60, center_z: 10, radius: 10, radius_z: 4 } },
  { id: "bay", name: "Bay", outline: { type: "polygon", vertices: [[100, 0], [110, 0], [110, 10], [100, 10]],
                                       controls: { 0: { out: [103, -8] }, 1: { in: [107, -8] } } } },
  { id: "road", name: "Road", outline: { type: "polyline", vertices: [[0, 50], [40, 50]], radius: 2 } },
  { id: "mark", name: "Mark", outline: { type: "point", vertices: [[10.5, 10.5]] }, reach: 2 },
];
const picked = (x, z) => placeAt(PLACES, x, z, 3)?.id ?? null;

test("a click picks the place whose outline holds it, the last drawn first", () => {
  assert.equal(picked(2, 2), "yard");
  assert.equal(picked(11, 12), "mark");
  assert.equal(picked(68, 10), "pond");
  assert.equal(picked(60, 16), null);
  assert.equal(picked(105, -4), "bay");
  assert.equal(picked(105, -7), null);
  assert.equal(picked(20, 52), "road");
  assert.equal(picked(20, 54), null);
  assert.equal(placeAt(null, 0, 0, 3), null);
});

test("a point is a dot, a line a stroke and every area a ring, each under its name", () => {
  const drawn = [];
  const record = (kind) => (first) => drawn.push([kind, Array.isArray(first) ? first.length : first]);
  paintPlaces({ dot: record("dot"), polyline: record("line"), ring: record("ring"), text: record("name") }, PLACES);
  assert.deepEqual(drawn.map(([kind]) => kind), ["ring", "name", "ring", "name", "ring", "name", "line", "name", "dot", "name"]);
  assert.ok(drawn[4][1] > 5, "a curved edge is drawn through more points than its corners");
});
