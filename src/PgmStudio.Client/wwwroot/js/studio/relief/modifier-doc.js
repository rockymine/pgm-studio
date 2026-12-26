/**
 * The sketch's modifier stack: the terraform operations run over the built ground in list order, each inside its
 * mask. Pure state and math, NO DOM. The list is exactly `SketchLayout.Modifiers`, the array the rasterizer runs,
 * so a modifier added here and one written by hand are the same modifier.
 */
import { applySymmetry, orbitAxes } from "../geometry/symmetry.js";
import { ellipseRing } from "../geometry/turn.js";
import { toRing, translateShape, withVertices } from "../geometry/shape.js";

/** The width a traced line starts with, in blocks, where its operation states none below. */
export const LINE_WIDTH = 6;

/**
 * The operations, with what the screen calls each and what the board traces for it: a `ring` outlines an area,
 * a `line` is an open run with a width, and `rough` is the edge a fresh area starts with. The words mirror
 * `PgmStudio.Vocabulary.ModifierOps`.
 */
export const MODIFIER_OPS = [
  { op: "mound", label: "Mound", trace: "ring" },
  { op: "crater", label: "Hollow", trace: "ring" },
  { op: "level", label: "Level", trace: "ring" },
  { op: "butte", label: "Butte", trace: "ring", rough: { cell: 8, share: 0.12 } },
  { op: "spire", label: "Spire", trace: "ring", rough: { cell: 4, share: 0.15 } },
  { op: "ridge", label: "Ridge", trace: "line" },
  { op: "scarp", label: "Scarp", trace: "line" },
  { op: "canyon", label: "Canyon", trace: "line" },
  { op: "profile", label: "Profile", trace: "line", width: 32 },
  { op: "road", label: "Road", trace: "line" },
  { op: "river", label: "River", trace: "line" },
  { op: "coast", label: "Coast", trace: "ring" },
  { op: "noise", label: "Roughness", trace: "ring" },
  { op: "lumps", label: "Lumps", trace: "ring" },
  { op: "shatter", label: "Shatter", trace: "ring" },
  { op: "gullies", label: "Gullies", trace: "ring" },
  { op: "warp", label: "Warp", trace: "ring" },
  { op: "tunnel", label: "Tunnel", trace: "line", width: 5 },
  { op: "chamber", label: "Chamber", trace: "ring" },
  { op: "shaft", label: "Shaft", trace: "ring" },
];

const FRESH = {
  mound: { rise: 8, power: 1.6, soft: 0.35 },
  crater: { floor: 4, flat: 2, slope: 1, melt: 3 },
  level: { top: 12, inner: 1, outer: 1.5 },
  noise: { sizes: [{ cell: 12, octaves: 2, rise: 1 }] },
  ridge: { rise: 8, wander: 2 },
  butte: { cliff: 1.5, talus: 6, apron: 0.3 },
  spire: { taper: 1.6 },
  scarp: { height: 6, side: 1, cliff: 2, talus: 5 },
  canyon: { depth: 12, bed: 0.35, wall: 2.5, ledges: 0 },
  river: { depth: 2, water: 1, bank: 4 },
  road: { grade: 0.25, shoulder: 4 },
  gullies: { count: 8, depth: 3, wander: 0.9, sharpness: 3 },
  warp: { amount: 6, cell: 24 },
  profile: { steps: [{ start: 4, end: 7, rise: 6 }, { start: 10, end: 13, rise: 12 }], jag: 1.5 },
  coast: { shelf: 10, depth: 6, slope: 0.35 },
  lumps: { count: 12, across: [6, 16], heights: [2, 5], jag: 0.25 },
  shatter: { cell: 10, amount: 3, tilt: 0.25, gap: 1, depth: 4, wander: 3 },
  tunnel: { cover: 3, mouth: 0, sag: 0, wander: 0.2 },
  chamber: { height: 6, cover: 3, jag: 0.15 },
  shaft: {},
};

/** The operations that read the modifier's own `seed`, as `ModifierOps.Seeded` lists them. */
export const SEEDED = ["noise", "ridge", "gullies", "warp", "profile", "lumps", "shatter", "tunnel", "chamber", "shaft"];

const freshSeed = () => 1 + Math.floor(Math.random() * 98);

/** What the screen calls an operation. */
export function opLabel(op) {
  return MODIFIER_OPS.find(entry => entry.op === op)?.label ?? op;
}

/** Whether an operation is traced as an open line rather than an outline. */
export const isLineOp = (op) => MODIFIER_OPS.find(entry => entry.op === op)?.trace === "line";

/** An id for a new modifier of `op`, unique among `modifiers`: the operation's name, numbered past the first. */
export function freshModifierId(modifiers, op) {
  const taken = new Set((modifiers ?? []).map(modifier => modifier.id));
  const stem = opLabel(op).toLowerCase();
  if (!taken.has(stem)) return stem;
  for (let n = 2; ; n++) if (!taken.has(`${stem}-${n}`)) return `${stem}-${n}`;
}

