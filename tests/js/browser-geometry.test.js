// Every geometry script of the browser, held to the answer the C# gives. tests/fixtures/browser-geometry has one
// file per script C# has an answer for; PgmStudio.Export.Tests/BrowserGeometryTests.cs gives the answers in it.
//
// A case with a `browser` field is one the two answer differently: `browser` is what the script says, `why` where the
// difference comes from. Such a case fails once the script agrees, and then loses both fields.
// WRITE_BROWSER_GEOMETRY=1 writes `browser` for the cases that differ and takes it from those that agree.
import { test } from "node:test";
import assert from "node:assert/strict";
import { existsSync, readFileSync, readdirSync, writeFileSync } from "node:fs";

const scriptsAt = new URL("../../src/PgmStudio.Client/wwwroot/js/studio/geometry/", import.meta.url);
const fixturesAt = new URL("../fixtures/browser-geometry/", import.meta.url);
const writes = process.env.WRITE_BROWSER_GEOMETRY === "1";

const names = readdirSync(scriptsAt).filter(file => file.endsWith(".js")).map(file => file.slice(0, -3)).sort();
const modules = Object.fromEntries(await Promise.all(names.map(async name => [name, await import(new URL(`${name}.js`, scriptsAt))])));
const {
  polygon, polyline, simplify, transform, rasterize, symmetry, shape, stroke, boolean, islands,
  "outline-points": outlinePoints, "decompose-cut": decomposeCut, "region-convert": regionConvert,
} = modules;

// ── how an answer is written ───────────────────────────────────────────────────
/** A ring without its closing repeat: the browser's rings are closed, the C# ones open. */
const open = (ring) => {
  const [first, last] = [ring[0], ring[ring.length - 1]];
  return ring.length > 1 && first[0] === last[0] && first[1] === last[1] ? ring.slice(0, -1) : ring;
};
const xz = ({ x, z, y }) => [x, z ?? y];

/** Blocks as text: a row per z from the stated corner, # where a block stands. */
function picture(cells) {
  const held = new Set(cells.map(([x, z]) => `${x},${z}`));
  if (!held.size) return { x: 0, z: 0, rows: [] };
  const xs = cells.map(([x]) => x), zs = cells.map(([, z]) => z);
  const [minX, maxX, minZ, maxZ] = [Math.min(...xs), Math.max(...xs), Math.min(...zs), Math.max(...zs)];
  const rows = [];
  for (let z = minZ; z <= maxZ; z++) {
    let row = "";
    for (let x = minX; x <= maxX; x++) row += held.has(`${x},${z}`) ? "#" : ".";
    rows.push(row);
  }
  return { x: minX, z: minZ, rows };
}
const cellsOf = (keys) => [...keys].map(key => key.split(",").map(Number));
const blocks = (shapes) => cellsOf(rasterize.rasterizeShapes(shapes));

/** The blocks two halves hold together, which must not share one. */
function halves(pair) {
  if (!pair) return null;
  const [first, second] = pair.map(half => polygon.rasterisePolygon(half.exterior ?? half.vertices, half.holes));
  const all = [...first, ...second];
  assert.equal(new Set(all.map(String)).size, all.length, "the two halves share a block");
  return picture(all);
}

const orbit = ({ symmetry: { mode, centerX = 0, centerZ = 0 } }, image) =>
  symmetry.orbitAxes(mode).map(axis => image(axis, centerX, centerZ));

