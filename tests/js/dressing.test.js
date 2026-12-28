// Placed dressing (dressing/dressing-doc.js + controllers/dressing-controller.js) — the half of the phase
// that has no server in it. What is worth asserting is the interaction: that a drag places one thing and
// ends when the button comes up, that a click drops a marker, and that the next thing placed inherits the
// settings the last one was given — which is what lets an author place a stand of ten oaks.
import { test } from "node:test";
import assert from "node:assert/strict";

import { DressingDoc, defaultPiece, isMarker, isRect, MAX_FOOTPRINT, onLayer, outlineRing, pieceAnchor, pieceReach, rectFootprint,
         translatePiece } from "../../src/PgmStudio.Client/wwwroot/js/studio/dressing/dressing-doc.js";
import { DressingController, DRESSING_TOOLS }
  from "../../src/PgmStudio.Client/wwwroot/js/studio/controllers/dressing-controller.js";
import { MIN_FOOTPRINT_SPAN } from "../../src/PgmStudio.Client/wwwroot/js/studio/shared/building.js";
import { layerAlpha, OFF_LAYER_ALPHA, paintDressing }
  from "../../src/PgmStudio.Client/wwwroot/js/studio/render/dressing-render.js";
import { recordingPainter } from "./_painter-stub.js";

// No handle layer and no viewport: the point grips are the one DOM-bearing part of the controller, and
// `refreshHandles` is a no-op without a layer — so everything below exercises the interaction, not the SVG.
const controller = (callbacks = {}) => {
  const doc = new DressingDoc();
  return { doc, tools: new DressingController(doc, null, null, callbacks) };
};

// A drag: press, trace, release — the whole interaction, and the reason there is no way to get stuck.
function drag(tools, tool, points) {
  tools.onMouseDown(points[0][0], points[0][1], tool);
  for (const [x, z] of points.slice(1)) tools.onMouseMove(x, z, tool);
  tools.onMouseUp();
}

// ── the document ──────────────────────────────────────────────────────────────
test("a fresh piece of each kind starts at the same numbers the server does", () => {
  assert.equal(defaultPiece("paint").label, "path");
  assert.deepEqual(defaultPiece("fluid"), { kind: "fluid", id: "", fluid: "water", radius: 3, depth: 2 });
  assert.equal(defaultPiece("paint").material.kind, "solid");
  // A tree and a boulder are put down with a click, so what is placed is a position and what stands there is
  // a recipe named from the library — empty until one is picked.
  assert.equal(defaultPiece("tree").recipe, "");
  assert.equal(defaultPiece("boulder").recipe, "");
  assert.equal(defaultPiece("tree").x, 0);
  assert.deepEqual(defaultPiece("flora").masks.map(mask => mask.to ?? mask.blocks?.[0] ?? mask.of), ["air", "grass block", 0.45, "tree"]);
  assert.throws(() => defaultPiece("unicorn"));
});

test("markers are points and the rest are areas", () => {
  assert.ok(isMarker("tree") && isMarker({ kind: "boulder" }));
  assert.ok(!isMarker("paint") && !isMarker({ kind: "flora" }));
  assert.deepEqual(pieceAnchor({ kind: "tree", x: 4, z: 9 }), [4, 9]);
  assert.deepEqual(pieceAnchor({ kind: "fluid", outline: { type: "polyline", vertices: [[0, 0], [10, 20]], radius: 3 } }), [5, 10]);
});

test("moving an area moves every point, so a drag keeps its shape", () => {
  const moved = translatePiece({ kind: "fluid", outline: { type: "polyline", vertices: [[0, 0], [10, 4]], radius: 3 } }, 3, -2);
  assert.deepEqual(moved.outline, { type: "polyline", vertices: [[3, -2], [13, 2]], radius: 3 });
  assert.deepEqual(translatePiece({ kind: "tree", x: 1, z: 1 }, 2, 2), { kind: "tree", x: 3, z: 3 });
});

test("a stored document round-trips, and a kind the client cannot draw is dropped", () => {
  const doc = DressingDoc.from({ pieces: [
    { kind: "tree", id: "d1", x: 1, z: 2 },
    { kind: "wormhole", id: "d2" },
  ] });
  assert.equal(doc.placements.length, 1);
  assert.equal(doc.toJSON().pieces[0].kind, "tree");
});

test("a cloud round-trips with the height, form and size it states, and moves as a marker", () => {
  const cloud = { kind: "cloud", id: "c1", x: 4, z: -6, y: 96, form: "bank", size: 12, seed: 3 };
  const doc = DressingDoc.from({ pieces: [cloud] });
  assert.deepEqual(doc.toJSON().pieces[0], cloud);
  assert.ok(isMarker(cloud));

test("a map's placement lines survive an editor load and save", () => {
  const placement = [{ id: "wider goal ring", for: ["tree"], masks: [{ kind: "blocks", of: "goal", side: "across", within: 12, not: true }] }];
  assert.deepEqual(DressingDoc.from({ pieces: [], placement }).toJSON().placement, placement);
  assert.equal("placement" in DressingDoc.from({ pieces: [] }).toJSON(), false);
});
  assert.deepEqual(translatePiece(cloud, 2, 1), { ...cloud, x: 6, z: -5 });
});

