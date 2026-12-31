# The client JS layer — map and contracts

Status: **current** (describes what is in `src/PgmStudio.Client/wwwroot/js` today, verified against the
tree). This is the orientation document for the browser-side half of the studio: what the layers are, what
each module is for, which rules keep them from tangling, and where the known rough edges are. Blazor owns
chrome, forms, state and persistence; this layer owns everything that draws or responds to a pointer.

Read alongside `../tools/sketch.md` and `../tools/configure.md` (what the two map tools mean), and
`../tools/flow.md` (which tool works at which level, and how a map moves between them).

## 1. The one fact that frames everything

Every Configure step that draws on the world mounts **the same `WorldCanvas`**, differing only by
parameters. Fourteen steps mount it today — `WorldScan`, `WorldIslands`, `WorldSymmetry`, `TeamAssign`,
`Spawn`, `Protection`, `BuildLayer`, `WoolRoom`, `WoolSpawn`, `WoolMonuments`, `WoolObjectives`,
`DestroyableObjectives`, `CoreObjectives` and `CoreCasing` — and the component lives with them in
`Features/Configure/`.

The consequence is the single most useful thing to know before changing anything here: **wiring a
capability into `WorldCanvas` and its bridge makes it available to fourteen surfaces at once**, and
breaking one breaks all of them. The `if`/mode branches that configure the canvas per phase
(`IslandSelect`, `SymmetryMode`, `PointPick`, `RectDraw`) are intentional configuration, not
duplication — leave them alone.

The other two canvases are genuinely separate engines because they draw different things: `SketchCanvas`
(freeform shapes and boolean groups) and `SideviewCanvas` (a Canvas2D depth cross-section).

Both drawing surfaces — world and sketch — are **hybrid**: the world layers are painted each
frame to a 2-D `<canvas>` pinned under the `<svg>` (via `render/canvas-painter.js` — the fix for Firefox
holding a stale rasterization across a zoom), while the screen-space chrome (labels, selection box, resize
handles, the scale bar) stays in the svg, which is also the single pointer target. Two consequences run
through everything below. Nothing world-side is retained, so a canvas's own state *is* the picture and
every setter ends in a repaint rather than an element edit — which is also why a controller's in-progress
preview is state with a `paint(painter)` method rather than elements it mutates. And nothing drawn is
addressable as an element: hit-testing is data-driven off the document, and the world half reports its
paint order through `painter.layers` rather than through `data-layer`. The fixed-fit previews
(`ConfigureRenderer`) are retained SVG on purpose: with no viewport transform, they hold no rasterization
that can go stale.

`SideviewCanvas` is the third surface and the odd one: it is painted throughout, with no svg half at all.
It has no viewport matrix either — its viewport is a fitted integer scale with centring offsets, and it
neither pans nor zooms, which is why it does not extend `CanvasBase`. It shares `CanvasPainter` for the
backing store (the CSS box × device pixel ratio) and the colour-token cache, and it draws through the
primitives whose call sites take plain numbers: `text`, `dot`, `line`. The box-shaped primitives are named
for the map's x/z axes seen from above while this surface's second axis is elevation, so `min_z` would name a Y — those
draws are raw context calls inside a `layer()` phase, which brackets them in save/restore.

**Every colour a canvas draws in is a token, except the game's own.** The axis, a piece role, a box kind, a
zone, a goal, a building, a piece, a seam, rule evidence, a diff and a refused drop are each a
`--canvas-*` custom property in `css/studio/tokens.css`: the dark value in `:root`, and a light one under
`:root[data-theme="light"]` wherever the dark one loses its contrast on the light viewport. A layer writes
`var(--canvas-…)` with no fallback beside it, so the stylesheet is the one source. An svg attribute takes the
reference as it stands; the painter resolves it through `token` and drops its cache when `data-theme` moves.

The painter strokes every closed shape inside its own area. A box and a circle draw their line half its width in
from the edge, and a ring, a polygon and an ellipse clip a stroke twice as wide to themselves, so an outline never
covers a block outside the region it draws.

The per-kind tables name those tokens rather than colours: `OBJECTIVE_COLORS`, `BUILDING_COLORS`,
`UNKNOWN_KIND_COLOR` and `REFUSED_COLOR` in `render/primitive-style.js`, `ROLE_FILL` and `PIECE_FILL` in
`render/sketch-render.js`, and `KIND_STYLE` in `render/dressing-render.js`.

Three kinds of colour stay literal. Minecraft's chat and dye colours are game data: `render/palette.js`
mirrors `game-colors.json`, which the C# reads too, under a drift test, and a team, a wool or a monument is
drawn in its own. A height ramp — the contour shading, the side view's depth shading — is
a function of a value whose stops sit beside it. And the painter's fallback for a token it cannot read is a
literal, because it is what paints when the token is missing.

## 2. Seven layers, one direction

Modules are grouped by archetype, and imports run strictly **downward** — verified against the `import`
statements, with no cycles. *documents* is the three document folders, `dressing/`, `relief/` and `theme/`:

```
bridge      → canvas, controllers, render, documents, shared, geometry
canvas      → controllers, render, documents, shared, geometry
controllers → render, documents, shared, geometry
render      → documents, shared, geometry, vendor
documents   → shared, geometry
shared      → geometry
geometry    → (vendor only)
```