/** The mask area an operation makes of a trace: a line for a line operation, else a polygon. */
export function traceArea(op, points) {
  const copy = points.map(([x, z]) => [x, z]);
  const { width = LINE_WIDTH, rough } = MODIFIER_OPS.find(entry => entry.op === op) ?? {};
  if (isLineOp(op)) return { type: "polyline", vertices: copy, radius: width / 2 };
  return { type: "polygon", vertices: copy, ...(rough && { rough: { ...rough, seed: freshSeed() } }) };
}

/** A new modifier of `op` whose mask is the traced `points`. */
export function newModifier(modifiers, op, points) {
  return {
    id: freshModifierId(modifiers, op),
    op,
    mask: { areas: [traceArea(op, points)], mirror: true },
    ...structuredClone(FRESH[op] ?? {}),
    ...(SEEDED.includes(op) && { seed: freshSeed() }),
  };
}

/** `modifier` with one more area in its mask, traced the way its operation traces. */
export function addArea(modifier, points) {
  const areas = [...(modifier.mask?.areas ?? []), traceArea(modifier.op, points)];
  return { ...modifier, mask: { ...modifier.mask, areas } };
}

/** `modifiers` with the one named `id` patched; `mask` is replaced whole, and a number set to null is dropped. */
export function patchModifier(modifiers, id, patch) {
  return modifiers.map(modifier => {
    if (modifier.id !== id) return modifier;
    const next = { ...modifier, ...patch };
    for (const [key, value] of Object.entries(patch)) if (value === null) delete next[key];
    if (next.off === false) delete next.off;
    return next;
  });
}

/** `modifiers` with the one named `id` moved `by` places, held inside the list. */
export function moveModifier(modifiers, id, by) {
  const from = modifiers.findIndex(modifier => modifier.id === id);
  if (from < 0) return modifiers;
  const to = Math.max(0, Math.min(modifiers.length - 1, from + by));
  if (to === from) return modifiers;
  const next = [...modifiers];
  const [moved] = next.splice(from, 1);
  next.splice(to, 0, moved);
  return next;
}

const ELLIPSE_POINTS = 48;

/** Whether an area is an open line with a width. */
export const isLineArea = (area) => area?.type === "polyline";

/** How wide the band of a line area is, in blocks. */
export const lineWidth = (area) => area.radius === undefined ? LINE_WIDTH : area.radius * 2;

/** The points an area is reshaped by, or null for the whole board and an area of too few points. */
export function areaPoints(area) {
  switch (area?.type) {
    case "polygon": return (area.vertices ?? []).length >= 3 ? area.vertices : null;
    case "polyline": return (area.vertices ?? []).length >= 2 ? area.vertices : null;
    case "rectangle": return toRing(area).slice(0, -1);
    case "ellipse": return area.center_x === undefined ? null
      : ellipseRing(area.center_x, area.center_z, area.radius ?? 0, area.radius_z ?? area.radius ?? 0, area.turn ?? 0, ELLIPSE_POINTS);
    default: return null;
  }
}

/** The run of a line or the ring of an area, curved edges sampled, or null where it draws none. */
export const areaRing = (area) =>
  areaPoints(area) && area.type === "polygon" && area.controls ? toRing(area).slice(0, -1) : areaPoints(area);

/** `modifier` with `points` drawing area `index`, `was` as `withVertices` takes it. */
export function withAreaPoints(modifier, index, points, was) {
  const areas = (modifier.mask?.areas ?? []).map((area, at) =>
    at !== index ? area : area.vertices ? withVertices(area, points, was)
      : { type: "polygon", vertices: points, ...(area.rough && { rough: area.rough }) });
  return { ...modifier, mask: { ...modifier.mask, areas } };
}

/** `modifier` with its whole mask moved by `(dx, dz)`. */
export function translateModifier(modifier, dx, dz) {
  const areas = (modifier.mask?.areas ?? []).map(area => area.type === "board" ? area : translateShape(area, dx, dz));
  return { ...modifier, mask: { ...modifier.mask, areas } };
}

/** Every area a modifier works in — its own and, where its mask mirrors, their images under the map's
 *  symmetry — as `{ points, image, line, width }`. */
export function maskRings(modifier, mirrorMode, cx = 0, cz = 0) {
  const rings = [];
  for (const area of modifier?.mask?.areas ?? []) {
    const points = areaRing(area);
    if (!points) continue;
    const line = isLineArea(area), width = line ? lineWidth(area) : 0;
    rings.push({ points, image: false, line, width });
    if (modifier.mask.mirror === false) continue;
    for (const axis of orbitAxes(mirrorMode))
      rings.push({ points: points.map(([x, z]) => applySymmetry(x, z, axis, cx, cz)), image: true, line, width });
  }
  return rings;
}