test("ids are minted for pieces that arrive without one, and never collide with the ones that have", () => {
  const doc = DressingDoc.from({ pieces: [{ kind: "tree", id: "d7", x: 0, z: 0 }, { kind: "tree", x: 1, z: 1 }] });
  const ids = doc.placements.map(p => p.id);
  assert.equal(new Set(ids).size, 2);
  const added = doc.add(defaultPiece("boulder"));
  assert.ok(!ids.includes(added.id));
});

// ── placing ───────────────────────────────────────────────────────────────────
test("a click drops one marker where it was clicked", () => {
  const { doc, tools } = controller();
  tools.onMouseDown(12, 34, DRESSING_TOOLS ? "dress:tree" : "");
  assert.equal(doc.placements.length, 1);
  assert.deepEqual([doc.placements[0].x, doc.placements[0].z], [12, 34]);
  assert.equal(doc.placements[0].kind, "tree");
});

test("a marker cannot be dropped into the void — it must land on terrain", () => {
  // A tree seats on the ground; the export refuses one placed on nothing, so the canvas refuses it first. The
  // terrain predicate the canvas supplies here says only the right half is land.
  const doc = new DressingDoc();
  const tools = new DressingController(doc, null, null, { onTerrain: (bx) => bx >= 0 });

  tools.onMouseDown(-10, 5, "dress:tree");     // over the void
  assert.equal(doc.placements.length, 0);           // nothing placed
  tools.onMouseDown(10, 5, "dress:boulder");   // over the land
  assert.equal(doc.placements.length, 1);
  assert.deepEqual([doc.placements[0].x, doc.placements[0].z], [10, 5]);
});

test("a drag places one route, and releasing is what ends it", () => {
  // The bug this replaced: a click-by-click path had no way to stop. Here the pointer-up *is* the end.
  const { doc, tools } = controller();
  drag(tools, "dress:paint", [[0, 0], [4, 2], [9, 6], [14, 4], [20, 8]]);
  assert.equal(doc.paint.length, 1);
  assert.equal(doc.paint[0].outline.type, "polyline");
  assert.ok(doc.paint[0].outline.vertices.length >= 2);
  assert.deepEqual(doc.paint[0].outline.vertices[0], [0, 0]);
  assert.deepEqual(doc.paint[0].outline.vertices.at(-1), [20, 8]);
});

test("a fluid channel is dragged as an open line, the same way a path is", () => {
  // Water shares the path's press-trace-release: an open route kept in draw order, not a closed ring.
  const { doc, tools } = controller();
  drag(tools, "dress:fluid", [[0, 0], [6, 3], [12, 2], [20, 6]]);
  assert.equal(doc.placements.length, 1);
  assert.equal(doc.placements[0].kind, "fluid");
  const { type, vertices, radius } = doc.placements[0].outline;
  assert.deepEqual([type, radius, doc.placements[0].radius], ["polyline", 3, undefined]);
  assert.ok(vertices.length >= 2);
  assert.deepEqual(vertices[0], [0, 0]);
  assert.deepEqual(vertices.at(-1), [20, 6]);
});

test("a route keeps its direction; an area is simplified as an outline", () => {
  const { doc, tools } = controller();
  drag(tools, "dress:paint", [[0, 0], [10, 0], [20, 0], [30, 0]]);
  const route = doc.paint[0].outline.vertices;
  assert.deepEqual(route[0], [0, 0]);
  assert.deepEqual(route.at(-1), [30, 0]);

  drag(tools, "dress:flora", [[0, 0], [10, 0], [10, 10], [0, 10], [0, 5]]);
  const cover = doc.paint[1];
  assert.equal(cover.outline.type, "polygon");
  assert.ok(cover.outline.vertices.length >= 3);
  assert.equal(cover.points, undefined);
});

test("a traced ground cover is a paint rule with an id of its own, while it takes air", () => {
  const { doc, tools } = controller();
  drag(tools, "dress:flora", [[0, 0], [10, 0], [10, 10], [0, 10]]);
  assert.equal(doc.placements.length, 0);
  assert.deepEqual([doc.paint[0].id, doc.paint[0].kind, doc.byId("cover-1").kind], ["cover-1", undefined, "flora"]);

  doc.setPaint([{ ...doc.paint[0], masks: doc.paint[0].masks.slice(0, 2) }]);
  assert.equal(doc.byId("cover-1").kind, "flora", "it still takes air");
  doc.setPaint([{ ...doc.paint[0], masks: doc.paint[0].masks.slice(1) }]);
  assert.equal(doc.byId("cover-1").kind, "paint");
  drag(tools, "dress:flora", [[40, 0], [50, 0], [50, 10], [40, 10]]);
  assert.equal(doc.paint[1].id, "cover-2");
});

test("a drag too short to be anything places nothing", () => {
  const { doc, tools } = controller();
  tools.onMouseDown(5, 5, "dress:paint");
  tools.onMouseUp();
  assert.equal(doc.pieces.length, 0);
});

test("two pieces of the same kind are two different pieces", () => {
  // Same knobs, different seed — or a stand of oaks would be one oak stamped ten times.
  const { doc, tools } = controller();
  tools.onMouseDown(0, 0, "dress:boulder");
  tools.onMouseDown(20, 20, "dress:boulder");
  assert.notEqual(doc.placements[0].seed, doc.placements[1].seed);
});

