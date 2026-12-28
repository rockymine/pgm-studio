/**
 * The dressing a map carries: the list of things an author placed, and what a fresh one of each starts as.
 * Pure state and math, NO DOM.
 *
 * This is deliberately not a registry. A theme is a recipe named once and applied to many footprints, so it is
 * stored by name and referenced; a piece was *put somewhere*, so what is stored is the placement. The document
 * below is therefore a flat list of placed things — the wire format `PgmStudio.Build.Reading.DressingDoc`
 * deserializes, with the same `kind` discriminator, so there is no second model of a piece.
 */

import { MIN_FOOTPRINT_SPAN } from "../shared/building.js";
import { toRing, translateShape, withVertices } from "../geometry/shape.js";

/** The things that can be placed, in the order their tools sit on the toolbar. */
export const PIECE_KINDS = ["fluid", "house", "tree", "boulder", "chest", "cloud", "object", "bridge"];

const GRASS = { kind: "solid", id: 31, data: 1 };

/** A fresh piece of each kind, before the author has touched a knob. The numbers mirror the C# record defaults,
 *  so a piece drawn on the canvas and one deserialized from an empty object are the same piece. */
export function defaultPiece(kind, seed) {
  const base = { kind, id: "", seed: seed ?? 0 };
  switch (kind) {
    case "paint":
      return { kind, id: "", label: "path", radius: 2.5, material: { kind: "solid", id: 13, data: 0 } };
    case "fluid":
      return { kind, id: "", fluid: "water", radius: 3, depth: 2 };
    case "flora":
      return {
        kind, id: "",
        material: { kind: "cell", cellSize: 1, jitter: 0, palette: [GRASS, GRASS, GRASS, { ...GRASS, data: 2 }] },
        masks: [
          { kind: "blocks", blocks: ["air"] },
          { kind: "blocks", blocks: ["grass block"], side: "below" },
          { kind: "cell", to: 0.45 },
          { kind: "blocks", of: "tree", parts: ["crown"], side: "above", within: 16, not: true },
        ],
      };
    case "chest":
      return { ...base, x: 0, z: 0, turn: 0, items: [] };
    case "cloud":
      // A heap of cumulus, its main lobe nine blocks across its middle, floating with its base at y100.
      return { ...base, x: 0, z: 0, height: { at: 100 }, form: "heap", size: 9 };
    case "tree":
    case "boulder":
      // A click puts down a position; what stands there is a recipe the document names once. `recipe` is the
      // key into that registry, empty until the author picks one from the library.
      return { ...base, x: 0, z: 0, recipe: "" };
    case "house":
      // A key into the document's registry, like a tree's, empty until a shell is picked from the library: an
      // empty key is the bedrock box, so a building drawn and never dressed is still a building rather than
      // nothing. `wings` is a list of rectangles rather than one — the canvas only ever drags the first, but the
      // shape carries more the day something else authors one.
      return { ...base, wings: [], front: null, recipe: "" };
    default:
      throw new Error(`Unknown piece kind: ${kind}`);
  }
}

/** Whether a kind is placed at a point (a marker) rather than over a drawn area. The two are placed and
 *  edited differently — a marker is clicked and dragged, an area is traced — so the distinction is worth a
 *  name. Takes a kind or a piece; a house placed at a point rather than drawn in wings is a marker. */
export const isMarker = (pieceOrKind) => {
  const subject = typeof pieceOrKind === "string" ? { kind: pieceOrKind } : pieceOrKind;
  const kind = subject?.kind;
  return ["tree", "boulder", "chest", "cloud", "object", "bridge"].includes(kind)
    || (kind === "house" && subject.x !== undefined && !subject.wings?.length);
};

/** Whether a piece is built from a recipe of blocks. */
export const isOfBlocks = (subject, recipes = {}) =>
  subject?.kind === "object" || subject?.kind === "bridge" || recipes?.[subject?.recipe]?.kind === "blocks";

/** Whether a piece or a kind is drawn along a line: a painted line or a channel. */
export const isRoute = (pieceOrKind) => {
  const subject = typeof pieceOrKind === "string" ? { kind: pieceOrKind } : pieceOrKind;
  return (subject?.kind === "paint" || subject?.kind === "fluid") && (!subject.outline || subject.outline.type === "polyline");
};

