// A room's house shaped in Layout (controllers/room-house-controller.js): which room and wing a building shape
// is, the wing a click on a free wall adds — five deep, shrunk to the room's region, refused where none fits — and
// the chests and seats dragged inside it.
import { test } from "node:test";
import assert from "node:assert/strict";

import { RoomHouseController, cellMoved, cellsCarried }
  from "../../src/PgmStudio.Client/wwwroot/js/studio/controllers/room-house-controller.js";
import { wingOf } from "../../src/PgmStudio.Client/wwwroot/js/studio/shared/pick.js";
import { TRANSFORM_CORNERS, TRANSFORM_EDGES }
  from "../../src/PgmStudio.Client/wwwroot/js/studio/render/canvas-chrome.js";

// A spawn region 0..20 square with its room's wing at 2..12 × 2..18, max-exclusive as the canvas holds them.
const shapes = () => [
  { id: "spawn-red", role: "spawn", min_x: 0, min_z: 0, max_x: 20, max_z: 20 },
  { id: "spawn-red-building", role: "building", min_x: 2, min_z: 2, max_x: 12, max_z: 18 },
];

function controller(structural, edited) {
  const tools = new RoomHouseController(null, () => ({ scale: 1, panX: 0, panY: 0 }), () => structural, {
    onEdited: (room, wings) => edited.push({ room, wings }),
    onDoorsEdited: (room, doors) => edited.push({ room, doors }),
    onRefused: (sentence) => edited.push({ refused: sentence }),
  });
  tools.setEnabled(true);
  tools.refresh("spawn-red-building");
  return tools;
}

test("a building shape names its room and which wing of the house it is", () => {
  assert.deepEqual(wingOf("spawn-red-building"), { room: "spawn-red", wing: 0 });
  assert.deepEqual(wingOf("wool-lime-building-3"), { room: "wool-lime", wing: 2 });
  assert.equal(wingOf("spawn-red"), null);
});

test("a click on the middle of a free wall adds a wing five deep along it, the room's first", () => {
  const edited = [];
  const tools = controller(shapes(), edited);
  tools.onPointerHover(12, 10);          // the east wall, x = 12
  tools.addWing();
  assert.equal(edited.length, 1);
  assert.equal(edited[0].room, "spawn-red");
  assert.deepEqual(edited[0].wings[0], { min_x: 2, min_z: 2, max_x: 12, max_z: 18 });
  assert.deepEqual(edited[0].wings[1], { min_x: 12, min_z: 2, max_x: 17, max_z: 18 });
});

test("a wing is shrunk to the room's region, and refused where less than a wing fits", () => {
  const edited = [];
  const near = shapes();
  near[1] = { ...near[1], max_x: 17 };   // three blocks between the east wall and the region's edge
  const tools = controller(near, edited);
  tools.onPointerHover(17, 10);
  tools.addWing();
  assert.deepEqual(edited, [{ refused: "There is no room for a wing off that wall." }]);

  const roomy = shapes();
  roomy[1] = { ...roomy[1], max_x: 14 };  // six blocks: the wing takes five
  const fits = [];
  const wide = controller(roomy, fits);
  wide.onPointerHover(14, 10);
  wide.addWing();
  assert.deepEqual(fits[0].wings[1], { min_x: 14, min_z: 2, max_x: 19, max_z: 18 });
});

test("an edge of the picked wing drags that side alone, and a corner both, held to the region", () => {
  const edited = [];
  const structural = shapes();
  const tools = controller(structural, edited);
  tools.grab(TRANSFORM_EDGES.find(grip => grip.key === "e"));
  tools.onHandleMove(15.4, 0);
  tools.onHandleUp();
  assert.deepEqual(edited[0].wings[0], { min_x: 2, min_z: 2, max_x: 15, max_z: 18 });

  tools.grab(TRANSFORM_CORNERS.find(grip => grip.key === "nw"));
  tools.onHandleMove(-5, 6);
  tools.onHandleUp();
  assert.deepEqual(edited[1].wings[0], { min_x: 0, min_z: 6, max_x: 15, max_z: 18 }, "the corner stops at the region's edge");
});

test("nothing is offered while house editing is off", () => {
  const edited = [];
  const tools = controller(shapes(), edited);
  tools.setEnabled(false);
  tools.onPointerHover(12, 10);
  tools.addWing();
  assert.deepEqual(edited, []);
});

// ── doors ────────────────────────────────────────────────────────────────────────────────────────────────────

const wings = [{ min_x: 2, min_z: 2, max_x: 12, max_z: 18 }];

test("a press on a free wall states a door on its outer edge, centred on the block pressed", () => {
  const edited = [];
  const tools = controller(shapes(), edited);
  tools.setDoors("spawn-red", [{ edge: "north" }]);
  assert.equal(tools.toggleDoorAt(12.2, 9.7), true);   // the east wall, x = 12
  assert.deepEqual(edited.at(-1).doors, [{ edge: "north" }, { edge: "east", x: 12, z: 9.5 }]);
});