// ── editing ───────────────────────────────────────────────────────────────────
test("editing the selection carries into the next one placed", () => {
  // The whole point of the tool having settings: widen one channel and the next is already that wide.
  const { doc, tools } = controller();
  drag(tools, "dress:fluid", [[0, 0], [10, 0], [20, 0]]);
  const rough = { cell: 5, share: 0.2, seed: 1 };
  tools.updateSelected({ outline: { ...doc.placements[0].outline, radius: 6, rough }, depth: 4, shallows: 2 });

  drag(tools, "dress:fluid", [[0, 40], [10, 40], [20, 40]]);
  assert.equal(doc.placements[1].outline.radius, 6);
  assert.deepEqual([doc.placements[1].outline.rough, doc.placements[1].rough, doc.placements[1].shallows], [rough, undefined, undefined]);
  assert.deepEqual(doc.placements[1].outline.vertices[0], [0, 40]);
  assert.equal(doc.placements[1].depth, 4);
});

test("a click picks the piece under it, and the smallest one wins an overlap", () => {
  const { doc, tools } = controller();
  tools.onMouseDown(0, 0, "dress:tree");
  drag(tools, "dress:flora", [[-20, -20], [20, -20], [20, 20], [-20, 20]]);

  tools.onMouseDown(0, 0, "select");
  assert.equal(doc.byId(tools.selectedId).kind, "tree");   // the marker, not the area it stands in
  tools.onMouseDown(18, 18, "select");
  assert.equal(doc.byId(tools.selectedId).kind, "flora");
});

test("dragging a placed piece moves it, and a press with nothing under it clears the selection", () => {
  const { doc, tools } = controller();
  tools.onMouseDown(10, 10, "dress:tree");
  const id = tools.selectedId;

  tools.onMouseDown(10, 10, "select");
  tools.onMouseMove(16, 13, "select");
  tools.onMouseUp();
  assert.deepEqual([doc.byId(id).x, doc.byId(id).z], [16, 13]);

  tools.onMouseDown(200, 200, "select");
  assert.equal(tools.selectedId, null);
});

test("on a page that may not write, a piece is picked and nothing is placed, moved or reported changed", () => {
  let editable = true, changed = 0;
  const { doc, tools } = controller({ isEditable: () => editable, onChanged: () => changed++ });
  tools.onMouseDown(10, 10, "dress:tree");
  const id = tools.selectedId;
  changed = 0;
  editable = false;

  tools.onMouseDown(30, 30, "dress:tree");
  assert.equal(doc.placements.length, 1);

  tools.onMouseDown(10, 10, "select");
  assert.equal(tools.selectedId, id);
  tools.onMouseMove(16, 13, "select");
  tools.onMouseUp();
  assert.deepEqual([doc.byId(id).x, doc.byId(id).z], [10, 10]);
  assert.equal(changed, 0);
});

test("a placement ends its tool, so the next click picks the piece instead of dropping another", () => {
  // The bug this replaced: the tree tool stayed armed, so clicking the tree you just placed planted a second
  // one on top of it and there was no obvious way to pick one up.
  let placed = 0;
  const { tools } = controller({ onPlaced: () => placed++ });
  tools.onMouseDown(4, 4, "dress:tree");
  assert.equal(placed, 1);
  drag(tools, "dress:paint", [[0, 0], [10, 0], [20, 0]]);
  assert.equal(placed, 2);
  tools.updateSelected({ layer: "roof" });    // a knob edit is not a placement
  assert.equal(placed, 2);
});

test("a route's points are draggable one at a time — the band follows the line", () => {
  const { doc, tools } = controller();
  drag(tools, "dress:paint", [[0, 0], [10, 0], [20, 0]]);
  const id = tools.selectedId;
  const before = doc.byId(id).outline.vertices.length;

  assert.ok(tools.beginPointDrag(id, 1));
  tools.onHandleMove(10.4, 7.6);
  assert.ok(tools.onHandleUp());
  assert.deepEqual(doc.byId(id).outline.vertices[1], [10, 8]);   // block-snapped where the cursor was
  assert.equal(doc.byId(id).outline.vertices.length, before);    // dragging a point never adds or drops one
  assert.ok(!tools.onHandleUp());                      // the drag is over — nothing left to release
});

test("an area's outline is reshaped the same way, so a ground cover can be corrected in place", () => {
  const { doc, tools } = controller();
  drag(tools, "dress:flora", [[0, 0], [20, 0], [20, 20], [0, 20]]);
  const id = tools.selectedId;

  tools.beginPointDrag(id, 0);
  tools.onHandleMove(-12, -9);
  tools.onHandleUp();
  assert.deepEqual(doc.byId(id).outline.vertices[0], [-12, -9]);
});

const ROUND = { kind: "fluid", id: "pond", shape: "pool", outline: { type: "ellipse", center_x: 10, center_z: 4, radius: 6 } };
const CURVED = { kind: "fluid", shape: "pool", id: "bed", outline: { type: "polygon", vertices: [[0, 0], [10, 0], [10, 10], [0, 10]],
  controls: { 1: { out: [14, 4] }, 3: { in: [2, 14] } } } };

test("an area reads by its outline whatever that is drawn as, and moves whole", () => {
  assert.deepEqual(pieceAnchor(ROUND), [10, 4]);
  assert.deepEqual(translatePiece(ROUND, 3, -2).outline, { type: "ellipse", center_x: 13, center_z: 2, radius: 6 });
  assert.deepEqual(translatePiece(CURVED, 1, 2).outline.controls[1].out, [15, 6]);
  assert.deepEqual(outlineRing({ kind: "flora", outline: { type: "point", vertices: [[2.5, 3.5]] } }), [[2, 3], [3, 3], [3, 4], [2, 4]]);
  assert.equal(outlineRing({ kind: "flora" }).length, 0);
  const { doc, tools } = controller();
  doc.add(structuredClone(ROUND));
  tools.onMouseDown(12, 5, "select");
  assert.equal(tools.selectedId, "pond");
  assert.equal(tools.insertPoint(0), false, "an ellipse has no edge that takes a point");
});