/** The open ring round the ground a piece's `outline` covers, empty where it draws none. */
export function outlineRing(subject) {
  const outline = subject?.outline;
  if (!outline) return [];
  if (outline.type === "point") {
    if (!outline.vertices?.length) return [];
    const [x, z] = outline.vertices[0].map(Math.floor);
    return [[x, z], [x + 1, z], [x + 1, z + 1], [x, z + 1]];
  }
  return toRing(outline).slice(0, -1);
}

/** The points of a line, or the vertices of a point or polygon; null for every other piece. */
export function drawnPoints(subject) {
  if (!subject || isMarker(subject) || isRect(subject)) return null;
  return ["point", "polygon", "polyline"].includes(subject.outline?.type) ? subject.outline.vertices ?? null : null;
}

/** The patch that gives a piece `points`, `was` the index each had before, or -1. */
export const withDrawnPoints = (subject, points, was = (at) => at) => ({ outline: withVertices(subject.outline, points, was) });

/** Whether a piece rests on the storey `layer` names. A piece naming no layer rests on the top surface and a
 *  board with no active layer is flat, so either reads as on every storey. */
export const onLayer = (subject, layer) => !layer || !subject?.layer || subject.layer === layer;

/** Whether a kind is placed by dragging a rectangle rather than by tracing an outline. A building is the only
 *  one: its footprint is what the stamper takes, and a stamper takes a box — one or more of them. Stored as
 *  `wings`, a list of rectangles each as two opposite corners, so a wing moves, mirrors and reshapes through
 *  the same per-rectangle code the single box always used; the canvas drags only the first one today. */
export const isRect = (pieceOrKind) =>
  (typeof pieceOrKind === "string" ? pieceOrKind : pieceOrKind?.kind) === "house" && !isMarker(pieceOrKind);

/** One wing's two opposite corners. A stored wing is `AuthoredWing` — `{corners, spec?}` — because a wing
 *  states its own layers, roof and ridge alongside its rectangle; everything here reads its corners through
 *  this one accessor so the rest of the canvas never has to know the wrapper is there, and so the wrapper can
 *  gain fields without every reader learning about them. Anything that is not a pair of corners reads as no
 *  wing at all rather than as a crash: a drawn layer must not be taken down by one malformed piece. */
export const wingCorners = (wing) => {
  const corners = wing?.corners ?? wing;
  return Array.isArray(corners) && corners.length >= 2
      && Array.isArray(corners[0]) && Array.isArray(corners[1]) ? corners : null;
};

/** A wing carrying the given corners, keeping whatever else it states. */
export const withCorners = (wing, corners) => ({ ...(wing ?? {}), corners });

/** The largest footprint a placed building may cover, in blocks — three times the 8x8 shell a wool cage is
 *  stamped in, so a 12x16 house is buildable and a 20x30 one is not. Restated here rather than served because
 *  it is a rule the *canvas* has to apply while a drag is still in the pointer, before anything could be asked
 *  of the server; it is the same number `HousePiece.MaxFootprint` holds, and the same reason the minimum span
 *  is restated below it. */
export const MAX_FOOTPRINT = 192;

/** A rect piece's footprint in whole blocks, or null when it is no building — too small to hold two walls and
 *  an inside, or past `MAX_FOOTPRINT`. The same floor and ceiling `HousePiece.Footprint` holds, so the canvas
 *  refuses exactly what the stamp would. Reads the wing being dragged or edited — the canvas only ever offers
 *  one at a time — so this is the live-drag and single-wing check; the server is the authority on a whole
 *  multi-wing plan's own covered area. */
export function rectFootprint(subject) {
  const plan = rectPlan(subject);
  if (!plan) return null;
  return plan.width < MIN_FOOTPRINT_SPAN || plan.depth < MIN_FOOTPRINT_SPAN
      || plan.width * plan.depth > MAX_FOOTPRINT ? null : plan;
}

/** The rectangle two corners bound, whatever its size — what a drag in progress is, before it is judged. Takes
 *  either an in-progress trace (`{points: [c1, c2]}`, the shape a rectangle drag builds before it is placed) or
 *  a stored building (`{wings: [{corners: [c1, c2]}, ...]}`), reading its first wing — the one the canvas
 *  actually drags. */