// ── the scripts asked ──────────────────────────────────────────────────────────
const answers = {
  polygon: {
    pointInRing: ({ at, ring }) => at.map(([x, z]) => polygon.pointInRing(x, z, ring)),
    ringSelfIntersects: ({ ring }) => polygon.ringSelfIntersects(ring),
    rasterisePolygon: ({ ring, holes }) => picture(polygon.rasterisePolygon(ring, holes)),
    clipHalfPlane: ({ ring, origin, normal }) => picture(polygon.rasterisePolygon(polygon.clipHalfPlane(ring, ...origin, ...normal))),
    polysOverlap: ({ first, second }) => polygon.polysOverlap([first], [second]),
  },
  simplify: {
    douglasPeucker: ({ points, tolerance }) => simplify.douglasPeucker(points, tolerance),
    simplifyRing: ({ ring, tolerance }) => simplify.simplifyRing(ring, tolerance),
  },
  transform: {
    buildTransform: ({ bbox, size, at }) => at.map(([x, z]) => xz(transform.buildTransform(bbox, ...size)(x, z))),
    buildInverseTransform: ({ bbox, size, at }) => at.map(([x, y]) => xz(transform.buildInverseTransform(bbox, ...size)(x, y))),
    toScreen: ({ viewport, at }) => at.map(([x, z]) => xz(transform.toScreen(x, z, viewport))),
  },
  rasterize: {
    rasterizeShapes: ({ shapes }) => picture(blocks(shapes)),
    rasterizeBoard: ({ shapes, groups, symmetry: { mode, centerX, centerZ } }) =>
      picture(cellsOf(rasterize.rasterizeBoard(shapes, groups, mode, centerX, centerZ))),
  },
  "outline-points": {
    edgeNear: ({ points, closed, at: [x, y], threshold }) =>
      outlinePoints.edgeNear(points, closed, { x, y }, { scale: 1, panX: 0, panY: 0 }, threshold)?.edge ?? null,
    withMidpoint: ({ points, closed, edge }) => outlinePoints.withMidpoint(points, edge, closed)?.points ?? null,
    withoutPoint: ({ points, closed, index }) => outlinePoints.withoutPoint(points, index, closed),
  },
  symmetry: {
    applySymmetry: (ask) => orbit(ask, (axis, cx, cz) => ask.at.map(([x, z]) => symmetry.applySymmetry(x, z, axis, cx, cz))),
    applySymmetryToBounds: (ask) => orbit(ask, (axis, cx, cz) => symmetry.applySymmetryToBounds(ask.bounds, axis, cx, cz)),
  },
  "decompose-cut": {
    enclosedVertices: ({ ring, lasso }) => decomposeCut.enclosedVertices(ring, lasso),
    polygonArea: ({ ring }) => decomposeCut.polygonArea(ring),
    splitPiece: ({ ring, holes, from, to, inside }) => halves(decomposeCut.splitPiece({ exterior: ring, holes }, from, to, inside)),
  },
  shape: {
    toRing: ({ shape: drawn }) => open(shape.toRing(drawn)),
    containsPoint: ({ shape: drawn, at }) => at.map(([x, z]) => shape.containsPoint(drawn, x, z)),
    toBounds: ({ shape: drawn }) => shape.toBounds(drawn),
    boundsOfShapes: ({ shapes }) => shape.boundsOfShapes(shapes),
    rectToPolygon: ({ shape: drawn }) => shape.rectToPolygon(drawn).vertices,
    translateBounds: ({ bounds, by }) => shape.translateBounds(bounds, ...by),
    translateShape: ({ shape: drawn, by }) => picture(blocks([shape.translateShape(drawn, ...by)])),
    rotateShape: ({ shape: drawn, quarters, pivot }) => open(shape.toRing(shape.rotateShape(drawn, quarters * Math.PI / 2, pivot))),
    scaleShape: ({ shape: drawn, from, to }) => open(shape.toRing(shape.scaleShape(drawn,
      (to.max_x - to.min_x) / (from.max_x - from.min_x), (to.max_z - to.min_z) / (from.max_z - from.min_z), [from.min_x, from.min_z]))),
    snapShape: ({ shape: drawn }) => shape.toBounds(shape.snapShape(drawn)),
    splitShape: ({ shape: drawn, cut: [from, to] }) => halves(shape.splitShape(drawn, from, to)),
  },
  polyline: {
    lineLength: ({ points }) => polyline.lineLength(points),
    nearestOnLine: ({ points, at }) => at.map(([x, z]) => {
      const near = polyline.nearestOnLine(points, x, z);
      return [near.distance, polyline.lineLength([...points.slice(0, near.edge), [near.x, near.z]])];
    }),
    distToSegment: ({ segment: [from, to], at }) => at.map(([x, z]) => polyline.distToSegment(x, z, ...from, ...to)),
  },
  "region-convert": {
    blockToExtentBounds: ({ block }) => regionConvert.blockToExtentBounds(...block),
    drawnBoundsFromBlocks: ({ blocks: [from, to] }) => regionConvert.drawnBoundsFromBlocks(...from, ...to),
    regionToBounds2d: ({ region }) => regionConvert.regionToBounds2d(flat(region)),
  },
  stroke: {
    strokeCenterline: ({ points }) => stroke.strokeCenterline(points),
    strokePath: (ask) => stroke.strokePath(ask),
    strokeRing: (ask) => open(stroke.strokeRing(ask)),
    valueNoise: ({ at }) => at.map(([x, z, seed, scale]) => stroke.valueNoise(x, z, seed, scale)),
  },
  boolean: {
    computeGroups: ({ shapes }) => boolean.computeGroups(shapes).groups
      .map(group => picture(polygon.rasterisePolygon(group.exterior, group.holes)))
      .sort((one, other) => leastColumn(one) - leastColumn(other)),
    computeMirrorPreview: ({ ring, symmetry: { mode, centerX = 0, centerZ = 0 } }) =>
      boolean.computeMirrorPreview([{ id: "drawn", mirrors: true, exterior: ring, holes: [] }], mode, centerX, centerZ).map(image => image.exterior),
  },
  islands: {
    geojsonToSimplified: ({ islands: found }) => picture(islands.normalizeIslands(found)
      .flatMap(({ simplified_polygon: { exterior, holes } }) => polygon.rasterisePolygon(exterior, holes))),
  },
};

/** The order C# lists columns in: by z, then x. */
const leastColumn = ({ x, z, rows }) => rows.length ? z * 100000 + x + rows[0].indexOf("#") : 0;