test("a curved edge's handles follow their point through a drag, an insert and a removal", () => {
  const { doc, tools } = controller();
  doc.add(structuredClone(CURVED));
  tools.select("bed");
  tools.beginPointDrag("bed", 1);
  tools.onHandleMove(12, 1);
  tools.onHandleUp();
  assert.deepEqual(doc.byId("bed").outline.controls, { 1: { out: [16, 5] }, 3: { in: [2, 14] } });
  assert.ok(tools.insertPoint(0));
  tools.onHandleUp();
  assert.deepEqual(Object.keys(doc.byId("bed").outline.controls), ["2", "4"]);
  tools.beginPointDrag("bed", 2);
  tools.onHandleUp();
  assert.ok(tools.deleteSelectedPoint());
  assert.deepEqual(doc.byId("bed").outline.controls, { 3: { in: [2, 14] } });
});

test("a marker's grip drags it, and stops at the terrain edge like every other way of moving one", () => {
  const doc = new DressingDoc();
  const tools = new DressingController(doc, null, null, { onTerrain: (bx) => bx >= 0 });
  tools.onMouseDown(10, 10, "dress:tree");
  const id = tools.selectedId;

  tools.beginPointDrag(id, -1);      // -1 is the anchor: a marker has one point and it is where it stands
  tools.onHandleMove(24, 18);
  assert.deepEqual([doc.byId(id).x, doc.byId(id).z], [24, 18]);
  tools.onHandleMove(-30, 18);       // over the void — the drag simply doesn't follow
  assert.deepEqual([doc.byId(id).x, doc.byId(id).z], [24, 18]);
  tools.onHandleUp();
});

test("a point drag on a piece that is gone releases instead of throwing", () => {
  const { tools } = controller();
  tools.onMouseDown(0, 0, "dress:tree");
  const id = tools.selectedId;
  tools.beginPointDrag(id, -1);
  tools.deleteSelected();
  assert.ok(!tools.onHandleMove(5, 5));
  assert.ok(!tools.onHandleUp());
});

test("delete removes the selection and nothing else", () => {
  const { doc, tools } = controller();
  tools.onMouseDown(0, 0, "dress:tree");
  tools.onMouseDown(30, 30, "dress:boulder");
  assert.ok(tools.deleteSelected());
  assert.equal(doc.placements.length, 1);
  assert.equal(doc.placements[0].kind, "tree");
  assert.ok(!tools.deleteSelected());
});

// ── buildings: the third interaction ──────────────────────────────────────────
test("a building is a rectangle, and reads the same whichever corner it was dragged from", () => {
  assert.equal(isRect("house"), true);
  assert.equal(isRect("flora"), false);

  const forward = rectFootprint({ points: [[4, 6], [12, 14]] });
  assert.deepEqual(forward, { minX: 4, minZ: 6, width: 9, depth: 9 });
  assert.deepEqual(rectFootprint({ points: [[12, 14], [4, 6]] }), forward);
  assert.deepEqual(rectFootprint({ points: [[12, 6], [4, 14]] }), forward);
});

test("a rectangle under the least span any footprint takes is no footprint at all", () => {
  // MIN_FOOTPRINT_SPAN is the one law: a room's footprint is the single-wing case of a building's, so the
  // floor a wing is held to is the floor a room is held to.
  assert.equal(rectFootprint({ points: [[0, 0], [1, 8]] }), null);
  assert.equal(rectFootprint({ points: [[0, 0], [MIN_FOOTPRINT_SPAN - 2, 8]] }), null);   // one short
  assert.notEqual(rectFootprint({ points: [[0, 0], [MIN_FOOTPRINT_SPAN - 1, MIN_FOOTPRINT_SPAN - 1]] }), null);
  assert.equal(rectFootprint({ points: [[0, 0]] }), null);
});

test("a kind that names a library recipe starts with an empty key, never an inline object", () => {
  // The server reads `style` on a tree, a boulder and a building as a key into the document's registry, and
  // the inspector reads it as text; an object there is refused on save and throws in the inspector.
  for (const kind of ["tree", "boulder", "house"]) assert.equal(defaultPiece(kind, 0).recipe, "", kind);
});

test("dragging a building keeps two corners however far the pointer wandered", () => {
  // A rectangle's second corner is rewritten by every move where a traced outline appends one — otherwise a
  // wandering drag would store a hundred points the stamp has no use for.
  const { doc, tools } = controller();
  drag(tools, "dress:house", [[2, 3], [5, 6], [9, 4], [12, 9]]);

  assert.equal(doc.placements.length, 1);
  assert.equal(doc.placements[0].kind, "house");
  assert.equal(doc.placements[0].wings.length, 1);
  // A wing is stored as the server reads it — an AuthoredWing, corners under their own key, so the wing has
  // somewhere to state its storeys, roof and ridge.
  assert.equal(doc.placements[0].wings[0].corners.length, 2);
  assert.deepEqual(rectFootprint(doc.placements[0]), { minX: 2, minZ: 3, width: 11, depth: 7 });
});

