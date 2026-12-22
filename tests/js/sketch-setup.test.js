// The map's symmetry, as the host is told it. The bridge announces `OnSymmetry(mode, centerX, centerZ)` on every
// change, so Info and the Setup controls show the mode the map has.
import { test } from "node:test";
import assert from "node:assert/strict";
import { mountSketchBridge } from "./_sketch-bridge-stub.js";

const lastSymmetry = (board) => board.firedOf("OnSymmetry").at(-1);

test("a load announces the symmetry it carries", async () => {
  const board = await mountSketchBridge();
  await board.handle.load({ symmetry: { mode: "mirror_x", centerX: 8, centerZ: -4 }, layers: [] });
  assert.deepEqual(lastSymmetry(board), ["mirror_x", 8, -4]);
});

test("an edit of the mode or the centre is announced", async () => {
  const board = await mountSketchBridge();
  board.handle.setMode("rot_90");
  assert.deepEqual(lastSymmetry(board), ["rot_90", 0, 0]);
  board.handle.setCenter(12, 6);
  assert.deepEqual(lastSymmetry(board), ["rot_90", 12, 6]);
});

test("a symmetry edit is no step: Identity takes no undo, and no other phase's undo takes it back", async () => {
  const board = await mountSketchBridge();
  board.handle.setPhase("info");
  board.handle.setMode("mirror_z");
  board.handle.setCenter(5, 5);
  assert.deepEqual(board.firedOf("OnHistory").at(-1), [false, false], "Identity's Undo is greyed");

  board.handle.setPhase("draw");
  board.handle.undo();
  assert.deepEqual(lastSymmetry(board), ["mirror_z", 5, 5], "the symmetry stands");
});