`geometry/` and the documents are pure: point arrays, numbers and wire-shaped state, **no DOM**, which is
exactly why they are the parts under unit test (§7). `shared/` is mixed — `pick.js` and `building.js` are
pure, while `keys.js`, `ui-scale.js` and `panel-resize.js` listen on the page.
`render/` is stateless emit in two dialects. The **painted** dialect is the
default and takes a `CanvasPainter` plus data: `shape-render`, `sketch-render`, `symmetry-render`,
`canvas-chrome`'s working area, and `primitive-style`'s whole vocabulary speak it. The **retained** dialect
(`svg.js`) covers what stays in the DOM — the screen-space overlays and the fixed-fit previews. Where both
are wanted the *geometry* is factored out rather than written twice: `symmetryAxes`
is the type→lines rule for both, and the path builders (`ringToPath`/`polyToPath`) serve both because a
canvas `Path2D` takes SVG path data. Neither dialect holds document state. `canvas/` is where state lives.
`controllers/` are interaction strategies a canvas plugs in. `bridge/` is the only layer that talks to C#.

Keeping a new module in the lowest layer that can hold it is the rule that has kept this tree navigable;
the corollary is that **pure logic must not be written inside a canvas class**, because nothing below the
canvas layer can then reuse or test it.

| Module | Role |
|---|---|
| `geometry/transform.js` | world↔SVG coordinate math — the single bridge between block space and screen space |
| `geometry/polygon.js` | **the** point-in-polygon home (`pointInRing`, `pointInPoly`), the ring-level `polysOverlap` predicate, rasterisation, half-plane clip |
| `geometry/polyline.js` | points and the lines between them: `distance`, `lineLength`, the nearest point of a line (`nearestOnLine`), the step from one point toward another |
| `geometry/turn.js` | angles about a point: `radians`, `angleAbout`, `turnBetween`, and the ring of a turned ellipse |
| `geometry/shape.js` | the unified primitive model: rectangle / ellipse / polygon / polyline, `toRing`/`toBounds`/`containsPoint` |
| `geometry/outline-points.js` | the point edits every outline outside the shape editor takes — a modifier's mask, a decoration route or area, an approach wall: the edge a pointer is near, a point put at an edge's middle, a point taken out while a ring keeps three and a run two |
| `geometry/boolean.js` | group booleans over `polygon-clipping` — the one sketch-domain geometry layer; falls back to `polysOverlap` where the clipper throws (§5.1) |
| `geometry/decompose-cut.js` | lane decomposition: lasso enclosure, edge markers, splitting a piece at two seams |
| `geometry/symmetry.js` | the JS twin of `PgmStudio.Geom.Fold` (`.claude/rules/client.md`) |
| `geometry/islands.js`, `region-convert.js` | GeoJSON coercion; PGM `+1`-rule bounds conversions |
| `dressing/dressing-doc.js` | the decoration document: the flat list of placed pieces, in the wire shape `DressingDoc` deserializes, and `onLayer` (§6) |
| `relief/modifier-doc.js` | the modifier stack, in the wire shape `SketchLayout.Modifiers` is: the operations and which of them trace a line, a new modifier from a traced outline or run, a patch, a move in the order, a mask moved or reshaped, the distance to a line, and every area a mask is drawn with under the symmetry |
| `theme/theme-model.js` | the unthemed ground a new terrain theme starts from, and the theme id uniquifier |
| `render/svg.js` | the retained dialect: the element factory for the screen-space overlays and the fixed-fit previews, plus the path builders both dialects share |
| `render/layer-stack.js` | the z-ordered **screen-space** layer groups, declared once per canvas (key order = paint order, bottom first); each group carries `data-layer="<name>"`, plus `showLayers`/`clearLayer` |
| `render/canvas-painter.js` | the painted dialect, and the whole of it: a DPR-aware 2-D surface — `begin(scale, pan)` applies the viewport so draws are in world units, `layer(name, paint)` brackets each phase in save/restore and records its name (`painter.layers` is the queryable paint order), `screenPx` holds a constant screen size — a stroke width, and equally a label's `size`, since text asked for in world units grows with the map and a label states what a thing *is* rather than how big it is, `token`/`color` resolve and cache CSS custom properties (demoting any value the context won't parse), `toSurface` carries the world→surface fit, and the primitives (`rect`/`line`/`polyline`/`segments`/`circle`/`dot`/`ellipse`/`path`/`ring`/`poly`/`text`/`image`) take world coordinates and one style vocabulary |
| `render/canvas-chrome.js` | viewport-derived chrome shared by the drawing canvases: the visible-world rect, the grid-step ladder, the painted working area, the scale bar, the dimension pill, and the **transform box** every surface scales a selection by (§5) |
| `render/shape-render.js`, `sketch-render.js`, `symmetry-render.js`, `block-render.js` | shared stateless painting for primitives, sketch overlays, symmetry axes, block PNGs |
| `render/primitive-style.js` | the one place a primitive's fill/stroke style is decided, for the world canvas and the sketch alike |
| `render/iso-webgl.js` | the depth-buffered 3-D preview, on raw WebGL, lazily imported: a mesh uploaded once, a camera fitted to the board then zoomed at the pointer and panned along the ground, and `navigate(target)`, the wheel, drag and double-click a host wires to whatever element receives its input |
| `render/column-mesh.js` | the server's per-column runs → the triangles that preview draws; decides which faces are seen, and drops the runs of any sketch layer the viewer has hidden before deciding |
| `bridge/live-feed.js` | the one debounced, sequence-guarded POST of a bridge's document to a route, answering only the latest request, and the one `refusalText` that reads the sentence out of a refusal envelope |
| `bridge/sketch-undo.js` | what a step back in one sketch phase takes back: the layout cut into parts by the phase that owns each, the step between two readings, and the step back that restores its own phase's parts and another's only where nothing has changed it since |
| `bridge/iso-preview.js` | the 3-D preview the sketch bridge drives: enter, the mesh kept against the document it came from, rebuild on demand, rotate, layer hiding, and the two reasons it cannot run |
| `bridge/turnable-view-bridge.js` | the library editors' 3-D view of a building, tree or boulder: an `IsoScene` on a wrap with no canvas under it (§6) |
| `canvas/canvas-base.js` | the shared pan/zoom/drag machinery (§3) |
| `canvas/world-canvas.js` | the world engine every Configure canvas step mounts (§1) |
| `canvas/sketch-canvas.js`, `sideview-canvas.js` | the sketch surface, the depth cross-section (both painted; the first hybrid, the second painted throughout) |
| `canvas/static-renderer.js`, `configure-renderer.js` | fixed-fit non-interactive previews |
| `controllers/*` | one interaction mode each (§4) |
| `bridge/*` | one `mount()` per surface (§6) |
| `shared/panel-resize.js`, `studio.js` | sidebar drag bars; Lucide icons and small interop helpers |
| `icons/terrain-icons.js` | the `terrain-*` glyphs, registered into the vendored Lucide set after it loads |
| `shared/keys.js`, `keys-overlay.js` | the one keyboard registry every owner binds into (§9), and the sheet/palette rendered from it |
| `shared/pick.js` | the two-level selection rule the sketch canvas resolves a click with (§5) |