test("a building drag too small to stand up places nothing", () => {
  const { doc, tools } = controller();
  drag(tools, "dress:house", [[4, 4], [5, 9]]);
  assert.equal(doc.placements.length, 0);
});

test("a building moves as a whole, corners together", () => {
  const moved = translatePiece({ kind: "house", wings: [{ corners: [[2, 3], [10, 9]] }] }, 5, -2);
  assert.deepEqual(moved.wings, [{ corners: [[7, 1], [15, 7]] }]);
});

test("moving a building keeps what each wing states about itself", () => {
  // The corners move; the spec is the wing's own statement and has nothing to do with where it stands.
  const moved = translatePiece(
    { kind: "house", wings: [{ corners: [[0, 0], [8, 6]], spec: { ridge: "AlongZ", storeysHigh: 2 } }] }, 3, 3);
  assert.deepEqual(moved.wings[0].corners, [[3, 3], [11, 9]]);
  assert.deepEqual(moved.wings[0].spec, { ridge: "AlongZ", storeysHigh: 2 });
});

test("a building of several wings moves every wing by the same delta", () => {
  const moved = translatePiece(
    { kind: "house", wings: [{ corners: [[0, 0], [10, 6]] }, { corners: [[0, 7], [6, 12]] }] }, 5, -2);
  assert.deepEqual(moved.wings,
    [{ corners: [[5, -2], [15, 4]] }, { corners: [[5, 5], [11, 10]] }]);
});

test("a building tool is a tool like any other", () => {
  assert.equal(DRESSING_TOOLS["dress:house"], "house");
  assert.equal(isMarker("house"), false);
  assert.deepEqual(defaultPiece("house").wings, []);
  assert.equal(defaultPiece("house").front, null);
});

test("a building larger than a small house is refused, and the canvas refuses the same one the stamp does", () => {
  assert.equal(MAX_FOOTPRINT, 192);
  assert.notEqual(rectFootprint({ points: [[0, 0], [11, 15]] }), null);   // 12x16, the largest there is
  assert.equal(rectFootprint({ points: [[0, 0], [11, 16]] }), null);      // 12x17
  assert.notEqual(rectFootprint({ points: [[0, 0], [15, 11]] }), null);   // the same rectangle turned
  assert.equal(rectFootprint({ points: [[0, 0], [19, 29]] }), null);      // 20x30, a building, not scenery
});

test("a building drag past the cap places nothing", () => {
  const { doc, tools } = controller();
  drag(tools, "dress:house", [[0, 0], [40, 40]]);
  assert.equal(doc.placements.length, 0);
});

test("a building of several wings anchors in the middle of the whole plan, not just the first wing", () => {
  // An L: a hall along x, and a cross wing off its west end — the same shape HousePieceTests.Ell() draws.
  const ell = { kind: "house", wings: [{ corners: [[0, 0], [10, 6]] }, { corners: [[0, 7], [6, 12]] }] };
  assert.deepEqual(pieceAnchor(ell), [5, 6]);   // middle of the box the whole plan spans, x:0-10, z:0-12
});

// ── the dressing layer draws, whatever a piece turns out to hold ────────────────
// The layer is painted in one pass, so one piece that throws takes every other piece down with it — which is
// how a wing shape the canvas did not recognise made the trees and boulders disappear along with the houses.

test("a joined building paints one silhouette, and each wing's outline inside it", () => {
  const painter = recordingPainter();
  const ell = { id: "h1", kind: "house", front: "south",
                wings: [{ corners: [[0, 0], [10, 6]] }, { corners: [[0, 7], [6, 12]], spec: { ridge: "AlongZ" } }] };

  paintDressing(painter, [ell], { selectedId: "h1", selectedWing: 1 });

  // One building, one filled silhouette: the wings are stamped as a single shell under one roof.
  const filled = painter.of("ring").filter(([, style]) => style.fill);
  assert.equal(filled.length, 1);
  const ring = filled[0][0];
  assert.equal(ring.length, 6, "an L has six corners");
  // The silhouette spans both wings and holds no point inside the notch the L cuts.
  const xs = ring.map(([x]) => x), zs = ring.map(([, z]) => z);
  assert.deepEqual([Math.min(...xs), Math.max(...xs)], [0, 11]);
  assert.deepEqual([Math.min(...zs), Math.max(...zs)], [0, 13]);
  assert.ok(!ring.some(([x, z]) => x === 11 && z === 13), "the notch is not filled in");

  // Each wing is outlined inside it, unfilled, so the seam shows; the picked one in the selection ink.
  const wings = painter.of("ring").filter(([, style]) => !style.fill);
  assert.equal(wings.length, 2);
  assert.deepEqual(wings[0][0], [[0, 0], [11, 0], [11, 7], [0, 7]]);
  assert.ok(wings[0][1].dash, "a wing that is not picked is dashed");
  assert.equal(wings[1][1].stroke, "var(--accent)");
});

test("wings that do not touch still paint an outline each", () => {
  const painter = recordingPainter();
  const apart = { id: "h2", kind: "house",
                  wings: [{ corners: [[0, 0], [9, 7]] }, { corners: [[40, 0], [49, 7]] }] };

  paintDressing(painter, [apart]);
  assert.equal(painter.of("ring").filter(([, style]) => style.fill).length, 2);
});

test("a building of one wing paints its one outline and nothing over it", () => {
  const painter = recordingPainter();
  paintDressing(painter, [{ id: "h3", kind: "house", wings: [{ corners: [[0, 0], [9, 7]] }] }], { selectedId: "h3" });
  assert.equal(painter.of("ring").length, 1);
});

