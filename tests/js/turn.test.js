// Angles about a point (geometry/turn.js), turning from +x toward +z.
import { test } from "node:test";
import assert from "node:assert/strict";
import { angleAbout, ellipseRing, radians, turnBetween } from "../../src/PgmStudio.Client/wwwroot/js/studio/geometry/turn.js";

const near = (one, other) => assert.ok(Math.abs(one - other) < 1e-9, `${one} is not ${other}`);

test("an angle about a point grows from +x toward +z", () => {
  near(angleAbout([5, 5], 9, 5), 0);
  near(angleAbout([5, 5], 5, 9), radians(90));
  near(angleAbout([5, 5], 5, 1), radians(-90));
});

test("the way between two angles is the shorter one, over the seam as well", () => {
  near(turnBetween(radians(170), radians(-170)), radians(20));
  near(turnBetween(radians(-170), radians(170)), radians(-20));
  near(turnBetween(radians(10), radians(40)), radians(30));
});

test("an ellipse keeps its radii when it is turned", () => {
  const [first, second] = ellipseRing(10, 20, 6, 2, 90, 4);
  near(first[0], 10); near(first[1], 26);
  near(second[0], 8); near(second[1], 20);
});