## 3. The shared base

`CanvasBase` owns the machinery every interactive surface needs and nothing else: `_scale`/`_panX`/`_panY`,
the viewport `<g>`, wheel zoom about the cursor, middle-drag and left-drag pan, a 4px click-vs-drag dead
zone so a sloppy click still selects, body-drag of a grabbed handle, and `_clientToSvg`. It also owns the pan
cursor: `canvas--pan` (an open hand) while the pan tool is up and `canvas--panning` (a closed one) while the
view is dragged.

Subclasses do not override behaviour; they fill in hooks. `_onToolMousedown`, `_onPointerMove`,
`_onToolMouseup`, `_onCanvasClick`, `_onViewportChanged`, `_onZoom` and `_onMouseleave` are notifications.
`_onResizeMove` and `_onResizeUp` are *consume* hooks — returning `true` intercepts the event before pan
logic runs, which is how a controller claims a drag. Body-drag is a small protocol of its own: `_toWorld`
maps a point into world space (identity for the sketch, an inverse transform for the world canvas), `_hitMovable`
decides whether something was grabbed, and `_moveStart`/`_moveTo`/`_moveBy`/`_commitMove` carry the drag
through to persistence, with `_moveTo` offering a snap-aware absolute path and `_moveBy` the incremental
fallback.

**A canvas lets go of the page when its tool unmounts.** The base adds its drag listeners to `document`, not to
its own element, because a drag that leaves the SVG must still end; `_disposeCanvasBase` removes both, with the
resize observer, the pending chrome frame and the iso renderer, and every subclass `dispose` ends by calling it.
A bridge's `dispose` clears only what the bridge itself holds and then reaches `canvas.dispose()`, so a throw
before that line leaks a whole canvas per mount. `SideviewCanvas` stands outside the base and ends a drag on a
`window` `pointerup` for the same reason, which its own `dispose` removes. `tests/js/canvas-dispose.test.js` mounts
the sketch bridge under a stub and asserts both the clean dispose and the removed listeners, and holds the side-view
canvas to the same.

**A canvas on a page the caller may not write is read-only, and refuses at the source.** `setReadOnly(on)` sets
`_readOnly` and calls the `_onReadOnlyChanged` hook; the base then begins no body-drag, and each surface
refuses its own edits rather than discarding their results. The sketch canvas treats it as select-only and
more: no draw tool or placement begins, no brush paints, no edit handle, transform grip or point grip is
drawn, and its delete, promote and join chords stand down; the decoration and modifier controllers take an
`isEditable` accessor that keeps a piece or a mask pickable and never placed, dragged or gripped. The world
canvas draws, places and resizes nothing and drops its arrow nudge, and the side view's height line cannot be dragged. Each bridge
exposes `setReadOnly`; `sketch-bridge` also refuses a tool that changes the board, its nudge, undo, redo and
duplicate, and marks nothing dirty, so nothing reaches a save.

## 4. Controllers

A controller encapsulates exactly one interaction mode. It is a plain class that takes **accessor
closures** in its constructor — getters for the screen-space layer or transform it needs — plus a
callbacks object. It exposes `onMouseDown`/`onMouseMove`/`onMouseUp`, `cancel()`, and mode-specific extras
such as `onResizeMove`/`onResizeUp`, `onDblClick` or `refresh`. It never reaches into canvas internals
beyond its accessors. The canvas forwards its `CanvasBase` hooks into whichever controller is active.

