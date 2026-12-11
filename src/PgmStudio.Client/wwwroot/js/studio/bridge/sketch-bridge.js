// sketch-bridge.js — JS-interop bridge for the Sketch tool's Layout canvas. Plays the "layout activity"
// role on the JS side: owns the live shape list + the group recompute loop
// (geometry/boolean.js, the hot path), drives SketchCanvas, owns the arrow-key nudge, and pushes the
// group→shape tree to the Blazor panel. Blazor owns the toolbar/panel chrome + persistence; it calls
// the handle methods and receives OnShapeSelected / OnGroupSelected / OnLayout / OnDirty / OnToolChanged / OnSetup.
// getState() returns the layout for the host to PATCH (persistence wiring = S2d).

import { SketchCanvas } from "../canvas/sketch-canvas.js";
import { computeMirrorPreview, settleGroups, uniqueGroups, outlineKey } from "../geometry/boolean.js";
import { rectToPolygon, translateShape, rotateShape, boundsOfShapes, splitShape, footprintOf, asSolid } from "../geometry/shape.js";
import { surfaceHeights } from "../geometry/slope.js";
import { defaultThemeJson, uniqueScopeId } from "../theme/theme-model.js";
import { newModifier, addArea, patchModifier, moveModifier, maskRings } from "../relief/modifier-doc.js";
import { opOfTool } from "../controllers/modifier-controller.js";
import { fireTo } from "./fire.js";
import { isoPreview } from "./iso-preview.js";
import { liveFeed, refusalText } from "./live-feed.js";
import * as Keys from "../shared/keys.js";
import { isHeightMode, isReliefScope } from "../shared/relief-words.js";
import { diffOverlay } from "../render/diff-render.js";
import { DRESSING_TOOLS } from "../controllers/dressing-controller.js";
import { rectsJoinUp, wingRects } from "../dressing/dressing-doc.js";
import { cellsCarried } from "../controllers/room-house-controller.js";
import { wingOf } from "../shared/pick.js";
import { UNDO_PHASES, documentParts, stepBetween, stepBack, composeParts } from "./sketch-undo.js";

// Default footprint = 2-team landscape (120×80), framed about the origin. CTW maps fit a ~120-block long
// axis with 10–15-wide lanes; a tight default keeps the canvas at a scale where those read true.
const DEFAULT_SETUP = { bbox: { min_x: -60, max_x: 60, min_z: -40, max_z: 40 }, center: { cx: 0, cz: 0 }, mirror_mode: "rot_180" };

let _seq = 0;
const genId = () => `s${Date.now()}_${_seq++}`;

// Height invariants: every shape is at least one block tall (height >= 1, default 1) and its floor never
// dips below 0. clampHeight/clampFloor coerce an unset or out-of-range value to the nearest valid one.
// The numbers a solid states, each brought into the range the rasterizer reads: a turn is a bearing, a tilt
// stays short of straight up, a sink is blocks under the floor and a tube is at least a block.
const SOLID_NUMBERS = {
  turn: (v) => ((Math.round(v * 100) / 100 % 360) + 360) % 360,
  tilt: (v) => Math.max(-90, Math.min(90, Math.round(v * 100) / 100)),
  sunk: (v) => Math.max(0, Math.round(v)),
  tube: (v) => Math.max(1, Math.round(v)),
};

const MIN_HEIGHT = 1;
const clampHeight = (h) => Math.max(MIN_HEIGHT, h ?? MIN_HEIGHT);
const clampFloor  = (f) => Math.max(0, f ?? 0);

// What a freshly drawn shape stands at — the plan document's surface height, so a sketch and a plan of the
// same board are the same height before either is touched. Distinct from MIN_HEIGHT, which is the floor a
// stored value is clamped to and stays 1: a one-block shape an author asked for is still valid.
const NEW_SHAPE_HEIGHT = 9;

function dimLabel(s) {
  const kind = footprintOf(s);
  if (kind === "rectangle") return `${s.max_x - s.min_x} × ${s.max_z - s.min_z}`;
  if (kind === "circle")    return `radius ${s.radius}`;
  // A path reads as how wide it is, not how many points it took to draw — the width is the knob an author
  // reaches for, and the point count is already visible as handles on the canvas.
  if (kind === "polyline")      return `${(s.radius ?? 0) * 2} wide`;
  return `${s.vertices?.length ?? 0} points`;
}

