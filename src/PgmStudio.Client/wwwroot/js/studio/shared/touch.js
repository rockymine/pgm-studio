import { distance } from "../geometry/polyline.js";

/** How far in screen px a finger may wander and still be a tap. */
export const DRAG_SLOP = 10;

const pens = new Set();
if (typeof document !== "undefined") {
  document.addEventListener("pointerdown", (e) => { if (e.pointerType === "pen") pens.add(e.pointerId); }, true);
  for (const type of ["pointerup", "pointercancel"])
    document.addEventListener(type, (e) => { pens.delete(e.pointerId); }, true);
}

/** Whether a touch is the hand holding a pen, which does nothing. */
export const isPalm = (e) => e.pointerType === "touch" && pens.size > 0;

/** The midpoint of two pointers and the distance between them. */
export function pinchOf(a, b) {
  return { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2, spread: Math.max(1, distance(a.x, a.y, b.x, b.y)) };
}

/** Follow the touches on `target`, telling when two are down, move or part; returns what stops it. */
export function trackTouches(target, { onPair, onPairMove, onPairEnd }) {
  const down = new Map();
  const two = () => [...down.values()].slice(0, 2);
  const start = (e) => {
    if (e.pointerType !== "touch" || isPalm(e)) return;
    if (e.isPrimary) down.clear();
    down.set(e.pointerId, { x: e.clientX, y: e.clientY });
    if (down.size === 2) onPair(...two());
  };
  const move = (e) => {
    if (!down.has(e.pointerId)) return;
    down.set(e.pointerId, { x: e.clientX, y: e.clientY });
    if (down.size >= 2) onPairMove(...two());
  };
  const end = (e) => {
    if (down.delete(e.pointerId) && down.size < 2) onPairEnd();
  };
  target.addEventListener("pointerdown", start);
  document.addEventListener("pointermove", move);
  document.addEventListener("pointerup", end);
  document.addEventListener("pointercancel", end);
  return () => {
    target.removeEventListener("pointerdown", start);
    document.removeEventListener("pointermove", move);
    document.removeEventListener("pointerup", end);
    document.removeEventListener("pointercancel", end);
  };
}