A **draw** controller holds its in-progress primitive as numbers and draws it through `paint(painter)`
from the canvas's `draw` phase, reporting each change through `onPreviewChanged` so the canvas repaints.
It does not own a layer, because nothing world-side persists between frames. An **edit** controller is the
opposite case and emits elements: its handles are screen-space, where a fixed pixel size, a cursor and a
`pointerdown` target are exactly what is wanted.

There are two pairs — `world-draw`/`sketch-draw` and `world-edit`/`sketch-edit` — and **they are
deliberately not merged.** They share a protocol, not an implementation: the world canvas draws region
primitives (rectangle drag, two-click cylinder) and resizes bounds with the shared transform box plus keyboard
nudge, while the sketch tool draws four shape types under a boolean operation and edits individual
vertices, Bézier tangents and snapped edges. Unifying them would mean one class with two disjoint halves.
The protocol is the abstraction; the bodies are the domain.

## 5. Hit-testing — deliberately not one rule

Different surfaces need different notions of "what did I click", and the divergence is a decision, not
drift:

| Picker | Geometry | Why |
|---|---|---|
| `WorldCanvas.#hitTest` | smallest-area **AABB** containment, else nearest within a 2-block margin | forgiving region select — a 1-block point needs a clickable target, and a click inside a circle's bbox should still select it |
| `WorldCanvas.#hitTestIsland` | exact **point-in-polygon** | islands are world polygons, where "inside" must mean inside |
| `SketchCanvas` group pick | exact point-in-polygon, exterior minus holes | same, and holes must not swallow clicks |

All of them route through the one predicate in `geometry/polygon.js`. That single home matters more than
it looks: two subtly different copies of a point-in-polygon test is how a hit test starts behaving
differently in one tool than another, which is precisely the bug a duplicate copy in `decompose-cut.js`
was set up to cause before it was removed.

### 5.1 Where the clipper refuses the question

`polygon-clipping` is a sweepline, and a sweepline has inputs it cannot answer for. Two outlines drawn to
abut — the gesture that makes a sunken bed sit flush in the ground around it — put a vertex a fraction of a
block off a neighbour's edge, and the split that produces leaves a segment the sweep can no longer find in
its own tree: `union` succeeds and every `intersection` against the result throws.

**A throw is not an answer, and reading it as `false` is worse than propagating it.** `assignShapesToGroups`
asks the intersection which group each shape contributes to, so a `false` there takes the shape out of every
group — and group membership is what the server fans across the symmetry orbit, what a name and a `mirrors` flag are keyed by,
and what carries a `keepClear` mark. The shape then builds where it was drawn and nowhere else, with the
group *outline* still drawn mirrored around it, because an outline is the union of the ground a group fused
rather than the shapes it lists. The criterion `shape mirrored` (`SK17`) reports such a shape
on the built map.

So `_intersects` answers from the rings instead: `polysOverlap` in `geometry/polygon.js` takes containment
either way, then any pair of edges meeting, over `[exterior, ...holes]` polygons — the same predicate the
clipper computes, without the sweep. An edge that only touches counts, since two shapes drawn to abut are one
landmass. It runs on the error path alone, and the throw is logged rather than swallowed.

**The sketch's selection model is built on top of these hit tests and has two levels.** A plain click picks
the unit the canvas states — a group, or a shape where the phase sets the unit to shapes (`setPickUnit`) — and
two modifiers reach past it. `Ctrl`/`⌘`+click reaches the member under the cursor directly and enters its
group as the **scope** in the same motion; `SketchCanvas.#scopeGroupId` is the field the canvas holds it in.
`Alt`+click does the opposite: it resolves to
the group itself, whatever is under the cursor, and leaves any scope that was entered. Once a scope is
entered, a plain click reaches a member and a click landing outside the group's footprint leaves the scope
before landing normally.

**Going deeper is a gesture, and coming back is the same gesture reversed.** A double-click steps one level
in and `Escape` steps one out; `Enter` is the keyboard's way in, where the double-click is the pointer's. The
sketch's ladder runs group → shape → points, because a shape is made of points. The rung the ladder is on is what
decides which chrome is drawn (§5), and a double-click only ever goes *down* from what the two clicks that
made it up have already selected — nothing re-resolves the press, so the gesture cannot land somewhere the
single click would not have. `CanvasBase._onCanvasDblClick` is the hook, gated exactly as `_onCanvasClick`
is, and a surface that does not answer it keeps two levels. Closing a drawn polygon remains no part of this:
it ends on `Enter`, or on a click landing back at its own first vertex, which is a coordinate test against
that vertex rather than a test of how fast two clicks arrived. A finger or a pen has no `Enter`, so their
double tap also ends a line.

**A finger and a pen are pointers too.** Every surface listens to pointer events, and its element states
`touch-action: none`, so a drag on it is never the page scrolling. A finger's press reaches the tool once it
moves or lifts; a second finger landing before that makes the two a pinch, which zooms and pans and reaches no
tool. While a pen is on the glass, touches are the hand holding it and do nothing. `shared/touch.js` follows
the fingers for the 2-D surfaces and the 3-D preview.