test("a piece the canvas cannot read is skipped, and the pieces beside it still paint", () => {
  const painter = recordingPainter();
  const broken = { id: "bad", kind: "house", wings: [{ nonsense: true }] };
  const tree = { id: "t1", kind: "tree", x: 20, z: 20, height: 6 };

  assert.doesNotThrow(() => paintDressing(painter, [broken, tree]));
  assert.ok(painter.calls.length > 0, "the tree beside the unreadable building still drew");
});

// ── the storey a placement rests on ───────────────────────────────────────────
// A layer is the board's, not the piece's: whatever is placed lands on the storey being drawn on, the way a
// stroke lands on the active layer in any paint program.
test("a piece placed on a stated layer records it", () => {
  const doc = new DressingDoc().setLayer("upper");
  const placed = doc.add(defaultPiece("tree", 1));
  assert.equal(placed.layer, "upper");
  assert.equal(doc.toJSON().pieces[0].layer, "upper", "and it is what the layout stores");
});

test("a flat board names no layer, which is what an unstacked board has always meant", () => {
  const placed = new DressingDoc().add(defaultPiece("tree", 1));
  assert.equal(placed.layer, undefined);
});

test("a piece that already names a layer keeps it", () => {
  const doc = new DressingDoc().setLayer("upper");
  const placed = doc.add({ ...defaultPiece("boulder", 2), layer: "ground" });
  assert.equal(placed.layer, "ground", "an edit re-placing a piece does not move it to the storey on screen");
});

test("a stored layer survives a read", () => {
  const doc = DressingDoc.from({ pieces: [{ kind: "tree", id: "d1", layer: "upper", x: 0, z: 0 }] });
  assert.equal(doc.placements[0].layer, "upper");
});

// ── which storey a piece is drawn on ───────────────────────────────────────────
// A stacked board's pieces are all drawn, and the ones on another storey dimmed, so a gallery-floor tree and
// the roof tree over it read as two floors rather than one plane. A dimmed piece is context: a click reaches
// only the storey being drawn on, the way another layer's shapes ghost and are not picked.
test("a piece on the active storey draws at full strength, one on another storey dimmed", () => {
  assert.equal(layerAlpha({ kind: "tree", layer: "roof" }, "roof"), 1);
  assert.equal(layerAlpha({ kind: "tree", layer: "gallery" }, "roof"), OFF_LAYER_ALPHA);
  assert.ok(OFF_LAYER_ALPHA > 0 && OFF_LAYER_ALPHA < 1, "dimmed, not hidden");
});

test("a piece naming no storey, or a board with none active, is never dimmed", () => {
  assert.equal(layerAlpha({ kind: "tree" }, "roof"), 1, "an unlayered piece rests on the top surface");
  assert.equal(layerAlpha({ kind: "tree", layer: "gallery" }, ""), 1);
  assert.ok(onLayer({ kind: "tree" }, "roof"));
});

test("the dressing layer dims every ring of a piece on another storey, and only that piece", () => {
  const painter = recordingPainter();
  const here = { id: "t1", kind: "tree", x: 0, z: 0, height: 6, layer: "roof" };
  const below = { id: "t2", kind: "tree", x: 40, z: 0, height: 6, layer: "gallery" };
  paintDressing(painter, [here, below], { activeLayer: "roof" });
  const [first, second] = painter.of("ring").map(call => call[1].alpha);
  assert.equal(first, 1);
  assert.equal(second, OFF_LAYER_ALPHA);
});

test("a click picks only a piece on the storey being drawn on", () => {
  const { doc, tools } = controller();
  doc.setLayer("gallery");
  const under = doc.add({ ...defaultPiece("tree", 1), x: 10, z: 10 });
  doc.setLayer("roof");
  tools.onMouseDown(10, 10, "select");
  assert.equal(tools.selectedId, null, "the gallery tree under the roof is not reached from the roof");
  doc.setLayer("gallery");
  tools.onMouseDown(10, 10, "select");
  assert.equal(tools.selectedId, under.id);
});

test("moving a selected piece to another storey writes its layer, and the next one placed still takes the active storey", () => {
  const { doc, tools } = controller();
  doc.setLayer("roof");
  tools.onMouseDown(10, 10, "dress:tree");
  const moved = tools.updateSelected({ layer: "gallery" });
  assert.equal(moved.layer, "gallery");
  assert.equal(doc.toJSON().pieces[0].layer, "gallery", "and it is what the layout stores");

  tools.onMouseDown(30, 30, "dress:tree");
  assert.equal(doc.placements[1].layer, "roof", "a storey is where one piece rests, not a starting value");
});

// ── a building's wings ────────────────────────────────────────────────────────
// A building is one rectangle or several touching ones. A wing is added the way a point is added to an outline:
// the pointer near the middle of a free wall shows the insert marker, and a press there adds a wing along that
// wall, five deep, shrunk to what fits. What is asserted is the wing it adds and that a wing's going never
// leaves two buildings.

/** Place a building at a rectangle, returning its id. */
function building(tools, doc, [x0, z0], [x1, z1]) {
  drag(tools, "dress:house", [[x0, z0], [x1, z1]]);
  return doc.placements[doc.placements.length - 1].id;
}

