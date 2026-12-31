// What a finger and a pen do to a canvas. The claims under test: a finger's tap reaches the tool as it lifts,
// its drag once it has moved, two fingers zoom without reaching the tool at all, and a hand resting beside a
// pen reaches nothing.
import { test } from "node:test";
import assert from "node:assert/strict";

const node = () => {
  const listeners = {};
  return {
    listeners,
    style: {}, classList: { add() {}, remove() {}, toggle() {} },
    addEventListener(type, fn, capture) { (listeners[type] ??= []).push({ fn, capture: !!capture }); },
    removeEventListener() {},
    getBoundingClientRect() { return { left: 0, top: 0 }; },
  };
};
globalThis.document = node();
globalThis.requestAnimationFrame = () => 1;

const { CanvasBase } = await import("../../src/PgmStudio.Client/wwwroot/js/studio/canvas/canvas-base.js");

// A pointer event as a browser delivers it: the document's capture listeners, the surface, then the document.
function send(svg, type, pointerType, pointerId, x, y, isPrimary = true) {
  const event = { type, pointerType, pointerId, isPrimary, button: 0, clientX: x, clientY: y, preventDefault() {} };
  const on = (target, capture) => {
    for (const entry of target.listeners[type] ?? []) if (entry.capture === capture) entry.fn(event);
  };
  on(document, true);
  on(svg, false);
  on(document, false);
}

function surface() {
  document.listeners.pointermove = [];
  document.listeners.pointerup = document.listeners.pointerup?.filter(entry => entry.capture) ?? [];
  document.listeners.pointercancel = document.listeners.pointercancel?.filter(entry => entry.capture) ?? [];
  const svg = node();
  const calls = [];
  const canvas = new class extends CanvasBase {
    _viewportG = node();
    _onToolMousedown(e) { calls.push(["press", e.clientX]); }
    _onPointerMove(e) { calls.push(["move", e.clientX]); }
    _onToolMouseup(e) { calls.push(["release", e.clientX]); }
  }(svg, node());
  canvas._viewportG.setAttribute = () => {};
  canvas._activeTool = "rectangle";
  return { svg, canvas, calls };
}

test("a finger's tap reaches the tool as it lifts", () => {
  const { svg, calls } = surface();
  send(svg, "pointerdown", "touch", 1, 50, 50);
  assert.deepEqual(calls, []);
  send(svg, "pointerup", "touch", 1, 52, 50);
  assert.deepEqual(calls, [["press", 50], ["release", 52]]);
});

test("a finger's drag presses where it landed, once it has moved", () => {
  const { svg, calls } = surface();
  send(svg, "pointerdown", "touch", 1, 50, 50);
  send(svg, "pointermove", "touch", 1, 55, 50);
  assert.deepEqual(calls, []);
  send(svg, "pointermove", "touch", 1, 90, 50);
  send(svg, "pointerup", "touch", 1, 90, 50);
  assert.deepEqual(calls, [["press", 50], ["move", 90], ["release", 90]]);
});

test("two fingers zoom about their midpoint and the tool sees neither", () => {
  const { svg, canvas, calls } = surface();
  send(svg, "pointerdown", "touch", 1, 100, 100);
  send(svg, "pointerdown", "touch", 2, 200, 100, false);
  send(svg, "pointermove", "touch", 1, 50, 100);
  send(svg, "pointermove", "touch", 2, 250, 100, false);
  assert.deepEqual(canvas._viewport(), { scale: 2, panX: -150, panY: -100 });
  send(svg, "pointerup", "touch", 2, 250, 100, false);
  send(svg, "pointerup", "touch", 1, 50, 100);
  assert.deepEqual(calls.filter(([what]) => what === "press"), []);
});

test("a hand resting beside a pen reaches nothing", () => {
  const { svg, calls } = surface();
  send(svg, "pointerdown", "pen", 7, 10, 10);
  send(svg, "pointerdown", "touch", 1, 300, 300);
  send(svg, "pointermove", "pen", 7, 40, 10);
  send(svg, "pointerup", "touch", 1, 300, 300);
  send(svg, "pointerup", "pen", 7, 40, 10);
  assert.deepEqual(calls, [["press", 10], ["move", 40], ["release", 40]]);
});