export function rectPlan(subject) {
  const points = subject?.wings ? wingCorners(subject.wings[0]) : wingCorners(subject?.points);
  if (!points) return null;
  const minX = Math.floor(Math.min(points[0][0], points[1][0]));
  const minZ = Math.floor(Math.min(points[0][1], points[1][1]));
  const maxX = Math.floor(Math.max(points[0][0], points[1][0]));
  const maxZ = Math.floor(Math.max(points[0][1], points[1][1]));
  return { minX, minZ, width: maxX - minX + 1, depth: maxZ - minZ + 1 };
}

/** Every wing of a building as a whole-block rectangle, in the order they are stated. Where `rectPlan` reads
 *  the one wing a drag is shaping, this reads the whole plan — what an overlap test, a silhouette and a joint
 *  have to be measured over. A wing that is not a pair of corners is left out rather than crashing the layer. */
export function wingRects(subject) {
  const rects = [];
  for (const wing of subject?.wings ?? []) {
    const corners = wingCorners(wing);
    if (!corners) continue;
    rects.push({
      minX: Math.floor(Math.min(corners[0][0], corners[1][0])),
      minZ: Math.floor(Math.min(corners[0][1], corners[1][1])),
      maxX: Math.floor(Math.max(corners[0][0], corners[1][0])),
      maxZ: Math.floor(Math.max(corners[0][1], corners[1][1])),
    });
  }
  return rects;
}

/** Whether two whole-block rectangles share a cell. */
export const rectsOverlap = (a, b) =>
  a.minX <= b.maxX && b.minX <= a.maxX && a.minZ <= b.maxZ && b.minZ <= a.maxZ;

/** Whether two whole-block rectangles meet along an edge — a shared line, not a shared corner, since a corner
 *  is not an edge to build a joint on. */
export const rectsAbut = (a, b) =>
  ((a.maxX + 1 === b.minX || b.maxX + 1 === a.minX) && a.minZ <= b.maxZ && b.minZ <= a.maxZ)
  || ((a.maxZ + 1 === b.minZ || b.maxZ + 1 === a.minZ) && a.minX <= b.maxX && b.minX <= a.maxX);

/** Whether every rectangle reaches every other through edges they share. A building is one shell under one
 *  roof, so its wings hang together; a set that falls into two pieces is two buildings whatever the document
 *  says. */
export function rectsJoinUp(rects) {
  if (rects.length < 2) return true;
  const reached = new Set([0]);
  const queue = [0];
  while (queue.length) {
    const at = queue.pop();
    for (let other = 0; other < rects.length; other++)
      if (!reached.has(other) && rectsAbut(rects[at], rects[other])) { reached.add(other); queue.push(other); }
  }
  return reached.size === rects.length;
}

/** Whether two buildings share ground. A plan states its ground once, so this is what a drag may not cross and
 *  what a merge is refused for: the same statement `HJ1` makes between two wings of one building and
 *  `DR-CLAIM` makes between two buildings, applied here in the pointer because a drag cannot wait for an
 *  answer. The server stays the authority — it claims what it stamps grown a block outward, which is wider
 *  than this — so a drag this allows may still be declined, and one it refuses would always have been. */
export function buildingsOverlap(a, b) {
  const left = wingRects(a), right = wingRects(b);
  return left.some(one => right.some(other => rectsOverlap(one, other)));
}

/** A piece's position, as one point: a marker's own cell, else the middle of what it covers. What a label is
 *  anchored to and what a click is measured against. A building's middle is measured across every wing's own
 *  corners, so a multi-wing plan anchors in the middle of the whole shape rather than of its first rectangle
 *  alone. */
export function pieceAnchor(subject) {
  if (isMarker(subject)) return [subject.x, subject.z];
  const points = isRect(subject)
    ? (subject?.wings ?? []).flatMap(wing => wingCorners(wing) ?? [])
    : isRoute(subject) ? (drawnPoints(subject) ?? []) : outlineRing(subject);
  if (!points.length) return [0, 0];
  const xs = points.map(([x]) => x), zs = points.map(([, z]) => z);
  return [(Math.min(...xs) + Math.max(...xs)) / 2, (Math.min(...zs) + Math.max(...zs)) / 2];
}