The rule itself is one function, `shared/pick.js`'s `resolvePick`, and `SketchCanvas` calls it with whatever
its own hit tests found: a group, a member, the scope currently entered, which level a plain click picks and
the two modifiers. It answers what to select and what the scope becomes. The geometry stays in the canvas,
because a group is a polygon the canvas holds; the rule sits below it in `shared/`, pure, so
`tests/js/pick.test.js` decides it without a canvas and a second surface that groups things takes the same
rule rather than a second one to learn.

**The sketch holds its selection in one place, the canvas.** `SketchCanvas` answers `selectedGroupId`, `selectedId`
(the shape drilled to, which is a single-member group's lone member) and `placesOwnPieces` (the Terraform and Decoration
phases, which own the selection while up and so drill to no member); `sketch-bridge` reads them and keeps no copy.
Every selection the canvas makes reaches the bridge through `onShapeSelected` / `onGroupSelected`, which call back
into the canvas, so there is no second field to fall out of step with the first.

**A brush pre-empts the rule, and is the only thing that does.** `SketchCanvas.#themeBrush` holds the theme
the Theme phase has in hand; while it is set, a click on a shape paints it, `Shift`+click paints every shape
its group holds and `Alt`+click lifts that shape's theme back into the hand — none of the three reaches
`resolvePick` at all. `Escape` follows the same reading: a thing in hand is the first thing it lets go of, so
with a brush armed it puts the brush down and touches neither the scope nor the selection, and with a drawing or
placing tool armed it puts that down the same way — after cancelling a shape half drawn, which is its own press. That is deliberate
and narrow: with something in hand the modifiers are read against what is held rather than against the
grouping, which is why `Alt` means eyedropper there and select-the-parent everywhere else. With an empty hand
the shared rule applies unchanged.

**Two pieces of selection chrome are one function, not one per surface.** How big the selected thing is reads as a pill
under it — `render/canvas-chrome.js`'s `renderDimensionPill`, in screen space so it stays a fixed size and
stays put at any zoom — and Configure's world canvas and the sketch both draw it by calling that, so a region
and a shape answer the same question in the same words in the same place. What a picked region or play piece is
rides with it: `renderSelectionMarks` writes its name small and left-aligned above the box and draws the pill
under it, and both canvases call that for a picked region or piece. The goal colours are the same
story: `render/primitive-style.js`'s `OBJECTIVE_COLORS` is the one table, and `render/sketch-render.js` reads
the sketch's monuments, cores, spawns and wools out of it rather than naming colours of its own.

**One transform box, four anchors, and the edges are bands rather than things.** `renderTransformBox` is the
box a selection is scaled by, and every authoring surface draws that one: the sketch at each rung of its
ladder, and for a placed piece, a wing of a room's house, and a room region, build area or water lane on the
Layout canvas (through `dressing-controller`, `room-house-controller` and `piece-resize-controller`), and `WorldEditController` for a region — which is every Configure canvas step
at once. A reader who has learnt the corners of a region has learnt a shape's, which is the whole reason it is
one emission and not a table of eight per surface.

It carries **four** anchors, one per corner, drawn ON the selection's own bounds. Each edge is a grab band
instead, unseen until the pointer is on it: hovering it draws the edge as a bar in the anchors' ink and shows the
one-dimensional double-headed arrow, and dragging it stretches or squashes that axis alone. A band stops short of both corners so the anchor there always wins the press, and
an edge with no room left between them gets no band at all.

**That is what lets the box sit on the bounds with no offset.** A ninth grip at an edge midpoint is the one
with nowhere to go: on a rectangular outline it lands on the midpoint-insert ghost, and one of the two always
loses. An edge carrying no anchor has nothing to collide with, so the ghost and the stretch share the edge —
the ghost is a target on the outline, the stretch a band on the box, and the pointer is never over both
meaning two things. The corner is safe for the same reason the levels are separate: point handles are drawn
only at the points rung, where no box is drawn.

**The grips say which rung they are, by shape rather than by colour.** A box anchor is a square and a point
of an outline is a disc, drawn the size of the midpoint-insert ghost because what the ghost offers is another
point of the same kind. They share the accent deliberately: a colour that changed with depth would make the
reader learn a second signal for something the shape already says, and would spend the one channel that is
carrying state — a picked vertex fills accent, a shift-marked slope control goes `--warning`.

Rotate zones are the one thing still outside the box, past the anchors they flank, and are drawn only where a
caller offers a turn — the sketch does at both its box rungs, the world canvas does not. `nx`/`nz`
are the shared vocabulary a grip is read through (`gripSideX`/`gripSideZ` answer which side it drags, −1, 0
or 1), and each caller maps that to what it states: a bound, a rectangle's side, or a field name that depends on
which way its transform is flipped.

## 6. Bridges — the interop seam

Each surface has one bridge exposing `async mount(...) → handle`. Blazor imports the module on demand
(`await JS.import`, no global and no load-order race), calls `mount` with the SVG and wrapper elements
plus a `DotNetObjectReference`, and keeps the returned handle to drive the canvas. Traffic is asymmetric
by design: **hot paths stay in JS** — cursor coordinates and zoom percentages are written straight to
label elements per pointer move — and only decisions cross to C# (`OnCanvasSelect`, `OnRegionDraw`,
`OnGroupSelected`, …).