test("a press on a free wall adds a wing the wall's length and five deep, and picks it", () => {
  const { doc, tools } = controller();
  const hall = building(tools, doc, [0, 0], [9, 7]);
  tools.select(hall);
  tools.onPointerHover(10.2, 4, "select");

  assert.deepEqual(tools.addWing(), { done: "added", wings: 2 });
  assert.deepEqual(doc.byId(hall).wings[1].corners, [[10, 0], [14, 7]]);
  assert.equal(tools.selectedWing, 1);
});

test("a wing added off a wall fits the least span between the buildings, and none where less is free", () => {
  for (const [beside, corners] of [[15, [[10, 0], [14, 7]]], [14, null]]) {
    const { doc, tools } = controller();
    const hall = building(tools, doc, [0, 0], [9, 7]);
    building(tools, doc, [beside, 0], [21, 7]);
    tools.select(hall);
    tools.onPointerHover(10.2, 4, "select");

    const added = tools.addWing();
    if (corners) assert.deepEqual(doc.byId(hall).wings[1].corners, corners);
    else assert.ok(added.refused);
  }
});

test("a press far from every wall adds nothing", () => {
  const { doc, tools } = controller();
  const hall = building(tools, doc, [0, 0], [9, 7]);
  tools.select(hall);
  tools.onPointerHover(40, 40, "select");

  assert.ok(tools.addWing().refused);
  assert.equal(doc.byId(hall).wings.length, 1);
});

test("a press on a wing picks that wing", () => {
  const { doc, tools } = controller();
  const hall = building(tools, doc, [0, 0], [9, 7]);
  tools.select(hall);
  tools.onPointerHover(10.2, 4, "select");
  tools.addWing();
  tools.onMouseUp();

  tools.onMouseDown(2, 2, "select");
  tools.onMouseUp();
  assert.equal(tools.selectedWing, 0);
  tools.onMouseDown(12, 2, "select");
  tools.onMouseUp();
  assert.equal(tools.selectedWing, 1);
});

test("a wing is deleted, but never the last one nor one the others meet through", () => {
  const { doc, tools } = controller();
  const hall = building(tools, doc, [0, 0], [9, 7]);
  tools.select(hall);
  assert.ok(tools.deleteWing(0).refused, "a building keeps a wing");

  doc.update(hall, { wings: [
    { corners: [[0, 0], [9, 7]] }, { corners: [[10, 0], [14, 7]] }, { corners: [[15, 0], [19, 7]] },
  ] });
  assert.ok(tools.deleteWing(1).refused, "the outer wings would no longer meet");
  assert.deepEqual(tools.deleteWing(2), { done: "deleted", wings: 2 });
  assert.equal(doc.byId(hall).wings.length, 2);
});

test("a wing's spec is set on that wing alone", () => {
  const { doc, tools } = controller();
  const hall = building(tools, doc, [0, 0], [9, 7]);
  doc.update(hall, { wings: [{ corners: [[0, 0], [9, 7]] }, { corners: [[10, 0], [14, 7]] }] });
  tools.select(hall);

  tools.updateWing(1, { ridge: "alongZ", storeysHigh: 1 });
  assert.deepEqual(doc.byId(hall).wings[1].spec, { ridge: "alongZ", storeysHigh: 1 });
  assert.equal(doc.byId(hall).wings[0].spec, undefined);
});

test("a building is not dragged onto another building's ground", () => {
  const { doc, tools } = controller();
  const still = building(tools, doc, [0, 0], [9, 7]);
  const moving = building(tools, doc, [20, 0], [29, 7]);
  const before = JSON.stringify(doc.byId(moving).wings);

  // Grab the moving building and push it straight through the standing one.
  tools.onMouseDown(25, 4, "select");
  for (let step = 1; step <= 20; step++) tools.onMouseMove(25 - step, 4, "select");
  tools.onMouseUp();

  const after = doc.byId(moving).wings;
  assert.notEqual(JSON.stringify(after), before, "the drag still moves it as far as it legally goes");
  const west = Math.min(after[0].corners[0][0], after[0].corners[1][0]);
  assert.ok(west > 9, `stopped against the standing building, not through it (reached x=${west})`);
  assert.equal(doc.placements.length, 2);
  assert.equal(doc.byId(still).wings.length, 1);
});

// ── the recipe registry ───────────────────────────────────────────────────────
// A tree and a boulder are a click, so what is placed is a position and what stands there is a recipe the
// document names once. The registry rides with the placements, because a key naming no recipe is a refusal
// and the document is the only thing that can carry both halves.

test("a pulled recipe is stated once however many placements name it", () => {
  const doc = new DressingDoc();
  doc.pull("oak-10", { kind: "tree", species: "oak", height: 10 });
  doc.add({ ...defaultPiece("tree", 1), recipe: "oak-10", x: 0, z: 0 });
  doc.add({ ...defaultPiece("tree", 2), recipe: "oak-10", x: 9, z: 0 });

  const stored = doc.toJSON();
  assert.equal(stored.pieces.length, 2);
  assert.equal(Object.keys(stored.recipes).length, 1);
  assert.equal(stored.recipes["oak-10"].height, 10);
  assert.deepEqual(stored.pieces.map(p => p.recipe), ["oak-10", "oak-10"]);
});