/** How far from its anchor a piece reaches, in blocks — the radius a hit test and a mirror ghost use.
 *
 *  A marker's reach is its recipe's, so the registry the placement names is read alongside it; a placement
 *  naming nothing yet still has a reach, because it is on the canvas and has to be clickable. */
export function pieceReach(subject, recipes = {}) {
  const recipe = (subject?.recipe && recipes?.[subject.recipe]) || null;
  if (subject?.kind === "cloud") return Math.max(4, subject.size ?? 9);
  if (isOfBlocks(subject, recipes)) {
    const across = (recipe?.parts ?? []).flatMap(part => part.blocks ?? []).map(([x, , z]) => Math.max(Math.abs(x ?? 0), Math.abs(z ?? 0)));
    return Math.max(2, ...across);
  }
  if (subject?.kind === "tree") return Math.max(3, (recipe?.height ?? 12) * 0.35);
  if (subject?.kind === "boulder") return Math.max(2, recipe?.size ?? 4);
  return 0;
}

/** Move a piece by (dx, dz), returning a new piece. Areas move point by point, and a building's every wing moves
 *  the same delta together, so a drag keeps every part's shape and the wings' own relative positions. */
export function translatePiece(subject, dx, dz) {
  if (isMarker(subject)) return { ...subject, x: Math.round(subject.x + dx), z: Math.round(subject.z + dz) };
  const shift = ([x, z]) => [Math.round(x + dx), Math.round(z + dz)];
  if (isRect(subject)) {
    // A wing moves by its corners and keeps everything else it states.
    return { ...subject, wings: (subject.wings ?? []).map(wing => {
      const corners = wingCorners(wing);
      return corners ? withCorners(wing, corners.map(shift)) : wing;
    }) };
  }
  return subject.outline ? { ...subject, outline: translateShape(subject.outline, Math.round(dx), Math.round(dz)) } : subject;
}

const grows = (rule) => (rule.masks ?? []).some(mask => mask?.blocks?.includes("air") && !mask.not && (mask.side ?? "at") === "at");

const asPiece = (rule) => ({ ...rule, kind: grows(rule) ? "flora" : "paint" });

/** What a recipe *is*, as one comparable string: the same fields in the same order however the object reached
 *  here, so a recipe fetched from the library and the same recipe read back out of a stored document compare
 *  equal. Object keys are sorted and arrays keep their order, position being part of what a body says. */
function canonicalBody(value) {
  if (value === null || typeof value !== "object") return JSON.stringify(value ?? null);
  if (Array.isArray(value)) return `[${value.map(canonicalBody).join(",")}]`;
  return `{${Object.keys(value).sort()
    .map(key => `${JSON.stringify(key)}:${canonicalBody(value[key])}`).join(",")}}`;
}

function freeKey(registry, name) {
  if (!(name in registry)) return name;
  for (let n = 2; ; n++) if (!(`${name}-${n}` in registry)) return `${name}-${n}`;
}

function pulled(registry, name, body) {
  if (!name || !body) return null;
  const said = canonicalBody(body);
  for (const [key, held] of Object.entries(registry)) if (canonicalBody(held) === said) return key;
  const key = freeKey(registry, name);
  registry[key] = body;
  return key;
}

/**
 * The dressing document: pieces in the order they were placed, with ids minted here so a canvas can select,
 * move and delete one among many. Mutating methods return the document so a caller can chain; the caller owns
 * when to persist.
 */
export class DressingDoc {
  #placements = [];
  #nextId = 1;

  #paint = [];

  // The recipes the placements name, by key — what a tree, a boulder or a building is made of, stated once
  // however many placements wear it. A library row is pulled in here and the key is what a placement carries;
  // the registry is the document's, so retuning the library row afterwards leaves this map alone.
  #recipes = {};

  #paints = {};

  #placement = null;

  // The layer a placement lands on — the layer the board is being drawn on, not a property of the piece
  // being placed. Empty means the board is flat and the export resolves the top surface, which is what an
  // unstacked board has always meant.
  #layer = "";