`world-bridge` mounts `WorldCanvas`, `sketch-bridge` `SketchCanvas`, `sideview-bridge` `SideviewCanvas`,
`scan-bridge` the non-interactive `ConfigureRenderer`, and `turnable-view-bridge` an `IsoScene` with no canvas
under it (below). `fetch-json.js` is the shared no-store fetch `world-bridge` and `scan-bridge` import. The
bridges look repetitive but are not: each owns different document semantics. `sketch-bridge` is the one that
imports the invoke wrapper `fire.js`, `live-feed.js` and `iso-preview.js`; each is a module of its own, so each
is driven alone under test (§7).

**A feed asks the server about the live document through `liveFeed`, and only the latest ask is answered.**
`liveFeed({ url, body, delay, when, onAnswer, onRefused, onUnreachable })` returns `schedule()` (debounced; `now`
fires on the next tick), `request()` (immediate) and `cancel()` (drops the wait and any reply in flight). `url`
and `body` may be functions, read when the request is sent, so a debounced feed posts the document as it stands
when the edits settle. Every request takes a sequence number and a reply, a refusal or an unreadable body that
is no longer the latest reaches none of the callbacks. A refusal arrives as the sentence out of the envelope
(`message`, then `error`, then the bare status); a request that fails or returns an unreadable body arrives as
`onUnreachable`, which a feed that keeps its last good answer leaves unset. The sketch's paint (120 ms) and
relief (140 ms) overlays, the Board layer's columns and the preview's columns are each one feed. `moveStructural` is not a
feed — a PATCH whose refusal puts the piece back — and reads its refusal sentence with the same `refusalText`.

**The 3-D preview is `isoPreview`, configured by what differs.** The sketch bridge hands it its canvas, the columns
route, the document as a wire body (which is also the cache stamp), the bounds to fit and two callbacks:
`onUnavailable(reason)`, and `onBuilt(payload, hidden)` where the sketch reports what the build left out and
which layers it has. `show()` enters the preview and draws the cached mesh when the stamp still matches the
document, else asks for the columns; `drop()` is what every edit calls; `hide()`, `rotate()` and
`setLayerShown()` are the rest. Zoom and pan are the scene's own rather than the preview's: `CanvasBase` hands its
drawing surface to `IsoScene.navigate`, so while the preview is shown the wheel and a drag move the 3-D picture and
the 2-D board's handlers stand aside, entering resets the picture to the whole board, and the readout shows the 3-D
zoom until the preview is left. On the Blazor side one `IsoView` (state, in `Components/Canvas`) and one
`IsoToggle` (the 2D/3D switch with the note that says why it is disabled) serve the sketch tool's host.

**The sketch bridge's verb table is where an edit is gated.** `MUTATORS` in `sketch-bridge.js` names every handle verb
that changes the document, and one wrapper makes each an undo step of the phase in view and refuses it while the page is read-only. A
verb that only reads the document stays out of it, and so does `load`, which opens a document rather than editing
one. A new verb that writes the document is added to the list, or it is neither undoable nor refused read-only.

**`turnable-view-bridge` is the one with no canvas under it.** The library's editors draw a draft in 3-D, and
nothing is drawn in 2-D on that surface, so it takes neither a `CanvasBase` nor a document: `mount(wrapEl)`
gives an `IsoScene` the wrap outright and answers a handle of `draw`/`show`/`hide`/`rotate`/`dispose`, or
**null** where WebGL cannot run — which is what lets the editor say so instead of showing an empty box. It
does not fetch either. A draft is small enough that its blocks ride on the preview response the editor
already asks for, so `draw` takes the payload rather than a route, counts its courses from the lowest one drawn so the thing rests on its shadow, and the mesh is kept against it so
turning and resizing re-render rather than re-mesh.

**A layer switch seeds group identity from the layer it is switching to.** `sketch-bridge` keeps one live
group list for the active layer and caches the rest. `recompute` settles the groups (`settleGroups`): a group
the layer was loaded with and no edit has touched is kept exactly as stated, and every other piece carries a
name, a `mirrors` flag and — load-bearingly — an **id** from the loaded record it overlaps most, else from
whatever that live list holds, matching by centroid within 32 blocks.
Loading another layer onto the canvas without reseeding leaves the outgoing layer's groups there, and two
layers of one board are centred on the same place, so the match always succeeds: the ground of a stacked
board comes back carrying the workings' id, and because
the tool saves what the canvas holds, the wrong id is written into the document. `loadActiveToCanvas`
therefore sets the live list to the incoming layer's own groups before recomputing.

**The active layer reaches the decoration through the decoration document, and nowhere else.** A layer switch
calls `pushActiveLayer`, which sets `DressingDoc.layer` before the recompute repaints; the document stamps it on
each new placement, `sketch-canvas` hands it to `paintDressing` as `activeLayer`, and the decoration controller's
hit test reads it too. One predicate, `onLayer` in `dressing-doc.js`, answers whether a piece rests on it, so
the dimmed drawing and the click that skips a dimmed piece cannot disagree — the same pair of answers another
layer's shapes get from being ghosted rather than loaded onto the canvas.

**A saved group record is claimed by one group.** The other half of the same fact: `restoreGroupMeta`
copies a name, a `mirrors` flag and an **id** from the persisted group records onto the recomputed
groups, matched by shapeId overlap. Matching each group to its best record independently gives every
group of a split board the same record, so the board then has several
groups under one name. The pairing is resolved greedily
instead: strongest overlap first, each record and each group claimed once, and a group no record
reaches keeps the identity it was computed with — unless a kept group or a matched one already answers to
that id, when `settleGroups` gives it a fresh one. `SK12` reports a layout that still carries one id twice.