test("a house names a form and a paint, and a paint no house names is dropped", () => {
  const doc = new DressingDoc();
  const rules = [{ id: "wall", material: { kind: "solid", id: 45 }, masks: [{ kind: "blocks", parts: ["wall"] }] }];
  assert.equal(doc.pullPaint("brick", rules), "brick");
  assert.equal(doc.pullPaint("other", structuredClone(rules)), "brick");
  assert.equal(doc.pullPaint("brick", []), "brick-2");
  assert.deepEqual(doc.recipes, {});
  doc.prune();
  assert.deepEqual(doc.paints, {});
});

test("pulling the same recipe again is the entry already held", () => {
  const doc = new DressingDoc();
  const oak = { kind: "tree", species: "oak", height: 10 };
  assert.equal(doc.pull("oak-10", oak), "oak-10");
  doc.add({ ...defaultPiece("tree", 1), recipe: "oak-10" });

  // The same recipe, arriving as a fresh object with its fields written in another order.
  assert.equal(doc.pull("oak-10", { height: 10, species: "oak", kind: "tree" }), "oak-10");
  assert.equal(Object.keys(doc.toJSON().recipes).length, 1);
});

test("a recipe already held answers its own key however the row pulling it is named", () => {
  const doc = new DressingDoc();
  doc.pull("oak-10", { kind: "tree", species: "oak", height: 10 });
  // A second library row, named differently and made of the same thing, is not a second recipe.
  assert.equal(doc.pull("my-oak", { kind: "tree", species: "oak", height: 10 }), "oak-10");
  assert.deepEqual(Object.keys(doc.recipes), ["oak-10"]);
});

test("two library rows sharing a name are two recipes, and the first keeps its placements", () => {
  const doc = new DressingDoc();
  assert.equal(doc.pull("oak", { kind: "tree", species: "oak", height: 10 }), "oak");
  doc.add({ ...defaultPiece("tree", 1), recipe: "oak" });

  // A different row, and the display name the author gave it is one the registry already holds.
  assert.equal(doc.pull("oak", { kind: "tree", species: "oak", height: 22 }), "oak-2");
  assert.equal(doc.pull("oak", { kind: "tree", species: "birch", height: 22 }), "oak-3");

  // What the placement already down is made of did not move.
  assert.equal(doc.recipes["oak"].height, 10);
  assert.equal(doc.recipes["oak-2"].height, 22);
  assert.equal(doc.placements[0].recipe, "oak");
});

test("a pull states nothing without a name or a recipe", () => {
  const doc = new DressingDoc();
  assert.equal(doc.pull("", { kind: "tree" }), null);
  assert.equal(doc.pull("oak", null), null);
  assert.equal(Object.keys(doc.recipes).length, 0);
});

test("a document with no recipes writes no registry", () => {
  const { doc, tools } = controller();
  drag(tools, "dress:stroke", [[0, 0], [5, 0]]);
  assert.equal(doc.toJSON().recipes, undefined);
});

test("a stored registry round-trips", () => {
  const doc = new DressingDoc();
  doc.pull("cairn-3", { kind: "boulder", form: "cairn", size: 3 });
  doc.add({ ...defaultPiece("boulder", 1), recipe: "cairn-3" });
  const back = DressingDoc.from(doc.toJSON());
  assert.equal(back.recipes["cairn-3"].form, "cairn");
  assert.equal(back.pieces[0].recipe, "cairn-3");
});

test("pruning drops the recipes nothing names", () => {
  const doc = new DressingDoc();
  doc.pull("kept", { kind: "tree", height: 10 });
  doc.pull("tried-and-moved-off", { kind: "tree", height: 30 });
  doc.add({ ...defaultPiece("tree", 1), recipe: "kept" });

  doc.prune();
  assert.deepEqual(Object.keys(doc.recipes), ["kept"]);
});

test("a marker's reach is its recipe's, so the hit test follows what stands there", () => {
  const doc = new DressingDoc();
  doc.pull("tall", { kind: "tree", species: "oak", height: 40 });
  const small = { ...defaultPiece("tree", 1), recipe: "" };
  const tall = { ...defaultPiece("tree", 2), recipe: "tall" };

  assert.equal(pieceReach(small, doc.recipes), Math.max(3, 12 * 0.35));
  assert.equal(pieceReach(tall, doc.recipes), 40 * 0.35);
});

test("a stated recipe is a marker whose reach is the widest offset of its parts", () => {
  const styles = { cart: { kind: "blocks", parts: [{ name: "hull", blocks: [[0, 0, 0, 5, 0], [-6, 0, 2, 5, 0]] }, { name: "mast", blocks: [[1, 3, 4, 85, 0]] }] } };
  const placed = { kind: "object", id: "s", x: 4, z: 4, seed: 0, recipe: "cart" };

  assert.ok(isMarker(placed));
  assert.equal(pieceReach(placed, styles), 6);
  assert.equal(pieceReach({ ...placed, recipe: "" }, styles), 2);
});

test("a recipe that does not mirror is drawn once", () => {
  const drawn = (mirrors) => {
    const painter = recordingPainter();
    const crate = { id: "c", kind: "object", x: 4, z: 4, turn: 0, recipe: "crate", ...(mirrors === undefined ? {} : { mirrors }) };
    const recipes = { crate: { kind: "blocks", parts: [{ name: "body", blocks: [[0, 0, 0, 5, 0]] }] } };
    paintDressing(painter, [crate], { recipes, order: 2, mirrorPoint: (x, z, k) => (k ? [-x, z] : [x, z]) });
    return painter.of("ring").length;
  };
  assert.equal(drawn(undefined), 2 * drawn(false));
  assert.ok(drawn(false) > 0);
});