export async function mount(svgEl, wrapEl, coordsEl, zoomEl, dimEl, dotnetRef, slug) {
  let setup = { ...DEFAULT_SETUP };
  // Stacked layers (S7b): each holds its own shapes/groups at a base_y. The canvas always edits the
  // ACTIVE layer's shapes; other layers keep cached shapes+groups for ghosting (2-D) and stacking (iso).
  let layers = [{ id: genId(), name: "Ground", baseY: 0, shapes: [], structural: [], groups: [], savedMetas: [], baseline: new Map() }];
  let active = 0;
  // The layers switched off, by id: the 2-D ghosts and props leave them out, and the preview is told the same.
  const hiddenLayers = new Set();
  let groups = [];            // alias of layers[active].groups — kept current by recompute()
  let mirrorVisible = true;
  let selectedStructuralId = null; // the picked plan piece, whose rail states the height it carries
  const interiors = new Map();       // room id → the chests and seats it was last read built with
  // Every play piece that is not a room, as the intent places it: drawn and moved with the rooms, never
  // written into the layout, because none of them is ground the layout states.
  let pieces = [];
  let carriedRooms = new Set();   // the spawns and wool rooms that are an orbit's images, not its authored one
  let pieceKind = null;        // the play piece the Layout step places next, or null
  let placeShape = null;       // the shape of place the Places step draws next, or null
  let reliefMode = false;      // the Relief phase is up: marks are drawn, edited, and reported to the host
  let modifiers = [];          // the terraform stack, in the order it runs (`SketchLayout.Modifiers`)
  let pickedModifier = null;   // the modifier whose mask the board outlines, or null
  let groundStep = null;     // the ground read after this many modifiers that are on; null reads all of them
  let changes = {};            // columns each modifier moved, by id, as the server last counted them
  let dressingMode = false;    // the Dressing phase is up: props are, and a shape is not reachable under them
  // Terrain-paint theming: a map-global registry + default; a shape's own override
  // rides on the shape (`shape.theme`), assigned via the Theme phase and resolved at export.
  let themes = {};
  // The map-wide biome field, or undefined for a board that states
  // none — which is plains everywhere. Carried on the layout like the themes, so the editor's own save keeps
  // a field written through the API instead of dropping it.
  let biome;
  // Which library row that field was copied from, or 0 for a board whose field came from none — one written
  // over HTTP, or none at all. The field itself is the snapshot; this only says which row to show as held.
  let biomeSource = 0;
  let things = [];        // the things the layers draw (`things`), held as read and written back
  // The board's paint rules, in the order a column meets them: each a material laid
  // over the top courses where the ground is what it asks for. Empty paints every column its theme.
  let paint = [];
  // Which library row each theme was copied from, theme id -> row id. A theme authored on the board
  // has no entry. It is what a copy-in matches by, so a rename on either side still finds the one theme.
  let themeSources = {};
  let mapTheme = "";
  // The two room-style snapshots the map binds: the shell every wool cage is stamped with
  // and the one every spawn cube is. Snapshots rather than library ids, so a library edit never rebuilds a
  // shipped map's rooms — and map-wide rather than per room, because a cage that differed between teams would
  // be a sightline that differed between teams.
  // Three states each, matching the stored layout: an object is the bound style, `undefined` is unpicked (the
  // bedrock box gets stamped), and `null` is no building at all — a pad on open ground. Keeping them apart
  // is what lets an open room survive being opened and saved here; collapsing them would rebuild it.
  let roomStyles = { wool: undefined, spawn: undefined };
  // Dressing does NOT ride beside theming. A theme is a recipe named once and applied to many
  // footprints; a prop was put somewhere, so the canvas owns the placements and this owns only the load/save.
  // Theme phase: the canvas is a selection surface only. Geometry is the Draw phase's to edit.
  let selectOnly = false;
  // The caller may not write this map: the canvas refuses every edit at its source, the tools that change the
  // board cannot be armed, the chords that do stand down, and nothing is marked dirty, so nothing is saved.
  let readOnly = false;
  const VIEW_TOOLS = new Set(["select", "move", "measure"]);
  // The theme a click paints while the Apply step is up; "" is no brush. Held here as well as on the canvas
  // because the assignment is the bridge's and the hit test is the canvas's.
  let themeBrush = "";

  function setThemeBrush(id) {
    themeBrush = id || "";
    canvas.setThemeBrush(themeBrush);
    fire("OnThemeBrush", themeBrush);
  }

  const fire = (name, ...args) => fireTo(dotnetRef, name, ...args);
  const markDirty = () => { if (!readOnly) fire("OnDirty", uniqueGroups(groups).length); };

  // Why the last point-level edit was not made, shown beside the overlay bar for a few seconds and then taken
  // down; null clears it at once.
  const EDIT_NOTE_MS = 6000;
  let editNoteTimer = null;
  function noteEdit(message) {
    clearTimeout(editNoteTimer);
    fire("OnEditNote", message);
    if (message) editNoteTimer = setTimeout(() => fire("OnEditNote", null), EDIT_NOTE_MS);
  }
  const syncActive = () => { if (layers[active]) layers[active].shapes = canvas.getShapes(); };

  // A layer's groups from its shapes, settled against the ones it was loaded with (used for non-active
  // layers at load).
  const computeLayerGroups = (layer) => settleGroups(layer.shapes, layer.savedMetas, layer.baseline, []);

  // The other layers' group outlines (for the 2-D ghost render).
  const ghostPolys = () => layers.flatMap((L, i) => i === active || hiddenLayers.has(L.id) ? []
    : L.groups.map(o => ({ exterior: o.exterior, holes: o.holes })));

  // The canvas's own callbacks are the other way an edit arrives — a draw, a drag, a key. Every one that
  // changes the document is a step; `history.step` is re-entrant, so the ones that arrive inside a pointer
  // drag fold into that drag's single step rather than making one each.
  const edit = (fn) => (...args) => history.step(() => fn(...args));

  /** Hand the canvas back to select, and have the toolbar follow. */
  function putDownTool() {
    armPiece(null);
    armPlace(null);
    canvas.setActiveTool("select");
    fire("OnToolChanged", "select");
  }

  /** A finished draw, cut or placement puts its tool down — unless Shift is held as it lands, which keeps the
   *  tool in hand. Answers whether the tool was put down. */
  function dropTool() {
    if (Keys.keepsTool()) return false;
    putDownTool();
    return true;
  }

  const canvas = new SketchCanvas(svgEl, wrapEl, {
    cursorEl: coordsEl, zoomEl, dimEl,
    onShapeCreated: (partial) => pieceKind ? pieceStep(() => placePiece(pieceKind, partial))
      : placeShape ? drawnPlace(placeShape, partial) : addShape(partial),
    onPlaceSelected: (id) => fire("OnPlaceSelected", id ?? null),
    onShapeUpdated: edit(() => { recompute(); markDirty(); }),
    onShapeSelected: (id) => selectShape(id),
    // A brush in hand paints the shape it is clicked on; shift widens it to every shape the group holds, and
    // alt lifts that shape's theme back into the hand. All three write through the one assignment.
    onThemePaint: edit((id) => { setShapeTheme(id, themeBrush); afterThemeChange(); }),
    onThemePaintGroup: edit((groupId) => { setGroupTheme(groupId, themeBrush); afterThemeChange(); }),
    onThemeLift: (id) => {
      const shape = canvas.getShape(id);
      setThemeBrush(shape?.theme ?? "");
    },
    onThemeDrop: () => setThemeBrush(""),
    onGroupSelected: (id) => selectGroup(id),
    onStructuralSelected: (id) => selectStructural(id),
    // The release is where the intent is asked, and the write is the step: the drag's frames only drew it.
    onStructuralMoved: (piece, putBack) => pieceStep(() => moveStructural(piece, putBack)),
    // A room's house shaped on the canvas — a wing resized or added — is written whole, keeping what each wing
    // and the house already stated.
    onRoomHouseEdited: (room, wings) => pieceStep(() => reshapeHouse(room, wings)),
    // A door shift-pressed onto or off a room's wall is written with the room's other doors, whole.
    onRoomDoorsEdited: (room, doors) => pieceStep(() => writeDoors(room, doors)),
    // A chest or a seat dragged inside a room is written with the rest of its list, on the room's house.
    onRoomInteriorEdited: (room, field, cells, wings) => pieceStep(() => writeInterior(room, field, cells, wings)),
    onRoomHouseRefused: (sentence) => fire("OnStructuralNote", sentence),
    // A wall's end dragged to a corner is asked of the intent the way a whole-wall drag is.
    onWallLineEdited: (piece, points, putBack) => pieceStep(() => setWallLine(piece, points, putBack)),
    // Placing, moving and picking a prop all happen on the canvas; the bridge only has to relay the result.
    onDressingChanged: edit(() => afterDressingChange()),
    onPropSelected:    () => fire("OnDressing", dressingState()),
    // A placed prop ends its tool, the same as a completed draw: the toolbar follows the canvas back to select.
    // A tool kept in hand lets go of the prop instead, so the inspector shows what the next press places.
    onDressingPlaced:  () => { if (!dropTool()) canvas.dressingTools?.select(null); },
    // A wing added off a wall is one edit and one undo step; a press that adds none says why.
    onDressingWing: edit((result) => {
      if (result?.refused) fire("OnDressing", dressingState(result.refused));
      else afterDressingChange();
    }),
    // A modifier's mask follows the same three rules, for the same reasons.
    getModifiers:       () => modifiers,
    onModifierTraced:   edit((op, points) => traced(op, points)),
    onModifiersChanged: edit((next) => { modifiers = next; afterModifierChange(pickedModifier); }),
    onModifiersPreview: (next) => { modifiers = next; paintMasks(); },
    onModifierSelected: (id) => { pickedModifier = id; fire("OnModifiers", modifierState()); paintMasks(); },
    onModifierPlaced:   () => { dropTool(); },
    onToolDropped:   () => putDownTool(),
    onShapeDeleted:  edit((id) => { canvas.removeShape(id); recompute(); selectShape(null); markDirty(); }),
    // Taking a point out is one step, opened here because the key press that asks for it is not a pointer
    // press and so has no step open yet; a refused removal changes nothing and costs none. Either way the
    // author is told, because a key that does nothing reads as a dead key.
    onVertexDelete:  (remove) => {
      const result = history.step(remove);
      if (result) noteEdit(result.refused ?? null);
    },
    onShapePromote:  edit((id) => promoteShape(id)),
    onSplit:         edit((a, b) => splitAt(a, b)),
    // A view is not an edit to the board — it is kept beside it — so it is relayed rather than stepped.
    onViewPicked:    (from, look, id) => fire("OnViewPicked", from?.[0] ?? null, from?.[1] ?? null, look[0], look[1], id ?? null),
    onVertexSelected: (shapeId, idx) => {
      const s = canvas.getShape(shapeId);
      const h = s ? clampHeight(s.anchor_heights?.[idx] ?? s.height) : MIN_HEIGHT;
      fire("OnVertexSelected", shapeId ?? null, idx, h);
    },
    // The shift-marked surface-slope control set changed — send each control's index + its current height
    // so the inspector can offer a height box per marked vertex + Apply.
    onSlopeControls: (shapeId, indices) => {
      const s = canvas.getShape(shapeId);
      if (!s?.vertices) { fire("OnSlopeControls", shapeId ?? null, "[]"); return; }
      const base = clampHeight(s.height);
      const controls = indices.map(idx => ({ idx, height: clampHeight(s.anchor_heights?.[idx] ?? base) }));
      fire("OnSlopeControls", shapeId ?? null, JSON.stringify(controls));
    },
  });

  // Promote a rectangle to a polygon (keeps id, so its group membership + selection survive); a no-op
  // for any other type. After promotion the shape edits as a polygon (vertex/midpoint/Bézier).
  function promoteShape(id) {
    const s = canvas.getShape(id);
    if (!s || s.type !== "rectangle") return;
    canvas.updateShape(rectToPolygon(s));
    recompute();
    selectShape(id);
    markDirty();
  }

  // Split tool: the slice a→b cuts the topmost shape it crosses into two, in place. Try shapes
  // top-first; the first that yields a clean two-way cut is replaced by its two halves.
  function splitAt(a, b) {
    for (const s of [...canvas.getShapes()].reverse()) {
      const halves = splitShape(s, a, b);
      if (!halves) continue;
      canvas.removeShape(s.id);
      for (const h of halves)
        canvas.addShape({ ...h, id: genId(), override: h.override ?? false, height: clampHeight(h.height), floor: clampFloor(h.floor) });
      recompute();
      dropTool();
      selectShape(null);
      markDirty();
      return;
    }
  }

  function selectShape(id) {
    canvas.selectShape(id);
    selectStructural(null);
    fire("OnShapeSelected", id ?? null);
    fire("OnGroupSelected", null);
  }

  /**
   * Pick one of the room pieces, or let go of it. What rides to the rail is the piece rather than its
   * id: the shape is not in `canvas.getShape`, so nothing on the other side could look it up, and the rail
   * needs what it states — the role, who it belongs to, and the height a region carries.
   *
   * `heightAuthored` is the fact the rail is for. A region's `height` is the flat surface the layout was
   * written with until an author corrects it, so the rail has to show which of the two an author is looking at.
   */
  function selectStructural(id) {
    canvas.selectStructural(id ?? null);
    const s = id ? canvas.getStructural(id) : null;
    selectedStructuralId = s ? s.id : null;
    // One click selects one thing. The canvas has already dropped the terrain selection; the panel and the
    // rail are told too, or the group list goes on lighting a row whose chrome is gone.
    if (s) { fire("OnShapeSelected", null); fire("OnGroupSelected", null); }
    if (s?.role === "building") { loadDoors(structuralTarget(s).id); loadInterior(structuralTarget(s).id); }
    fire("OnStructuralSelected", s ? JSON.stringify(structuralRow(s)) : null);
  }

  /** A structural piece as the host reads it — `SketchStructuralRow`. */
  const structuralRow = (s) => ({
    id: s.id, role: s.role, color: s.color ?? null, piece: s.piece === true,
    height: s.height ?? null, heightAuthored: s.height_authored === true,
    minX: s.min_x, minZ: s.min_z, maxX: s.max_x, maxZ: s.max_z, carried: s.carried === true,
  });

  /** The piece a structural shape is part of, and which wing of its house a building shape is. */
  function structuralTarget(piece) {
    const building = piece.role === "building" ? /-building(?:-(\d+))?$/.exec(piece.id) : null;
    return building ? { id: piece.id.slice(0, building.index), wing: building[1] ? Number(building[1]) - 1 : 0 }
                    : { id: piece.id, wing: 0 };
  }

  /**
   * The release of a drag on a plan piece. Where the rectangle *is* is the intent's answer, not the canvas's
   * — the sketch draws these out of it — so the move is asked rather than told: the intent write goes first,
   * and a refusal puts the piece back where it stood and says why. Moving the region carries the room seated
   * on it, and every mirror image of the piece moves with it; both are the intent's rule and happen on the
   * far side, so nothing here has to know them.
   *
   * A region's shape id is its piece's id, and a building's is that id with `-building` after it, then `-2`
   * on for every wing past the house's first; the move names which wing was dragged and moves the house. The
   * rectangle is not part of the sketch document — the studio draws the rooms in from the intent — so the
   * move dirties nothing here.
   */
  async function moveStructural(piece, putBack) {
    if (!slug) { canvas.restoreStructural(putBack); return; }
    const { id, wing } = structuralTarget(piece);
    try {
      const res = await fetch(
        `/api/map/${encodeURIComponent(slug)}/intent/pieces/${encodeURIComponent(id)}`, {
          method: "PATCH", headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ part: piece.piece ? undefined : piece.role, minX: piece.min_x, minZ: piece.min_z,
                                 maxX: piece.max_x, maxZ: piece.max_z, wing: wing || undefined }),
        });
      if (!res.ok) {
        canvas.restoreStructural(putBack);
        fire("OnStructuralNote", await refusalText(res));
        return;
      }
    } catch {
      canvas.restoreStructural(putBack);
      fire("OnStructuralNote", "Couldn't move the piece. Try again.");
      return;
    }
    fire("OnStructuralNote", null);
    await refreshRooms();
    await refreshPieces();
    selectStructural(piece.id);
  }

  /** A picked wall's corners changed — one dragged, added or taken out — asked to run through `points`, the wall
   *  put back where it stood on a refusal. */
  async function setWallLine(piece, points, putBack) {
    if (!slug) { canvas.restoreStructural(putBack); return; }
    try {
      const res = await fetch(`/api/map/${encodeURIComponent(slug)}/intent/pieces/${encodeURIComponent(piece.id)}/line`, {
        method: "PUT", headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ points }),
      });
      if (!res.ok) {
        canvas.restoreStructural(putBack);
        fire("OnStructuralNote", await refusalText(res));
        return;
      }
    } catch {
      canvas.restoreStructural(putBack);
      fire("OnStructuralNote", "Couldn't change the wall. Try again.");
      return;
    }
    fire("OnStructuralNote", null);
    await refreshPieces();
    selectStructural(piece.id);
  }

  /**
   * Turn a picked room, its building, or an area a quarter at a time — `quarters` clockwise seen from above,
   * negative the other way. Asked of the intent the way a move is, and read back the same way.
   */
  async function turnStructural(id, quarters) {
    const piece = canvas.getStructural(id);
    if (!slug || !piece) return;
    const target = structuralTarget(piece).id;
    try {
      const res = await fetch(
        `/api/map/${encodeURIComponent(slug)}/intent/pieces/${encodeURIComponent(target)}`, {
          method: "PATCH", headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ part: piece.piece ? undefined : piece.role, turn: quarters }),
        });
      if (!res.ok) { fire("OnStructuralNote", await refusalText(res)); return; }
    } catch {
      fire("OnStructuralNote", "Couldn't turn the piece. Try again.");
      return;
    }
    fire("OnStructuralNote", null);
    await refreshRooms();
    await refreshPieces();
    selectStructural(id);
  }

  /** A drawn rectangle becomes a shape of the active layer. The drag's two end blocks are a line tool's and
   *  are not part of a shape. */
  const addShape = edit(({ from: _from, to: _to, ...partial }) => {
    const shape = { ...partial, id: genId(), override: partial.override ?? false, height: clampHeight(partial.height ?? NEW_SHAPE_HEIGHT), floor: clampFloor(partial.floor) };
    canvas.addShape(shape);
    recompute();
    if (dropTool()) selectShape(shape.id);
    markDirty();
  });

  // The pieces a click places, centred on the block clicked; every other kind is the rectangle dragged out.
  const POINT_KINDS = new Set(["destroyable", "core", "controlPoint", "ironCube", "chest", "observer"]);
  const ROOM_KINDS = new Set(["spawn", "woolRoom"]);

  /** Arm the rectangle tool to place `kind` rather than draw a shape, or `null` to put it back to drawing. */
  function armPiece(kind) {
    pieceKind = readOnly ? null : kind || null;
    canvas.setClickPlaces(!!pieceKind && POINT_KINDS.has(pieceKind));
    if (pieceKind) { selectShape(null); canvas.setActiveTool("rectangle"); }
  }

  /**
   * The two block corners a wall dragged from block `from` to block `to` runs between: the outer corners along
   * each axis the drag moved on, and the shared grid line on one it did not, so a straight drag lays the wall
   * over the blocks it crossed.
   */
  function wallEnds(from, to) {
    const ends = (a, b) => b > a ? [a, b + 1] : b < a ? [a + 1, b] : [a, a];
    const [x1, x2] = ends(from[0], to[0]);
    const [z1, z2] = ends(from[1], to[1]);
    return [[x1, z1], [x2, z2]];
  }

  /**
   * Place a piece where the rectangle was drawn — a wall along the line the drag ran, a click's block for a
   * piece that stands on a point — and read it back. A spawn or wool room placed over no ground also draws a
   * rectangle of ground the size of the room, as an ordinary shape of the active layer.
   */
  async function placePiece(kind, partial) {
    let [minX, minZ, maxX, maxZ] = [partial.min_x, partial.min_z, partial.max_x, partial.max_z];
    if (POINT_KINDS.has(kind)) [maxX, maxZ] = [minX + 1, minZ + 1];
    if (!slug) return;
    const body = kind === "wall"
      ? { kind, points: wallEnds(partial.from ?? [minX, minZ], partial.to ?? [maxX - 1, maxZ - 1]) }
      : { kind, minX, minZ, maxX, maxZ };
    let id;
    try {
      const res = await fetch(`/api/map/${encodeURIComponent(slug)}/intent/pieces`, {
        method: "POST", headers: { "Content-Type": "application/json" },
        body: JSON.stringify(body),
      });
      if (!res.ok) { fire("OnStructuralNote", await refusalText(res)); return; }
      id = (await res.json()).id;
    } catch {
      fire("OnStructuralNote", "Couldn't place the piece. Try again.");
      return;
    }
    if (ROOM_KINDS.has(kind) && !canvas.groundAt((minX + maxX) / 2, (minZ + maxZ) / 2))
      addShape({ type: "rectangle", operation: "add", override: false, min_x: minX, min_z: minZ, max_x: maxX, max_z: maxZ });
    else dropTool();
    fire("OnStructuralNote", null);
    await refreshRooms();
    await refreshPieces();
    selectStructural(id);
  }

  // The canvas tool each shape of place is drawn with; a point is a click.
  const PLACE_TOOLS = { point: "rectangle", box: "rectangle", ring: "polygon", lasso: "lasso", line: "polyline" };

  /** Arm the canvas to draw a place of `shape` — a point, a box, a ring, a lasso or a line — or `null` to put it
   *  back to drawing ground. */
  function armPlace(shape) {
    placeShape = readOnly ? null : shape || null;
    if (!placeShape) return;
    pieceKind = null;
    canvas.setClickPlaces(placeShape === "point");
    selectShape(null);
    canvas.setActiveTool(PLACE_TOOLS[placeShape]);
  }

  /** A drawn place handed on as `{shape, points}`: the block a point was clicked on, the corners of a box, the
   *  outline of a ring or a lasso, the run of a line. Nothing is added to the drawing. */
  function drawnPlace(shape, partial) {
    const points = shape === "point" ? [[partial.min_x + 0.5, partial.min_z + 0.5]]
      : shape === "box" ? [[partial.min_x, partial.min_z], [partial.max_x, partial.max_z]]
      : (partial.vertices ?? []).map(([x, z]) => [x, z]);
    dropTool();
    fire("OnPlaceDrawn", JSON.stringify({ shape: shape === "lasso" ? "ring" : shape, points }));
  }

  /** The house the intent states for `room`, or null where it states none. */
  async function storedHouse(room) {
    try {
      const res = await fetch(`/api/map/${encodeURIComponent(slug)}/intent`);
      if (!res.ok) return null;
      const intent = await res.json();
      return [...(intent.spawns ?? []), ...(intent.wools ?? [])].find(entry => entry.id === room)?.house ?? null;
    } catch { return null; }
  }

  /** Write `room`'s house as the canvas now draws its wings — max-exclusive rectangles, the room's first — each
   *  wing keeping what it stated about itself, and pick `pick`, the last wing where none is named. */
  async function reshapeHouse(room, rects, pick = rects.length - 1) {
    const house = await storedHouse(room) ?? {};
    const wings = rects.map((r, at) => ({ ...(house.wings?.[at] ?? {}), corners: [[r.min_x, r.min_z], [r.max_x - 1, r.max_z - 1]] }));
    // The chests and seats the house states keep their blocks as the room's wing moves under them, pushed back onto
    // the floor where a wall now stands over one.
    const read = interiors.get(room);
    const was = house.wings?.[0]?.corners;
    const carried = {};
    if (read && was && rects[0]) {
      const from = {
        min_x: Math.floor(Math.min(was[0][0], was[1][0])), min_z: Math.floor(Math.min(was[0][1], was[1][1])),
        max_x: Math.floor(Math.max(was[0][0], was[1][0])) + 1, max_z: Math.floor(Math.max(was[0][1], was[1][1])) + 1,
      };
      for (const field of ["chests", "monuments"])
        if (house[field]) carried[field] = cellsCarried(house[field], from, rects[0], read.floor);
    }
    await writeHouse(room, { ...house, ...carried, wings }, pick);
  }

  /** Write `room`'s chests or seats — `field` is `chests` or `monuments` — as the canvas now draws them, on the house
   *  it states, or on one of the wings the canvas draws where it states none. */
  async function writeInterior(room, field, cells, rects) {
    const house = await storedHouse(room) ?? {};
    const wings = house.wings?.length ? house.wings
      : rects.map(r => ({ corners: [[r.min_x, r.min_z], [r.max_x - 1, r.max_z - 1]] }));
    await writeHouse(room, { ...house, wings, [field]: cells }, wingOf(selectedStructuralId)?.wing ?? 0);
  }

  /** Write `room`'s house whole, read the board back and pick wing `pick` of it; a refusal puts the drawing back
   *  and says why. */
  async function writeHouse(room, house, pick = 0) {
    if (!slug) return;
    try {
      const res = await fetch(`/api/map/${encodeURIComponent(slug)}/intent/pieces/${encodeURIComponent(room)}/house`, {
        method: "PUT", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ house }),
      });
      if (!res.ok) fire("OnStructuralNote", await refusalText(res));
      else fire("OnStructuralNote", null);
    } catch {
      fire("OnStructuralNote", "Couldn't change the house. Try again.");
    }
    await refreshRooms();
    await refreshPieces();
    selectStructural(pick > 0 ? `${room}-building-${pick + 1}` : `${room}-building`);
  }

  /** Read the doors `room` is built with and draw them on its house — a room stating none shows the one it is
   *  given. */
  async function loadDoors(room) {
    if (!slug) return;
    try {
      const res = await fetch(`/api/map/${encodeURIComponent(slug)}/intent/pieces/${encodeURIComponent(room)}/doors`);
      if (!res.ok) return;
      canvas.setRoomDoors(room, (await res.json()).doors ?? []);
    } catch { /* the house keeps the doors it last drew */ }
  }

  /** Read the chests and seats `room` is built with and draw them inside its house — a room stating none shows
   *  the ones it derives. */
  async function loadInterior(room) {
    if (!slug) return;
    try {
      const res = await fetch(`/api/map/${encodeURIComponent(slug)}/intent/pieces/${encodeURIComponent(room)}/interior`);
      if (!res.ok) return;
      const interior = await res.json();
      interiors.set(room, interior);
      canvas.setRoomInterior(room, interior);
    } catch { /* the house keeps the markers it last drew */ }
  }

  /** Write `room`'s doors whole and draw them, and the chests and seats they settle, as built; a refusal keeps the
   *  doors as they were and says why. */
  async function writeDoors(room, doors) {
    if (!slug) return;
    try {
      const res = await fetch(`/api/map/${encodeURIComponent(slug)}/intent/pieces/${encodeURIComponent(room)}/doors`, {
        method: "PUT", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ doors }),
      });
      if (!res.ok) fire("OnStructuralNote", await refusalText(res));
      else fire("OnStructuralNote", null);
    } catch {
      fire("OnStructuralNote", "Couldn't change the doors. Try again.");
    }
    iso.drop();
    await loadDoors(room);
    await loadInterior(room);
  }

  /** Take wing `wing` out of `room`'s house. The room's own wing stays, and so does any wing the rest would no
   *  longer meet; a refusal says why and changes nothing. */
  async function deleteRoomWing(room, wing) {
    const house = await storedHouse(room);
    const wings = house?.wings ?? [];
    if (wing <= 0 || wing >= wings.length) { fire("OnStructuralNote", "The room's own wing stays."); return; }
    const rest = wings.filter((_, at) => at !== wing);
    if (!rectsJoinUp(wingRects({ wings: rest }))) { fire("OnStructuralNote", "The other wings would no longer meet."); return; }
    await writeHouse(room, { ...house, wings: rest }, wing - 1);
  }

  /** Delete a picked piece and every image of it, and read the board back. */
  async function deleteStructural(id) {
    const piece = canvas.getStructural(id);
    if (!slug || !piece) return;
    try {
      const res = await fetch(
        `/api/map/${encodeURIComponent(slug)}/intent/pieces/${encodeURIComponent(piece.id)}`, { method: "DELETE" });
      if (!res.ok) { fire("OnStructuralNote", await refusalText(res)); return; }
    } catch {
      fire("OnStructuralNote", "Couldn't delete the piece. Try again.");
      return;
    }
    selectStructural(null);
    await refreshRooms();
    await refreshPieces();
  }

  /** The rooms of the layer being drawn on, and on the ground layer every other piece with them. */
  // A room drawn from the intent is picked only as its orbit's authored image: the rest move with it.
  function showStructural() {
    const rooms = (layers[active].structural ?? [])
      .map(room => carriedRooms.has(structuralTarget(room).id) ? { ...room, carried: true } : room);
    const shown = active === 0 ? [...rooms, ...pieces] : rooms;
    canvas.setStructural(shown);
    // Layout's list: every piece but a room's building, which is reached through its room.
    fire("OnPieces", JSON.stringify(shown.filter(s => s.role !== "building").map(structuralRow)));
  }

  /** Read every piece that is not a room from the intent, where the studio says it stands. Every piece write
   *  ends here, and the intent is no part of the document the 3-D preview's mesh is stamped against, so the
   *  mesh is let go of too: a moved wall would otherwise be drawn where it stood. */
  async function refreshPieces() {
    if (!slug) return;
    iso.drop();
    let list;
    try {
      const res = await fetch(`/api/map/${encodeURIComponent(slug)}/intent/pieces`);
      if (!res.ok) return;
      list = await res.json();
    } catch { return; }
    const read = Array.isArray(list) ? list : [];
    carriedRooms = new Set(read.filter(p => (p.kind === "spawn" || p.kind === "woolRoom") && p.carried).map(p => p.id));
    pieces = read
      .filter(p => p.kind !== "spawn" && p.kind !== "woolRoom")
      .map(p => ({
        id: p.id, type: "rectangle", role: p.kind, color: p.color || null, piece: true, carried: p.carried === true,
        min_x: p.minX, min_z: p.minZ, max_x: p.maxX, max_z: p.maxZ, ...(p.line ? { line: p.line } : {}),
        ...(p.shape ? { shape: p.shape } : {}),
      }));
    showStructural();
  }

  /**
   * Read the rooms back after a move. The move carried more than the dragged rectangle — the building on a
   * region, every mirror image of the piece — so where each room stands is taken from the studio's answer,
   * and what the canvas holds about a room's ground (a height corrected and not yet saved) is kept.
   */
  async function refreshRooms() {
    let doc;
    try {
      const res = await fetch(`/api/map/${encodeURIComponent(slug)}/sketch`);
      if (!res.ok) return;
      doc = await res.json();
    } catch { return; }
    const ground = layers[0];
    if (!ground) return;
    const held = new Map((ground.structural ?? []).map(sh => [sh.id, sh]));
    ground.structural = (doc.layers?.[0]?.layout?.shapes ?? []).filter(sh => sh.role).map(sh => {
      const kept = held.get(sh.id);
      return kept ? { ...kept, min_x: sh.min_x, min_z: sh.min_z, max_x: sh.max_x, max_z: sh.max_z } : sh;
    });
    if (active === 0) showStructural();
  }

  /**
   * Correct the height a room piece stands at. It writes the number and the flag together, because either
   * alone is a lie: the number without the flag reads as the layout's own, and the flag without a number says
   * an author corrected something to the value the layout already stated. It writes `hold` with them, which is
   * what makes the terraform keep the room at the number rather than settle it on the ground under it.
   *
   * A `building` carries no height — the region it stands in is its ground — so
   * there is nothing here for one to state and the rail offers no field.
   */
  function setStructuralHeight(id, height) {
    const list = layers[active].structural ?? [];
    const s = list.find(x => x.id === id);
    if (!s || s.role === "building") return;
    s.height = clampHeight(height);
    s.height_authored = true;
    s.relief_scope = "hold";
    showStructural();
    canvas.selectStructural(id);
    selectStructural(id);
    markDirty();
  }

  function selectGroup(id) {
    canvas.selectGroup(id ?? null);
    // A single-member group shows the shape inspector (its member) — set height / convert / op without
    // drilling; a multi-shape group shows the group inspector. Either way the canvas keeps the group
    // selected, so arrow-nudge (and later rotate) act on the whole group. A phase placing things of its own
    // drills to neither: the canvas leaves no member selected there, the Draw actions are unavailable, and a
    // selected shape is what the shape-level chords reach.
    const single = canvas.selectedId;
    selectStructural(null);
    fire("OnShapeSelected", single);
    fire("OnGroupSelected", single ? null : canvas.selectedGroupId);
  }

  // Rotate the current selection by `deg` degrees about its bbox centre (the inspector's numeric field; the
  // canvas owns the drag-handle path). Group selected → all its members; a drilled shape → just that shape.
  function rotateSelected(deg) {
    const rad = (deg || 0) * Math.PI / 180;
    if (!rad) return;
    let ids;
    if (canvas.selectedGroupId) { const isl = groups.find(i => i.id === canvas.selectedGroupId); ids = isl?.shapeIds ?? []; }
    else if (canvas.selectedId) ids = [canvas.selectedId];
    else return;
    const shapes = ids.map(id => canvas.getShape(id)).filter(Boolean);
    if (!shapes.length) return;
    const b = boundsOfShapes(shapes);
    const pivot = [(b.min_x + b.max_x) / 2, (b.min_z + b.max_z) / 2];
    for (const s of shapes) canvas.updateShape(rotateShape(s, rad, pivot));
    recompute();
    markDirty();
  }

  // Settle the groups from the canvas's current shapes and push results to the canvas + panel. A group the
  // layer was loaded with stays as stated until an edit touches it (`settleGroups`); a piece no loaded record
  // reaches carries its identity from the previous groups, which `restoreFromSaved` (load only) leaves out.
  function recompute(restoreFromSaved = false) {
    const shapes = canvas.getShapes();
    const next = settleGroups(shapes, layers[active].savedMetas ?? [], layers[active].baseline ?? new Map(),
                              restoreFromSaved ? [] : groups);
    groups = next;
    layers[active].groups = next;
    layers[active].shapes = shapes;
    // `mirrors` rides along because the rasterizer fans only the groups that opted in, so a ghost anywhere
    // else is terrain that will never be built.
    canvas.setGroups(next.map(i => ({ id: i.id, shapeIds: i.shapeIds, exterior: i.exterior, holes: i.holes, mirrors: i.mirrors })));
    canvas.setGhostGroups(ghostPolys());
    refreshMirror();
    pushLayout();
    pushLayers();
    iso.drop();
    refreshPaint();   // the geometry moved, so the paint on it has too (no-op unless the overlay is on)
    // The modifiers run over the ground the shapes build, so moving the geometry re-shapes what they make.
    refreshRelief();
  }

  // ── the 3-D preview ────────────────────────────────────────────────────────
  // The picture is the world the export builds, not a second guess at it: the live layout goes to
  // `sketch/columns`, which runs the real build over it and answers every column's solid runs, and
  // `column-mesh.js` turns those into triangles. The client decides nothing about height — which is the
  // point, because it cannot: a shape's top is settled by the modifier stack and then again by
  // whatever the shape says about being erected, and neither is derivable here without a second copy of the
  // solver. Extruding in the browser would take only the first of those three stages.
  const NO_MAP = "This sketch has no map to build.";
  const columnsUrl = () => slug ? `/api/map/${encodeURIComponent(slug)}/sketch/columns${stepQuery("?")}` : null;
  const layoutBody = () => JSON.stringify(handle.getState());

  const iso = isoPreview({
    canvas,
    url: columnsUrl,
    missing: NO_MAP,
    state: layoutBody,
    bounds: () => setup.bbox,
    // What the build left out. The preview draws the world the export builds, so a shape the board's own
    // algebra discards is simply not in the picture — and an absence looks exactly like ground nobody drew.
    // The findings name which shapes, so the host can say so rather than leaving the author to notice. The
    // layers travel with them, and which of them are hidden.
    onBuilt: (payload, hidden) => {
      fire("OnIsoNotBuilt", JSON.stringify(payload.warnings ?? []));
      fire("OnIsoLayers", JSON.stringify({ layers: payload.layers ?? [], hidden }));
    },
    // A build that did not happen has nothing to report as left out; a stale list would name shapes
    // against a picture that is not on screen.
    onUnavailable: (reason) => { fire("OnIsoNotBuilt", "[]"); fire("OnIsoUnavailable", reason); },
  });

  // ── the Board layer: the built board from straight above, for placing a view ──
  // Drawn from the same columns the 3-D preview meshes, so it is the full build — trees, houses, fluids — and
  // it is asked for once per layout: placing a view edits nothing, so the board it shows cannot go stale
  // while it is up.
  let boardView = false, boardStamp = null;

  const boardFeed = liveFeed({
    url: columnsUrl,
    body: layoutBody,
    async onAnswer(payload, sent) {
      if (!boardView) return;
      const { boardMap } = await import("../render/board-map.js");
      boardStamp = sent;
      canvas.loadBoardLayer(boardMap(payload));
    },
    onRefused: (sentence) => { if (boardView) fire("OnBoardUnavailable", sentence); },
    onUnreachable: (sentence) => { if (boardView) fire("OnBoardUnavailable", sentence); },
  });

  function loadBoard() {
    if (!slug) { fire("OnBoardUnavailable", NO_MAP); return; }
    if (boardStamp === layoutBody()) return;
    boardFeed.request();
  }

  function refreshMirror() {
    if (!mirrorVisible || !setup.mirror_mode) { canvas.setMirrorPolygons([]); return; }
    const { cx = 0, cz = 0 } = setup.center ?? {};
    canvas.setMirrorPolygons(computeMirrorPreview(groups, setup.mirror_mode, cx, cz));
  }

  // Push the group→shape tree to the Blazor panel (compact — render fields + a precomputed dim label).
  function pushLayout() {
    const shapes = canvas.getShapes().map(s => ({
      id: s.id, type: s.type, operation: s.operation, override: !!s.override, dim: dimLabel(s),
      height: clampHeight(s.height), floor: clampFloor(s.floor),
      heightMode: s.height_mode ?? "", skirt: s.skirt ?? 0, reliefScope: s.relief_scope ?? "",
      radius: s.radius ?? 0, strokeEdge: s.stroke_edge ?? "", strokeSeed: s.stroke_seed ?? 0,
      turn: s.turn ?? 0, tilt: s.tilt ?? 0, sunk: s.sunk ?? 0, tube: s.tube ?? 0,
      deckCrown: s.deck?.[0] ?? 0, deckEnd: s.deck?.[1] ?? s.deck?.[0] ?? 0,
    }));
    fire("OnLayout", JSON.stringify({ groups: uniqueGroups(groups), shapes }));
  }

  // Push the layer list (id/name/base_y + active) to the Blazor layer panel.
  function pushLayers() {
    fire("OnLayers", JSON.stringify({ active: layers[active].id, layers: layers.map(L => ({ id: L.id, name: L.name, baseY: L.baseY, underside: L.stated?.underside ?? null })) }));
  }

  /** Tell the canvas which layer is being drawn on, so whatever is placed lands on it. */
  function pushActiveLayer() { canvas.dressing?.setLayer(layers[active]?.id ?? ""); }

  // Load the active layer's shapes onto the canvas (after a switch/delete) and recompute. The active layer's
  // locked plan pieces ride alongside as a render-only overlay — never a drawn/edited shape.
  //
  // `groups` is seeded from the layer being loaded before the recompute, because `recompute` carries
  // identity over from whatever `groups` holds: leaving the outgoing layer's there matches the incoming
  // group against a stranger by centroid and adopts its id. Two layers of one board are centred on the same
  // place, so the match always succeeds and the ground of a stacked board comes back named after the layer
  // under it, writing the wrong id into the document on the next save.
  function loadActiveToCanvas() {
    canvas.clearShapes();
    for (const sh of layers[active].shapes) canvas.addShape({ ...sh });
    showStructural();
    selectShape(null);
    pushActiveLayer();
    groups = layers[active].groups ?? [];
    recompute(!groups.length && (layers[active].savedMetas?.length ?? 0) > 0);
  }

  function switchLayer(id) {
    const i = layers.findIndex(L => L.id === id);
    if (i < 0 || i === active) return;
    syncActive();
    active = i;
    loadActiveToCanvas();
    markDirty();
  }

  function addLayer() {
    syncActive();
    const baseY = Math.max(0, ...layers.map(L => L.baseY)) + 10;   // stack the new slab above by default
    layers.push({ id: genId(), name: `Layer ${layers.length + 1}`, baseY, shapes: [], structural: [], groups: [], savedMetas: [], baseline: new Map() });
    active = layers.length - 1;
    loadActiveToCanvas();
    markDirty();
  }

  function deleteLayer(id) {
    if (layers.length <= 1) return;             // always keep one layer
    const i = layers.findIndex(L => L.id === id);
    if (i < 0) return;
    syncActive();
    layers.splice(i, 1);
    hiddenLayers.delete(id);
    canvas.setHiddenLayers([...hiddenLayers]);
    if (active > i) active--;
    if (active >= layers.length) active = layers.length - 1;
    loadActiveToCanvas();
    markDirty();
  }

  function renameLayer(id, name) { const L = layers.find(l => l.id === id); if (!L) return; L.name = name; pushLayers(); markDirty(); }
  // The underside rides in `stated` with the other layer fields the editor does not draw; null takes it off.
  function setLayerUnderside(id, json) {
    const L = layers.find(l => l.id === id); if (!L) return;
    const { underside, ...rest } = L.stated ?? {};
    L.stated = json ? { ...rest, underside: JSON.parse(json) } : rest;
    pushLayers(); iso.drop(); markDirty();
  }
  function setLayerBaseY(id, y) { const L = layers.find(l => l.id === id); if (!L) return; L.baseY = y; pushLayers(); iso.drop(); markDirty(); }

  // Move the selection by whole blocks. A group moves as its shapes; a drilled shape moves alone.
  function nudge(dx, dz) {
    if (selectOnly || readOnly) return false;   // select-only: the arrows are a move, and moving belongs to Draw
    return history.step(() => nudgeBy(dx, dz));
  }

  function nudgeBy(dx, dz) {
    let moved = false;
    if (canvas.selectedGroupId) {
      const isl = groups.find(i => i.id === canvas.selectedGroupId);
      for (const sid of (isl?.shapeIds ?? [])) {
        const s = canvas.getShape(sid);
        if (s) { canvas.updateShape(translateShape(s, dx, dz)); moved = true; }
      }
    } else if (canvas.selectedId) {
      const s = canvas.getShape(canvas.selectedId);
      if (s) { canvas.updateShape(translateShape(s, dx, dz)); moved = true; }
    }
    if (!moved) return false;
    recompute();
    markDirty();
    return true;
  }

  const onCanvas = () => wrapEl?.offsetParent != null;
  // One binding over the four arrows rather than four: they are one gesture with a direction, and a sheet
  // that lists them separately says the same sentence four times.
  const ARROWS = { arrowleft: [-1, 0], arrowright: [1, 0], arrowup: [0, -1], arrowdown: [0, 1] };
  const step = (e, by) => {
    const [dx, dz] = ARROWS[e.key.toLowerCase()] ?? [0, 0];
    return nudge(dx * by, dz * by);
  };
  Keys.register("sketch-bridge", [
    { id: "sketch.nudge", keys: Object.keys(ARROWS), label: "Move the selection 1 block",
      group: "Canvas", when: onCanvas, run: (e) => step(e, 1) },
    { id: "sketch.nudge16", keys: Object.keys(ARROWS).map(key => `shift+${key}`),
      label: "Move the selection 16 blocks", group: "Canvas", when: onCanvas, run: (e) => step(e, 16) },
    { id: "sketch.undo", keys: "mod+z", label: "Undo", group: "Everywhere",
      when: () => onCanvas() && !readOnly, inField: true, run: () => history.undo() },
    { id: "sketch.redo", keys: ["mod+shift+z", "mod+y"], label: "Redo", group: "Everywhere",
      when: () => onCanvas() && !readOnly, inField: true, run: () => history.redo() },
    { id: "sketch.duplicate", keys: "mod+d", label: "Duplicate the selected shape", group: "Canvas",
      when: () => onCanvas() && !selectOnly && !readOnly && !!canvas.selectedId, run: () => duplicateSelected() },
  ]);

  // ── undo ────────────────────────────────────────────────────────────────────────────────────────
  // Each phase that edits the document keeps its own stack (`UNDO_PHASES`), and a step is made in the phase in
  // view. A step is the parts of the document it changed (`sketch-undo.js`), so nothing here has to know which
  // edit happened, only that one did. A step is opened before an edit and closed after it, and closing compares
  // the two: a press that changed nothing costs no step, and a drag that fires on every frame between one open
  // and one close costs exactly one. Taking one back restores its own phase's parts, and another phase's only
  // where that phase has not changed it since.
  //
  // A play piece is not in the layout: it is the intent's, written on the server. So a step that took one also
  // holds the intent's text as the part `intent`, and stepping over it writes the intent back. While a piece
  // write is open the layout's own steps are held, so the ground a room placement draws is part of the
  // placement's step rather than one of its own. Piece writes take turns (`intentTurns`), so two placed close
  // together are two steps.
  const HISTORY_DEPTH = 60;
  const history = {
    stacks: Object.fromEntries(UNDO_PHASES.map(phase => [phase, { past: [], future: [] }])),
    phase: "draw", pending: null, held: false, moving: false,
    /** The stack of the phase in view, or null where that phase takes no undo. */
    get here() { return this.stacks[this.phase] ?? null; },
    /** Open a step, unless one is already open. Answers whether this call is the one that opened it — only
     *  that caller may close it, so an edit arriving mid-drag folds into the drag rather than ending it. */
    begin() {
      if (this.held || this.pending !== null) return false;
      this.pending = { phase: this.phase, parts: partsNow() };
      return true;
    },
    end() {
      if (this.pending === null) return;
      const { phase, parts } = this.pending;
      this.pending = null;
      if (!this.held) this.record(phase, parts, partsNow());
    },
    /** Keep what changed between `before` and `after` as `phase`'s step back. */
    record(phase, before, after) {
      const stack = this.stacks[phase];
      const step = stack ? stepBetween(phase, before, after) : null;
      if (!step) return;
      stack.past.push(step);
      if (stack.past.length > HISTORY_DEPTH) stack.past.shift();
      stack.future.length = 0;
      pushHistory();
    },
    /** Run an edit as one step. Inside an already-open step it folds into that one. */
    step(fn) {
      const mine = this.begin();
      try { return fn(); } finally { if (mine) this.end(); }
    },
    undo() { return this.move(true); },
    redo() { return this.move(false); },
    /** Take the phase in view one step back or forward. A step holding the intent writes it back before the
     *  drawing is restored; one the studio refuses stays where it was and says why. One step at a time: a press
     *  while one is on its way does nothing, and a press while a piece write is in flight waits for its step, so
     *  it steps over that write rather than the one before it. */
    async move(back) {
      const stack = this.here;
      if (this.moving || !stack) return false;
      const [from, to] = back ? [stack.past, stack.future] : [stack.future, stack.past];
      this.moving = true;
      // A step over the intent, or any step while the intent is being written, waits its turn behind the piece
      // write in flight; a step of the drawing alone with nothing in flight is taken at once.
      const release = intentTurns.busy || from.at(-1)?.before.intent !== undefined ? await intentTurns.take() : null;
      try {
        if (!from.length) return false;
        const entry = from[from.length - 1];
        const now = partsNow();
        if (entry.before.intent !== undefined) {
          now.intent = await intentText();
          if (now.intent === null) return false;
        }
        const { restore: parts, forward } = stepBack(now, entry);
        const intent = parts.intent !== undefined;
        if (intent && !(await writeIntent(parts.intent))) return false;
        from.pop();
        to.push(forward);
        restore({ ...now, ...parts });
        if (intent) { await refreshRooms(); await refreshPieces(); }
        pushHistory();
        return true;
      } finally {
        this.moving = false;
        release?.();
      }
    },
    get canUndo() { return (this.here?.past.length ?? 0) > 0; },
    get canRedo() { return (this.here?.future.length ?? 0) > 0; },
  };

  /** The stored intent as text, or null where it could not be read. */
  async function intentText() {
    if (!slug) return null;
    try {
      const res = await fetch(`/api/map/${encodeURIComponent(slug)}/intent`);
      return res.ok ? await res.text() : null;
    } catch { return null; }
  }

  /** Write the intent back whole, as a step held it; a refusal says why. */
  async function writeIntent(text) {
    try {
      const res = await fetch(`/api/map/${encodeURIComponent(slug)}/intent`, {
        method: "PUT", headers: { "Content-Type": "application/json" }, body: text,
      });
      if (!res.ok) { fire("OnStructuralNote", await refusalText(res)); return false; }
    } catch {
      fire("OnStructuralNote", "Couldn't save the game settings. Try again.");
      return false;
    }
    fire("OnStructuralNote", null);
    iso.drop();
    return true;
  }

  // Whatever writes the intent takes a turn: a piece write and an undo or redo over one each wait for the one
  // before to finish, so two writes made close together are two steps, and a step back after a write steps
  // over that write. `take()` answers once it is this caller's turn, with the function that ends it.
  const intentTurns = {
    tail: Promise.resolve(), busy: 0,
    take() {
      this.busy++;
      let end;
      const ended = new Promise(resolve => { end = resolve; });
      const turn = this.tail.then(() => () => { this.busy--; end(); });
      this.tail = this.tail.then(() => ended);
      return turn;
    },
  };

  // A piece write as one step: the intent and the layout as they stood before it, kept where either changed,
  // and a write the studio refused changed nothing and costs none.
  let pieceBefore = null;
  let pieceTurn = null;
  async function beginPieceStep() {
    const turn = await intentTurns.take();
    pieceTurn = turn;
    history.held = true;
    pieceBefore = { phase: history.phase, parts: partsNow(), intent: await intentText() };
  }
  async function endPieceStep() {
    const turn = pieceTurn;
    if (!turn) return;
    pieceTurn = null;
    try {
      history.held = false;
      const before = pieceBefore;
      pieceBefore = null;
      if (!before || before.intent === null) return;
      const intent = await intentText();
      if (intent !== null) history.record(before.phase, { ...before.parts, intent: before.intent }, { ...partsNow(), intent });
    } finally {
      turn();
    }
  }
  async function pieceStep(write) {
    await beginPieceStep();
    try { return await write(); } finally { await endPieceStep(); }
  }

  const partsNow = () => documentParts(handle.getState());

  /** Put the document back to `parts`, every one of them, with the setup as it stands. */
  function restore(parts) {
    const state = composeParts(handle.getState(), parts);
    // What was picked, in each of the things that can be. Restoring the document rebuilds the prop document
    // from scratch, and building one clears its selection — so each is taken back afterwards where the step
    // left it standing.
    const wasSelected = canvas.selectedId;
    const wasModifier = pickedModifier;
    const wasProp = canvas.dressingTools?.selectedId ?? null;
    const wasPiece = selectedStructuralId;
    handle.load(state, true);
    // A shape that survived the step keeps its selection; one the step created is gone, so the selection
    // clears rather than naming nothing.
    if (wasSelected && canvas.getShape(wasSelected)) selectShape(wasSelected); else selectShape(null);
    canvas.modifierTools?.select(modifiers.some(modifier => modifier.id === wasModifier) ? wasModifier : null);
    if (wasProp && canvas.dressing.byId?.(wasProp)) canvas.dressingTools?.select(wasProp);
    // A plan piece survives every step — the plan writes it, not the author — so what a step back changes is
    // what it states, and the rail is re-announced rather than re-picked.
    if (wasPiece) selectStructural(wasPiece);
    markDirty();

    // A step reloads the whole document, so every phase reading a part of it has to be told. `load` puts
    // the shapes back on the canvas and `selectShape` re-announces the selection, which is the Draw phase
    // entire. The modifiers and the props are restored on the canvas by the same call and then not announced, so
    // their panels would go on listing what the step just undid, and the overlays drawn from the server would
    // go on showing the surface it was solved for. Each phase is told the way its own edits tell it; the
    // theme finish is announced by `load` itself.
    fire("OnDressing", dressingState());
    fire("OnModifiers", modifierState());
    paintMasks();
    syncRelief();                  // the statement moved, so the contours and the shading it produced have too
    refreshChanges({ now: true });
    refreshPaint({ now: true });
    iso.drop();                 // and the meshed board is a picture of a document that is no longer open
  }

  const pushHistory = () => fire("OnHistory", history.canUndo, history.canRedo);

  // A press on the canvas opens a step and the release closes it, so a drag — which marks dirty on every
  // frame — is one step back however many frames it took.
  wrapEl?.addEventListener("pointerdown", () => history.begin());
  const endStep = () => history.end();
  window.addEventListener("pointerup", endStep);

  /** Copy the selected shape clear of its original, and select the copy. */
  function duplicateSelected() {
    const source = canvas.getShape(canvas.selectedId);
    if (!source) return false;
    return history.step(() => {
      const copy = { ...structuredClone(source), id: genId() };
      canvas.addShape(translateShape(copy, 4, 4));
      recompute();
      selectShape(copy.id);
      markDirty();
      return true;
    });
  }

  /** The board's frame, centre and mirror. `keepView` states the working area without framing it: the camera
   *  is the author's, and a restore that moves it reads as a different board rather than as a step back.
   *  Every change of setup — a load, an edit, a step taken back — is announced as `OnSetup(mirrorMode, cx, cz)`,
   *  so the host holds what the document holds and states it nowhere else. */
  function applySetup(s, keepView) {
    setup = { bbox: s.bbox ?? setup.bbox, center: s.center ?? setup.center, mirror_mode: s.mirror_mode ?? setup.mirror_mode };
    if (s.bbox) { canvas.setBbox(setup.bbox); if (!keepView) canvas.fitToBbox(); }
    if (s.center !== undefined) canvas.setCenter(setup.center.cx ?? 0, setup.center.cz ?? 0);
    if (s.mirror_mode !== undefined) canvas.setMode(setup.mirror_mode);
    refreshMirror();
    fire("OnSetup", setup.mirror_mode ?? "", setup.center?.cx ?? 0, setup.center?.cz ?? 0);
  }

  function groupById(id) { return groups.find(i => i.id === id); }

  // A group's name or mirror flag, set on every part of it and on the record it was loaded as, so the
  // change outlives the next settle whether the group is kept as stated or recomputed.
  function setGroupField(groupId, field, value) {
    for (const part of groups) if (part.id === groupId) part[field] = value;
    for (const record of layers[active].savedMetas ?? []) if (record.id === groupId) record[field] = value;
  }

  // ── terrain-paint themes ────────────────────────────
  // The theme state the Theme phase reads: the registry, the map default, and the resolved per-shape override
  // (every shape carrying a `theme`). The group tree is the selection surface, so the phase derives an
  // group's theme from its member shapes (uniform → that theme, else mixed).
  function themesState() {
    const shapeThemes = {};
    let shapeCount = 0;
    syncActive();
    // Every layer, not the one being drawn on: a theme is the board's, so what carries one and how many
    // could are counted over the same set or the coverage answers a question nobody asked.
    for (const L of layers) for (const s of (L.shapes || [])) {
      shapeCount++;
      if (s.theme) shapeThemes[s.id] = s.theme;
    }
    // The room shells ride along because the Theme inspector reads them with the rest of the finish: a kind
    // that is absent was never asked, and one holding null was bound to no building at all. The biome travels
    // as the field itself and the library row it was copied from.
    return JSON.stringify({
      themes, themeSources, mapTheme: mapTheme || "", shapeThemes, shapeCount,
      roomStyles, biome: { field: biome ?? null, source: biomeSource },
      paint, modifierIds: modifiers.map(modifier => modifier.id),
    });
  }
  const announceThemes = () => fire("OnThemes", themesState());
  // A theme edit is a discrete action the author is waiting on the result of, so it repaints at once; only
  // the continuous geometry stream (drag, resize) is worth coalescing.
  function afterThemeChange() { syncActive(); markDirty(); announceThemes(); refreshPaint({ now: true }); }

  // ── dressing ────────────────────────────────────────────────
  // Placed props live on the canvas (it is where they are put, moved and picked); the bridge announces changes
  // and carries them in and out of the stored document. Unlike a theme edit this does not repaint the Blocks
  // overlay: that shows the painter's surface colours, and dressing adds blocks *above* the surface.
  function dressingState(note) {
    const tools = canvas.dressingTools;
    const selectedId = tools?.selectedId ?? null;
    return JSON.stringify({
      props: canvas.dressing.props,
      selectedId,
      // Which wing of a picked building the inspector edits.
      wing: tools?.selectedWing ?? 0,
      selected: selectedId ? canvas.dressing.byId(selectedId) : null,
      // The recipes travel with the state, because a placement names one and a preview of a placement has no
      // document behind it: what the inspector posts has to carry both halves or the key resolves to nothing.
      styles: canvas.dressing.styles,
      note: note ?? null,
    });
  }

  function afterDressingChange(note) { markDirty(); fire("OnDressing", dressingState(note)); }

  // ── the painted Blocks overlay ─────────────────────────────────────────────
  // The Blocks toggle shows the blocks the export places, not an approximation of them: the live layout goes
  // to `sketch/paint`, which runs the real painter over it and returns one colour per footprint cell, and the
  // canvas blits that as a bitmap. So a voronoi reads as its cells and a noise field as its patches — a
  // client-side "one representative colour per theme" could never show either. Only fetched while the overlay
  // is on, and coalesced: geometry edits fire continuously, and a paint is worth one round-trip per settle.
  // The wait is short because the paint itself is: a typical board repaints in tens of milliseconds, so this
  // is what a drag's trailing edge costs, not a cushion for slow work.
  //
  // It takes BOTH the Blocks toggle and the Theme phase. Theming is a finishing pass over a finished sketch,
  // so while the shapes are still being drawn the overlay shows the plain voxelization and nothing else —
  // that is what Blocks is for there, the exact cells an export would fill. Not painting during Draw also
  // costs the drawing loop nothing: no round-trip fires at all.
  const PAINT_DEBOUNCE_MS = 120;
  let blocksOn = false, paintPhase = false;
  const paintWanted = () => blocksOn && paintPhase;

  // Offline, refused or mid-navigation: the overlay keeps the stone footprint.
  const paintFeed = liveFeed({
    url: () => `/api/map/${encodeURIComponent(slug)}/sketch/paint`,
    body: layoutBody,
    delay: PAINT_DEBOUNCE_MS,
    onAnswer(data) {
      // Two wire forms, both palette-indexed: row-major runs (what a painted board almost always is), or a
      // per-cell list. The bitmap decoder reads runs directly; the cell list needs its colours expanded.
      const pixels = data.pixels;
      if (!pixels.runs && pixels.color_idx) pixels.colors = pixels.color_idx.map(i => pixels.palette[i]);
      canvas.loadPaintLayer(pixels);
      // What each rule takes goes to the rule list, and the columns stay here for the tint a hovered row asks for.
      paintClaims = new Map((data.rules ?? []).map(claim => [claim.rule, claim.runs]));
      if (tintedRule !== null) canvas.setPaintTint(paintClaims.get(tintedRule));
      fire("OnPaintRules", JSON.stringify((data.rules ?? []).map(({ rule, columns, shadowed }) => ({ rule, columns, shadowed }))));
    },
  });

  // The columns each paint rule took in the last paint, by rule id, and the rule whose columns are tinted.
  let paintClaims = new Map(), tintedRule = null;

  function refreshPaint({ now = false } = {}) {
    if (!paintWanted() || !slug) return;
    paintFeed.schedule({ now });
  }

  // Bring the overlay in line with the toggle + the phase: paint when both want it, drop the bitmap when
  // either stops, so re-entering can't flash a stale one.
  function syncPaint() {
    if (paintWanted()) refreshPaint({ now: true });
    else { paintFeed.cancel(); canvas.loadPaintLayer(null); canvas.setPaintTint(null); }
  }

  // ── the modifier stack ─────────────────────────────────────────────────────
  // The stack runs on the server, in the build every read takes, so the contours, the paint and the 3-D
  // preview are what show its effect. The board outlines every mask in Terraform, and the picked one with its
  // images under the map's symmetry.
  const modifierState = () => JSON.stringify({ modifiers, selectedId: pickedModifier, addingTo, step: groundStep, changes });

  /** The modifiers that run: the ones not switched off, which is what a step counts. */
  const modifiersOn = () => modifiers.filter(modifier => !modifier.off).length;

  /** `step=N` for a read of the ground after N modifiers, led by `lead`; empty when every modifier runs. */
  const stepQuery = (lead) => groundStep === null ? "" : `${lead}step=${groundStep}`;

  /** A step beyond the last modifier that is on is no step: the stack grew or a modifier was switched off. */
  function clampStep() {
    if (groundStep !== null && groundStep >= modifiersOn()) groundStep = null;
  }

  /** An edit to a modifier the step does not reach would change nothing on show, so it returns the view to
   *  the whole stack; an edit at or before the step keeps it. */
  function revealEdited(id) {
    if (groundStep === null || !id) return;
    const at = modifiers.filter(modifier => !modifier.off).findIndex(modifier => modifier.id === id);
    if (at >= groundStep) groundStep = null;
  }

  // The modifier a trace adds an outline to rather than starting a new one, or null.
  let addingTo = null;

  function paintMasks() {
    if (!reliefMode) { canvas.setMasks([]); return; }
    const centre = [setup.center?.cx ?? 0, setup.center?.cz ?? 0];
    canvas.setMasks(modifiers.flatMap(modifier => modifier.id === pickedModifier
      ? maskRings(modifier, setup.mirror_mode, ...centre).map(ring => ({ ...ring, picked: true }))
      : maskRings(modifier, "none").map(ring => ({ ...ring, off: !!modifier.off }))));
  }

  /** A finished trace: a new modifier of `op` with that outline, or one more outline on the modifier being
   *  added to. Either way it is the one picked. */
  function traced(op, points) {
    const into = addingTo ? modifiers.find(modifier => modifier.id === addingTo) : null;
    addingTo = null;
    const made = into ? addArea(into, points) : newModifier(modifiers, op, points);
    modifiers = into ? modifiers.map(modifier => modifier.id === made.id ? made : modifier) : [...modifiers, made];
    pickedModifier = made.id;
    canvas.modifierTools?.select(made.id, made.mask.areas.length - 1);
    afterModifierChange(made.id);
  }

  /** `edited` is the modifier the change was made to, where there is one. */
  function afterModifierChange(edited) {
    revealEdited(edited);
    clampStep();
    markDirty();
    fire("OnModifiers", modifierState());
    paintMasks();
    refreshRelief();
    refreshPaint();
    iso.drop();
  }

  // ── the contour overlay ─────────────────────────────────────────────────────
  // Same seam as the painted Blocks overlay, and for the same reason: the ground the modifier stack makes is
  // built by the export's own build, so the only honest preview is the one the server draws. The lines
  // come back as world points and are stroked at the live zoom, so unlike the block bitmap this does not
  // need re-fetching to stay sharp — only when the layout changes.
  //
  // It follows the toggle alone rather than a phase. Height is geometry: it is worth seeing while the
  // shapes over it are still being drawn, which is exactly when the paint overlay is not.
  const RELIEF_DEBOUNCE_MS = 140;
  let reliefOn = false;

  // `heights=true` brings the solved surface back with the lines it is traced from. It is already in hand on
  // the server, and the shading it draws is what makes the contours readable. Offline or mid-navigation, the
  // overlay keeps whatever it last drew.
  const reliefFeed = liveFeed({
    url: () => `/api/map/${encodeURIComponent(slug)}/sketch/relief?heights=true${stepQuery("&")}`,
    body: layoutBody,
    delay: RELIEF_DEBOUNCE_MS,
    onAnswer: (data) => canvas.loadReliefLayer(data),
  });

  // How many columns each modifier moved, for the inspector. Asked of the same document by the same debounce as
  // the contours, and only while the phase is up. A server that cannot answer leaves the counts out.
  const changesFeed = liveFeed({
    url: () => slug && reliefMode && modifiers.length ? `/api/map/${encodeURIComponent(slug)}/sketch/modifiers/changes` : null,
    body: layoutBody,
    delay: RELIEF_DEBOUNCE_MS,
    onAnswer(data) {
      changes = Object.fromEntries((data?.modifiers ?? []).map(entry => [entry.id, entry.columns]));
      fire("OnModifiers", modifierState());
    },
    onRefused: () => forgetChanges(),
    onUnreachable: () => forgetChanges(),
  });

  function forgetChanges() {
    if (Object.keys(changes).length === 0) return;
    changes = {};
    fire("OnModifiers", modifierState());
  }

  function refreshChanges({ now = false } = {}) {
    if (!reliefMode || !slug || !modifiers.length) { changesFeed.cancel(); forgetChanges(); return; }
    changesFeed.schedule({ now });
  }

  function refreshRelief({ now = false } = {}) {
    refreshChanges({ now });
    if (!reliefOn || !slug) return;
    reliefFeed.schedule({ now });
  }

  function syncRelief() {
    if (reliefOn) refreshRelief({ now: true });
    else { reliefFeed.cancel(); canvas.loadReliefLayer(null); }
  }

  // Set (or clear, with a falsy themeId) a shape's theme override — the live canvas shape so it persists on sync.
  /** Every shape a group holds takes `themeId` (empty clears). The group scope, written per member shape,
   *  which is where a theme is stored — so the brush's shift-click and the handle's assignGroup are one act. */
  function setGroupTheme(groupId, themeId) {
    const isl = groupById(groupId);
    if (!isl) return;
    for (const sid of (isl.shapeIds || [])) setShapeTheme(sid, themeId);
  }

  function setShapeTheme(shapeId, themeId) {
    const s = canvas.getShape(shapeId);
    if (!s) return;
    if (themeId && themes[themeId]) s.theme = themeId; else delete s.theme;
  }

  // Start in the default "move" (pan) tool — matches the Blazor toolbar default. Without this the canvas
  // sits at CanvasBase's null tool, which the base treats as click-to-select, so a click on first load
  // would select a shape/group even though the move tool is shown (only the select tool should select).
  canvas.setActiveTool("move");

  // Seed the default working bounds so drawing + the mirror preview work immediately.
  applySetup(setup);
  canvas.resize();

  const handle = {
    setTool(tool)      {
      armPiece(null);
      armPlace(null);
      if (readOnly && !VIEW_TOOLS.has(tool)) { canvas.setActiveTool("select"); fire("OnToolChanged", "select"); return; }
      canvas.setActiveTool(tool === "select" ? "select" : tool);
      // Leaving select mode clears the selection — otherwise arrow-nudge keeps moving a shape that's no
      // longer visibly selected (you've switched to panning/drawing). Arrow-move is a select-mode action.
      // Not so in select-only mode: nothing there moves the selection, and the selection is what the phase
      // is *for*, so reaching for the hand tool to pan must not throw away what you picked.
      if (tool !== "select" && !selectOnly) selectShape(null);
      // Arming a placing tool lets go of the prop or mark picked last, so the inspector shows the knobs the
      // next placement takes — otherwise a recipe picked with the tool in hand restyles the one already down.
      if (DRESSING_TOOLS[tool]) canvas.dressingTools?.select(null);
      if (opOfTool(tool) && !addingTo) canvas.modifierTools?.select(null);
    },
    // Selection-only: a phase that picks groups and shapes but edits none of them. Forcing the select tool
    // is part of the restriction — a draw tool left armed would add geometry, which is equally the Draw
    // phase's job — and it is where both phases that use the mode want to start. Lifting it only lifts it;
    // the tool stays where it is, which is what the Draw toolbar is already showing.
    setSelectOnly(on)  {
      selectOnly = !!on;
      canvas.setSelectOnly(selectOnly);
      if (selectOnly) canvas.setActiveTool("select");
    },
    setOperation(op)   { canvas.setOperation(op); },
    // The caller may not write this map. An armed tool that changes the board is put down for select.
    setReadOnly(on)    {
      readOnly = !!on;
      canvas.setReadOnly(readOnly);
      if (readOnly && !VIEW_TOOLS.has(canvas.activeTool ?? "move")) { canvas.setActiveTool("select"); fire("OnToolChanged", "select"); }
    },
    // ── Review: the views kept, and the one being placed ──
    setViews(viewsJson) { try { canvas.setViews(JSON.parse(viewsJson)); } catch { canvas.setViews([]); } },
    setViewDraft(viewJson) { canvas.setViewDraft(viewJson ? JSON.parse(viewJson) : null); },
    setMode(mode)      { applySetup({ mirror_mode: mode }); markDirty(); },
    setCenter(cx, cz)  { applySetup({ center: { cx, cz } }); markDirty(); },
    setShapesVisible(v){ canvas.setShapesVisible(v); },
    // Placing a view: the canvas shows the Board layer and the views alone.
    setBoardView(on)   {
      boardView = !!on;
      canvas.setBoardView(boardView);
      if (boardView) loadBoard();
    },
    setMirrorVisible(v){ mirrorVisible = v; canvas.setMirrorVisible(v); refreshMirror(); },
    setChunkVisible(v) { canvas.setChunkVisible(v); },
    setBlocksVisible(v){
      blocksOn = !!v;
      canvas.setBlocksVisible(blocksOn);
      syncPaint();
    },
    // The contour overlay. Unlike Blocks it is not phase-gated: height is geometry, so it is worth seeing
    // while the shapes over it are still being drawn.
    setReliefVisible(v){
      reliefOn = !!v;
      syncRelief();
    },
    // Whether this phase previews the finished paint. Only Theme does: Draw wants the raw voxelization while
    // the shapes are still moving, and painting the layout is server work worth not doing there at all.
    setPaintPreview(on) { paintPhase = !!on; syncPaint(); },
    setSnap(v)         { canvas.setSnapEnabled(v); },
    // The preview tells the host when it cannot run, and which of the two it was: an empty reason is
    // WebGL itself, and any other is the sentence the build answered with. The host says which, because
    // "no WebGL" on a browser that has it sends the reader to the wrong place entirely.
    setView(v)         {
      if (v === "iso") iso.show(); else iso.hide();
    },
    rotateIso()        { iso.rotate(); },
    // Show or hide one layer, in both views. The 2-D canvas drops its ghost outline and its props; the preview
    // is not rebuilt — the runs already say which layer drew them, so it re-meshes what is in hand.
    setLayerShown(id, shown) {
      if (shown) hiddenLayers.delete(id); else hiddenLayers.add(id);
      canvas.setHiddenLayers([...hiddenLayers]);
      canvas.setGhostGroups(ghostPolys());
      iso.setLayerShown(id, shown);
    },
    setHeight(id, base, floor) {
      const s = canvas.getShape(id); if (!s) return;
      if (base  !== null && base  !== undefined) s.height = clampHeight(base);   // >= 1
      if (floor !== null && floor !== undefined) s.floor = clampFloor(floor);         // >= 0
      canvas.updateShape(s);   // refresh vertex labels (default = base height)
      pushLayout(); iso.drop(); markDirty();
    },
    // Set one vertex's height (S5b). Materialises anchor_heights (length = vertices, default = base) on first use.
    setVertexHeight(id, idx, h) {
      const s = canvas.getShape(id);
      if (!s?.vertices || idx < 0 || idx >= s.vertices.length) return;
      const base = clampHeight(s.height);
      if (!Array.isArray(s.anchor_heights) || s.anchor_heights.length !== s.vertices.length)
        s.anchor_heights = s.vertices.map((_, i) => clampHeight(s.anchor_heights?.[i] ?? base));
      s.anchor_heights[idx] = clampHeight(h);   // a vertex is a height too — never below 1
      canvas.updateShape(s);   // re-render the vertex labels
      pushLayout(); iso.drop(); markDirty();
    },
    // Fit a tilted plane through the 2–3 control vertices (each `{idx, height}`) and read every vertex's
    // height off it → the shape's whole top becomes a flat slope (2 controls = a ramp, 3 = an aimed plane).
    // Heights round to blocks, so a slope reads as the neat straight steps of a staircase.
    applySlope(id, samplesJson) {
      const s = canvas.getShape(id);
      if (!s?.vertices) return;
      let samples;
      try { samples = JSON.parse(samplesJson); } catch { return; }
      const pts = samples
        .filter(c => c.idx >= 0 && c.idx < s.vertices.length)
        .map(c => ({ x: s.vertices[c.idx][0], z: s.vertices[c.idx][1], h: clampHeight(c.height) }));
      const heights = surfaceHeights(s.vertices, pts);
      if (!heights) return;   // fewer than 2 distinct control positions — nothing to fit
      s.anchor_heights = heights.map(clampHeight);
      canvas.updateShape(s);
      pushLayout(); iso.drop(); markDirty();
    },

    // The band a path stands for: its half-width, how its edges are drawn, and the seed a rough edge wanders
    // by. All three are stored on the shape and the ring is derived, so each lands as a reshape.
    setStrokeBand(id, radius, edge, seed) {
      const s = canvas.getShape(id);
      if (footprintOf(s) !== "polyline") return;
      if (radius !== null && radius !== undefined) s.radius = Math.max(1, Math.round(radius));
      if (edge) s.stroke_edge = edge;
      if (seed !== null && seed !== undefined) s.stroke_seed = Math.max(0, Math.round(seed));
      canvas.updateShape(s);
      recompute(); pushLayout(); iso.drop(); markDirty();
    },

    // Read a rectangle, circle or path as a solid (box, wedge, cylinder, sphere, torus, arch), or back as the
    // plain footprint when `kind` is empty. The footprint is what the canvas draws and groups, so it recomputes.
    setSolid(id, kind) {
      const s = canvas.getShape(id);
      if (!s) return;
      const next = asSolid(s, kind || "");
      if (next === s) return;
      canvas.updateShape(next);
      recompute(); pushLayout(); iso.drop(); markDirty();
    },

    // One number of a solid: how far it is turned, tilted or sunk, or a torus's tube. A zero turn, tilt or sink
    // is the field's absence, so a document that never used them stays as it was.
    setSolidField(id, key, value) {
      const s = canvas.getShape(id);
      if (!s || !SOLID_NUMBERS[key]) return;
      const next = SOLID_NUMBERS[key](value ?? 0);
      if (next === 0 && key !== "tube") delete s[key]; else s[key] = next;
      canvas.updateShape(s);
      recompute(); pushLayout(); iso.drop(); markDirty();
    },

    // An arch's deck at its crown and at its feet; the easing between them is kept as the document states it.
    setArchDeck(id, crown, end) {
      const s = canvas.getShape(id);
      if (s?.type !== "arch") return;
      s.deck = [Math.max(0, Math.round(crown)), Math.max(0, Math.round(end)), s.deck?.[2] ?? 1];
      canvas.updateShape(s);
      pushLayout(); iso.drop(); markDirty();
    },

    // How a shape's top is decided against the ground it stands on, and how far in it eases into the ground
    // it meets. Neither changes the footprint, so the group does not need recomputing — but both change the
    // column, so the iso and the saved document do.
    setHeightMode(id, mode) {
      const s = canvas.getShape(id);
      if (!s) return;
      if (isHeightMode(mode)) s.height_mode = mode;
      else delete s.height_mode;                    // absent, not empty: a shape without the word IS ground
      pushLayout(); iso.drop(); markDirty();
    },

    setSkirt(id, blocks) {
      const s = canvas.getShape(id);
      if (!s) return;
      s.skirt = Math.max(0, Math.round(blocks ?? 0));
      pushLayout(); iso.drop(); markDirty();
    },

    // Whether the modifiers leave the shape's ground out. Built on the server, so nothing here recomputes
    // — the next preview is what shows it.
    setReliefScope(id, scope) {
      const s = canvas.getShape(id);
      if (!s) return;
      if (isReliefScope(scope)) s.relief_scope = scope;
      else delete s.relief_scope;
      pushLayout(); iso.drop(); markDirty();
      refreshRelief(); refreshPaint();
    },

    // Panel-driven edits.
    selectShape(id)    { selectShape(id ?? null); },
    selectGroup(id)   { selectGroup(id ?? null); },
    rotateSelected(deg){ rotateSelected(deg); },
    deleteShape(id)    { canvas.removeShape(id); recompute(); selectShape(null); markDirty(); },
    promoteShape(id)   { promoteShape(id ?? canvas.selectedId); },
    toggleOp(id)       { const s = canvas.getShape(id); if (!s) return; s.operation = s.operation === "subtract" ? "add" : "subtract"; canvas.updateShape(s); recompute(); markDirty(); },
    toggleOverride(id) { const s = canvas.getShape(id); if (!s) return; s.override = !s.override; canvas.updateShape(s); recompute(); markDirty(); },
    toggleMirrors(groupId) { const i = groupById(groupId); if (!i) return; setGroupField(groupId, "mirrors", !i.mirrors); refreshMirror(); pushLayout(); markDirty(); },
    renameGroup(groupId, name) { if (!groupById(groupId)) return; setGroupField(groupId, "name", name); pushLayout(); markDirty(); },

    // Layer ops (S7b).
    addLayer()              { addLayer(); },
    switchLayer(id)         { switchLayer(id); },
    deleteLayer(id)         { deleteLayer(id); },
    renameLayer(id, name)   { renameLayer(id, name); },
    setLayerBaseY(id, y)    { setLayerBaseY(id, y); },
    setLayerUnderside(id, json) { setLayerUnderside(id, json); },

    // ── terrain-paint themes ──
    getThemes() { return themesState(); },
    // A snapshot as its JSON text, the text "null" for no building at all, or null/"" to fall back to that
    // kind's bedrock box.
    setRoomStyle(kind, styleJson) {
      if (kind !== "wool" && kind !== "spawn") return;
      let parsed = undefined;
      if (styleJson) { try { parsed = JSON.parse(styleJson); } catch { parsed = undefined; } }
      roomStyles = { ...roomStyles, [kind]: parsed };
      markDirty();
      announceThemes();
    },
    // ── the biome ──
    // Copy a field onto the board, recording the library row it came from, or take it off with an empty
    // string. Returns an error string on invalid JSON, else null.
    setBiome(text, source) {
      if (!text) { biome = undefined; biomeSource = 0; markDirty(); announceThemes(); return null; }
      let parsed; try { parsed = JSON.parse(text); } catch (e) { return e?.message || "This isn't valid JSON."; }
      biome = parsed;
      biomeSource = Number.isFinite(source) && source > 0 ? source : 0;
      markDirty(); announceThemes(); return null;
    },
    // ── paint rules ──
    // Replace the whole list with the JSON array text; returns an error string when it does not read.
    setPaint(text) {
      let parsed; try { parsed = JSON.parse(text || "[]"); } catch (e) { return e?.message || "This isn't valid JSON."; }
      if (!Array.isArray(parsed)) return "Paint rules are a list.";
      paint = parsed;
      afterThemeChange(); return null;
    },
    defineTheme(name) {
      const id = uniqueScopeId(Object.keys(themes), name || "theme");
      themes[id] = defaultThemeJson();
      afterThemeChange(); return id;
    },
    deleteTheme(id) {
      if (!themes[id]) return;
      delete themes[id];
      delete themeSources[id];
      if (mapTheme === id) mapTheme = "";
      for (const L of layers) for (const s of (L.shapes || [])) if (s.theme === id) delete s.theme;
      afterThemeChange();
    },
    // Record which library row a board theme was copied from, or clear the note with a row id of 0 — what a
    // theme edited on the board past the point of being that row's copy says.
    setThemeSource(id, libraryId) {
      if (!themes[id]) return;
      if (libraryId > 0) themeSources[id] = libraryId; else delete themeSources[id];
      afterThemeChange();
    },
    // The board theme copied from this library row, or "" for none — what a copy-in replaces instead of
    // defining a second theme, whatever either side has since been renamed to.
    themeFromLibrary(libraryId) {
      const found = Object.keys(themeSources).find(id => themeSources[id] === libraryId && themes[id]);
      return found || "";
    },
    // Replace a theme's material JSON (the raw TerrainTheme). Returns an error string on invalid JSON, else null.
    setThemeJson(id, text) {
      if (!themes[id]) return "That palette no longer exists.";
      let parsed; try { parsed = JSON.parse(text); } catch (e) { return e?.message || "This isn't valid JSON."; }
      themes[id] = parsed; afterThemeChange(); return null;
    },
    /** Which unit a plain click picks with no group entered — "group" or "shape". The phase states it. */
    setPickUnit(unit) { canvas.setPickUnit(unit); },
    /** Correct the height a room piece stands at, and mark it the author's. */
    setStructuralHeight(id, height) { setStructuralHeight(id, height); },
    /** Arm a theme so a click on a shape paints it; "" puts the brush down. */
    /** Turn the picked room, building or area `quarters` quarter turns clockwise. */
    turnStructural(id, quarters) { return pieceStep(() => turnStructural(id, quarters)); },
    /** Arm the Layout step's placing tool with a play piece kind. */
    armPiece(kind) { armPiece(kind); },
    armPlace(shape) { armPlace(shape); },
    /** The map's places, as `[{id, name, shape, points}]` JSON, drawn over the board. */
    setPlaces(json) { canvas.setPlaces(JSON.parse(json || "[]")); },
    selectPlace(id) { canvas.selectPlace(id ?? null); },
    setPlacesPickable(on) { canvas.setPlacesPickable(on); },
    /** Delete the picked play piece and its images. */
    deleteStructural(id) { return pieceStep(() => deleteStructural(id)); },
    /** Read every piece that is not a room back from the intent — after a setting changed one's footprint. */
    refreshPieces() { return refreshPieces(); },
    setThemeBrush(id) { setThemeBrush(id); },
    /** Draw what a change did over the board: `{before, after, world}` — the two layouts and the diff's world
     *  half, which may be absent — or null to take it away. */
    /** Tint the columns one paint rule took in the last paint, or none for a null id. */
    tintPaintRule(id) {
      tintedRule = id ?? null;
      canvas.setPaintTint(tintedRule === null ? null : paintClaims.get(tintedRule));
    },
    setDiff(json) {
      let data = null;
      try { data = json ? JSON.parse(json) : null; } catch { data = null; }
      canvas.setDiff(data ? diffOverlay(data.before, data.after, data.world) : null);
    },
    setMapTheme(id) { mapTheme = (id && themes[id]) ? id : ""; afterThemeChange(); },
    // Assign (or clear, with an empty themeId) a theme to one shape — a per-shape override.
    assignShape(shapeId, themeId) { setShapeTheme(shapeId, themeId); afterThemeChange(); },
    // Assign (or clear) a theme to every shape of a group — the coarse scope, written per member shape.
    assignGroup(groupId, themeId) { setGroupTheme(groupId, themeId); afterThemeChange(); },

    // ── dressing ──
    // Placing is the canvas's; the bridge exposes reading the document, editing the selection, and the
    // per-kind settings a newly placed prop starts from.
    setDressingMode(on) {
      dressingMode = !!on;
      canvas.setDressingMode(dressingMode);
      if (dressingMode) fire("OnDressing", dressingState());
    },
    selectProp(id) { canvas.dressingTools?.select(id || null); },
    /** Ring a prop on the board while its row in the Placed list is under the pointer; null lets go. */
    hoverProp(id) { canvas.dressingTools?.hover(id || null); },
    deleteProp() { if (canvas.dressingTools?.deleteSelected()) afterDressingChange(); },
    /** Write a room's house whole — its wings and its style — as the Layout inspector states it, and pick wing
     *  `pick` of it. */
    setRoomHouse(room, houseJson, pick) {
      let house; try { house = JSON.parse(houseJson); } catch { return; }
      return pieceStep(() => writeHouse(room, house, pick ?? 0));
    },
    /** Take one wing out of a room's house, and pick the one before it. */
    deleteRoomWing(room, wing) { return pieceStep(() => deleteRoomWing(room, wing)); },
    /** Open and close a step around a piece write made from outside the canvas — a setting on the rail. */
    beginPieceStep() { return beginPieceStep(); },
    endPieceStep() { return endPieceStep(); },
    /** Pick a plan piece by its id, as a click on it would. */
    pickStructural(id) { selectStructural(id || null); },
    /** Shape a picked room's house and drag a picked wall's ends on the canvas — Layout only. */
    setLayoutEditing(on) { canvas.setLayoutEditing(!!on); },
    /** Pick one wing of the picked building, whose settings the inspector edits. */
    selectWing(wing) { canvas.dressingTools?.selectWing(wing); fire("OnDressing", dressingState()); },
    /** Take a wing out of the picked building; a refusal says why and changes nothing. */
    deleteWing(wing) {
      const result = canvas.dressingTools?.deleteWing(wing);
      if (result?.refused) fire("OnDressing", dressingState(result.refused));
      else afterDressingChange();
    },
    /** State what one wing of the picked building says about itself: its storeys, roof, ridge and joint. */
    updateWing(wing, specJson) {
      let spec; try { spec = JSON.parse(specJson); } catch { return; }
      if (canvas.dressingTools?.updateWing(wing, spec)) afterDressingChange();
    },
    /** Put a library recipe in the document's registry and answer the key it is stated under — which the
     *  inspector's picker then names on the placement, so the document always states what its placements name.
     *  The key is the row's name where that name is free or already holds this very recipe, and a numbered
     *  variant of it otherwise. Null where nothing was pulled: a recipe that will not parse, or no document. */
    pullRecipe(name, recipeJson) {
      let recipe; try { recipe = JSON.parse(recipeJson); } catch { return null; }
      const key = canvas.dressing?.pull(name, recipe) ?? null;
      if (key) markDirty();
      return key;
    },
    /** Patch the selected prop. `patchJson` is a partial prop; returns an error string on bad JSON, else null. */
    updateProp(patchJson) {
      let patch; try { patch = JSON.parse(patchJson); } catch (e) { return e?.message || "This isn't valid JSON."; }
      canvas.dressingTools?.updateSelected(patch);
      afterDressingChange(); return null;
    },
    /** The starting values the next prop of a kind takes — what the inspector edits with nothing selected. */
    getPropSettings(kind) { return JSON.stringify(canvas.dressingTools?.settingsFor(kind) ?? {}); },
    setPropSettings(kind, patchJson) {
      let patch; try { patch = JSON.parse(patchJson); } catch (e) { return e?.message || "This isn't valid JSON."; }
      canvas.dressingTools?.setSettings(kind, patch);
      fire("OnDressing", dressingState()); return null;
    },

    // ── the modifier stack (docs/tools/sketch.md, Terraform) ──
    // Tracing and dragging a mask are the canvas's; the bridge holds the stack and edits it by id.
    setReliefMode(on) {
      reliefMode = !!on;
      canvas.setReliefMode(reliefMode);
      // The phase shows the stack and the ground it made together, so entering it turns the contour overlay on.
      if (reliefMode) { reliefOn = true; syncRelief(); fire("OnModifiers", modifierState()); }
      else {
        addingTo = null;
        canvas.modifierTools?.select(null);
        // Another phase reads the whole stack, so a step taken here does not follow it out.
        if (groundStep !== null) { groundStep = null; fire("OnModifiers", modifierState()); iso.refresh(); syncRelief(); }
        refreshChanges();
      }
      paintMasks();
    },
    /** Read the ground after the first `count` modifiers that are on (0 is the shapes alone); a count past the
     *  last, or none, reads them all. A view setting, not an edit. */
    setStep(count) {
      const wanted = count === null || count === undefined ? null : Math.max(0, Math.round(Number(count)));
      groundStep = wanted === null || wanted >= modifiersOn() ? null : wanted;
      fire("OnModifiers", modifierState());
      iso.refresh();
      syncRelief();
    },
    /** Patch one modifier; `patchJson` is a partial modifier, `mask` replaced whole. An error string on bad JSON. */
    updateModifier(id, patchJson) {
      let patch; try { patch = JSON.parse(patchJson); } catch (e) { return e?.message || "This isn't valid JSON."; }
      modifiers = patchModifier(modifiers, id, patch);
      afterModifierChange(id); return null;
    },
    deleteModifier(id) {
      modifiers = modifiers.filter(modifier => modifier.id !== id);
      if (pickedModifier === id) canvas.modifierTools?.select(null);
      afterModifierChange();
    },
    /** Move one modifier `by` places in the order the stack runs. */
    moveModifier(id, by) {
      modifiers = moveModifier(modifiers, id, Number(by));
      afterModifierChange();
    },
    /** Pick a modifier, or null. Picking is not an edit. */
    selectModifier(id) {
      canvas.modifierTools?.select(modifiers.some(modifier => modifier.id === id) ? id : null);
    },
    /** Put the picked modifier's own tool in hand so the next outline traced joins its mask. */
    addOutline(id) {
      const modifier = modifiers.find(entry => entry.id === id);
      if (!modifier || readOnly) return;
      addingTo = id;
      fire("OnModifiers", modifierState());
      canvas.setActiveTool(`modifier:${modifier.op}`);
      fire("OnToolChanged", `modifier:${modifier.op}`);
    },

    // Load a persisted layout: setup + the layers[] array. A flat board is a stack of one.
    load(state, keepView) {
      const wasActive = active;
      const s = state ?? {};
      if (s.setup) applySetup(s.setup, keepView);
      themes = (s.themes && typeof s.themes === "object") ? s.themes : {};
      themeSources = {};
      if (s.themeSources && typeof s.themeSources === "object")
        for (const id of Object.keys(s.themeSources))
          if (themes[id] && Number.isFinite(s.themeSources[id])) themeSources[id] = s.themeSources[id];
      mapTheme = (s.mapTheme && themes[s.mapTheme]) ? s.mapTheme : "";
      roomStyles = {
        wool: s.roomStyles && "wool" in s.roomStyles ? s.roomStyles.wool : undefined,
        spawn: s.roomStyles && "spawn" in s.roomStyles ? s.roomStyles.spawn : undefined,
      };
      biome = (s.biome && typeof s.biome === "object") ? s.biome : undefined;
      biomeSource = (biome && Number.isFinite(s.biomeSource)) ? s.biomeSource : 0;
      paint = Array.isArray(s.paint) ? structuredClone(s.paint) : [];
      canvas.setDressing(s.dressing && typeof s.dressing === "object" ? s.dressing : null);
      modifiers = Array.isArray(s.modifiers) ? structuredClone(s.modifiers) : [];
      // The things the layers draw are not drawn by the editor either, and go back as they came.
      things = Array.isArray(s.things) ? structuredClone(s.things) : [];
      if (!modifiers.some(modifier => modifier.id === pickedModifier)) pickedModifier = null;
      clampStep();
      const raw = (s.layers && s.layers.length) ? s.layers : [];
      // A layer's shapes are partitioned on load: role-tagged shapes are the play rooms the studio drew in
      // from the intent — carried as a locked render-only overlay, kept out of the drawn-shape pipeline (groups, raster,
      // mirror, edit) so they can neither be reshaped nor double-cover the ground. Everything else is terrain.
      // What the editor does not draw — a layer's `thing` and `seat`, and any other field the document
      // carries on a layer or its layout — is held as it was read and written back with it, so saving a board
      // from the browser cannot strip what an API caller stated.
      layers = raw.map((L, i) => {
        const all = (L.layout?.shapes ?? []).map(sh => ({ ...sh }));
        const { id, name, base_y, layout, ...stated } = L;
        const { shapes, groups, ...layoutStated } = layout ?? {};
        return {
          id: id || genId(),
          name: name || (i === 0 ? "Ground" : `Layer ${i + 1}`),
          baseY: base_y ?? 0,
          stated,
          layoutStated,
          shapes: all.filter(sh => !sh.role),
          structural: all.filter(sh => sh.role),
          groups: [],
          savedMetas: groups ?? [],
          baseline: new Map(all.filter(sh => !sh.role).map(sh => [sh.id, outlineKey(sh)])),
        };
      });
      if (!layers.length) layers = [{ id: genId(), name: "Ground", baseY: 0, shapes: [], structural: [], groups: [], savedMetas: [], baseline: new Map() }];
      // A restore keeps the layer being drawn on, for the reason it keeps the camera: which layer is active
      // is where the author is, not what the document says.
      active = keepView && wasActive < layers.length ? wasActive : 0;
      // Cache the non-active layers' groups (for ghosts/iso); the active one is computed by recompute(true).
      for (let i = 0; i < layers.length; i++) if (i !== active) layers[i].groups = computeLayerGroups(layers[i]);
      canvas.clearShapes();
      for (const sh of layers[active].shapes) canvas.addShape({ ...sh });
      showStructural();
      refreshPieces();
      pushActiveLayer();
      recompute(true);
      // Frame what was loaded: applySetup states the working area, and the drawing is what should be on
      // screen. An undo passes keepView, because a step back that also moves the camera reads as a different
      // board.
      if (!keepView) canvas.fitToBbox();
      announceThemes();
      fire("OnModifiers", modifierState());
      paintMasks();
    },
    // The layout for the host to persist (the SketchLayoutJson shape — now layers[]).
    getState() {
      syncActive();
      return {
        setup,
        // Terrain-paint theming: the registry + default ride the layout; each shape's
        // own override rides on the shape below. Omitted when empty so an unthemed sketch serialises as before.
        themes: Object.keys(themes).length ? themes : undefined,
        // Which library row each copied theme came from. Omitted when nothing was copied in, so a board whose
        // themes are all its own serialises without the key.
        themeSources: Object.keys(themeSources).length ? themeSources : undefined,
        mapTheme: mapTheme || undefined,
        // The bound room shells, omitted when neither is picked so a sketch that never opened the step
        // serialises exactly as it did before it existed.
        roomStyles: (roomStyles.wool !== undefined || roomStyles.spawn !== undefined)
          ? { wool: roomStyles.wool, spawn: roomStyles.spawn }
          : undefined,
        // The map-wide biome, omitted where the board states none — which is plains everywhere and what a
        // board that never opened the question exports as — and the library row it was copied from.
        biome,
        biomeSource: biomeSource || undefined,
        // The paint rules, omitted when there are none.
        paint: paint.length ? paint : undefined,
        // Dressing rides the same way, and is likewise omitted when empty so an undressed sketch serialises
        // exactly as it did before the phase existed.
        dressing: canvas.dressing.isEmpty ? undefined : canvas.dressing.toJSON(),
        // The terraform stack, omitted when empty, so opening the phase and leaving it cannot add a key to the
        // layout.
        modifiers: modifiers.length ? modifiers : undefined,
        things: things.length ? things : undefined,
        layers: layers.map(L => ({
          ...L.stated,
          id: L.id, name: L.name, base_y: L.baseY,
          layout: {
            ...L.layoutStated,
            // Merge the locked plan pieces back in so they persist with the terrain they annotate.
            shapes: [...L.shapes, ...(L.structural ?? [])],
            groups: uniqueGroups(L.groups ?? []),
          },
        })),
      };
    },
    undo() { return history.undo(); },
    redo() { return history.redo(); },
    /** The phase in view, by the host's word for it: Undo and Redo walk that phase's own steps. */
    setPhase(phase) { history.phase = phase; pushHistory(); },
    fitToBbox() { canvas.fitToBbox(); },
    dispose() {
      paintFeed.cancel();
      reliefFeed.cancel();
      changesFeed.cancel();
      boardFeed.cancel();
      window.removeEventListener("pointerup", endStep);
      Keys.unregister("sketch-bridge");
      canvas.dispose();
    },
  };
  // Every handle verb that changes the document, wrapped once so a panel edit is a step and no verb has to
  // remember to be one — and so none runs while the page is read-only, where the canvas already refuses its own
  // edits at the source. A pointer edit is already bracketed by the press and the release, and a step opened
  // inside an open one folds into it, so the two paths cannot double-count. `load` is not here: opening a
  // document is not an edit of the one that was open. Reads are not here either: a verb that only reads the
  // document has no business being a step.
  const MUTATORS = [
    "setMode", "setCenter",
    "setHeight", "setVertexHeight", "applySlope", "setStrokeBand", "setHeightMode", "setSkirt", "setReliefScope",
    "setStructuralHeight", "setSolid", "setSolidField", "setArchDeck",
    "rotateSelected", "deleteShape", "promoteShape", "toggleOp", "toggleOverride", "toggleMirrors",
    "renameGroup",
    "addLayer", "deleteLayer", "renameLayer", "setLayerBaseY", "setLayerUnderside",
    "setRoomStyle", "defineTheme", "deleteTheme", "setThemeJson", "setMapTheme",
    "setThemeSource", "setBiome", "setPaint",
    "assignShape", "assignGroup",
    "deleteProp", "deleteWing", "updateWing", "pullRecipe", "updateProp",
    "updateModifier", "deleteModifier", "moveModifier",
  ];
  for (const verb of MUTATORS) {
    const bare = handle[verb];
    if (typeof bare !== "function") throw new Error(`[sketch-bridge] no verb named ${verb} to make undoable`);
    handle[verb] = (...args) => readOnly ? undefined : history.step(() => bare(...args));
  }

  return handle;
}