**A preview that cannot run says which of the two reasons it was.** The preview fails for two unrelated
causes — the browser has no WebGL, or the server would not build the board — and the two are different things
to do something about. `OnIsoUnavailable(reason)` carries which: an empty string is WebGL itself, and anything
else is the sentence the build answered with, read out of the refusal envelope. The host's chip reads *3-D
unavailable*, and its hover says that the browser has no WebGL for the first and gives the build's own words
for the second. A failure with a sentence available should never be
reported as a different failure.

**A caller the server would refuse never gets to try.** The preview is a build, which only someone on the
whitelist may ask for (`docs/access.md`), so `IsoToggle` reads the shell's `StudioBuildReason` and greys the
switch up front with that reason on hover, the same way a `Button` marked `Builds` closes.

**Four interop details cost an afternoon each the first time.** `InvokeVoidAsync(name, params object?[])`
**spreads** an array argument, so passing one whole array means boxing it — `(object)ids.ToArray()` — or the
JS side receives the elements as separate parameters. A Razor markup lambda cannot contain a `"` literal, so
an inline handler that needs an empty string uses `string.Empty` or a method group instead. A
`.control-input--hidden` checkbox is `display: none`, so a test or a script that clicks it hits nothing —
the wrapping label is the clickable thing.

And **a handle field is cleared before its reference is disposed, not after.** Every call on `WorldCanvas`
and `SliceView` guards on `handle is not null`, and a disposed `IJSObjectReference` is still non-null — it
throws `ObjectDisposedException` instead. That is invisible while a host paints synchronously after an edit
and fatal the moment one **awaits** first: a step that reads a column height and repaints when the answer
comes back can resume after the author has moved on, and the throw escapes into the renderer, where Blazor
answers with the yellow *Reload* bar and the page is dead. Clearing the field first makes the guard mean what
it says, and every in-flight caller no-ops instead.

## 7. What is tested, and what is not

`npm test` (or `tools/js-test.sh`) runs Node's built-in runner over `tests/js/` — no `node_modules`, so it
works from the shared folder.

Coverage splits cleanly along the DOM line. The modules the tests import average around 90% lines, several
at 100% (`transform`, `symmetry`, `polygon`, `decompose-cut`, `shape-render`, `pick`, `live-feed`);
`canvas-painter` is the one DOM-adjacent module under test, via a small context stub. The sketch's bridge and
canvas are mounted whole by the harness below, and `canvas-dispose.test.js` mounts `sketch-bridge` and
`canvas-base` under a stub. The studio modules the tests never import at all are the world canvas and its
`world-draw`, `world-edit` and `select` controllers, `static-renderer` and `configure-renderer`, every bridge but
the sketch's and the three modules it imports (`world-bridge`, `sideview-bridge`, `scan-bridge`,
`turnable-view-bridge`, `fetch-json`), `iso-webgl`, `keys-overlay`, `panel-resize` and `studio.js`. Note that
`node --test --experimental-test-coverage` reports such files as *absent*, not as zero, so the report reads healthier than the tree is.

This is a coherent split rather than neglect: pure logic is tested, DOM-bound code is not. The painted
render layer sits on the tested side of it because a stateless painter takes a stand-in — `_painter-stub.js`
records what was drawn, so `shape-render`, `symmetry-render` and the style vocabulary are asserted on
without a canvas. For the canvases and controllers the way in is still to keep extracting decidable logic —
hit-testing, snapping, viewport maths, selection resolution — down into the pure layers the existing harness
already reaches.

**The bridges are the exception, and the split has hidden it.** A bridge is not DOM-bound in the way a canvas
is: `mount()` is handed its canvas and its elements, and the only other thing it touches is `fetch`. Both are
already stubbable with what `tests/js/` has — `_dom-stub.js` and `_painter-stub.js` are precedent — so
`iso-preview.js` and `live-feed.js` can be driven directly, with the canvas a recorder and `fetch` answering a
canned payload or a refusal; `live-feed.test.js` does, for the sequence guard, the debounce and the preview's two
failure paths. `_sketch-bridge-stub.js` is that harness for `sketch-bridge`: it mounts the real bridge and the
real `SketchCanvas` over stand-in elements and a recording host, so `tests/js/sketch-selection.test.js` and
`sketch-setup.test.js` drive handle verbs and assert on the events the host was sent. That matters because the
preview is the most stateful code a bridge holds — an await, a race guard, a cache stamp and two failure paths —
and a mistake inside it reaches the browser as a `ReferenceError` that the C# build cannot see.

Above the unit line, `tests/e2e/paint.mjs` is the one check that a painted surface actually paints. A blank
canvas raises no error and leaves no elements behind, so it is exactly as "clean" as a working one to the
smoke sweep; `paint.mjs` asserts on pixels instead, for each of the two hybrid surfaces: painted
coverage, buffer = CSS box × DPR, the screen chrome present in the svg, and that a wheel burst *changes*
the pixel signature — which a stretched raster would not. It reaches the world canvas through the
Configure tool's nav rail, on World · Scan, since that route opens on a phase with no canvas mounted.

## 8. Known duplication and open work