/** A region as the browser holds it, its places spread into one field an axis. */
function flat({ type, radius, bounds_2d: bounds, ...places }) {
  const region = { type, radius };
  for (const [name, place] of Object.entries({ ...bounds, ...places }))
    for (const [axis, value] of Object.entries(place ?? {})) region[name === "position" ? axis : `${name}_${axis}`] = value;
  return region;
}

/** What a script exports that no fixture asks, and why. */
const unasked = {
  boolean: {
    shapeToMultiPoly: "the vendored clipper's input", pointInGroup: "pointInRing over a ring and its holes",
    outlineKey: "the canvas's own bookkeeping", settleGroups: "the canvas's own bookkeeping", uniqueGroups: "the canvas's own bookkeeping",
    assignShapesToGroups: "the canvas's own bookkeeping", restoreGroupMeta: "the canvas's own bookkeeping",
  },
  "decompose-cut": {
    centroid: "C# takes no mean of corners", edgeMarkers: "C# finds that two lines cross and never where",
    geoPolys: "a change of form", deriveLaneRole: "no screen uses it", labelCut: "no screen uses it",
  },
  islands: { normalizeIslands: "asked with geojsonToSimplified" },
  "outline-points": { leastPoints: "asked with withoutPoint", edgeCount: "asked with edgeNear" },
  polygon: { pointInPoly: "asked with polysOverlap" },
  polyline: { distance: "asked with lineLength", stepToward: "held in polyline.test.js" },
  "region-convert": { sketchShapeToPgmRegion: "a change of form, and no screen uses it" },
  shape: {
    CIRCLE_POINTS: "asked with toRing", BEZIER_SAMPLES: "asked with toRing", circleToRing: "asked with toRing", sampleBezierEdge: "asked with toRing",
    SOLID_FOOTPRINTS: "held in solid-shape.test.js", SOLIDS_OF: "held in solid-shape.test.js", isSolid: "held in solid-shape.test.js",
    footprintOf: "held in solid-shape.test.js", asSolid: "C# changes no shape's kind", isAxisRect: "which grips the canvas draws",
    ringCentroid: "C# takes no mean of corners",
  },
  slope: { surfacePlane: "the browser alone turns a slope into heights", surfaceHeights: "the browser alone turns a slope into heights" },
  stroke: { SMOOTH_SAMPLES: "asked with strokeCenterline", DEFAULT_WANDER_LENGTH: "asked with strokePath", MAX_WANDER: "asked with strokePath" },
  symmetry: { orbitAxes: "asked with applySymmetry" },
  turn: {
    radians: "held in turn.test.js", angleAbout: "held in turn.test.js", turnBetween: "held in turn.test.js",
    ellipseRing: "asked with toRing, which rounds its points",
  },
};

function same(one, other) {
  if (typeof one === "number" && typeof other === "number") return Math.abs(one - other) <= 1e-9;
  if (one === null || other === null || typeof one !== "object" || typeof other !== "object") return one === other;
  const [keys, others] = [Object.keys(one), Object.keys(other)];
  return Array.isArray(one) === Array.isArray(other) && keys.length === others.length
    && keys.every(key => Object.hasOwn(other, key) && same(one[key], other[key]));
}

const rounded = (value) => typeof value === "number" ? Math.round(value * 1e12) / 1e12 + 0
  : Array.isArray(value) ? value.map(rounded)
  : value && typeof value === "object" ? Object.fromEntries(Object.entries(value).map(([key, inner]) => [key, rounded(inner)])) : value;

for (const name of names) {
  const file = new URL(`${name}.json`, fixturesAt);
  const cases = existsSync(file) ? JSON.parse(readFileSync(file, "utf8")) : [];

  for (const one of cases)
    test(`${name}.js, ${one.function}: ${one.name}`, () => {
      const said = answers[name][one.function](one.ask);
      if (writes) {
        if (same(said, one.answer)) { delete one.browser; delete one.why; }
        else { const why = one.why ?? ""; delete one.why; one.browser = rounded(said); one.why = why; }
      } else if ("browser" in one) {
        assert.ok(!same(said, one.answer), "the script gives the C# answer now: take `browser` and `why` out of the case");
        assert.deepEqual(rounded(said), one.browser, "the script gives neither the C# answer nor the one it was known to give");
        assert.ok(one.why, "a case that differs says where the difference comes from");
      } else if (!same(said, one.answer)) assert.deepEqual(rounded(said), one.answer);
    });

  test(`${name}.js: every export is asked or says why not`, () => {
    const asked = new Set(cases.map(one => one.function));
    const left = Object.keys(modules[name]).filter(key => !asked.has(key) && !unasked[name]?.[key]);
    assert.deepEqual(left, []);
  });

  if (writes && cases.length) test(`${name}.json is written`, () => writeFileSync(file, "[\n" + cases.map(one =>
    "  {\n" + Object.entries(one).map(([key, value]) => `    ${JSON.stringify(key)}: ${JSON.stringify(value)}`).join(",\n") + "\n  }").join(",\n") + "\n]\n"));
}
