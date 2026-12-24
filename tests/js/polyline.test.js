// Points and the lines between them (geometry/polyline.js), beyond the distances C# answers too: which edge the nearest
// point lies on, and the step from one point toward another.
import { test } from "node:test";
import assert from "node:assert/strict";
import { nearestOnLine, stepToward } from "../../src/PgmStudio.Client/wwwroot/js/studio/geometry/polyline.js";

const RUN = [[0, 0], [20, 0], [20, 20]];

test("the nearest point names its place and the point its edge ends at", () => {
  assert.deepEqual(nearestOnLine(RUN, 10, 4), { x: 10, z: 0, distance: 4, edge: 1 });
  assert.deepEqual(nearestOnLine(RUN, 24, 10), { x: 20, z: 10, distance: 4, edge: 2 });
});

test("a point as near to two edges is on the first, and a single point is no line", () => {
  assert.equal(nearestOnLine(RUN, 23, -4).edge, 1);
  assert.equal(nearestOnLine([[3, 3]], 0, 0), null);
  assert.equal(nearestOnLine([], 0, 0), null);
});

test("a step toward a point is one long, and none toward the point itself", () => {
  assert.deepEqual(stepToward([1, 1], [4, 5]), [0.6, 0.8]);
  assert.deepEqual(stepToward([4, 5], [4, 5]), [0, 0]);
});