  /** Read a stored document. Anything unrecognised is dropped rather than carried as a shape nothing can
   *  edit — a piece kind the client does not know is a piece the client cannot draw. */
  static from(stored) {
    const doc = new DressingDoc();
    for (const subject of stored?.pieces ?? []) {
      if (!PIECE_KINDS.includes(subject?.kind)) continue;
      doc.#placements.push({ ...subject, id: subject.id || doc.#mintId() });
    }
    if (stored?.recipes && typeof stored.recipes === "object") doc.#recipes = { ...stored.recipes };
    if (stored?.paints && typeof stored.paints === "object") doc.#paints = { ...stored.paints };
    if (Array.isArray(stored?.placement)) doc.#placement = stored.placement;
    doc.#nextId = Math.max(doc.#nextId, ...doc.#placements.map(p => (parseInt(String(p.id).replace(/\D/g, ""), 10) || 0) + 1));
    return doc;
  }

  /** The stored form — exactly what the pass deserializes. The registry rides with the placements, because a
   *  key naming no recipe is a refusal and a document is the only thing that can carry both. */
  toJSON() {
    return {
      pieces: this.#placements,
      ...Object.keys(this.#recipes).length ? { recipes: this.#recipes } : {},
      ...Object.keys(this.#paints).length ? { paints: this.#paints } : {},
      ...this.#placement ? { placement: this.#placement } : {},
    };
  }

  /** The recipes this document names. */
  get recipes() { return this.#recipes; }

  /** The paints its houses name. */
  get paints() { return this.#paints; }

  /** Puts a recipe in the registry and returns its key; an equal recipe keeps the key it has. */
  pull(name, recipe) { return pulled(this.#recipes, name, recipe); }

  /** Puts a house paint in the registry of paints and returns its key. */
  pullPaint(name, rules) { return pulled(this.#paints, name, rules); }

  /** Drop the recipes and paints no placement names, so a registry holds nothing an author tried and left. */
  prune() {
    for (const [registry, field] of [[this.#recipes, "recipe"], [this.#paints, "paint"]]) {
      const named = new Set(this.#placements.map(subject => subject[field]));
      for (const key of Object.keys(registry)) if (!named.has(key)) delete registry[key];
    }
    return this;
  }

  get placements() { return this.#placements; }

  /** The paint rules, a later one over an earlier one. */
  get paint() { return this.#paint; }
  setPaint(rules) { this.#paint = rules ?? []; return this; }

  /** Everything the canvas draws and picks: the painted outlines, and the pieces over them. */
  get pieces() { return [...this.#paint.filter(rule => rule.outline?.type && !rule.off).map(asPiece), ...this.#placements]; }
  get isEmpty() { return this.#placements.length === 0; }

  byId(id) { return this.pieces.find(piece => piece.id === id) ?? null; }

  /** Which layer a piece placed from now on rests on. */
  setLayer(id) { this.#layer = id || ""; return this; }

  get layer() { return this.#layer; }

  /** Place a piece. It takes the active layer unless it names one already — an edit that carries a layer
   *  keeps it, and a re-placed piece is not silently moved to whichever layer is being looked at. */
  add(subject) {
    if (subject.kind === "paint" || subject.kind === "flora") {
      const { kind, id, ...rule } = subject;
      this.#paint = [...this.#paint, { id: this.#freeRule(kind === "flora" ? "cover" : "path"), ...rule }];
      return this.byId(this.#paint.at(-1).id);
    }
    const placed = { ...subject, id: subject.id || this.#mintId() };
    if (this.#layer && !placed.layer) placed.layer = this.#layer;
    this.#placements.push(placed);
    return placed;
  }

  update(id, patch) {
    const at = this.#placements.findIndex(subject => subject.id === id);
    if (at < 0 && this.byId(id)) {
      this.#paint = this.#paint.map(rule => rule.id === id ? { ...rule, outline: patch.outline ?? rule.outline } : rule);
      return this.byId(id);
    }
    if (at < 0) return null;
    this.#placements[at] = { ...this.#placements[at], ...patch, id, kind: this.#placements[at].kind };
    return this.#placements[at];
  }

  remove(id) {
    if (this.#placements.some(subject => subject.id === id)) this.#placements = this.#placements.filter(subject => subject.id !== id);
    else this.#paint = this.#paint.filter(rule => rule.id !== id);
  }

  #freeRule(name) {
    const taken = new Set([...this.#paint, ...this.#placements].map(piece => piece.id));
    for (let n = 1; ; n++) if (!taken.has(`${name}-${n}`)) return `${name}-${n}`;
  }

  #mintId() { return `d${this.#nextId++}`; }
}