The layer is about 10,000 lines of first-party code (the raw ~17,300 figure includes a 2,130-line vendored
`polygon-clipping` and the 227-line icon subset, plus comments and blanks). It is not bloated, and the remaining duplication is small in
line terms — a few hundred at most. What it costs is *consistency* rather than size.

The **bridge invoke wrapper** is the live case. `bridge/fire.js` is the shared guard — two catches, because a
host torn down mid-call rejects asynchronously as well as throwing — and `sketch-bridge` imports it. An event the host declares no `[JSInvokable]` for is not swallowed: on a
`localhost` host it is a `console.error` naming the event, which the e2e sweep turns into a failed page. `world-bridge` and `sideview-bridge` call `invokeMethodAsync` directly, so an
unwired feed on either surfaces as an unhandled rejection and, in the e2e sweep, as a faulted page.

One stale reference remains in a module header: `static-renderer.js` cites an `OverviewRenderer` that no
longer exists.

## 9. The keyboard

One module, `shared/keys.js`, owns every keyboard binding in the studio: a single `keydown` listener on
`document`, and a single registry every owner adds a named set of entries to. An entry is `{ id, keys, label,
group, run, when?, priority?, inField?, passive?, held? }`. `label` and `group` are required — `register` throws
without them, because a binding that cannot be listed is a binding nobody finds — and `run(ev)` is what the
chord does, prevented from its browser default unless the entry marks itself `passive`. An owner registers its
whole set under one name and drops it by that name when it unmounts, so a chord can never outlive the
component that answers it.

A chord is normalised to one spelling, `mod` then `ctrl` then `alt` then `shift` then the key, so
`shift+mod+z` and `mod+shift+z` match the same entry however the modifiers were written or pressed. `mod` is
the platform's own command key — ⌘ on Apple, Ctrl elsewhere — and a chord that means the *other* platform's
Ctrl explicitly is written `ctrl+…`. Where two owners register the same chord, matching prefers the higher
`priority` first, then whichever owner registered most recently. `when()` gates whether an entry can run at
all — a hidden canvas or an empty selection answers false — and typing into a text field silences every entry
except those marked `inField`, so a bare letter in a name box is a letter rather than a tool switch.

**One modifier is held rather than pressed.** A finished draw, cut or placement drops its canvas back to
select, so the next press can move or tune what was just put down; Shift held as it lands keeps the tool in hand
instead, until `Escape` or `V` puts the tool down. `keepsTool()` is that rule, read off the modifiers of every key and pointer event the document sees
(`noteModifiers`, installed in the capture phase so it is current when the release lands), and the
sketch's drop-to-select site asks it — the sketch bridge's `dropTool`. A
`held` entry is how the sheet lists it: it is shown, it takes no `run`, and neither the dispatcher nor the
theme ever offers it. `KEEP_TOOL` is that row, and `sketch-canvas` includes it in its set.

The `?` sheet and the `Ctrl`/`⌘`+`K` command palette (`shared/keys-overlay.js`) are both rendered from this
same registry, so neither can offer a chord the app does not have. The sheet lists every registered binding,
not only the ones that can run now, grouped as their owners first registered them and dimmed where `when()`
currently answers false — a chord that needs a selection is still a chord the tool has. The palette lists
every *live* entry by name, filtered as it is typed, and runs the highlighted one on Enter or a click.

**The palette is also the studio's search.** Under the commands it lists the maps, glossary terms and rules the
typed words find, five of each, once two letters are typed. They come from `StudioSearch`, a C# service the studio
bar hands the palette through `studio.setPaletteSearch`, so a map opens in the tool its row on the maps page opens
(`MapLayers.Opens`) and a term at the anchor the glossary page gives it (`Glossary.Slug`): the maps the caller may
see from `GET /api/maps`, asked again once the answer is a minute old, the terms from `Glossary.Terms` by name or
another name they are called, the rules from `RuleBook` by id or by what they refuse. A found row opens its page
through `Blazor.navigateTo`, so the app is not reloaded.

Blazor reaches the registry through two calls rather than the module directly: `studio.registerKeys(ownerId,
dotnetRef, entriesJson)` imports `keys.js` and registers one entry per `{id, keys, label, group, inField,
priority}` in `entriesJson`, each wired to call back `dotnetRef.invokeMethodAsync("OnShortcut", entry.id)`;
`studio.unregisterKeys(ownerId)` drops the set. A component owns what a chord *does*, in its own
`OnShortcut(id)` switch; the registry owns only whether the chord fires and how it is listed, so a binding's
words and its effect stay in the language each is written in. The canvases and their bridges register
directly against `keys.js` instead of through this interop seam, for chords their own JS state has to gate or
run inline — `sketch-canvas` (which also registers `sketch-draw`), `sketch-bridge` and `world-edit-controller` are
each their own owner.

## 10. Where to look for what

Changing how something *looks* → `render/`, and check `primitive-style.js` first, since it may already own
the decision. Changing how something *behaves under the pointer* → the relevant `controllers/` module, or
`canvas-base.js` if it affects every surface. Adding maths → `geometry/`, never a canvas class. Changing
what crosses to C# → the surface's bridge, and remember hot paths stay in JS. Touching symmetry → read the
twin rule in `.claude/rules/client.md` first; it has a canonical C# counterpart that must stay in step.