test("a press on a door already cut takes it away, and the last door stays", () => {
  const edited = [];
  const tools = controller(shapes(), edited);
  tools.setDoors("spawn-red", [{ edge: "east", x: 12, z: 9.5 }, { edge: "north" }]);
  tools.toggleDoorAt(12.1, 10.6);                      // a block along the same wall
  assert.deepEqual(edited.at(-1).doors, [{ edge: "north" }]);

  tools.setDoors("spawn-red", [{ edge: "north" }]);
  tools.toggleDoorAt(7, 2);                             // the centred door on the north wall
  assert.deepEqual(edited.at(-1), { refused: "A room keeps at least one door." });
});

test("a press away from every wall is not about a door", () => {
  const edited = [];
  const tools = controller(shapes(), edited);
  tools.setDoors("spawn-red", [{ edge: "north" }]);
  assert.equal(tools.toggleDoorAt(40, 40), false);   // further than the wall reach from every wall
  assert.equal(edited.length, 0);
});

test("a door is drawn where the stamper cuts it: on the free wall holding it, nearest its line", async () => {
  const { doorPoint } = await import("../../src/PgmStudio.Client/wwwroot/js/studio/controllers/room-house-controller.js");
  // Centred on the room's wing's side.
  assert.deepEqual(doorPoint({ edge: "south" }, wings), { x: 7, z: 18 });
  // Stated on the region's edge, a block out from the wall: drawn on the wall.
  assert.deepEqual(doorPoint({ edge: "west", x: 0, z: 6.5 }, wings), { x: 2, z: 6.5 });
  // A second wing along the east wall carries a door stated on its own face.
  const grown = [...wings, { min_x: 12, min_z: 4, max_x: 17, max_z: 14 }];
  assert.deepEqual(doorPoint({ edge: "east", x: 17, z: 9.5 }, grown), { x: 17, z: 9.5 });
});

// ── chests and seats ─────────────────────────────────────────────────────────────────────────────────────────

// The spawn's room is the wing at 2..12 × 2..18; a wall course stands round it and the pad covers 6..8 × 9..11.
const interior = () => ({
  corner: [2, 2], floor: [1, 1, 9, 15], pad: [4, 7, 6, 9],
  chests: [], monuments: [[1, 1], [8, 1], [1, 14], [8, 14]], seated: 2,
});

test("a dragged seat moves by whole blocks, and the release hands the whole list from the room's corner", () => {
  const edited = [];
  const tools = new RoomHouseController(null, () => ({ scale: 1, panX: 0, panY: 0 }), () => shapes(), {
    onInteriorEdited: (room, field, cells, wings) => edited.push({ room, field, cells, wings }),
  });
  tools.setEnabled(true);
  tools.refresh("spawn-red-building");
  tools.setInterior("spawn-red", interior());

  tools.grabCell("monuments", 1);
  tools.onHandleMove(7.9, 5.2);          // block (7, 5): offset (5, 3)
  tools.onHandleUp();

  assert.equal(edited.length, 1);
  assert.equal(edited[0].field, "monuments");
  assert.deepEqual(edited[0].cells, [[1, 1], [5, 3], [1, 14], [8, 14]], "every derived seat is stated, the dragged one moved");
  assert.deepEqual(edited[0].wings[0], { min_x: 2, min_z: 2, max_x: 12, max_z: 18 });
});

test("a seat is held to the floor inside the walls, off the pad and off the other seats", () => {
  const read = interior();
  assert.equal(cellMoved(read, "monuments", 0, 2.5, 8), null, "x = 2 is the west wall's course");
  assert.equal(cellMoved(read, "monuments", 0, 6.5, 9.5), null, "block (6, 9) is on the pad");
  assert.equal(cellMoved(read, "monuments", 0, 10.5, 3.5), null, "block (10, 3) holds seat 1");
  assert.equal(cellMoved(read, "monuments", 0, 3.2, 3.9), null, "block (3, 3) is where seat 0 already stands");
  assert.deepEqual(cellMoved(read, "monuments", 0, 4.5, 3.1), [[2, 1], [8, 1], [1, 14], [8, 14]]);
});

test("a drag that never left its block writes nothing", () => {
  const edited = [];
  const tools = new RoomHouseController(null, () => ({ scale: 1, panX: 0, panY: 0 }), () => shapes(), {
    onInteriorEdited: (room, field, cells) => edited.push({ room, field, cells }),
  });
  tools.setEnabled(true);
  tools.refresh("spawn-red-building");
  tools.setInterior("spawn-red", interior());
  tools.grabCell("monuments", 0);
  tools.onHandleMove(3.5, 3.5);           // its own block
  tools.onHandleUp();
  assert.deepEqual(edited, []);
});

test("a resized room keeps each stated cell on its block, pushed back onto the floor", () => {
  const from = { min_x: 2, min_z: 2, max_x: 12, max_z: 18 };
  // The west side drawn in two blocks, the south side out one: block (3, 3) is under the new west wall.
  const to = { min_x: 4, min_z: 2, max_x: 12, max_z: 19 };
  assert.deepEqual(cellsCarried([[1, 1], [8, 14], [5, 7]], from, to, [1, 1, 9, 15]), [[1, 1], [6, 14], [3, 7]]);
});
