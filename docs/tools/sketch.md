# The Sketch tool

## What it is

Sketch authors the ground itself: the outline of every landmass, the height of every part of it, what it is
made of, and what stands on it. It is the largest of the studio's tools and the only one that draws real
geometry — a plan states rectangles on a coarse grid, and everything finer than that happens here.

It is also one of the two tools a map can be started in. Opened empty it is a drawing surface and nothing
more: a sketch alone produces geometry and states no intent, so a map begun here has no teams, no spawns and
no goal until Configure gives it one. Opened on a map stored from a compiled plan, it receives the compiled
layout — the plan's abutting same-height pieces already fused into single polygons — and refines it.

The route is `/maps/{slug}/sketch`. Six phases sit on the rail in the order the work is done: **Identity**,
**Draw**, **Terraform**, **Theme**, **Decoration** and **Review** — and, at the rail's foot and outside Back and
Next, one that is not a step in making the board: **History**, its changes. This
document names them as the app does; the code calls Identity the Info phase, Terraform the Relief phase, Theme
the Theme phase, and Decoration the Dressing phase. Identity states what the
board is and is its own body; Review is the board as a player sees it, with the author's notes on it, in two
steps: Cameras, on the canvas, and Notes, a body of its own. The
other phases share the one live canvas, which stays mounted while Identity or Notes is up so the
drawing state and the zoom survive the trip. Draw has three steps, Places, Ground and Layout, on that one canvas, and Places is an admin's only. Terraform,
Theme, Decoration and History have no steps: each swaps what the columns hold and which overlays the overlay bar offers, and the canvas is reused as it stands.

**The address says where the author is.** It carries the phase by the rail's word — `identity`, `draw`, `terraform`,
`theme`, `decoration`, `review`, `history` — and its step by the rail's (`?phase=draw&step=layout`), and is
rewritten in place as the author moves, so a reload or a shared link opens there; a step the caller does not have,
Places for anyone but an admin, opens on the phase's first step they do.

What a drive reads back about the board is not a phase: it is `GET /map/{slug}/report`, an agent's
read (*The report*, under the API).

**Each phase owns its state, in one of two shapes.** A phase whose truth is on the canvas — Terraform,
Decoration and Theme — takes one snapshot the bridge announces (`OnRelief`, `OnDressing`, `OnThemes`) and hands
it, with the bridge handle, to its list and its inspector, which write back through the handle. The Theme
snapshot is one value, `SketchThemes`: the registry and each theme's document, the map default, which shape
carries which theme, where each copy came from, the room shells and the biome, announced on every change of any
of them and on a load and a step taken back alike. A phase whose truth is the server's loads it itself: Identity
is a component that reads its own document, and a phase with two bodies — History, and the views
Review's two steps show — has a plain state object (`SketchHistory`, `SketchViews`) that the host holds once and
passes to both. The map's notes are one more, `SketchNotes`, read in one place for Review and for the threads
History names. The host keeps the phase switch, the save before a page phase opens, the canvas mode, overlays and tool,
and the bridge's callbacks; the state objects reach the canvas and the save through delegates it hands them.

The editor bar (`EditorBar`, `docs/client/routing-and-ia.md`) is the same in every phase. Its path reads
*Maps / the map's name / Sketch* — the name Identity states, and the slug until one is saved — and the tool is the
progress switcher, whose menu opens the map's Configure where it holds one. **The rail says where the work is**: the
open phase takes the accent and its steps hang under it on a thread, one dot each, the current one filled; a
step is opened from there, and Back and Next walk them. The round control on the rail's edge folds it to its
glyphs and the open phase's dots, with each name on hover; it opens unfolded, and the fold is remembered in the
browser. At the right the bar carries the save state, the *View only* tag and the checks button, then one group of icon buttons
— **Undo**, **Redo**, **Download** — a divider, and Back and Next, which is the only filled button and names where
it goes: the step after this one, or the phase after the last step (*Next: Ground*, *Next: Terraform*); on
Review's last step it is the finish, *Build & open Configure*, and History draws neither Back nor Next. A visitor
who may not change the map is drawn no Undo or Redo, and one who may not have the studio build it no Download.
Below 960px Back, Undo, Redo and Next are a foot pinned to the window's bottom; below 600px the rail is
not drawn and the foot's middle is a button naming the phase and step, which opens a sheet drawing the rail. The number of
groups on the board is not in the bar: the sidebar's *Shapes* list, each group with its shapes under it, is that count. The tool saves
continuously — every change schedules a debounced write 800 ms later, and Ctrl+S flushes it at
once. The save state reads *Saving…* while an edit waits for that write and *Saved* once every edit has landed;
in Identity it is the identity's own save, and a refused save leaves it to the checks button's *Save blocked*. The finished map leaves by **Download** (an icon-only button titled *Download map*, which pulses while it builds) on every phase: it flushes the layout, builds
the world the first time (the finish, `POST …/sketch/finish`, which rasterizes the layout and moves the
map to `progress=configure`), and saves the export — the world ZIP with its `map.xml`. A board built from a plan
carries the plan's game settings, so its export needs nothing from Configure. What stops the map, and what the
build left out of it, sits behind **one button** in the bar — *Download blocked* or *Save blocked* with the number
of rules beside it, or *Unfinished*, *Declined* and *Complaints* where nothing stops it — which opens the findings as a list of
rules (`ProblemList`, `docs/client/ui-conventions.md`): the download's refusal, the save's refusal or the
complaints a landed save carried, the board's play rules, and the declines the 3-D build raised. **The play rules
are `GET /map/{slug}/findings`**, read on opening and again a moment after a save lands or a piece is placed,
moved or deleted, so a board whose sides no walk joins says so while it is being drawn. The export refuses on the
same reading (every refusal is in `GET /api/rules`), so a refusal among them already reads *Download blocked* before
Download is pressed. Where every such refusal is for something the map does not state yet, as a new map states no
spawn, the button reads *Unfinished* in no warning colour until a download is asked and refused. A refused download opens the list. Where the export refused, each of its rules but the
play rules carries **Open Configure**, which is where a hand-drawn board's teams, spawns and goals are
stated; a play rule is answered on the drawing. In the 3-D preview the declines are a *N declined* button in the overlay bar, opening
the same list on that kind. Building the export costs the server a world, so **Download** needs an account on
the whitelist and is greyed for anyone else (`docs/access.md`). The phases run in order, Draw's *Next* going on
to Terraform. A draft that was never drawn on is discarded on the way out. A caller who may not change the map
sees every phase read-only: the canvas pans, selects and measures and changes nothing, the fields that write
are greyed, and nothing is saved or discarded (`docs/client/ui-conventions.md`). The bridge enforces it below the
greying: every handle verb that edits the document is refused while the page is read-only (`docs/client/canvas-interaction.md` §6).

**Override and export downloads the map though its rules refuse it.** Where a download was refused, the check
list offers it beside *Open Configure*, and it asks `GET …/export?override=true`. That writes the world and its
`map.xml` as far as anything can be written, each refusal riding on the export as a complaint behind one `EX10`
naming the rules that refused. A map too large to build (`SK2`), a decoration document that does not parse and an
export that cannot be written past what a refusal found are still refused, the last by the refusal it overrode.

**The geometry follows the drawing after the first build, too.** The scan the finish writes records the layout and intent
revisions it was rasterized from, since a room holds the ground under it and lives in the intent, so a layout
written later (a vertex moved, a coast bent, a shape redrawn) or an intent that moves a room is rasterized
again the first time anything reads the scan (`SketchFinish.RefreshAsync`). Every read of it goes through one
accessor, `FeatureData` — the segment rows behind `segments`, `column-floor` and `block-seat`, the surface
layer behind `top-surface`, the islands behind `islands` and `symmetry`, the configuration and the bounds
behind `regions/tree` and Configure — and an Api test fails on a route that loads the scan around it. So
every route answers for the board as it is drawn now, never for the one the first build saw. A scan written again
keeps what the author set on the configuration (the islands excluded), and drops a symmetry detected off the
old islands unless the author confirmed it. The connectivity reads walk the built world instead
(`docs/tools/configure.md`), and `scan-summary` counts wool, chests and resources a sketch scan never writes.

**A tab writes only what was drawn in it, and only over the board it read.** It holds the `ETag` the layout
was read at and states it as `If-Match` on every save, so where the stored board has moved on since — an agent
driving the API, a second tab — the save is refused `RQ13` at 409 rather than writing the older board back over
the newer (the held revision, the serialised saves and the refusal's sentence are `DocumentSave`). The checks button then says so, no further save is sent until the page is reloaded, and **Download**
stops rather than build a board that is not the one on screen. A flush with no edit behind it — entering Review,
leaving the tool — sends nothing at all. What a layer states and the canvas has no control for, its `piece` and `seat`, is
held as it was read and written back with the layer, and the sketch's `pieces` with it, so a thing an API caller
seated stays seated through a save from the browser.

**This document is the tool**: what each phase authors, what it writes, and what refuses. The rules the
finishing passes raise are served by `GET /api/rules` (`WX`, `DR`, `PT`, `HS`, `HJ`), and
`docs/world-export/sketch-world-export.md` is the world folder the export writes.

## What it writes

The drawing is one artifact: the `sketch_layout_json` blob on the map row, read and written through `MapArtifactStore`
like every other artifact. It is stored **verbatim** as the browser produced it —
authoring source rather than a canonical document — which is why the editor's own save replaces the whole blob
and a deletion therefore sticks. No write merges.

The identity of the map — its display name and authors — lives on the map row and is saved through
`PATCH /api/map/{slug}/metadata`, not in the layout.

**The views an author keeps in the Review phase are a second artifact beside it**, `map_views_json`: a list of
`{id, name, lookX, lookZ, fromX?, fromZ?, y?, pitch?, yaw?, picture}`, where a view is only where the eye stands and
what it looks at, or which way it turns, and `picture` marks the one the map's picture is drawn from. It sits beside the layout rather than in it, so keeping a picture is not an edit to the board and does
not change the world the board builds — and a board loaded again over its own slug keeps its views.

**The map's places are a third artifact, `map_places_json`, and a kept one**: every write is a change in the
map's history, diffed and restored beside the layout and the intent. A place is a name over
its own `outline`, stated in the words a ground shape is drawn with: a `point`, a `rectangle`, a `polygon` with straight
or curved edges, an `ellipse` or a `polyline`. It may name the play piece it holds. A place links to nothing else: a
shape of the layout is redrawn as the ground is worked, so a place states its own geometry.

**The ground a place holds is what its outline covers.** A `polyline` covers its `radius` to each side. A `point`
covers its `reach`, the blocks round it measured from the stated `[x, z]`, and with no `reach` the one column it
falls in.

**What an author or an agent has to say about a place is the thread of a note on it.** `area` is the ground the board is meant to fill,
`[minX, minZ, maxX, maxZ]`, for an agent drawing a board that does not exist yet; a person's board is the size of
what is drawn. `verdict` is where the places stand with the author — `proposed`, `changes` or `approved`, absent
being `proposed` — and an agent builds on places the author approved; nothing the studio stores is refused for it.

**A place may state what it is for, as a `kind`.** Each kind is drawn as the outline the ground it marks takes: `road`, `crest` and `path` (a painted path, laid onto the
surface and never cut) are polylines; `room` is a rectangle; `flat` is a rectangle, a polygon or an ellipse; `hall`, `lane` and `stair` are a rectangle or a polygon. A point
takes no kind: what a point marks is the play piece it holds. A place stating no kind is a mark and nothing more.

**A place may state its height, and where it states it depends on its outline.** A rectangle, a polygon or an ellipse states one number,
`floor`: the height it stands at in blocks, a flat's level or a room's or a space's floor block. A point and a
polyline carry theirs on their `vertices` instead, as a third coordinate, `[x, z, y]`, because a road climbs knot by knot:
every point of a polyline carries one, or none does. Nothing else about a place's ground goes in the document — loft
frames, a space's headroom and cover, its openings and the tuning are a step's parameters, kept by the board
script under the place's id.

**On a sketch board places make no terrain of themselves**, whatever kind and height they state: the rasterizer
reads the layout and never the places. A place becomes ground when it is taken over as a shape. What a place
does reach is the paint: a paint rule held to a
place by its id lays over the ground the place holds, whatever
its verdict.

Example: [`approved-places`](../examples/maps/approved-places.json).

**A place becomes ground by being taken over as a shape.** `POST /map/{slug}/places/{id}/shape` writes one place
of approved places into the layout (`PlaceShape.TakeOver`) as a sketch shape with the place's own outline and under the place's own id, so a read of the shape says
which place it came from. The kind chooses the operation and nothing else: a `road`, a `crest`, a `flat` and a place
stating no kind are taken over with `add`. The result is an ordinary shape of the layout, patched, moved point by
point and deleted through the shape routes, and the place is left as it was.

**A place's height is absolute and a shape's is a thickness over its `floor`, so the take-over converts.** A place
names the course its top block lies in; a shape's column spans `[floor, floor + thickness)`. Each height is
therefore written as `height + 1 − floor`: a polyline's point heights as its `anchor_heights`, the `floor` of a polygon,
a rectangle or an ellipse as the shape's `height`. The shape states `height_mode: level`, which reads its top from its
own floor and not from the ground under it, so its top course is the place's height wherever it is drawn, and it
is a stage of the ground's history (*What the rasterizer makes of it*). The body states the shape's `floor`, 0
where it states none, and a height under it is refused. A place stating no height is taken over as its outline
alone. The body also names the `layer` (the first of the stack where absent), the `group` the shape joins, as
`POST …/layers/{layerId}/shapes` reads it, and a polyline's `radius`, its half-width, which is
the place's own where absent.

Example: [`place-taken-over`](../examples/maps/place-taken-over.json).

Sent for `main-road` of the places above, that answers `{"id": "main-road"}`, and `GET /map/{slug}/sketch/shapes/main-road` then reads
`"type": "polyline"`, `"vertices": [[-0.5, -0.5], [6, 12], [14, 26]]`, `"radius": 2`, `"height_mode": "level"`,
`"floor": 24` and `"anchor_heights": [7, 7, 8]`: the knots at 30, 30 and 31 as 7, 7 and 8 courses over a floor
of 24.

**A room, a hall and a lane are taken over as the floor of an enclosure.** Each becomes a polygon stating
`operation: enclose` whose top course is the place's `floor`, a `rectangle` as its four corners. It states no entry:
those are added to the shape.

**It refuses what is not a shape.** Places whose `verdict` is not `approved` are refused, since the author has
not agreed to build on them. A `point` has no outline. A `path` is painted onto the ground and never laid. A
`stair` is a flight, which an entry of its enclosure lays. A `room`, a `hall` or a `lane` drawn as a polyline or
stating no `floor` has no floor to enclose, and an enclosure's outline has no curved edges. A place whose id a shape of the layout already carries is refused
rather than drawn twice.

**The notes an admin leaves in the Review phase are rows, not an artifact.** `map_note` holds one per note —
its map by slug, what it is pinned to and its status — and `map_note_message` its thread, each message
with who wrote it, the token it was written with where it was one, the change to the map's documents it was
written at, the picture it carries by hash, and a reply's own mark on a picture. A note names its map by slug rather than by row because a driver replaces
the map row on every build, and a thread outlives every rebuild of the board it is about; deleting the map is
what lets its notes go. The pictures themselves are files, named by the SHA-256 of their bytes under
`Notes:Pictures` (*Notes*, under Review).

### Shapes

A shape is one entry in a layer's `shapes` array. Its `type` says which fields draw it, and a shape that leaves one of
them out is refused:

| `type` | Reads |
|---|---|
| `rectangle` | `min_x`, `min_z`, `max_x`, `max_z` |
| `ellipse` | `center_x`, `center_z`, `radius`, and optionally `radius_z` along its own z and `turn` in degrees from east toward south; without `radius_z` it is a circle |
| `polygon` | `vertices`, a closed ring, with optional Bézier `controls` per vertex |
| `polyline` | `vertices`, an open line, and `radius`, its reach to each side |
| `box`, `cylinder`, `sphere` | the footprint of a rectangle or a circle, standing in the block grid (*Solids*, below) |

These are the fields of `StatedOutline`, which places, the areas of modifiers, paint rules, pools and basins are read through as well. Every shape carries an `operation` — `add` builds ground, `subtract` removes it, `enclose` is the floor of an underground section (*An underground section*, below) — and an `override`
flag that decides the order the set algebra resolves in: the ordinary pass is adds minus subtracts, then
override-adds overwrite whatever column they land on, then override-subtracts remove theirs last. An override add states no relative height: `raise`, `sink` and `drape` measure from the ground it clears, so the gate refuses either with it (`SK38`).

**An override also decides how far a shape's own `material` reaches.** The shape states its whole column, so its
material paints the whole column. Without the flag it paints the courses the shape adds.

**`keepClear` says the shape is not ground to dress.** A shape drawn to *be* something — a town wall, a crop
bed, a well's rim, a flight of stairs — is terrain by construction: nothing about its material, its layer or
its provenance separates it from the ground beside it, so a road repaints its top course and a channel cuts it
down to its line. Marking it makes its columns the place `kept clear`: a piece that lands there is declined as
`DR-KEEP` naming the cell, and no plant or water is laid there. The mark is **exact, with no margin,** because
the wall a road runs through a gate of has to keep its own columns and not a verge either side of them; it is
the marked shape's own footprint rather than what survives the layer's set algebra, and it travels through the
symmetry fan with its group, so a marked shape on a mirrored group keeps its images clear too.

**A distance a piece keeps is a placement line.** A line names what it is asked of in `for` and holds `blocks` masks
`across`: `GET /api/rules?measure=distance` gives the line of each row as `statement`, and the group `placement` of
`GET /api/examples` states them.

**A rule with a number prints a line as well.** Its `statement` names `measure`, `way`, `least` and `most` in place of
`masks`, with `at`, `to` and `over` where the rule reads them. `for` names what it judges, `map` for the whole map and
`piece` for every piece.

**A map changes such a line under its own id.** `least`, `most` and `verdict` may differ from what the studio prints,
and everything else is left out or stated as printed. A measured rule takes `complaint` or `report` as its `verdict`;
`decline` stays with mask lines, and a rule that refuses the map takes no change. A rule of pieces may narrow `for` to
kinds, uses, ids or style names, and a rule of the map or of a region names exactly what its line prints.

**A new `id` adds an own rule.** Its line states `measure`, `way`, `at`, `to`, `over` and `parts` as some studio rule
of the same kind prints them, with its own `for`, `least` or `most`, and `complaint` or `report`. A rule of a region,
such as `goal`, is named as printed. `to` may name other kinds, ids, recipes or printed words. A rule of the map states
`only` and `without` itself, and a rule of pieces states `without`. Own rules are judged on the finished map.

**The ways between spawns and goals are two complaints.** `way wide enough` asks each way for a free square of 4 by 4
with 3 open blocks over it, steps up of one block and drops of up to 3, and names the width found where there is none. `way climbs little`
allows 3 blocks placed at one place, climbing only where the ground drops on both sides. Their lines state `from`, `to` and `via` in words such as
`spawn`, `enemy wool`, `own core`, `goal` (a monument or core), `flag` or `hill`, and `high`. A team's own closed room is
reached at its edge.

**A line with an `id` and `for` alone lifts the rule.** The rules without a number are lifted the same way, and a
complaint among them may be turned to `report`. What a lifted rule would have failed is listed as a report that names
the line.

**A boulder keeps off steep ground by a line too.** `boulder off steep ground` holds a `slope` mask of at most 60
degrees, asked at every column of the foot (`DR-STEEP`). A line of the map with the same `id` takes its place, and one
without masks lets the boulder stand. A boulder on a stated height is not asked.

**A map states its own lines in `dressing.placement`.** A later line of one `id` counts for what it names in `for`: a
kind, a use, the id of a piece or of a thing drawn in layers, or the name of a style. A studio id takes the place of that
row, a line without masks exempts (`piece held` and `piece meets by face` among them, for what floats on purpose), and a new id adds a rule whose refusal is `DR-PLACE`. Every studio row can be replaced, those for goals, spawns, rooms, doors
and kept ground too: what such a line lets through is listed as a report that names the line, the piece and the distance.
A house is asked for goals by its lowest course, against `goal outside its walls`: seals, and what lies inside its own
walls, do not count. `verdict` is `decline` or `complaint`, `decline` if absent: a line that only
complains lets the thing stand and says what failed. A line without masks states no `verdict`. A `blocks` mask `across` with `not` is a distance row, asked when the thing is
placed and again on the finished map, where a failure complains; the placement question names under `unasked` a line that
keeps off a thing placed later. Every other mask is asked at the top block of ground under each column of the foot and
sees the thing's whole height. A thing drawn in layers takes masks too, asked at the ground under its lowest course;
it is already built, so a failure complains, and its line takes no `parts`. A line without masks takes a studio id, and `for` takes a standing kind, a use, a piece's
id, a drawn thing's id or a style.

**A line can ask named parts.** `parts` names the parts of the thing by the words its recipe gives them, `whole` for all
of it, and the masks are then asked at the place of each of those blocks. `share` is how many of them must pass, 1 if
absent. A mask `of` `other pieces` or `ground` with `not` says how much of the
part may be lost. Those masks make the same judgements as the studio's rules on a lost crown, trunk, foot or block, before
the thing is laid and on the finished map, so a line with their `id` takes their place. Any other mask is counted when the
thing is placed, and the finding says how many blocks passed.
`foot` on a recipe that names no such part is its lowest course, except on a line about lost blocks. A part that no thing
of `for` has is a complaint.

**The ground under a house is asked by two criteria.** `site not level` refuses a house whose ground rises as far as the
house stands high, and `site dug` complains where it rises more than three blocks.

**Plants and water are asked lines too, block by block.** Neither is laid on kept-clear ground or on what the match
is played on, and no water in front of a door. Grass and flowers are walked through, so they grow everywhere else they
can stand, up to the walls and in front of the doors. What a line bars is left as it was.
Water that would have stood under its level is named once for each line (`DR-HELD`). Plants are named only where the lines
leave a whole rule without one (`DR-PLACE`). A map
states `flora` or `fluid` in `for` to ask more; the `bare verge` line of `GET /api/examples` keeps water off the walls.

**Where a thing may stand is asked of those lines.** `POST /api/map/{slug}/sketch/placement?for=<word>` takes a kind,
a style of the layout or the id of a piece, and marks every column: a dot where it may stand, else a letter for the
first rule that refuses it, with whether the build declines or only complains and its lines under the picture. A kind
wins over a style or an id of the same word. A style and an id are asked with their own foot and height, so only a
house style takes `width` and `depth`, and `rise` is read for a kind alone.

**A shape says what paints it at one of two grains, and never both.** `theme` names the layout's registry
and is ground: five parts whose choice is made per column by whether that column is an edge — a rim on the
lip, a wall down the riser, a surface over the middle. `material` states one `TerrainMaterial` and is what
the shape is **made of**: one material over every course the shape adds, no rim, no wall, no surface depth. Which to reach for
follows from the shape rather than from taste. Ground with a middle to it takes a theme; a thing with no
middle — a two-block stilt, a one-block kerb, a stair tread, a rail — takes a material, because every one of
its columns is an edge and a theme scoped to it can only ever paint its rim over its wall (`SK23`). A shape
stating both is refused (`SK24`).

**A material paints the courses its shape adds, and the ground under the shape keeps its own paint.** This holds for a
shape with a `height_mode` and for a solid. A hedge draped one block high is one course of leaves over the ground, and a
lintel leaves the pillars under it their stone. Where the ground beside a raised shape is lower, the outside face shows
the material for the courses it adds and the ground's own wall below them. A sunk shape paints its top course. Between two columns of one `level`,
`raise` or `sink` shape the material reaches down to the lower column, so a stair's risers are its own. A stone plinth
that is filled down to the bedrock states `override`.

**`material` is about paint and says nothing about walking.** The word that takes a thing out of the walks is a
layer's `piece`, and it is a **layer's**, not a shape's: it takes the whole layer out of the ground everything
rests on, out of the reachability walk and out of the stacking rules. That is right for a train, a statue or a
balloon and wrong for a stair, which is the way onto a storey and has to stay ground a player is measured
over. The two are independent: a stair tread states a material and no thing, a train's slice states both.

**A subtract is a hole, not a dip.** It takes the whole column out at every cell its outline covers, so its
own height is not read — a one-block-tall subtract carves exactly as deep as a hundred-block one. That is the
difference from a terraform modifier, and it is the whole of it: a modifier moves a surface, a subtract removes it.

**A subtract drawn across the symmetry's seam is a hole in both halves.** Its cut and every image of its cut are taken
from the ground of every image, so the other half of an island does not fill it.

**A subtract with a lid over it is a roofed void, and it is the shortest way to state underground space.**
A subtract has no `y` at all — it is a set of `(x, z)` cells, which is why its own height is not read — so it
cannot hollow a column out from the middle. What it can do is state that a column is empty and let something
else stand over it: an **override add above the subtract's own floor** takes the layer's one span with it and
records nothing beneath, so the void the subtract stated is still void, with a deck on top. Measured on a
landmass built `[0..20)` with a subtract through it and an override add stated at `floor 14`: the column comes
back holding `[14..17)` and nothing else, and the board raises **no finding at all**. The same lid stated at
`floor 0` — at the subtract's own floor — is the fill `SK13` names.

That is the whole rule, and the two halves of it are one sentence: an override add **above** the subtract's
floor is a lid and is silent; **at or below** it is a fill and is named. So a chamber under a hill can be
stated as the ground it is not rather than built as walls and a ceiling around a gap — the negative space
first, then what roofs it.

**A hollow ring is one polygon and not two shapes.** A subtract is named where an add of another layer, or a later add
of its own, shares a course the subtract takes (`SK13`, below). Of a subtract on another layer only the courses where its
own layer holds ground count, so a ring wall is a disc with a smaller disc taken out of it only where no floor or roof
reaches its courses. Under a floor or a roof it is instead one polygon that traces its outer ring, slits
inward along a radius, traces its inner ring the other way round and returns along the slit: the fill rule is
**even-odd**, so the doubly-wound interior is outside the shape and the annulus stands. Nothing special reads
it — it is a vertex list like any other, draggable in Draw, and the same construction makes an elliptical
wall, a drum, a crenellated parapet and every hollow tower.

**An override add lays a floor inside a wall whatever their heights are.** A layer keeps one span per column
and the taller add wins it floor and all, so a low deck drawn inside a tall ring on one layer is simply not in
the world. Marked `override` it is laid after the ordinary pass and overwrites the columns it covers outright,
which is what puts a floor inside a tower, a lid on a shaft and a walkway across a court without a second
layer.

Height is two numbers. `floor` is where the shape's base sits and `height` is its thickness, so the
column spans `[floor, floor + height]`. A polygon whose `anchor_heights` line up with its
vertices varies that thickness per vertex, interpolated across the footprint as a TIN. A shape is never
thinner than one block and never floors below zero; a freshly drawn one starts at height 9.

**An edit that adds or removes points carries the heights with it.** A point that was a vertex keeps its
height; a point the edit adds — an insert, a pull, a bend's resampled coast — takes the height the old outline
had where it stands, interpolated along its nearest edge and rounded to a whole block; a removed point takes its
own height with it. So an insert on an edge leaves the ground exactly where it was, and a removal changes the
slope only through the point that went. The canvas and the server's vertex, pull and bend edits keep this one
rule. Heights that did not already line up with the outline are left as they stand, for `SK22` to name.

**`anchor_heights` is read by the two kinds that state points, and each reads it in its own frame.** A
rectangle and an ellipse have no points to align to, so a height per vertex on one is `SK22`.
A **polygon** encloses its own footprint, so the heights interpolate over a TIN of it. A
**polyline** encloses nothing — its points are a centreline — so every cell of the band around it is somewhere
*along* that line, and the heights interpolate over the **arc** between the two drawn points bracketing it.
That is what makes a causeway the ramp it is: `"vertices": [[-60,0],[0,0],[60,0]]` with
`"anchor_heights": [4, 20, 4]` builds a bank rising 16 blocks to its middle and falling back, symmetrically.
Before the first drawn point and past the last it is that end's own value, a band being cut square at its
ends. An array that is not the length of its own point list is `SK22` too, for the same reason under either
frame: the reading is one height to one point, so a mismatch cannot be built and the shape falls back to its
`height`.

**A road is a polyline standing level with a height at every point.** `height_mode: level` reads the heights from
the shape's own `floor`, so the band cuts through ground that stands higher and stands on its own columns where
none does, and its top course at a point is `floor + anchor_heights − 1` there. The thickness is read down to the
whole course (`Erect`), so a climbing road reaches the course a point states in the cells past that point and
never before it. A group's image of the road stands on the road's own cells and reads the road's own heights,
each at the point an image cell came from.

Example: [`winding-stroke`](../examples/sketch/winding-stroke.json).

That is the main road of pgmvox's `feat-roads` board, whose knots stand at 10 to 18 at the centres of their
blocks, and its two branches are stated the same way. Laid on a half-turn board over a floor at course 4 the three
roads cover 693 columns. The band holds the cells whose centres lie within its `radius`, 3 across, and grades
straight along its arc between the knots' heights.

**A flat is a polygon standing level, and a tilted one states a height at every corner.** A plain flat states
`height_mode: level` with its `floor` and `height`, so its top is cut at one course whatever ground stands
under it; a tilted one states `anchor_heights` beside the word and its top is the plane through them, read from
its own `floor`.

**A shape stating `frames` is lofted through them.** A polygon or a polyline with a height at each of
its own points is one frame, and `frames` lists further ones in order, each a list of `[x, z, height]` points
with the height a thickness over the shape's `floor`, as `anchor_heights` is. The build lays one surface from
the first frame to the last (`Shape.Loft`, through `ShapeLoft`): a spline along every frame, the frames brought
to one point count, and a spline from frame to frame through each point in turn. A point is the middle of the
top course of its column, so the surface runs through every point stated. A polygon's frames are
closed rings, which makes a mound of an outline with a ring inside it; a polyline's are open lines, which makes
a pad of rows.

**The shape covers its own outline, and the loft is its top.** The columns are those the polygon's ring or the
polyline's band holds, as for any shape, so `radius` is how far a lofted polyline reaches. A column of the
outline no sample of the loft fell in reads the nearest column one did: the inside of a mound's last ring
stands at that ring's height. A shape stating `frames` stands as one stating `height_mode: level` does unless
it states another word, is a stage of the ground under its own id, and is held from the modifiers. Frames that
cannot be read are `SK22`: a rectangle or an ellipse stating any, a shape without a height at each of its own
points, a point that is not three numbers.

Example: [`ringed-knoll`](../examples/sketch/ringed-knoll.json).

**An image holds the columns of the drawn half.** The loft is laid once, from the frames as stated, and a
mirroring group's image reads its thickness off the shape itself at the point each of its own cells came from,
as a graded road's image does. The image stands as the drawn shape does, by the same `height_mode`, whether the
drawn shape states the word or stands by its `frames` or `sides`.

**A line on the board's centre line is lofted as one chain across it.** A polyline whose own points are their
own image under the board's symmetry — each in place under a mirror, the list reversed under a turn — is the
middle of the board. The images of its further frames are joined ahead of it, last frame first, and the whole
chain is lofted as one surface, so the ground is level across the centre line where two lofts meeting there
would crease.

Example: [`ridge-stroke`](../examples/sketch/ridge-stroke.json).

That is the middle of pgmvox's `map-ctw-r5` board: three rows of 5, 4 and 2 clicks at courses 30 and 31, the
first across the centre of a half-turn board. Laid over a floor at course 4, every one of the 162 columns
pgmvox's flats step raises on its drawn part but one stands at the same course in the sketch; the one, at
(-11, 6), lies outside the band of radius 10. The band holds 80 further columns on that part the loft does not
reach, which stand at the nearest lofted column's height.

**A polyline states which of its sides are lofted, and the build derives the rungs.** `sides` holds a `left`
and a `right`, named as the line is drawn from its first point to its last, each with a `setback` and a `rise`
as `[least, most]`: how far out from the line's edge the ground reaches, in blocks, and how far it stands over
the line there, in courses. `SideLoft.Rungs` walks the edge and lays a rung, a line of two points, square to it at
stations 3 to 5 blocks apart, one point on the edge at the line's own height and one a drawn setback out and a
drawn rise up, drawn from the shape's `seed`. The rungs are lofted in runs of seven, each
run starting on the last rung of the one before.

**Neighbouring rungs neither crowd nor cross, and their far points climb gently.** A rung whose far point
lies within 3 blocks of the one before it, or whose edge point within 2.5, is left out, as is one whose far
point falls behind the last along the line. A far point stands at most 0.8 of a course higher or lower than
its neighbour for each block between them, and 1.6 on a side stating `dramatic`. Inside a bend the far point is
pulled in half a block at a time until the rung clears the one before it, and a rung shorter than 3 blocks is
not laid.

**The inside of a bend takes a rung of its own, which has the right of way.** `SideLoft.Bays` walks the edge
and compares how far apart two points 8 blocks out from it lie with how far apart the edge points under them
lie, 2 blocks either way along the line. Where that share falls under 0.7 the side is the inside of a bend, and
the place it is least is a station of its own; two such places within 6 blocks are the deeper one. The rung
laid there is kept whatever it crowds or falls behind: the rungs before it are taken out, last first, until it
stands clear of the one before, and no rung after it removes it. Only another bay's rung is never taken out.

**A side reaches the line's last point.** The rung at the end of the line has the right of way a bay's rung
has, so the rungs before it give way and the loft ends square on the line's end as it starts square on its
first point.

**A column the loft passes by beside the band stands with the loft.** A loft runs straight between two rungs
where the band's edge and the line of the far points curve. A column that touches the band and that no loft
reached takes the lowest course of the lofted columns touching it, and so, one after another, does a column
with the loft or the band on three of its four sides.

**A side meets ground that was laid before it at that ground's rim.** A rung that reaches a column an earlier
standing shape claimed, within 5 blocks past its setback, ends there at that column's height, and one such
rung alone is left out: laid ground is joined by a run of rungs or by none. A rung that reaches the end of
the land within 4 blocks past its setback is aimed 4 blocks beyond it. The lofts move only columns that hold
ground, never one a standing shape claimed nor the line's own band. A lofted column within 3 blocks of claimed
ground is graded toward that ground's rim, by its distance. A flat a road's side is to meet is therefore stated
before the road.

**Laid ground hugging the line is aimed across.** Where the claimed column lies within 3 blocks of the band's
edge — a flat or a place laid against the road — the rung walks on across it to the end of the land and, if
that lies within 15 blocks of the edge, is aimed 4 blocks beyond it at the side's rise. Land reaching further
leaves the station without a rung, as does a station square on an end of the line. The flat stands as it was
laid, and what the rung lofts is the ground past it.

**A side cuts ground that stands over it as it raises ground that stands under it.** A lofted column stands at
the loft's course whatever ordinary ground held it before, so a road stated through a hill has the hill cut
back to its sides, and never under the column's floor. Past a side's far points the hill stands as it was, a
sheer face where the side ends under it.

Example: [`side-lane`](../examples/sketch/side-lane.json).

**A side falls where its drawn rise is under nought.** A `rise` whose least is negative, as `[-3, 4]`, has some
stations draw a far point under the line and others one over it, so the side drops away from the road along
one stretch and climbs from it along the next, the far points still held to 0.8 of a course a block between
neighbours. A falling side cuts the ground it is stated over down to the loft, and never under a column's
floor.

Example: [`causeway`](../examples/sketch/causeway.json).

The lofted columns are part of the polyline's own stage, `shape:<id>`, and an image holds them copied from the
drawn half through `Fold.ImageCell`. Where the line is held from the modifiers, the columns its sides raised
or cut are held with it. A polyline stating `sides` stands as one stating `height_mode: level`
does unless it states another word. A line of `radius` 0 has no band and lofts from the ground under it. `sides`
on any other kind, or a `setback` or `rise` that is not `[least, most]`, is `SK22`.

**A cliff is a line with one lofted side that may carry a shelf.** The polyline is the cliff's foot, with
`radius` 0 where it lays no band of its own, and the side states the face: `setback` how far back the top lies,
`rise` how high it stands, both drawn afresh at every station, so the top line wanders in plan and in height
within the two ranges and the 1.6 a block a `dramatic` side allows. A side stating `shelf` gives half its
stations, drawn, a third point between the foot and the top, 0.3 to 0.7 of the way out and 0.3 to 0.7 of the
way up, so a section across the face has three points at most and no two stretches of it are alike. Where
ground laid before the cliff stands within reach, the face ends on that ground's rim instead of at a drawn top.

Example: [`cliff-face`](../examples/sketch/cliff-face.json).

pgmvox's `feat-roads` roads stated so on a bare floor, the sides' ranges taken from the board's band, raise 958
columns on the drawn part to a mean top course of 13.9, between 9 and 19. pgmvox's first pass raises 654 there,
with the board's flats standing, to a mean of 13.7, between 9 and 20. On the 504 columns both raise, 157 stand
at the same course and the mean difference is 1.0. The two draw from different rows, so no column is expected
to match.

**A polygon stating `points` is a mesh: it fills the ground of its outline that nothing laid.** `points` is an
unordered list of `[x, z, height]`, the height a thickness over the shape's `floor` as a frame's is. The polygon
lays its outline one course thick at its `floor`, and the mesh raises the columns of that outline that hold
ground no other shape laid: none an override add or a standing shape claimed, none a lofted side moved, none
the held ground holds, none standing over the mesh's own floor course. A column of an enclosing shape's outline
is the mesh's all the same: the shape stands as its floor only until the enclosure is laid, and the land over its
roof is the mesh's (*An underground section*). It raises only, and every other column stays as it stood.

**The build adds derived points to the stated ones.** One stands on every 3 by 3 square of the rim of the ground
that stays, at that ground's top course or the course a held cell is held at, and one on every 3 by 3 square of the mesh's own columns beside no
ground, the board's edge, at the course they stand at. A derived point standing on a stated one is left out
and every other is kept (`ShapeMesh.OverrideReach`), so a stated point beside a road's side or the rim of a hall's
roof lifts the surface between it and that ground, and the rim still holds the surface to the ground's own course.
A stated point past the mesh's outline states its edge: once one is stated, no point is derived on the columns
beside no ground, and the edge stands where the points stated past it put it rather than at the course it held.
A stated point over ground that stays is not read. A crest is a polyline standing `level` with a height at each
of its points: it is laid before the mesh, as every `level` shape is, and the mesh reads its rim.

**The held ground is laid in the first steps, before any standing shape, mesh or modifier.** `rooms` lays every
cell a held room stands on at the room's stated top, on the top layer of ground under it, and each enclosure's
`shape:<id> treads` and `shape:<id> plates` lay the treads, the cheek walls and the flat entry plates past its
surround at the top course they stand at, on every image (`SketchRasterizer.FirstSteps`). No standing shape settles
on a held cell, no mesh raises one, and the modifier stack and the fixes move none, so the mesh meets a flat entry
plate at the plate's own height and the flight's sides at the treads'.

**A held cell is a place or a structure** (`GroundHold`). A place is ground a player is headed for: a held room and
an enclosure's flat entry plate. A structure is ground held and kept that nobody is headed for: the enclosure's
treads past the surround and its cheek walls.

**The surface is the Delaunay triangles over the points, eased toward a blur of itself.** `ShapeMesh.Courses`
hands the points over as one mesh (`Shape.Mesh`), which joins them into triangles, answers each column at its centre
and takes the nearest point's height past the triangles. Ground that stays is read at its own course, and the whole
is blurred with a Gaussian of 1 block. A column takes the blur by a share that is nought within 1 block of
ground that stays and grows to 0.6 at 5 blocks from it, so the mesh meets laid ground at its rim and the
triangles' edges do not show in the open.

**Points on one circle are joined by one rule.** Any diagonal of a square lattice makes Delaunay triangles, so
`Delaunay` takes the diagonal whose ends are nearest in height, then the higher one, then the shorter one. The surface
is the same wherever the lattice starts, in any order of the points, and on every side of a symmetric map.

**A mesh is laid after the ground it meets, whatever its place in the document.** Every other standing shape of the layer
settles first, except one measured from the mesh (below), so the mesh reads a road's sides and a flat that are stated after it, and its stage,
`shape:<id>`, follows theirs. It closes the sheer outer wall a lofted side leaves where it ends over the floor:
on a board of a road with two sides and the land round it, no column of the mesh stands more than 2 courses
from a neighbour where 100 and more did before it.

**Two meshes side by side meet.** A mesh reads no flat floor of a mesh that comes after it as ground, its own images
included, so the two join without a groove.

**A `raise`, `sink` or `drape` shape that lies over a mesh is laid after it.** It measures from the ground the mesh
made, and the mesh runs on under it and does not ease down to it. The same holds where it lies over an image of the
mesh. A `level` shape states its own height, so the mesh meets it.

**The mesh is computed on the drawn half, and an image holds its columns.** Each image of a mirroring group
takes the drawn columns copied through `Fold.ImageCell`, and where the drawn columns and an image's lie
over each other the taller stands. The points are joined by their own images before they are triangulated and
no derived point stands where the outline meets its own image, so the surface runs on across the board's centre
line.

**The modifier stack moves a mesh, and its change fades in from held ground.** A mesh is ground like any drawn
landmass, held only where it states `relief_scope: hold`. A pit is a `crater` modifier drawn over it, and
standing water is a `basin` fluid in that hollow; neither has a second form. A column of a mesh's outline takes a share of each
modifier's change by its distance from the nearest held column: none within 3 blocks, all of it from 10, and
in between the share its distance gives (`SketchTerraform.FadeIn`). So noise stated over the whole board leaves
a road, its lofted sides and a flat as they were laid, leaves the mesh where it meets them, and roughens it in
the open. Ground that is not a mesh's meets held ground at a hard edge.

`points` on a rectangle, an ellipse or a polyline, beside `frames`, `sides`, `height_mode` or `anchor_heights`,
or holding a point that is not three numbers, is `SK22`.

Example: [`mesh-with-points`](../examples/sketch/mesh-with-points.json).

A board of a road, the land round it as a mesh, a pit in the open and noise over all of it:

Example: [`road-pit-and-noise`](../examples/sketch/road-pit-and-noise.json).

**That is what makes a tilted quad a stair.** The surface is sampled at each cell's **centre** and the
thickness is `Math.Round` of what it reads, ties away from zero — so a quad rising one course a cell builds a
stair of single courses, and a shallower one climbs a course at a time too. `anchor_heights [8, 20]` over
twelve cells builds `8 9 10 11 12 13 14 15 16 17 18 18`; a 9-wide shape stated 1 on one side and 9 on the
other builds nine treads of one. A flight is one shape at any gradient.

**Ties away from zero rather than to even, and gradient 1 is why.** A quad rising exactly one course a cell
reads every cell centre on a half — the default round-half-to-even would send those alternately down and up
and build `7 9 9 11 11 13`, a flight with a two-block rise in every other tread that no player walks. It is
the only whole ramp that ties on every cell, measured over every rise from 3 to 16 cells of run, and it is
the one an author states to mean forty-five degrees.

**What a voxel column cannot do is a step smaller than one block.** The gradient decides how often a
one-block step falls, never how big it is: a 1:2 ramp is the same sequence of one-block steps as a 1:1 stair
with a flat cell between each pair. `slopes` reads a one-block rise as `. walk` and a two-block rise as
`: climb 1 block`, so the whole design space of a climb is where its steps fall.

**And a flight has to arrive somewhere.** Nothing in the document says a shape is a flight, so nothing used to
say where one ends: a quad that tops out level with the ground beside it for a single cell and then falls
twenty-four is walkable at every tread and is not a way up anything. The report `flight arrives` (`GET
/api/map/{slug}/criteria`) reads it on the built map: where a shape climbs two blocks or more, a step off its lowest and
off its highest places onto other ground is one block at most. Give the end a landing: a few cells of ground at the last
tread's own height, **in front of** the flight rather than beside it.

**A flight can be stated three ways.** An object of stair blocks placed on the finished ground, shapes on a layer of
their own, or a ramp with a paint rule that lays a stair block in the air cell before every step. A flight of stair
blocks climbs one course for each column without a jump, and a flight of whole blocks asks a jump at every step.

Examples: [`stair-object`](../examples/look/stair-object.json), [`stair-layer`](../examples/look/stair-layer.json) and
[`stair-rule`](../examples/look/stair-rule.json).

**A stair walled in by the land is named too.** `stair cut into the land` (same read) complains where natural ground
stands 4 blocks or more over both sides of a climbing shape, on more than 0.15 of its sides, and the floor does not
wear that ground. A stair along a cliff has one side walled and passes.

**The fix depends on where the way leads, and the author chooses it.** The straight cut shows the layers of the ground.
A way that leads underground gets a retaining wall in its own material, which makes the transition clear. A way to a
lower part of the map gets the land eased down with a `road` modifier, and a `canyon` modifier suits a place where a
gully fits. Layers that show at the edge or the front of the map, where it meets the void, are normal.

Four further fields decide how a shape meets the ground under it and the modifiers over it. `height_mode` —
`level`, `raise`, `sink` or `drape` — makes a shape stand at its own statement over the ground rather than be
part of it: a mesa cut flat at an absolute height, a
plinth held a fixed amount above the middle of the ground it sits on, a quarry the same downward, and a field
wall or a hedge held that amount above the ground at every cell, so it climbs the hillside it is laid over.
The Draw inspector names `height` by what it is under the mode: **Top** for `level`, edited as the
absolute y of the flat top (`floor + height`); **Height above ground** for `raise`, measured from the median
height of the ground under the shape; **Depth below ground** for `sink`; **Height above ground**, measured at every
cell, for `drape`; and **Height above floor** for ordinary ground, with a readout under it stating the top's y. `skirt` is how far in
from its own outline an erected shape eases back into the ground it meets, in blocks; zero is a sheer face,
which is right for a built thing and wrong for a hillside. `relief_scope` is `hold`, `ride`, `follow` or absent and
says how the shape meets the modifier stack (see *Groups and layers*): `hold` keeps its columns out of every
modifier, `ride` keeps its form and moves it with the ground, and `follow` lets the modifiers reshape it. Absent
is `follow` for ground and `hold` for a solid. Play rooms always hold. The canvas
bridge writes only the words `ReliefScopes` and `HeightModes` name, validated against one JS list
(`shared/relief-words.js`) that a test holds equal to the C# sets. And a polyline carries its `ends` and its `rough` edge, since it is
stored as the open centreline it was drawn as and the band around it is derived.

**A polyline is the layout's other curve, and it is the one that does not have to be authored.** The drawn
points are run through a centripetal Catmull-Rom spline at eight samples a segment *before* the band is offset
to either side, so four clicked points become a twenty-five-point smooth centreline and the band around it
reads as a flowing wall rather than a chain of chords. Nothing has to be stated for that: it is what the
rasterizer does with every polyline. `ends` decides how the band stops at its first and last point: `square`, the
default, cuts it there, `round` closes each end with a half circle of the half width, and `tapered` narrows the
band toward both ends. `rough` lets both edges wander: `cell` is the width of the widest
bump in blocks, `share` how far the edge moves (0 to 0.5), and `seed` draws other bumps. At a share of 0.5 the edge
reaches from two thirds to twice the half width, at 0.3 from three quarters to one and a half times it. Where `share` times
the half width is more than 0.3 of `cell`, blocks come loose from the edge, and `SK40` names the cell it needs. It is read at the block, so the points a line is drawn through do not change its edge. `opus5-millrace`'s canal
walls are the worked example: `wall-s` is four points with `radius 1`, and it draws as a curve.

**A band that laps itself loses the lap, and `SK25` says so.** The two offset edges are one ring and a ring is
filled even-odd, so a centreline that winds back beside itself — a spiral, a hairpin tighter than the band is
wide — cancels wherever the two windings cross, and the overlap comes back as void rather than as ground.
What a coil is instead is one polyline per part-turn: two shapes contesting a column is the ordinary case, the
taller add wins it, and the coil is continuous. `pgm-studio-mapgen`'s `geometry.spiral_arcs` is the worked
example, and `maps/geometry-showcase` carries the spiral ramp it builds.

The other curve is `controls` on a polygon's ring — per-vertex Bézier handles, absolute coordinates,
which is what a bend fits and what the *Reshaping ground a compile drew* section below writes. The two are
not alternatives: a ring is a closed outline of ground and takes handles, a polyline is an open line and takes
a spline it did not ask for.

**A `polyline` shape is ground, and a `polyline` outline of a paint rule is colour.** The shape adds columns, from `floor`
to `floor + height`, which a player stands on. The rule paints blocks that stand already and adds none. Both curve their
line through `Centreline`. Both state their `ends` and `rough`. A rule's masks thin
or break the band.

A shape tagged with a `role` is not terrain at all. It is something the plan placed, projected in so it stays
visible instead of dissolving into the fused group, and loaded as a locked render-only overlay: never
hit-tested, never edited, laying no ground of its own, and merged back into the saved document unchanged.

**It places no terrain and it does scope paint**, which are not the same claim. The rasterizer takes no ground
from a role shape — the island under it already holds that — but it does read one as a **paint scope** over the
cells it covers, the way it reads a shape stating a `height_mode`: a candidate at whatever height it carries,
never the surface another shape is measured against. That is how a room's own ground is stated, and without it
there is no shape to state it on; a role shape naming no theme says nothing and the board's own ground stands.
The plinth the build levels under a room's footprint is finished by whatever theme resolves there.

**A room is drawn from the intent, and the layout stores only what it says about the ground under it.** Every
spawn and wool whose `protection` is one ring is drawn into the first layer, as the rectangle round it, when it is read
(`ProjectedLayout.Of`) — by `GET /sketch`, by every partial write, by the world build — and no stored layout
holds one. What the layout states about a room lives in its **`rooms`** record, keyed by the id the room is
drawn under: `floor`, `height`, `anchor_heights`, `relief_scope`, `height_authored`, `doors`, `theme` and
`material`, each meaning what it means on a shape. A body `PUT` back with its rooms drawn is stored folded
(`ProjectedLayout.Stored`): the rectangles go, and what each room shape stated about its ground lands in its record.
A room with no record stands on the ground the modifiers leave under it (*How a room meets the stack*, below).

**A composed board states a record for every orbit image of a room.** Each image's record holds the plan's
surface and its doors turned onto the image, so each image holds where its authored room holds.

**A room is drawn as its region and its house's wings.** `spawn` and `woolRoom` are the *region* — the
ground the room stands on and the protection around it — drawn under the piece's id, with the `color` their
labelled box is filled with, and the height the room's ground is held at. `building` is one *wing* of the
house raised inside it, drawn in the **building ink** — the same one a
house dressed onto the ground takes, because a room's building is that kind of house — as an outline over the
box rather than a second filled one. It carries no height of its own: the region is what the room's ground is
stated on and what an author corrects a height on. The room's wing takes the region's id plus `-building`,
and every wing after it `-building-2`, `-building-3` on. **A room stating no house is drawn with the one it is
raised as** — the default, the region inset a block and further on a spawn's door sides, a walled room's
(`RoomHouse.Default`) — so a composed or newly placed room shows its building, and a drag or a resize of it
states the house where it was let go. A region stated as several rectangles is not drawn at all.

**Its footprint stays inside the fused polygon, and has to.** A room places no terrain of its own, so the
ground it stands on is the group's. Selecting the polygon in front of a room therefore selects one that
reaches under the room as well — which is the shape of the thing, not a fault in it.

**How a room meets the stack.** A room stating no height rides it: its region and its house's wings move as
one by the median change the modifiers made to the ground under them, so it stands level on the hill, the
apron or the hollow it was placed in, and a Level traced round it makes the yard it opens onto. A room stating a
height — the plan's, where it was compiled from one, or the one an author corrects in Layout's *Surface* — stands
at that height whatever the ground under it does, and the ground around it meets it. Every image of the room stands
at that height too, unless the room on the image states its own. A room stating `relief_scope: hold` keeps the ground it
was drawn on (`SketchRasterizer.RoomRelations`).

**A held room's footprint is closed to the standing shapes.** The cells a room stating a height or
`relief_scope: hold` stands on, its wings' with it, and each image of one under the board's axes, are left as
the ordinary shapes laid them: no shape standing by a height word or by `frames` settles on one, no lofted side
moves one and grades toward it as toward claimed ground, and no mesh raises one, reading it as ground that
stays. A room that rides is not closed. The cells are `SketchRasterizer.ClosedToStanding`'s.

### An underground section: a polygon that encloses

**A polygon stating `operation: enclose` is the floor of an underground section, and the build derives the rest.**
The shape states the floor's outline and its height as any polygon does, `floor` and `height` or a height at
each vertex, so the lane is solid from its floor to its top. Beside them it states the `clearance` of the roof,
the `cover` over it and its `entries`, and the few things the floor cannot decide: void it adds, void it holds
back, openings toward the outside and the cores of the pillars between them. The air over the floor, the void
beside it, the surround and the roof are not drawn: `EnclosureReader` derives them outward from the floor.

**Polygons whose floors touch are one enclosure.** Shapes of one layer that share a cell or an edge of one form
a single section, so a lane that changes height, a landing and a crossing are each a polygon at its own height.
The enclosure takes the id of the first of them in document order and the largest `cover` any of them states.

**A subtract cuts the floor as it cuts the ground.** The floor is what the layer's algebra leaves of the shape, so
a `subtract` on the same layer over part of it — the hole of a ring, drawn as a polygon with a subtract inside it
— is outside the outline, and the surround stands in it from every side as it stands outside: the void 3 in from
the floor, the fill 2 past that and the bedrock 1, so a hole 12 across holds a bedrock core down its middle. An
`added_void` over the hole makes it a void hole instead, air from the bottom of the world to the roof's underside.
An entry whose face a hole cuts opens on no floor and is not laid.

**The surround is a band stack measured out from the floor's outline.** The distance is the square one, so a
band turns once where the floor turns once. The void is 3 wide: air from the bottom of the world to the roof.
The fill is 2 wide round floor and every void, and the bedrock ring 1 wide round the fill; both stand from the
bottom to the roof, so they follow a void the shape adds and the sides of an opening. Every
size of an enclosure stands in `EnclosureLimits`, by its role: the origin floor or an entry.
The export writes the ring, the cores and the roof's slab
as bedrock under the paint. The criterion `enclosure in bedrock` (`ST13`) reads the ring, the slab and the fill off the built world. The criterion `bedrock hidden` asks
that none of its bedrock is seen, and `enclosure void open` (`LN7`) that no column of its void holds a block under
the roof.

**One flat roof covers the floor, the void and the surround.** The roof's slab lies at the highest top of the
floor under it plus the largest `clearance` of 13 or more any shape states, 13 where none does. Over the slab lies the
`cover`, 2 deep unless a shape states 1. Ground that stood higher than the cover before the enclosure was laid
stays, so a hill over a section is the land's own: a mesh lies over the floor's outline as over open ground, and
the roof is laid under what it raised.

**A modifier shapes the floor of a hall by a mask.** `masks` on the modifier holds
`{"kind":"blocks","of":"<hall shape>","parts":["floor"]}`; it then moves that floor and no other ground. The 3 blocks
inside each mouth and round a wool room keep their stated height, so nothing outside moves. The roof stays over the stated floor, so a raised
lane loses headroom, and less than 3 blocks is `SK41`. A dip keeps one block of floor. A roof is no target.

**The same list leaves ground out.** `of` a shape keeps the modifier to its columns and those of its images, and
with `not` to every other column. A modifier without masks moves the ground on top, over a hall's roof too.

**A shape stating a `clearance` under 13 stands under a lower roof of its own.** Its slab lies at the highest
top of its own floor plus its `clearance`, never under 3 and never over the
enclosure's roof. The column over it is solid from that slab up to the cover over it, or to the ground that stood
higher, so where the room meets the hall the roof steps down: the hall's air stands to its own roof, and over the
room's edge a face of ground closes the step from the lower slab to the higher. The surround round the room stands
to the enclosure's roof as it does round the hall, and an entry on the room's outline hangs its lip from the
room's roof. A wool room at the end of a lane is the case: its floor at the lane's height, its own air 6 high.

Example: [`sealed-wool-room`](../examples/sketch/sealed-wool-room.json).

**A wool room on a hall's floor is a part of the hall without being drawn as one.** A wool whose `layer` names
an enclosure's own layer (`enclosure <id>`) and whose region meets that enclosure's floor makes the region floor
of it, level with the highest floor it meets, under a lower roof whose slab lies on the room's shell: its
clearance is the shell's top course over the frame it is stamped on (`RoomFraming.ShellClearance`, 8 for the
shipped wool shell, and the hall's own roof for a room on open ground). No void lies
within 3 of the region, so the fill and the bedrock stand flush behind and beside the room, and an `added_void`
on the enclosure's shapes brings the void back where it covers. The room is drawn in from the intent
(`ProjectedLayout.Of` states the clearance on the room's shape) and never stored as a shape; a room is drawn
into the first layer, so only a hall on the first layer takes one in.

Drawn beside a lane whose top is also 11 under a roof at y 24, that room's slab lies at y 17, its air from y 11
to 16, and from y 17 the column stands solid up to the land over it.

**An entry is a way through the surround on one edge of the outline.** `entries` lists them, each with the
`edge` it opens on and its `width`. Edge `n` runs from vertex `n` to the vertex after it and has to run along x
or along z; the entry is centred on it. No void lies past the line of an edge that carries an entry unless the
shape adds it, so there the fill and the bedrock stand against the floor and end 3 past the entry's face. The passage runs through
those 3 at the entry's width, its floor at the height of the floor it leaves, and the fill and the bedrock
line its two sides as they line the floor. A lip hangs from the roof over the passage, 3 high, or 2 where the
entry states `lip`.

Example: [`enclosed-lane-with-entry`](../examples/sketch/enclosed-lane-with-entry.json).

That lane is 9 wide with its top at 8. Its roof's slab lies at y 21, the cover at y 22 and 23, and the lip over
the entry reaches down to y 18. The void runs 3 wide along its two long sides and its far end; the surround ends
at z 17, 3 past the face at z 20.

**An entry that states `rise` has a flight.** `rise` is how many blocks the flight bridges going out of the
enclosure: over 0 where it climbs, under 0 where it descends, never more than 7 either way.
The flight is straight and as wide as the entry. Its first cell past the face lies level
with the floor, each tread after it is 2 long and one block from the last, and the first cell of the last tread
is the flight's outer end, so a flight bridging `n` is `2n` long. Under the roof the treads are the passage's
floor, under the lip; past the surround each is a column of the layer the shape is drawn on, open to the sky.
In the example the cell at z 19 has its top at 8, z 18 and 17 at 9, z 16 and 15 at 10, z 14 and 13 at 11, and
z 12 at 12.

**The flat entry plate lies past the flight's outer end.** It is the flight's width and at the last tread's height,
and it is where the teams arrive and fight, so it is at least 10 long whatever the entry's width.
An entry stating `place` has one that long, for ground that wants more room past
the flight; a `place` under 10, or one on an entry stating no `rise`, leaves the shape unread. The build levels
the land that lies there to it and lays none where there is none: in the example z 11 to 2 at a top of 12.

**`SK33` names a shape the flat entry plate cuts.** The place is levelled down as well as up, so ground a drawn shape
laid there above the last tread is taken away. The complaint names the entry's shape and edge, the shape that
lost ground, the most blocks one column lost and where, and how many of the shape's columns are cut: "the flat
place of shape 'lane' at its edge 0 removes 8 blocks at (72, 44) from shape 'wall', and cuts 20 columns of it".
A mesh's land is the ground a place is levelled into and is never named. The answer is to move the shape clear
of the place, or to change the entry's `rise` until the last tread stands at the shape's top.

**A cheek wall stands either side of a flight that climbs out.** Each is 3 wide
beside the treads past the surround, where land lies, and holds back the ground the flight is cut into. The
entry's `cheeks` states its form:

- **`angled`**, the form where none is stated, falls a block a row, at forty-five degrees, so it reads as built
  and takes a texture in courses. It starts from the top of the roof's cover in the row beside the surround, or
  from the line up from the last tread a block a row, whichever stands higher, and falls until it is level with
  the last tread. Where the cover stands higher, that is past the flight's outer end, and the wall runs on beside
  the flat entry plate. In the example the cheeks stand on x -5 to -3 and x 3 to 5, with their highest blocks at y 23
  at z 16 and one lower each row to y 11 at z 4: beside the treads to z 12, then beside the place.
- **`level`** stands level with the top of the roof's cover the flight's whole length and ends flush with its
  outer end: y 23 from z 16 to z 12 in the example. `cheek_height` sets it that many blocks over the last tread
  instead, for a lower wall.
- **`none`** lays no wall, so the ground the flight is cut into is its side.

A flight that descends, and one of `rise` 1, has none, and stating `cheeks` on such an entry, a form not one of
the three, or a `cheek_height` without `level` or under 1, leaves the shape unread.

**The report `entry plate level` asks the ground beside every flat entry plate.** The plate is where the teams arrive, so
ground beside it is walked onto. It names the largest step off each plate on the built map, past one block, and a plate
with no ground under it, where the flight comes out over the void. A mesh meets the plate at its height, so the step
comes from a drawn shape or a mesh too steep to ease into the plate.

**Four lists state what the floor cannot.** Each is a list of outlines, every outline a ring of `[x, z]` points
as a polygon's `vertices` are, covering the blocks whose centres lie inside it. They are read in this order:

| Field | Each outline is | What the build lays |
|---|---|---|
| `no_void` | void held back | no void of the 3 round the floor, so the fill and the bedrock stand against the floor there |
| `added_void` | void added | void from the bottom to the roof's underside, whether or not it lies within 3 of the floor; held-back void and the line past an entry give way to it |
| `openings` | a way through the surround toward the outside | void as the added void is, under the roof; its sides are lined as the floor is, and no fill or bedrock lies farther from the rest of the hall than the opening reaches, so it is open at its outer end |
| `cores` | the core of a pillar between two openings | bedrock from the bottom to the roof, where no floor, void or passage lies |

No outline turns floor into void: a floor cell stays floor whatever covers it. A shape of the enclosure states
its own lists and the enclosure reads all of them.

**Void added past an entry's surround is open to the sky.** In the passage's three rows the void either side
of the passage is under the roof, and the lip hangs over it as over the passage, from wall to wall. Past those
rows it lies under no roof: air from the bottom of the world up, with no fill or bedrock round it, and the
surround ends 3 past the entry's face along the whole width the lip spans and 3 beyond it. A cheek wall beside
a flight stands on the far side of such a void, not on it.

Example: [`enclosed-lane-over-void`](../examples/sketch/enclosed-lane-over-void.json).

That lane adds void beside its passage and past it, x 3 to 7 from z 6 to 19: the rows z 17 to 19 are roofed and
under the lip, which runs from x -2 to 7; z 6 to 16 are open to the sky, and the east cheek wall stands on x 8
to 10 beside them and on x 5 to 7 past the void, at z 5 and 4. No void lies on x 5 to 7 from z 30 to 34, where the fill and the bedrock stand instead. Two openings run
west from the void at x -7 to the outline's edge at x -13, lined on their sides, and the bedrock core at x -13
to -10, z 34 closes the pillar between them.

**The enclosure is laid in up to eight parts, and each is a stage.** `treads` and `plates` are among the first
steps, laid before any standing shape; the other six are laid after the modifiers and the fixes. Until then an enclosing
shape is the `add` its outline and height make, in the drawn shapes' set algebra and under the modifier stack
like any ground. `floor` cuts the hall's air over the floor up to the roof's slab; `void` empties the void's
columns under it, and the whole column where the void is open to the sky; `surround` stands the fill, the
bedrock ring and the cores; `roof` lays the slab with its cover, the
passages and the lips; `flights` lays every entry's treads and flat entry plate, where an entry states `rise`; `cheeks`
lays the cheek walls, where a flight has them. The stages are named `shape:<id> <part>`; the last six follow the fixes in the ground's history.

**A column under the roof holds two runs.** The ground over the roof's slab stays a run of the layer the shape
is drawn on. The floor, the fill and the bedrock ring are runs of the enclosure's parts layer,
`enclosure <id>`, under it; a void column has none. A play piece that stands in the hall names that layer.

**The treads, the cheek walls and the face over a lower roof are the enclosure's too.** A tread past the
surround and a cheek wall of every form are runs of `enclosure <id>` from the ground's bottom to their top. A
column under a lower roof holds a third run, of `enclosure <id> lower roofs`, from its slab to the hall's roof,
which is the face the hall sees; it is a layer of its own so the floor under it stays the parts layer's surface.
The flat entry plate stays the drawn layer's ground.

**The first of an enclosure's shapes that states its paint paints the parts layer.** Its `theme` or `material`
reaches every cell of the enclosure's layers (`Enclosure.PieceCells`): the floor, the fill, the bedrock ring, the
passages, the treads, the cheek walls and the faces over a lower roof, on every image, and with none stated the
map default does. The hall's lining is that theme's rule for air beside, `wall` in most: the innermost ring of
the fill takes it from the bottom to the roof's underside, and a team band in it is a `banded` wall on the
`height` axis. The ground over the roof, the lips with it, is the
drawn layer's and is painted as that layer is, whatever height the enclosing shape states, and it is ground to the
build's record, so a paint rule of the ground lays snow on it. A tread or a cheek wall open to the sky takes snow
from a rule that names the enclosure.

**A build area over an enclosure's void is outlined as one over the open void.** The void is air from the bottom to
the roof, so a side of the build area facing it carries the redstone line, and the floor, the fill and the ground
beside the hall dock it as land does.

**An image holds the drawn enclosure's own cells.** The parts are derived once, from the shapes as drawn, and
each image of a mirroring group or of a layer without groups is every cell of them carried through
`Fold.ImageCell`.

**What cannot be read is `SK22`, and the shape is laid as an `add`.** An enclosing shape is a polygon
with straight edges, without `override`, `role`, `height_mode`, `frames`, `sides` or `points`. Each number and word
it states is held to `EnclosureLimits` and the word lists, and a fault names its field and what the field takes: a
`clearance` under 3, a `cover` that is not 1 or 2, a `lip` that is not 2 or 3, a `rise` of 0 or of more than 7
either way. These cannot be read either: an entry on an edge the outline does not have or on one along neither axis,
a `width` longer than its edge, and an outline of `added_void`, `no_void`, `openings` or `cores` with fewer than 3
points, a point that is not `[x, z]` or no block inside it.

### Solids: shapes that stand in the block grid

A shape's `type` is also one of three solid words: `box`, `cylinder` and `sphere`. Ground
stays in columns, and a solid is read the same way: its body is cut into the runs of blocks a vertical line meets,
and each run is a `ColumnSegment` of the layer the shape is on. So a solid joins the ground, the paint, the
modifier stack's relations, the walk and the symmetry through the machinery every shape uses, and there is no
second world to keep in step. A body is in a column when the **centre of a block** is in the body, and a centre
exactly on its surface counts as inside, so a body and its mirror image cover the same blocks.

**A solid reads the footprint of the kind it is drawn as, and its height from `floor` and `height`.** A
`box` reads a rectangle (`min_x`, `min_z`, `max_x`, `max_z`); a `cylinder` and a `sphere` a circle (`center_x`,
`center_z`, `radius`). The canvas draws, groups, moves and hit-tests a solid as that footprint (`ShapeKinds.Footprint`,
`footprintOf` in `geometry/shape.js`), which is why a rectangle drawn with the rectangle tool becomes a box by
changing a word.

| `type` | Reads | Size | Body |
|---|---|---|---|
| `box` | the rectangle | `height` tall | a cuboid the footprint wide and deep |
| `cylinder` | the circle | `height` tall | an upright cylinder of the radius |
| `sphere` | the circle | the radius, all three ways | a sphere standing on its `floor` |

**Three numbers place a body.** `turn` swings it about the vertical through its middle, in degrees, clockwise as the
canvas draws it: its width axis points `(cos turn, sin turn)` on the plan, so a turn of 90 swaps a box's width and
depth. `tilt` then tips it about its own width axis so the `+depth` end rises: a box of tilt 45 is a ramp that gains a
block a column along its depth. `sunk` sets the body down: its lowest point
stands at `floor − sunk`, so `floor` is the surface a body is bedded in and `sunk` how much of it is under that
surface. Nothing is built under the layer's own base, so a body sunk past `base_y` is cut off there.

**A body makes one run in a column.** A box, cylinder and sphere are convex at any turn and tilt, so a column meets
each in one span `[floor, top)` with a floor and a top of its own: a sphere is its diameter at the middle and thins to
its rim, and a tilted box rises along its tilt.

**A solid is the one shape a layer holds in more than one span of a column.** An ordinary layer keeps a single span
per column, and the taller shape wins it (`SK9`). A solid keeps every run it makes: where a run overlaps or touches
the span already there the two are one mass, so a sphere bedded in a hill leaves no hollow under itself; where it stands apart, both stay — the higher is the column's span
and the other is laid as a further `ColumnSegment` of the same layer in the same column
(`SketchRasterizer.LayerGround.Beneath`). Everything downstream already reads several segments in a column, because a
gallery under a deck is that. A subtract over the column takes the whole column with it, spans under the top one
included. A solid on a layer of its own has no set algebra with the ground at all, and standing in the ground
beneath it is two layers driven into each other (`SK10`) unless they share a single course.

**A solid holds against the modifiers unless it says otherwise.** Its columns are out of every modifier, so a hill
raised beside it leaves it whole and the ground round it is shaped up to its edge. `relief_scope: "follow"` lets
the stack reshape it as it reshapes any ground, and `ride` moves it by the median change under it. A ground shape
follows when it states nothing and a solid holds, which is why `follow` is a word. A solid states no `height_mode`: its
height is its body.

**Symmetry fans a solid by its images, not by a copy.** A group that mirrors carries each solid through each axis of
the orbit: the middle goes where the axis takes it, and `turn` is read off where the axis takes the body's depth
direction, so an image of a tilted box tilts the same way. A layer that states no groups mirrors its built columns, runs under the top one included. Either way the
images are the exact mirror of the original, block for block.

A board of every solid:

Example: [`every-solid`](../examples/sketch/every-solid.json).

Read against the fields above: the monolith is a box turned 20° and bedded two blocks into the plate, so it stands
from 8 to 22 in columns it shares with the ground; the fallen obelisk is a box tipped 8° and half-sunk; the dome is a
sphere bedded two blocks, the ramp a slab tilted 30° so it climbs along its depth, and the drum states `follow`, so
the modifiers reshape it where the rest hold. Every image the symmetry draws is the exact mirror of what is stated.

**The gate knows them.** An unknown word is `SK3`; a body with no volume (a radius of nothing, a footprint with no
area, a `height` of nothing) draws nothing (`SK4`, `SK31`); and a
solid's own top, not its `height`, is what `SK5` holds against the world's height. The 3-D preview and the
column reads see a solid as the segments it makes, so they show it as they show any ground.

### The symmetry of the map

**A map states its symmetry once, in its intent.** `PUT /api/map/{slug}/intent/symmetry` takes `mode`, `centerX` and
`centerZ`, and the ground, the pieces and every play piece are copied by it. `GET /api/map/{slug}/sketch` answers the
layout with a `symmetry` drawn in from the intent, and a layout sent with one is stored without it.
`PUT /api/map/{slug}/intent` replaces the whole intent, so one sent without a `symmetry` leaves the map without one.

**The centre stands on a block corner or in the middle of a block.** `centerX` and `centerZ` on whole numbers are a
centre of 2×2 blocks, on halves in both a centre of one block. On a whole number along one axis and a half along the
other it is a centre of 1×2 blocks. A half turn and the two straight mirrors carry blocks onto blocks about all three.

**A quarter turn and a diagonal mirror refuse a centre of 1×2 blocks** (`SK39`). Both swap the axes, so every copy would
stand half a block off the grid. `Fold.KeepsBlocks` asks the images of one block corner, and the sketch is not built
where one of them is off the grid.

### Groups and layers

A **group** drawn in the tool is computed, not authored. Every time the shapes change, the tool unions them
and reports the connected pieces that result, so two rectangles pushed together become one group and pulling
them apart splits it again. What an author owns is the group's `name` and its `mirrors` flag — whether the
group is copied onto its symmetry orbit — and those survive a recompute by matching the group back to its
previous self. A single-member group shows the shape inspector rather than the group one, so a lone rectangle
needs no drilling.

**A group the board was loaded with is kept as stated until an edit touches it** (`settleGroups` in
`boolean.js`). The build reads a group's `shapeIds` for its fan and its keep-clear, and an API
caller may state a group the geometry would not have made — one group over pieces that do not touch, or a
post held unfanned in a group of its own over the wall it stands on. So a loaded group keeps its id, name,
`mirrors` and `shapeIds` while none of its shapes changes outline or is deleted and no new or reshaped shape
overlaps one of them; a theme, a height or a name set on a shape is not an outline change. A touched group,
and any shape no group lists, is grouped from the geometry as a drawn one is, and takes its identity from
the loaded group it overlaps most. A group of several pieces is drawn as one outline per piece.

The group matters beyond naming: **it is the unit the symmetry fan and the keep-clear fan are read off**, because
the build copies a mirroring group's `shapeIds` onto their images. It is not the unit a terraform is stated over.
The modifier stack runs over the whole board's ground, each modifier inside its own mask, so two parts of one
landmass are reshaped separately by two masks.

**A shape can stand out of the modifiers, and this is where the fusion stops being a cage.** `relief_scope` on a
shape says how it meets the stack (*Terraform*). `hold` keeps the shape's columns out of every
modifier: it keeps its own column — its stated floor, its thickness and any per-vertex tilt — and the ground
around it is reshaped up to its edge. `ride` keeps the shape one thing standing proud: each of its columns
moves by the median change the stack made to the ground under the shape, as a `raise` does, so a building on a
hill the stack raises rises with it and is not itself reshaped. Absent lets the modifiers reshape the shape like
any other ground. A play room rides unless it states a height or `hold` (*How a room meets the stack*).

That is what makes a mixed board possible. A flat rectangle with a raised step attached to it is one group;
marking the step `hold` leaves it standing at exactly the height it was drawn at while a Mound beside it reshapes
the ground around it.

A shape declaring a `height_mode` meets the modifiers without a scope. A `level` shape holds: its flat top is an
absolute height and no modifier moves it. A `raise`, `sink` or `drape` shape rides: the stack moves it with the
change it made to the ground under it, a `drape` cell by cell, so a wall climbs the hill raised under it, and a
`raise` or `sink` by the median change under it, so a plinth stays one flat thing standing proud. A shape stating
`relief_scope: ride` moves by that median whatever its height mode.

### Layers, and what a stack of them is

**A layout is composed of layers, and the ground is one of them.** The document holds `layers[]` and nothing
beside it, so a flat board is a stack of one — the layer a compiled plan emits, id `ground`, at `base_y` 0.
Every reader takes the stack through one entry point, `SketchLayout.Stack`, which also names a layer that
named nothing by its position (`layer0`); the gate, the rasterizer and the theme scope therefore cannot
disagree about which shapes a document holds, nor about what to call the layer holding them.

**A layer is a slab, and that is the whole of what makes stacking work.** One layer holds exactly one span per
column — a `(Top, Floor)` pair — and where two adds contest a cell the taller replaces the shorter *outright,
floor included*; **at one height the deeper column wins**, so a deck drawn over the ground it crosses leaves
that ground reaching whatever it reached before. So two shapes drawn over one another on a single layer do not
stack: the lower one is simply not in the world, and the gate says so by name (`SK9`, below). A stack is a
stack **of layers**, and `base_y` is what puts one span above another.

Reading the floor on a tie is what makes the merge **commutative**, and that matters because a mirrored board
does not merge its two halves in the same order: the authored half contests two authored shapes, the image
half contests an image against ground already merged. Left to the list order the two faces of one seam came
out differently — a viaduct and the island it lands on, both topping out at the same course, gave solid
ground to bedrock on one face and a four-course deck over void on the other, cell by cell.

The consequence is a drawing rule. **A roofed gallery is walls clamped around a tucked-in floor, on two
layers** — four wall shapes leaving a channel, the floor shape claiming that channel, and the roof on the
layer above. Drawing a low floor inside a tall wall shape on one layer builds the wall alone, because the wall
is the taller add. `opus5-mineshaft` is that board built both ways: the two-layer version and the two one-layer
variants that do not work, all three committed.

**The three height words, and where each is measured from.** `floor` is the underside of a shape, measured
*inside* its layer; `height` is the thickness above that floor; `base_y` shifts the whole layer. A cell's
column is that layer's `[floor, floor + height)` shifted by `base_y`, so `base_y 20` with `floor 4` puts a
soffit at y 24 whatever the modifiers do above it. `anchor_heights` interpolates thickness per vertex across a
polygon, which is how a ramp climbs from one layer's floor to another's.

**The modifiers run in world y.** The stack runs over the top of each column among the layers that are not made
things (*Terraform*), so a stacked board answers one built surface and a caller reading a height off `column`
never adds `base_y` a second time.

**The set algebra runs by category, not in document order**: `((adds − subtracts) ∪ override-adds) −
override-subtracts`, per layer. An override-add is therefore laid after every ordinary subtract, which is what
lets a shape sit inside a hole another shape cut. **An override add standing in ground keeps the ground under
its floor.** It overwrites the column it lands on, and where that column's ordinary span reaches the
override's floor the result runs from the ground's own floor to the override's top — a wall traced along a
lip with its floor a few courses under the bed is the wall from its floor up and the ground below that, not a
wall over a shaft to bedrock. A deck drawn above the ground's top keeps the air beneath it, because that gap
was drawn; only a column the override actually stands in is filled.

**One line lets an air gap survive between two slabs.** `TerrainPainter.Paint` writes only where the world
already holds *stone*, and the gap between a gallery and the deck over it is air. Without that invariant the
painter would fill the layer out of existence.

**A placement names the layer it rests on.** A goal, a spawn, a room, a piece and a structure — an approach
wall, an iron cube, a defence chest, an entrance line — each carry an optional `layer`; naming none takes the
board's ground, the tops of everything that is not a thing. A piece naming a layer the board has no ground on
is declined rather than seated on the top (`DR-LAYER`), and any other placement naming one takes the board's
ground (`ST12`).

**A column carries one theme per layer, not one theme.** The board is painted one pass per layer, each layer
against its own surface, so a cell standing on two layers is painted twice. Within a layer the paint follows
the shape that forms the surface: among the shapes covering a column only those reaching its visible top may
own it, and among those the smallest-area themed shape wins. Across layers there is no contest, because each
surface shows its own. A shape id is unique within its layer and not across the stack — two things compiled by one tool
number their shapes alike — and the theme a cell paints with is its own layer's shape's.

**A stacked board is walked layer by layer.** The walk's node is a place — a cell and the layer of it — so
a deck twenty blocks over a yard is two somewheres rather than one, and a step between them is a step only
where the lower one's clearance admits it. A yard roofed by the deck over it is a separate board from the deck;
cut a hole in the roof and the two join there. `docs/world-scan/read-backs.md` §"What a walk costs" carries the
rule.

**What a stacked board says about itself, and what it does not.** `SK10` names two layers cutting into one
another and `SK11` names a mass no route reaches, both as complaints. What neither can say is which layer a
scanned world's ground belongs to: a scan's segments carry no layer at all, because **a scanned cave and a
stacked sketch are one geometry seen twice**, differing only in provenance.

In the editor, the active layer is the one being drawn on; the others ghost underneath in 2-D and stack in the
isometric preview, and a new layer defaults to ten blocks above the highest existing one. A placed piece follows
the same rule in the Decoration phase: one resting on another layer is drawn dimmed, and a click reaches only the
pieces of the layer being drawn on.

### A piece, and the word that says a layer draws one

Everything above describes **ground**: slabs stacked into decks, galleries and terraces, each one terrain that
a player stands on. A layer can hold something else. A ship, a balloon, a statue or a gatehouse is a **piece**:
one piece with an id and a kind, drawn out of layers because layers are what can hold an
arbitrary solid, shape by shape, in the same editor and by the same set algebra as the ground.

**The sketch states its pieces once, in `pieces`, and a layer names the one it draws.** A piece spanning several
layers is named by each of them, and they seat, stage and are recorded as one unit. A layer naming no piece is
ground.

| Field | On | Takes | Says |
|---|---|---|---|
| `id` | a piece | any name, unique in the sketch | what the layers, the provenance and the stages call it |
| `kind` | a piece | a `PieceKinds` word, `object` for one built by hand | what the piece is; the build record names the piece's columns by this kind and its id |
| `name` | a piece | any text | what an author reads it as |
| `piece` | a layer | a piece's id | that the layer is one slice of that piece |
| `seat` | a layer | `ground` | that the floors of the layer, and of every layer of its piece, are taken from the ground beneath it rather than stated absolutely |

The document refuses a piece with no id or an id stated twice (`SK36`) and a kind outside the three (`SK37`), and
complains of a layer naming a piece `pieces` does not state (`SK35`); such a layer still draws a piece, read as an
object.

**An enclosure is a derived structure.** It is never stated in `pieces`: each enclosure shape is a piece of kind
`structure` under its own id, and its floor, fill and bedrock ring are drawn on its parts layer,
`enclosure <id>`. `SketchRasterizer.DrawnPieces` answers every piece of a sketch, stated or derived, with the layers
that draw it.

**A piece is out of the stacking rules.** `SK10` reads two layers whose spans meet as a gap that is not in the
world, and `SK11` reads a mass under open sky that nothing reaches as a way onto a deck somebody forgot to draw.
Both are right about terrain and wrong about a sculpture: a solid form sinking into a hill has no gap to lose, and
a raised arm, a dome on columns or an antenna is no standable ground. So a piece's layers are out of `SK10`'s pair
walk and out of `SK11`'s detached mass walk, and the rules stay as strict about the ground they were written for.
The painter paints a piece's layers before the ground, so a piece is its own material in every course it spans
and the ground under a ladder or a cactus keeps its surface. Otherwise a piece's layer rasterizes, themes and
mirrors identically.

**On an island several teams spawn on, every column takes the colour of the team whose spawn is nearest.** A column
as near to two teams stays neutral. An island one team owns tints everything on it in that team's colour
(`TeamTerritory.DamageAt`).

**A piece wears the team colour of the image that drew it where its island has no single team.** Each cell of a
piece's layer, an enclosure's parts layer included, takes the team whose spawn the same image places. That is the
image of the mirroring group or enclosure copy that drew the cell, else the team of the spawn nearest it. On an
island no team owns, the ground under the piece stays neutral.

**A built world records which piece laid each block.** A block of a piece's layer belongs to a piece of the piece's
kind and id, one image apart from the other (`WorldProvenance.ColumnsOf`). A block of an enclosure belongs to the shape
that states it, and its part says whether it is floor, fill, surround or roof.

**Every block with a direction is turned on every copy.** The direction is stated once, on the authored half: a
door, a stair, a ladder, a log's axis, a rail, a sign, a vine, a chest and every other entry of `GET /api/blocks`
whose `meaning` is a direction. Each other image writes it through that image's turn (`BlockGeometry.Turned`). So a
ladder with its back to a wall has its back to the image of that wall in every mode. A mirror moves a door's hinge to
the other hand.

**Paint, roads, banks and house walls turn as copied pieces do.** A theme laying a hay bale along x on the authored
half lays it along z on a quarter turn. The map default takes the turn of the shape whose ground it paints. Where a
shape crosses the middle of the board and meets its own image, the two share the cells evenly. A block that lies on a
diagonal mirror line is its own image and keeps the direction it was given.

**The turn is read from the fan, never from the fold.** What decides it is which image of a shape's orbit claimed
the cell, so a piece the author drew a second time on the far half of a group that does not mirror is image 0
there and is written exactly as drawn.

**`seat` is where the house model is borrowed from.** A house piece seats on the lowest column of its own
footprint one course down, carves the terrain standing over that floor out of every footprint column, and
declines rather than half lands. A seated layer does the same with the same three moves, over the whole piece: the
lowest solid column under the columns the piece **rests on** decides one drop, every layer of the piece is
shifted by it together, and the ground standing above the settled floor is cut out of the whole footprint so a
bank the piece digs into stops at its own hull.

**The drop is one number for the whole piece, and a seat on one of its layers is enough.** The layers naming one
piece seat as a unit and keep the distances they were drawn at, whichever of them states the seat. A ground layer
stating a seat seats on its own.

**What it rests on is the columns where a layer stating the seat starts at that layer's lowest course.** A crane
standing on a quay with its jib over the harbour covers water it never touches, so the feet are what the seat is
measured from. A keep whose wall states the seat stands on its wall, and a tower drawn deeper than the wall digs
into the ground. This is the seat a placed piece takes (`SiteReadings` reads a piece's resting course).

**A seat cuts ground only.** The cut runs over the whole footprint, so a hull driven into a bank clears the bank.
It stops at the seat, or at the lowest block of the piece where a column starts deeper. No layer of the piece itself
is cut, and no layer of another piece.

**The seat measures against terrain and any other piece that states its own absolute height.** So a balloon over a
ship does not settle onto the ship's deck unless it says it should: it states no `seat` and hangs where it was
drawn, or seats and finds the water beneath.

A piece whose footprint covers no ground at all has nothing to measure against and stays at the height it was
drawn. The criterion `piece on ground` (`SK16`) complains about every piece that ends up on the bottom of the world with no
ground in any of its columns.

**The criterion `floor not sunk` complains about a floor dug into the ground.** It reads each level patch of an
object's floor that a team's way crosses, and counts the sides a player steps over onto the ground or a painted road.
Where that is a block higher on more than half of them, the floor is named with the count. A raised floor passes, as
does one on a slope with higher ground on up to half of its sides. A side two blocks higher is no step and is left out.

**A seated layer is painted over its own span.** Terrain's bands run from the bedrock course to the surface. A
piece's layer's bands run over `[its own floor, its own top]` instead, so a hull flying at y24 is not filled
down to bedrock.

### A layer's underside

**A floating layer hangs rock under itself when it states an `underside`.** Without one a layer is the slab its
shapes state, so ground standing over void ends in a flat bottom. With one, each column's floor drops to a rock
that is `edge` blocks thick at the rim of the layer's footprint and `taper` blocks thicker for every block inward,
which narrows an island to a keel and leaves the rim thin. The underside belongs to the **layer** and not to a
shape, because one layer is one landmass: two shapes of a layer that touch hang as a single island, and a
per-shape underside would cut a seam into the rock wherever they meet. A group is no owner either, since a group
only decides what is copied onto the symmetry orbit.

| Field | Takes | Says |
|---|---|---|
| `edge` | blocks, default 4 | the rock's thickness under a rim column, counted from the column's top |
| `taper` | blocks per block, default 0.9 | the thickness added for each block inward, measured as the straight-line distance to the nearest cell the layer does not hold, so a corner narrows faster than a straight rim and a lake in the island has a rim of its own |
| `undulation` | blocks, default 0 | how far noise lowers or lifts the floor of the rock, in features about 12 blocks wide |
| `seed` | integer, default 0 | the noise row; the same seed hangs the same underside on every build |
| `sheer` | shape ids, default none | shapes of the layer whose outline beside open air is a rift side |

**The thickness is measured from each column's own top, after the modifiers and the seats have settled it**, so
terraform that raises a hill raises the rock under it with it. A column's floor is the lower of the flat floor its
shapes state and the underside, which makes an underside only ever add rock: a slab already thicker than the rock
under its rim keeps its own floor there and hangs only where the taper has gone deeper than the slab is thick. A
mesh is the exception: its column takes the underside alone, so a leaning mesh is as thick at its high end as at its
low.
The floor never rises above the course under the top and never falls below course 1.

**With `undulation`, the noise is read at each cell's canonical member under the board's symmetry**
(`PgmStudio.Geom.Fold.Canonical`), so a mirrored layer hangs the same on every image and the two halves of a
rot_180 board cannot be told apart from underneath.

**A `sheer` side drops far before it narrows.** The open air touching the outline of a named shape makes the
columns beside it hang 26 blocks at the rim and 1.2 more per block inward, in place of `edge` and `taper`
(`Underside.SheerEdge`, `Underside.SheerTaper`). Where a column is near both kinds of rim the shallower reading
applies, so a sheer face on one side of an island does not deepen the others. A shape id that names no shape of
the layer is ignored.

**An underside rests on the terrain below where it would leave under four blocks clear.** When another terrain
layer stands under the column, and the floor would sit fewer than `Underside.Clear` (4) blocks over that layer's
top, the floor is that top instead and the two join, so an island hung low over a hill is one mass with it and
no sliver of air is left to fall into. A column whose floor stays four blocks or more clear hangs free, so a rim
can hang over a valley while the keel meets the ridge under it. Only terrain is rested on: a thing's layer below is
not ground. Every reader sees the joined floor, because they all read `ColumnSegment` — the walk, the painter's
bands (a column whose lowest stone is above course 1 is a floating one and takes a base), the export and
`sketch/columns`.

An island of one shape with an undulating, sheer-edged underside, set 40 blocks over void:

Example: [`island-underside`](../examples/sketch/island-underside.json).

Read against the fields above: both shapes are one island of one layer, `height` 1 leaves the rock to the
underside, and the west edge, which `cliff` draws, hangs 26 blocks at its rim where the other three hang 4. In the
Draw phase the active layer's panel carries an *Underside* box with the four numbers; `sheer` is stated over the
API and rides through a save from the browser untouched.

### What the rasterizer makes of it

`SketchRasterizer.RasterizeColumns` turns the document into the solid runs of the finished world, one
`ColumnSegment` each: `(x, z)`, the span `[YFloor, YTop)`, and **the id of the layer that drew it**. A cell
standing on two layers answers twice, once per layer, which is what lets a read tell a gallery from the deck
over it. A layer that named itself keeps its id; one that did not is named by its position (`layer0`), so a
segment can never come back belonging to no layer. Group mirror copies follow the saved `shapeIds` and the setup's
mode, so a group that opted out of mirroring is rasterized once.

**An image is its drawn shape cell for cell.** A mirroring group's image of a shape covers the cells the drawn
shape covers, each carried through `Fold.ImageCell`, and reads its thickness off the drawn shape at the point
each of its cells came from. The turned outline is never rasterized a second time: a cell whose centre lies
exactly on an outline, as at the square end of a road whose points stand at block centres, is decided once, on
the drawn shape, and the image holds the answer. A column of a mirroring group that no other shape covers
therefore stands the same on every image under every mode.

**A shape drawn once that is its own image covers a column where any image of it does.** A centre exactly on the
outline counts on the low side of a shape and not on the high side, so a diamond over the centre would hold a column on
one half and miss its image on the other. `Fold.SelfImage` says whether the outline is its own image, and the columns
that come in are the images of columns the shape holds (`SketchImages.DrawnOnce`). None is lost. A shape
that cuts follows the same rule, so it cuts such a column on every image.

**Two rasterizers have to agree, and five constants are what make them.** The live group preview runs the
boolean in the browser (`boolean.js`, over the vendored `polygon-clipping`) because it is the hot path; the
server rasterizes the same document authoritatively and re-detects groups. Neither is derived from the other,
so the drawn outline and the built one stay identical only as long as both sides read the same numbers:

| Constant | Value | Where |
|---|---|---|
| ellipse resolution | **64** points | `Shape.EllipsePoints` ⇄ `shape.js ELLIPSE_POINTS` |
| Bézier sampling | **16** samples per curved edge, endpoint excluded | `Shape.BezierSamples` ⇄ `BEZIER_SAMPLES` |
| set-algebra order | adds − subtracts, then override-adds, then override-subtracts | both |
| `keepClear` footprint | the marked shapes rasterized alone, fanned by group | `SketchRasterizer.KeepClearCells` |
| `controls` keying | the vertex index as a **string** | `Dictionary<string, SketchControl>` |
| `rot_270` | `(Δx, Δz) → (Δz, −Δx)` | the internal third image of a `rot_90` orbit — never an authored mode |

**The scripts are held to the C# answers by a fixture.** `tests/fixtures/browser-geometry` has one file per script of
`geometry/`, each case a question with the answer C# gives. `slope.js` has none: the browser alone turns a slope
into heights. `BrowserGeometryTests` gives the answers, and
`tests/js/browser-geometry.test.js` asks the scripts. A case the two answer differently carries what the script says
and where the difference comes from (TS268, TS269, TS270).

**The ground is made in stages, and each standing shape is one.** `SketchRasterizer.GroundHistory` answers them in
the order they are laid, each with the blocks it set and removed per column. `shapes` is first: every layer as its drawn
shapes make it, where a shape stating a `height_mode`, `frames`, `sides` or `points` has laid only its outline,
one course thick at its `floor`. Then come the first steps: `room:rooms`, where a play room stating a height raised or
cut the ground it stands on, and each enclosure's `shape:<id> treads` and `shape:<id> plates`.
Then comes one stage per standing shape, `shape:<id>`, layer by layer and within a layer in document order. Every
mesh comes after the other shapes, and after the meshes come the `raise`, `sink` and `drape` shapes that lie over one,
which measure from the ground the mesh made. Each stage is the shape
settling on the ground the stages before it left and holding the courses it raised or cut, its images' columns
among them. Then one stage per modifier that ran, `modifier:<id>`, the last of them holding what the stack
settled after it: the banks raised to their water and the shapes that ride. Then comes one stage per fix,
`fix:<name>` (below), then `seat`, where a seated thing layer or a hung underside moved the ground, and last the
remaining parts of each enclosure, `shape:<id> <part>`. Each stage holds the blocks it set and the blocks it removed. A name is the shape's or the modifier's own
`id` after the word for what it is; where two standing shapes state one id the second is `shape:<id> #2`, and so
on, so a stage is never named twice. A standing shape a subtract removed whole is still a stage, holding nothing.

**The ground after any stage is read from the log.** Every move is a step of the build record, so the ground as it stood
after a stage is the finished build played back up to it (`StagedWorld.At`,
`docs/world-export/sketch-world-export.md`). `StagedWorld.StagesOf` lists the history's names ahead of the build's own
stages, and `GET /api/map/{slug}/stages` shows any of them. A posted layout has no build yet, so `?step=N` solves its ground
once and lays the moves up to the Nth modifier (`StagedGround`).

**The ground's fixes run after the rooms, each taking one family of artefact.** A fix moves ground nothing
holds: columns the mesh, a modifier, a lofted side or a standing shape that does not hold laid last, and a mesh's
own columns no later stage moved. Held ground is held by a line, a structure or a place (`GroundHold`): a line is a
standing polyline that holds (a crest, a road's band, a cliff's foot), a structure a solid or an enclosure, and a
place any other held shape (a level place, a held slab) or a room. Each fix states its reach, the strongest hold whose ground it moves, and so does
its stage, which is what the ground check's `GS1` asks (`BuildStep.Moves`): every fix but the last reaches no
hold, and the last reaches a line, so it evens the single blocks a held line leaves, never where a held place lies
under it. A held place, a rider, a play room, a drawn slab, and water and the columns beside it are never moved,
though each still counts as a neighbour: a bank lowered under its water would leave water standing over dry ground. A mesh's stated points are not held: a point
says where the mesh passes, and one standing a block over every neighbour is the artefact the first fix takes.
Each run of a fix is a stage, so
the stage views and the artefacts read's *laid by* name the columns it moved (`GroundFixes`). A fix the chain lists
again runs again over the ground the fixes between left, as the same fix, and its stage is counted the way a repeated
shape's is: `fix:single blocks #2` (`GroundMove.Counted`). On a mirrored board a fix moves every image of a column alike: of
each orbit it keeps the move it made on the member standing for all of it (the least z, then the least x), and the
other images take the same top, so a fix that places its moves by position still leaves the halves equal. Ground a
fix may not move it may not move on any image either, and no fix makes the step from a column to a neighbour it may
not move taller than a block and taller than it was, so the ground beside a bank, a held place or a room is never
steepened against it. Elsewhere a fix may leave a step of two where a jog or a slid stretch of steps ends, as a hand
edit does. They run in this order:

- **`fix single blocks`.** A column standing a block or more above three of its neighbours is cut to the
  highest of the three lower ones, and one a block or more below three of them is filled to the lowest of the
  three higher ones, over the whole board at once and twice over (`Build.Solve.SingleBlocks` finds them,
  `Levelling` moves them, and the artefacts read asks the same finder). A column on the
  board's outline has three neighbours and is judged against those; a corner, with two, is not judged. It takes
  the holes, lone blocks, spur tips and indents, the knobs along the outline, and the ends of a ridge
  or trench one block wide, and leaves every shape two blocks wide or wider. It leaves terrace edges a little
  straighter, since a spur cut off an edge leaves the edge one line.
- **`fix contours`.** Every height line is cleared of the arms too narrow to stand on, all heights at once. Read
  as a stack of slices, the ground at or above each height is shrunk by a block every way and grown back, which
  takes any raised arm under 3 blocks wide off its slice; the ground at or below each height is then grown and
  shrunk back, which fills any sunk arm as narrow. Every slice is smoothed by the same 3×3 square, so each still
  sits inside the one under it and the result is a ground again: grayscale opening, then closing
  (`Build.Solve.NarrowArms` finds the arms, `Clearing` takes them off, and the artefacts read asks the same finder). The slices are smoothed whole, held ground among them, and only a column
  the fixes may move takes its smoothed top: putting held ground back between the steps cuts new single blocks
  along its edges. A column off the board is no neighbour, so the outline is never an edge to shrink from. It takes the fingers,
  gullies, ridges and trenches one or two blocks wide, and it too leaves the height lines it smooths straighter.
- **`fix tall differences`.** A tall difference is 6 blocks or more between two columns the fixes may move: what a hill
  breaks into, which an author smears up and down by hand. Within 4 columns of one, every difference taller than 2 settles a
  block at a time, its foot rising and, where it is still 4 or more, its top cut, pass after pass until none there is
  taller than 2 (`Build.Solve.TallDifferences` finds them, `Settling` settles them). More is filled than cut, so the slope becomes differences of one and two
  leaning out over its foot. A wall a held shape stands for, a level place's or a cliff's, is left, and so is a lower
  step on a slope.
- **`fix corners`.** Where two straight edges of a height line meet square, the corner is cut a block if it points
  out of the ground at or above that height and filled a block if it points into it: the corner column and the first
  column along each edge drop to the height line under it, or rise onto it. A corner counts where its shorter edge
  runs straight for 3 blocks and its longer for 4 (`Build.Solve.RightAngles` finds them, `Levelling` moves them), the size an author marks a right
  angle from; the square the contour fix smooths by leaves such corners behind.
- **`fix single blocks #2`.** The first fix again, over the single blocks a cut corner leaves.
- **`fix creases`.** A crease is where two staircases running down a slope side by side stand a block apart: a
  straight run of at least 4 columns down a staircase (risers of one, treads up to 2) beside which every column on one
  side stands exactly a block lower. It reads worst where a staircase beside it is wide, its rows repeating the
  crease's own steps; where one repeats for 3 rows or more, the lower half of the crease is jogged, the first row of
  the lower staircase rising onto the crease's height, so the straight line splits into two offset halves. It runs
  twice over, so a half still 4 long splits again (`Build.Solve.StaircaseCreases` finds them, `EdgeShift` jogs them). A crease between narrow
  staircases, treads of one or two among lines of different lengths, is left: it reads as a slope.
- **`fix staircases`.** The edge of a step one block high that runs straight for 6 blocks or more moves downhill in
  blobs about 4 blocks across, wherever a smooth noise field over the columns stands at or over one half: the column
  at its foot rises onto it (`Build.Solve.StraightEdges` finds the edges, `EdgeShift` moves them). On a wide staircase
  the rows so stop repeating each other. A single terrace edge moves the same way, since no staircase is asked for.
  The field depends on the column alone, so the same ground smears alike every build.
- **`fix corners #2`.** The corners again, over the right angles a slid blob leaves at its sides.
- **`fix step edges`.** Where a step's edge runs straight along an axis for 8 blocks or more, pieces of it 3 to 5
  blocks long move a block downhill, with gaps of 2 to 4 between them: over a riser one block high the ground below
  rises onto the step, and over a taller riser the step is cut back a block, since rising there only makes a taller
  face. Where the pieces fall is hashed from the edge and from how many times the fix ran before, so neighbouring steps
  are staggered (`Build.Solve.StraightEdges` finds the edges, `EdgeShift` moves the pieces).
- **`fix corners #3`.** The corners again, over the right angles a moved piece leaves.
- **`fix edge strips`.** Where the board's outermost column and the one inside it stand level and climb along the
  edge together, each riser runs straight across both: a face two blocks wide, the edge's version of the even stairs.
  At each the upper step gives way: on a step of 4 rows or more both columns drop a block over half of it, at most 5,
  and the inner column of the row after, which moves the riser along the edge; on a shorter step the inner column of
  its first row drops, which sets the riser back behind the outline. A riser of one block before a step of one row is
  a slope and stays, and nothing is raised (`Build.Solve.EdgeStrips` finds the risers, `EdgeShift` moves them). The edge is a column beside one off the
  surface.
- **`fix single blocks on lines`.** The first fix's evening once more, reaching held lines as well: it takes the
  single blocks the passes before it left and those a crest's end, a road's band or a cliff's foot leaves, which an
  author would break by hand.

A fix is not switched off: the layout's `fixes` is the word a stage cut writes to stop the ground before one.

The modifiers run inside that build (`SketchTerraform.Run`), so the contour overlay and every read of the
columns answer the same ground (*Terraform*). A layer's underside lowers its floors after the modifiers and the
seats have settled the tops (`SketchRasterizer.Hang`). A solid states its own runs (`SketchSolids`, over
`Geom.Solid` and `Geom.NaturalArch`): the top run of a column is the shape's span in the layer's set algebra, and
the spans under it ride beside the cells as further segments (*Solids*).

What becomes of those columns once the map is exported — the layer scheme the world folder is written in, its
`level.dat`, the coordinate anchoring, the wool-cage chests and the observer stand — is
`docs/world-export/sketch-world-export.md`.

## Phases

**Selection is a ladder of three rungs, and exactly one of them is on screen.** A plain click picks the unit
the phase states: a group in Draw, because a landmass is what moves; a modifier in Terraform, through its mask;
a shape in Theme, because a theme is assigned to one shape or to everything a group holds. A
**double-click goes one rung down** — from a group to the member under the cursor, from a shape to that
shape's points — and `Escape` comes back up one, so the two are the same gesture reversed. `Enter` is the
keyboard's way down, where the double-click is the pointer's.

**A single-member group is one rung and not two**, because its box and its lone member's box are the same
box and there is nothing for the shape rung to say; drilling it opens the points directly. Reaching a rung
across groups stays a modifier: `Ctrl`/`⌘`+click reaches the shape under the cursor whichever group holds
it, entering that group as the scope in the same motion, and `Alt`+click leaves any scope and picks the
parent group of whatever is under the cursor. Once a group is entered, a plain click reaches a member
shape and a click landing outside its footprint leaves the scope before landing normally — and a click on the
shape whose points are already open leaves them open, so working point by point is not interrupted by
touching what is being worked on.

`Escape` walks the whole way out in the order a press means it: an in-progress draw, then the tool in hand,
then the points, then a picked wing to its room and a picked piece or place to nothing, then the entered group,
then the selection itself — one step a press. Nothing on the rail deselects: `Escape` and a click on empty canvas
are the two ways out. With a theme in hand
it does none of that and puts the theme down instead. Finishing a drawn outline is no part of the ladder: a polygon closes on `Enter` or on a click landing back at
its own first vertex, and a polyline ends on `Enter`, open where its last point was placed.

**The Shapes chip draws every primitive on the board; without it, the selected or entered group draws its own
members instead** — faintly where the group is merely selected, plainly where it is entered, so a member
becomes reachable without hunting for the toggle first.

**Which layer is drawn on is the board's, not any one phase's own state, so the layer list heads every sidebar
the canvas has** (`SketchLayerList`). It lists the floors highest first, each row its name and its base y, in the
order the world stacks them: a layer moves in the list by its base, not by a drag, since that is the only order
the build reads. The layer drawn on is lit in the accent, and picking a row makes it the one. Each row's eye shows
or hides the layer in the 2-D drawing — its ghost outline and the pieces resting on it — and in the 3-D preview
alike, from one set, so taking the deck off to look under it is the same act in either; in 2-D the eye of the
layer being drawn on is closed, since that layer's shapes are what is being edited. Only Draw offers the `+` that
adds a layer above the highest, because that is drawing work. **In Ground a picked row opens the layer in the
inspector** (`SketchLayerInspector`): what it holds, its name, its base y, its underside, and **Delete this
layer** at the foot, where every inspector deletes, absent on the last layer since a board always stands on one;
picking a shape or a group, on the canvas or in the Shapes list under the layers, takes the inspector back.
Whatever is placed lands on the active layer — a placement takes it unless it already names one — so an author is
never asked twice which layer something belongs to. The Theme phase's swatch strip is canvas chrome for the
board's themes and floats above the dock.

**A phase offers the overlays it can use, and switches on the ones it works with.** The overlay bar is not a
fixed six: a phase shows the layer it works on and the layer it works against, and an overlay that would draw
a fact another shown layer already carries is not offered at all. Draw and Terraform keep the shapes, the mirror,
the chunk grid, the blocks and the contours; Draw offers the contours off, for the heights a shape builds while
it is being placed, and Terraform leads with them, because the paint has not run yet and the contours are the only
view of what is being stated. Theme and Decoration open with **Blocks and
Shapes on** — the paint is what they act on and the outlines say what carries it — and offer no contour chip,
because the painted ground already carries the height. Snap is in none of them: it changes what a drag does
rather than what is drawn, so it sits in the dock beside the shape tools, in Draw, the one phase that drags a
shape edge onto another. Entering a phase switches on what that phase works with and never switches anything
off, so an overlay asked for by hand is not taken away by walking through the phases. Placing a view in In
game is the one exception, and it takes nothing away either: the canvas draws the Board layer and the views
alone whatever the other chips say, offers no chip at all, and gives every other layer back as the author had
it on the way out.

**How big the selection is reads as a pill under it** — the same pill Configure draws under a region, from the
one function both call. A picked play piece is also named, by its id, small and left-aligned above its box, as
Configure names a picked region; no piece carries a name on the board otherwise, its colour saying what it is.
The corner readout is for what is being drawn or measured right now; what the selection measures is under the
selection.

**The map's monuments and cores show as markers**, in the colours the plan places them in. The sketch draws
the ground and owns no goal, so they arrive from the map's intent as positions and nothing else — no
name, no handle, nothing to select. An author refining the ground can see what it has to carry; Configure is
where one is edited.

**Undo takes back only what the phase in view edited.** Each phase that edits the layout keeps its own stack of
steps, sixty deep, and the editor bar's Undo and Redo — and `Ctrl`/`⌘`+`Z`, `Ctrl`/`⌘`+`Shift`+`Z` (or `Ctrl`+`Y`)
— walk the open phase's stack and no other: a shape drawn in Draw is not taken back from Theme, where Undo is
greyed until Theme has a step of its own. The host tells the bridge the phase on every switch (`setPhase`).

**The layout is cut into slices, each owned by the phase that edits it** (`bridge/sketch-undo.js`). Draw owns the
layers — every shape and group as drawn, the play pieces Layout places and the room ground they bring — and the
intent a piece write changes. Theme owns the finish (the registry, where each theme came from, the map default,
the room shells, the biome and the paint rules) and each shape's `theme`. Terraform owns the modifier stack and
each shape's `relief_scope`, which its Shapes list sets. The Decoration phase owns the pieces. Identity takes no undo: it
holds words and simple choices, the symmetry among them, so a setup edit is no step and no step restores the
setup. Review and History edit nothing in the layout and keep no stack.

**A step is the slices it changed, as they stood before and after it.** A press that changes nothing costs no
step, and a drag that fires on every frame between the press and the release costs exactly one. Taking a step
back restores its own phase's slices, and another phase's slice only where that slice still holds what the step
left: a shape deleted in Draw and taken back comes back with the theme it carried, while a relief scope set in
the Draw inspector and changed since in Terraform keeps Terraform's word. A theme is put back on a shape only
where the registry still holds it. A step is the document and not the view: the camera and the layer being drawn
on are where the author is, so both survive it. The canvas announces `OnSymmetry(mode, centerX, centerZ)` on every load
and edit, and the Setup controls and Identity read nothing else.

**A play piece is a step too, though it is not in the layout.** A piece is the intent's, written on the server
through `…/intent/pieces`, so placing, moving, resizing, turning, deleting or setting one keeps the intent's text
beside the layers as one of Draw's steps, and stepping over it writes that text back with `PUT /api/map/{slug}/intent` before
the layout is restored. The room ground a placement brings is part of the placement's step rather than one of its
own. A step the studio refuses is not taken, and the note beside the rail says why. Whatever writes the intent takes
a turn: a piece write waits for the one before it to be kept, so two pieces placed close together are two steps,
and an undo or redo pressed while a write is in flight waits for it and steps over the piece just placed rather
than the step before it.

**Every chord below is also live in the sheet and the theme.** `?` opens the keyboard sheet grouped like the
table below, dimming whatever cannot run on the current selection; `Ctrl`/`⌘`+`K` runs any of them by name.
`docs/client/canvas-interaction.md` describes the mechanism both draw from.

| Chord | Does | Group |
|---|---|---|
| `1`–`7` | Go to Identity · Draw · Terraform · Theme · Decoration · Review · History | Phases |
| `V` | Select | Tools |
| `H` | Pan | Tools |
| `R` | Rectangle | Tools |
| `P` | Polygon | Tools |
| `W` | Polyline | Tools |
| `L` | Lasso | Tools |
| `M` | Measure | Tools |
| `X` | Split | Tools |
| `B` | Flip build ⇄ carve | Tools |
| `F` | Fit the working bounds | Canvas |
| Double-click | Go one level deeper — into a group's member, then into that shape's points | Canvas |
| `Ctrl`/`⌘`+click | Reach the shape under the cursor and enter its group as the scope | Canvas |
| `Alt`+click | Pick the parent group and leave any scope | Canvas |
| `Enter` | Go one level deeper, or close the polygon/polyline in progress | Canvas |
| `Escape` | Cancel the draw, else put the brush or the tool down, else step back up a level, else clear the selection | Canvas |
| `Delete` / `Backspace` | Delete the selected point, where one is picked on the points rung | Canvas |
| `Delete` / `Backspace` | Delete the selected shape, where no point is picked | Canvas |
| Arrow keys | Nudge the selection one block (`Shift` for sixteen) | Canvas |
| `Shift`+`P` | Promote the shape to its own group | Sketch |
| `Ctrl`/`⌘`+`D` | Duplicate the selected shape | Canvas |
| `Alt`+`1`…`5` | Toggle Shapes · Mirror · Chunks · Blocks · Contours, where the phase offers it | Overlays |
| `Alt`+`6` | Snap while dragging | Tools |
| `[` / `]` | Take the previous / next theme in hand — answers only in Theme | Theme |
| `Shift`+click | Paint every shape the group holds, with a theme in hand | Theme |
| `Alt`+click | Lift a shape's theme into the hand, with a theme in hand | Theme |
| `Ctrl`/`⌘`+`Z` | Undo the open phase's last step | Everywhere |
| `Ctrl`/`⌘`+`Shift`+`Z` (or `Ctrl`+`Y`) | Redo the open phase's step | Everywhere |
| `Ctrl`/`⌘`+`S` | Save the sketch | Everywhere |

### Identity

Two steps. **Details** is the map's display name and its authors, loaded from `GET /api/map/{slug}` and saved
with `PATCH /api/map/{slug}/metadata` as it is typed, the way Configure's Identity saves: once typing pauses for
800 ms, and on leaving the phase. The editor bar says where the save stands — *Unsaved*, *Saving…*, *Saved*, or
why it was not saved; a name left empty is not saved. **An author named here is named in the map's intent too**, where the map
holds one: the rows are what the map document is written from and `meta.authors` is what the *export* reads,
since the observer stand's signs are stamped from the intent. A panel writing one of the two would credit the
map on its row and leave `EX6` saying it names nobody, with nothing in the interface able to settle it. The
traffic already ran the other way — an intent write resolves its names into the rows — so this is the return
leg, and the intent is patched as JSON rather than round-tripped through `MapIntent`, since a rename is not the
moment to rewrite an intent through a model. **Symmetry** is the symmetry the whole board is built against: the *Mode*
— `mirror_x`, `mirror_z`, `rot_180`, `rot_90` or `none` — and the centre X and Z, which the panel hides under `none`
since nothing turns about it. Under `none` every shape is drawn once: the canvas draws no axis and no mirror
preview, and a group's *mirrors* has nothing to fan. The words are `SymmetryModes`, and the panel offers the
five `SymmetryModes.Sketched` names; a layout may also state the two diagonals. There is no size to set; the map area
grows to fit whatever is drawn. Configure takes a sketched map's symmetry from here and does not ask it again. A
freshly created sketch opens here (`?phase=identity`); an existing one opens on Draw.

### Draw

The canvas, and where the geometry is made. **It has three steps, Places, Ground and Layout, one click apart in the
rail**: Places draws the places, Ground draws the shapes, and Layout places the play pieces. Ground and Layout draw
every shape and every piece, and each works on its own: Ground picks, moves and draws the shapes and passes over the
pieces, and Layout picks, moves, resizes, turns, adds and deletes the pieces and passes over the shapes. Draw opens on Ground, and Identity's last step goes on to Draw's first
step, where a new map starts.

**Each step's panel lists what that step works on.** Places lists the places, Ground the layer and its group→shape
tree, and Layout the play pieces: one section per kind, in the order the toolbars offer them, each piece under its
id, with a room's point after its room and a room's building reached through the room. Choosing a row picks the
piece as a click on it would, and the picked piece's row is lit. An orbit's image is listed beside the piece it
copies, tagged *image*, and takes no click, as on the canvas.

**Places is an admin's.** The places are the plan an agent and an admin talk over, so they are
written by the same people the notes are: an admin in a browser, or a token carrying the notes permission
(`docs/access.md`). Anyone else's Draw has two steps, Ground and Layout, and Review's Cameras step draws no
places for them.

**Places draws the places over whatever the board holds**, top-down, with the notes step's marks — a point, a rectangle,
a lasso — and a polygon and a polyline beside them; each draws a place rather than ground. A drawn place is
stored at once under the next free `place-{n}`, named *Place n*, and picked. The column lists the places, a click
on one on the canvas or in the list picks it, and its panel names it, sets the play piece it holds, its kind
from those its outline takes, the floor of an area, the reach of a point and the radius of a line, and deletes it; every change stores the whole document through `PUT /map/{slug}/places`, so each is a change in the map's
history. Above the list, **Verdict** says where the places stand with the author.

**A place holds one thread, and the list says which places have one.** A thread is about its place and nothing
else, so there is nothing to choose: to talk about another place, pick it. A place with a thread carries a speech
bubble at the end of its row: filled, with the count inside, while it holds messages that are new to the caller,
and an outline once they have all been read. Under the picked place's fields the thread fills the panel to the
bottom over one text box, with no filters and no New note step; the first message written there starts it, and
opening the place reads what was new in it. The places are drawn in this step and in Review's Cameras step, and
a click here picks a place and nothing under it.

**Layout's dock has three families.** *Pieces* places a *Spawn room* or a *Wool room*, *Zones* a
*Build zone* or a *Water lane* — each dragged out as a rectangle, the size it is drawn at — and *Markers* puts down
an *Iron cube*, a *Monument*, a *Core*, a *Control point* or a *Defence chest* with a click, centred on the block
clicked, or drags out a wall along the line from the block the drag starts at to the one it ends at, two blocks
thick at whatever angle that runs, which bends once corners are added to it (below). A chest placed beside a wall fronts away from it, and its rail turns it a quarter at a time. A
monument and a core are offered at two teams only; a control point belongs to nobody and is offered at any.
Each writes through `POST /map/{slug}/intent/pieces`, which places the piece and every image the symmetry draws
of it (`PlayPieceAdd`): a spawn goes to the first team that has none and faces the middle of the board, a team's
first wool takes its colour and every later one the next dye no wool on the board has, and a goal takes the
default structure and a control point a 7-block square pad. A room's marker stands at the middle of the rectangle,
moved half a block where the room is odd across one axis only, since a pad squares only on a marker whose two axes
share a parity (`WX3`). A map stating no teams takes the ones its symmetry gives — red and blue at two — with the first
piece placed, so every piece names a team the map has. **Only an orbit's authored image is picked**: the images
the symmetry draws of it are drawn dashed and fainter, a click on one picks nothing, and each moves, turns and goes
with its authored image. **A spawn or wool room placed where no ground lies also draws a rectangle of ground the size
of the room**, as an ordinary shape of the active layer, which Ground then reshapes like any other. A picked
piece's rail offers **Delete** in Layout, which takes the piece and every image of it out of the intent; the
ground a room brought stays, as the shape it is. Placing ends the tool unless Shift is held, as drawing does.

**A picked piece's rail carries its settings**:
a spawn's **Facing** with a turn, a monument's or core's **Name**, a monument's **Design**, **Material** and
**Height**, a core's **Lava footprint**, **Lava height**, **Casing**, **Height** and **Leak** with the casing and
the dig they imply, a wool's **Colour**, and a control point's **Name**, **Pad** (square or disc), **Taken by**
(hold or touch), **Capture time** in whole seconds and **Points** (`ObjectiveFields`, the one body both tools
show). Each is read from the intent by the piece's id and written through `PATCH
/map/{slug}/intent/pieces/{id}/settings` one setting at a time (`PlayPieceSettings`). What a unit shares every
image takes — a goal's structure is the same goal for every team, a control point's pad and capture the same
point on every image — while a name and a colour are set on the named image alone, and a spawn's facing turns its
images the way a turn does; a field put back to its default writes null. Under the settings a piece with a
stamp to switch carries a **Stamps** section, a box per stamp its kind has — a goal's marker, chest, kit pairing and
float check, a wool room's marker, chests and redstone line, a control point's marker, a build area's outline, a wall's bedrock —
each written as a setting under its `StampSwitches` word with a flag, and stored in the piece's `stampsOff`
(`docs/world-export/sketch-world-export.md` §5a). A monument made of gold for every team, and a control point
laid round:

Example: [`monument-material`](../examples/recipe/monument-material.json).

Example: [`monument-shape`](../examples/recipe/monument-shape.json).

**A room is picked whole before what stands on it.** A press on a room's building or its marker picks the room's
region the first time, as a click on a group picks the group before its member, and the wing or the marker under
the pointer once the room or something else standing on it is picked (`structuralAt`). A picked region, control
point, build area or water lane wears the transform box every rectangle wears, and dragging a corner or an edge
resizes it by whole blocks, the opposite side held (`PieceResizeController`); the release asks the piece route,
which keeps what stands on a region at the same fraction across it (below), and makes the longer side of a
control point's rectangle its size, from 3 to 15 blocks, centred where the rectangle is. A disc is drawn round
inside its box.

**A room's house is shaped where the room is placed.** Picking a wing of a room's building in Layout shows the
transform box on that wing and the round insert marker on its free walls, the gestures a dressed house takes in
Decoration (`RoomHouseController`): a corner or an edge drags to resize the wing, held to 5 blocks across and to
the room's region, and a press on the marker adds a wing along that wall, 5 blocks deep and shrunk to
fit the region, or says there is no room for one. The rail lists the wings with the room's own first, which stays;
deletes any other the rest still meet through; sets the picked wing's **Storeys**, **Roof**, **Ridge** and whether its
roof crosses the wing it meets; and dresses the room in a **House** — the **Map default** for its kind, a library house
copied onto it, or **No building**, the pad on open ground (`SketchRoomHouse`).

Every change writes the house whole through `PUT /map/{slug}/intent/pieces/{id}/house`, the room's wing first and
every other image of the room carried through the symmetry (`PlayPieceHouse`). A style left out wears the map's, and
a stated `null` is open ground. A spawn's house of two wings:

Example: [`spawn-house-two-wings`](../examples/recipe/spawn-house-two-wings.json).

**A room's doors are drawn on its house and placed by a shift-press.** While a wing is picked, each door the room
is built with is a bar on the outline where the stamper cuts it — on the free wall facing its way that holds its
place, nearest the line it was stated on — so a wool stating none shows the one its ground gives it. A shift-press
on a free wall adds a door there, centred on the block pressed, or takes away the one cut within 2 blocks of it,
and a room keeps at least one (`RoomHouseController`). The doors are read from `GET
/map/{slug}/intent/pieces/{id}/doors`, which answers them with `stated` false where the room states none, and every
change writes them whole through `PUT …/doors`, carried to every image of the room (`PlayPieceDoors`). A door on
the room's east wall, and one centred on its south:

Example: [`room-doors`](../examples/recipe/room-doors.json).

**A room's chests and monument seats are drawn inside its house and dragged into place.** While a wing is picked,
each chest stack of a wool room is a small square on its block inside the room's wing, and each monument seat of a
spawn room a small ring — filled for the seats the team's captured wools take, hollow past them. They are read from
`GET /map/{slug}/intent/pieces/{id}/interior`, which answers the cells as built, `stated` false where the house
states none (`RoomHouseController`). A drag moves one by whole blocks, held to the floor inside the walls, off the
pad and off the others, and the release writes the whole list onto the house through `PUT …/house`, so a room
stating none comes to state every cell it derives with the dragged one moved. Resizing the room's wing keeps each
stated cell on its block, pushed back onto the floor where a wall now stands over it.

**What a stamped chest holds is the layout's `loadouts`, by role.** `defense` fills every defence chest, and
`wool lower` and `wool upper` the two chests of each wool room stack; a role the layout does not state holds the
library seed's loadout (`docs/tools/library.md`, *A loadout is what a stamped chest holds*). A source states them
in its refinement as a list of stacks or a library name, and a role outside the three refuses the source.

Every cell is an `[dx, dz]` offset from the lowest corner of the house's first wing, and every other image of the
room takes the images of the cells. The route refuses two seats on one cell (`WX16`) and fewer
seats than the team captures (`WX17`), and the drawing goes back. A cell off the floor or on the pad is complained of
(`WX15`), and the derived cells stand in its place. A spawn whose first seat stands in the north-west corner of a 12-block room:

Example: [`house-with-monuments`](../examples/recipe/house-with-monuments.json).

**A wall runs through its corners, and bends at every one between its ends.** A wall states `points`, two or more
block corners in order, and is laid two blocks thick along every leg, the four blocks round each bend filled so
the band turns without a notch (`WallStructure.Line`, the one `Shape.Line` every line is laid by). In Layout a picked wall wears a square grip on each corner: dragging
one moves that corner alone, by block corners, and it snaps to the nearest point on a drawn shape's outline
within 3 blocks, so a wall run from shore to shore meets both. As on every outline the canvas draws, hovering a
leg offers a corner at its middle, which the press that adds it then drags, and a press on a corner that does not
move picks it, so `Delete` takes it out while two stay; a shift-press on a leg or a corner does the same at once
(`WallCornerController`). Every change writes the line whole
through `PUT /map/{slug}/intent/pieces/{id}/line`, and every image of the wall takes the line carried through
the symmetry (`PlayPieceLine`); a refusal puts the wall back. The seam rules ask a bent wall as the line between
its ends, which is the approach it bars (`SketchSeamCheck`, and the criterion `approach wall mouth`). A wall bent once on its way to (-6, 20):

Example: [`bent-wall-line`](../examples/sketch/bent-wall-line.json).

A build area placed by hand, which answers the id it was given:

Example: [`build-area`](../examples/sketch/build-area.json).

**Four tools draw, and one word decides what they draw.** Rectangle drags a box; polygon places vertices and
closes; polyline places points along a line and ends on `Enter`, leaving it open — it commits as a `polyline` of
radius 3 with a `solid` edge, a centreline the band is grown around, which the inspector then narrows to a wall
or widens to a lane; lasso traces freehand and closes itself, simplifying the trace at a four-block tolerance so
a big round blob arrives as about ten anchors rather than one per block — it commits as a polygon. Beside them sits the
operation, **Build** or **Carve**, wearing the colour the finished shape will take, so an armed carve cannot be
mistaken for an armed build. Two more tools read and cut rather than make: **measure** drags a ruler between
two points, the usual question being how wide a void gap is, and **split** slices the topmost shape it crosses
into two independent shapes. Every draw and every split drops the
tool back to select when it completes, with the new shape selected — unless **Shift** is held as it completes,
which keeps the tool in hand and selects nothing, so the next press draws again. `Escape` or `V` puts it down.

**The top two rungs wear the same box, and the third wears none.** A group and a shape are each drawn with
the **transform box** every surface in the studio uses (`docs/client/canvas-interaction.md` §5): four corner
anchors on the selection's own bounds, a grab band along each edge, drawn as a bar while hovered, that stretches or squashes that
one axis, and four rotate zones outside the corners. What a grip *does* differs with what it holds — an
group scales all its members proportionally, a rectangle moves the bound the grip names and snaps it to the
other shapes' edges, an outline moves every vertex and every Bézier handle proportionally, because "the same
shape but bigger" is not something point-by-point editing can say — but where the grips sit does not, so an
author learns one box.

**The points rung draws the points and nothing else**: a handle per vertex, a midpoint ghost on edge hover
that inserts a vertex where it is clicked, and a pair of Bézier tangent handles per vertex that round the
edges leaving and arriving — which is how an outline stops being rectilinear. No box, no anchors, no rotate.
That separation is what lets every box sit ON its bounds rather than offset outside it: an edge midpoint
carries no anchor, so the insert ghost has the spot to itself, and a corner carries no vertex handle, because
the rung that draws vertex handles draws no corners.

**A point is taken out with the key that takes a shape out.** Clicking a vertex handle picks it, and while a
point is picked `Delete` or `Backspace` removes that point and joins its two neighbours, where with none picked
the same keys delete the shape. A picked point belongs to the points rung: stepping up a rung, or picking
another shape, lets it go. The removal is refused, with a sentence in the overlay bar for a few seconds, where it
would leave a ring under three points or a path under two, or would fold a ring across itself — the refusals
`DELETE …/vertices/{index}` gives for an outline, with the same test for the fold. A removal renumbers the Bézier
`controls` and `anchor_heights` above the removed index, drops the removed point's handles and those of the two
points that now share an edge, and is one undo step.

**A grip's shape says which rung it belongs to, and its colour says what it is.** A square scales a whole
outline; a **disc is one point of it**, the size of the midpoint-insert ghost, because what that ghost offers
is another point of the same kind — the only difference between them is that the ghost is drawn in the
lighter accent, being a point proposed rather than a point placed. Both wear the accent, so nothing about
being drilled in is read off the colour: colour is left to say what a point IS — plain, picked for its own
height, or shift-marked in `--warning` as a surface-slope control.

A rectangle can be **promoted** to a polygon in place, keeping its id and therefore its group membership.
Selection can be rotated by a stated number of degrees about its own bounding-box centre, nudged a block at a
time with the arrow keys (sixteen with Shift), moved with snapping to other shapes' edges (Alt bypasses),
have its operation or its override flipped, or be deleted.

**Height is edited three ways.** The whole shape takes a floor and a thickness. A single selected vertex takes
its own height, which materialises the per-vertex array on first use. And two or three vertices shift-marked as
controls fit a plane through their stated heights and fill every remaining vertex from it — a ramp from two, an
aimed plane from three — rounding to blocks, so a slope reads as the neat straight steps of a staircase. Inserting a point on an edge renumbers the marked controls with the points, so each stays on the point it was placed on.

Six overlays sit above the canvas: **Shapes** (the draw primitives over the fused groups), **Mirror** (the
symmetry copies), **Chunks** (the 16-block grid), **Blocks** (the rasterized footprint — the exact cells an
export would fill), **Contours** (the height contours of the ground every group builds) and **Snap**.

**Blocks draws the footprint as stone until a phase paints it.** In Draw the browser rasterizes the board the
way `SketchRasterizer` does — every shape's cells, and each image of a group that mirrors, its shapes turned onto
that image and rasterized (`rasterizeBoard`) — and draws the cells as one pixel per block in vanilla stone's grey,
each block a fixed shade apart from its neighbours so the grid reads at any zoom with no line between blocks
(`stoneBitmap`). The finishing phases draw the server's paint in its place. Over the blocks or the height map a
group and a shape are drawn as outlines only, since a fill would tint the drawn half and leave its images
untinted beside it. An overlay a phase does not offer is not drawn in it: the Contours chip is kept as the author
set it and the contours come back in the next phase that offers the chip. A
read-only isometric preview draws **the world the export builds**: entering it posts the live layout to
`sketch/columns`, which runs the real build and answers every column's solid runs, and the browser meshes
those into triangles. So the picture carries the terrain's own materials, the ground the modifiers left,
the structures stamped on them and the goal markers hanging over the build ceiling — none of which the
browser can derive. It rotates in 90° steps and disables itself where WebGL is unavailable.

**The picture is looked at, not rebuilt, however it is moved.** The wheel zooms it at the pointer, from the whole
board up to forty times closer, and the canvas readout says by how much, 100% being the whole board; a drag pans
it, and a double-click shows the whole board again, as zooming all the way out does. The pan is a shift of the
point the camera looks at, along the ground and kept over the board, so a quarter turn keeps the same place in the
middle of the picture. Each of these redraws the mesh in hand — it is handed to the GPU once, when it arrives —
so none asks for a build, and the 2-D board under the preview keeps the zoom and pan it had.

**In the preview a layer is taken off by its eye in the sidebar's layer list**, the same eye that hides it in
2-D, because what an author wants of a picture of a stack is to take the deck off and look under it; the
preview's overlay bar holds only the turn. Every run in the payload says
which layer drew it, so hiding one is a filter over what the browser already holds rather than a second build
— and the faces are re-meshed against the board actually shown, so a gallery under a hidden deck gets its top
face rather than reading as roofed by something no longer there. **A run belongs to a layer by where it
starts**: the painter writes several runs inside one span, a stone core and the bands over it, and every one
of them begins inside the span that made the ground. A run beginning outside every span is a structure
standing on the terrain rather than being it — a house, a tree — and belongs to no layer, so hiding the
ground a house stands on does not take the house with it. A hidden layer **stays hidden across an edit**, and
one the author deletes is gone from the list and from the hidden set.

**Height is why it works this way.** A column's top is settled by the rasterized ground, by what an
erected shape says about levelling, raising or sinking, and by the modifier stack run over both — and only
the first is knowable client-side. A preview that extruded each shape to its own thickness drew stage one
and called it the answer, so a mesa read at its own thickness and a hillside read as a plate. Asking the
server is what makes the one view that exists to show height show the height model.

The build is the cost, not the payload: on a full board it is around a second against forty milliseconds to
read the columns back out. Nothing is drawn in 3-D, so the fetch happens on **entering** the preview rather
than on every edit — the view swaps at once and fills in when the columns land. Rotating redraws the mesh
already in hand, and re-entering an untouched board draws it again rather than rebuilding. A play piece written
— placed, moved, turned, resized, a wall's corner dragged, added or taken out, a house or its doors changed — touches the board too: it
changes the intent rather than the layout, so the mesh is let go of on every piece write and the next entry
builds again.

**A rectangle or an ellipse becomes a solid in the inspector.** The rectangle tool draws the footprint, and
the **Form** row of the shape's inspector reads a rectangle or an ellipse as a box, cylinder or sphere, converting between the two in place (the radius is half the shorter side), or back to
*Ground*. A solid's rows are its numbers: Height (box, cylinder), Floor, **Turn**, **Tilt** and **Sunk**; Terraform offers *Hold* (the solid's
default), *Follow* and *Ride*. The canvas draws a solid as its footprint, a turned box turned, and a turned box moves
but offers no resize grips, since its bounds are not its footprint.

In Ground the sidebar carries the active layer's settings — its name and its base Y — and the group→shape tree; the
inspector on the right edits whatever is selected. Which layer is active, and which layers there are, is
the strip's alone: a layer is switched where it is drawn on, so the sidebar states what the layer **is**
rather than offering a second list of the same rows.

### Terraform

One step, and the phase that turns the flat ground Draw made into terrain. It edits one thing, the layout's
**modifier stack**: terraform operations run over the built ground in list order, each inside its mask, so a
modifier changes the ground as the ones before it left it. The left panel lists the drawn shapes and the stack,
the dock holds one tool per operation, the picked modifier takes the inspector, and a strip at the canvas foot
steps the ground through the stack.

**The dock offers the operations in five families.** After Select and Move come four flyout groups, each showing
the operation last picked from it and a chevron that lists the rest: *Ground* (Mound, Hollow, Level, Butte,
Spire), *Lines* (Ridge, Scarp, Canyon, Profile, Road), *Water* (River, Coast), *Texture* (Roughness,
Lumps, Shatter, Gullies, Warp) and, in a group of its own, *Carve* (Tunnel, Chamber, Shaft).
Picking an operation arms its tool, `modifier:<op>`. Each operation has its own glyph, drawn as a profile or a plan
of the ground (*Icons*, below).

**A modifier is added by tracing its mask.** Pick an operation in the dock, press on the board, drag round the
ground it should shape and let go: the trace is simplified to the points at its real bends and becomes the new
modifier's mask, and the new modifier is picked. Releasing with Shift held keeps the tool in hand for the next
one. *Add an outline* in the inspector (*Add a line* on a modifier whose mask is lines) arms the picked
modifier's own tool, and the next trace joins its mask.

**The line operations trace an open run.** Ridge, Scarp, Canyon, Road and River are dragged as a line rather than
an outline, and the release keeps the run simplified with Douglas–Peucker at the same two-block tolerance. The
mask area is `{ "type": "polyline", "vertices": [[x, z], …], "radius": 3 }`: the band the operation works in reaches
`radius` blocks to either side of the run. A drag that travels under three blocks is a misfire and adds
nothing. Every other operation traces an outline, as above.

**With Select in hand the board edits masks the way Draw edits shapes.** Every mask is outlined; a press inside
an outline picks its modifier, the smallest outline winning where they nest, and a press within half a line's
width of it picks that, and a drag moves the whole mask. The picked mask carries a grip on each point, and
hovering an edge offers a new point there, which the press that adds it then drags. A line has no edge from its
last point back to its first. A press on a grip that does not move picks that point, and `Delete` takes the picked
point out while an outline keeps three and a line two; with no point picked, `Delete` removes the picked modifier. The picked mask is drawn bold and its images
under the map's symmetry dashed, a line with its band faintly beside it, and a modifier switched off is drawn faint.

**The left panel lists the shapes above the stack.** *Shapes* has a row for each drawn shape that is ground (a
carve has no ground of its own) with its kind and size, and the relation the modifiers have to it, set from the
row: *Follow* (the modifiers reshape it with the land around it, the default), *Hold* (`relief_scope` `hold`: it
keeps its own height and the modifiers leave it out) or *Ride* (`relief_scope` `ride`: it keeps its form and
moves by the median change the stack made to the ground under it). A shape that states a `height_mode` shows
that mode in place of the choice, because it already meets the stack by its own statement. Setting a relation is
the bridge's `setReliefScope`, so it is one undo step and the contours answer it.

**Below it, the stack is in the order it runs.** A row is the operation's icon, which names it on hover, and the
modifier's name across the rest of the row; picking it opens the modifier. Its own buttons, shown on hover or when
picked, *Move up*, *Move down* and *Switch off*, which keeps its numbers and leaves it out of the build. The inspector
heads with what the operation does and edits its name, its numbers two to a row with its mode and *Soft rim*, and the
seed of an operation that reads one. A number the operation works out for itself when it is not stated — a Level's or Butte's or Spire's *Top*, a
Coast's *Sea level*, a *Floor*, a *Heading* — takes its own row, reads *Auto* while empty and
says under the box what it takes then (*Auto: the median ground plus 12.*). *Soft rim* is a number with a default, 0,
a hard edge, never an empty box. The width over which an operation eases into the ground around it is its *Skirt*,
in blocks, on every operation that has one. The eye in its header is the row's eye, the one switch. Its *Area*
section, with the glossary's *area* behind its `?`, counts what was traced — *Acts inside 2 outlines.* — with *Make
symmetry copies* for whether the map's symmetry copies it, and the canvas draws the picked modifier's area in its own
colour over a halo while the others fall back. A field's unit — blocks, world y — reads after its label, and a `?`
beside it opens help only where the label cannot say what the number does. Every edit, on the canvas or in a panel,
is one undo step.

**The inspector carries every operation's numbers.** Each operation has the fields the table under *The modifier
stack* gives it; Scarp adds a *Raised side* choice (the side of the run, walking along it as it was traced), Profile
its *Steps* and Roughness its *Sizes* as sections of their own, and an area with lines has a *Line width* field for
each line, twice its `radius`. A Butte and a Spire have the *Rough edge* of each outline there. *Excluded shapes* lists the drawn shapes as checkboxes:
each ticked shape's columns are left out of that one modifier (`mask.leaves`), which is how one Mound spares a
plinth that the rest of the stack still shapes. *Changed N columns* under the operation's description is how many
columns the modifier moved, read from `POST …/sketch/modifiers/changes` with the live layout after the same pause
the contours wait for; where the studio cannot answer, the line is not shown.

**The step strip reads the ground part-way through the stack.** At the canvas foot, in 2-D and in the 3-D
picture alike, a range labelled *Modifiers shown* runs from 0 to the number of modifiers that are on, and its
readout says how many of them the board shows and the one it ends on — *14 of 20 · up to lumps-2*, or *shapes
only* at 0. Releasing the thumb sets the step, and the
bridge adds `?step=N` to the contour overlay's read (`sketch/relief?heights=true`) and to the 3-D read
(`sketch/columns`), so both show the ground after the first N modifiers that are on. The last step is the whole
stack and sends no `step`. The step is a view, not an edit: it is not saved and not an undo step, a switched-off
modifier or a deleted one that leaves it past the end returns it to the whole stack, and leaving Terraform does the
same. So does an edit to a modifier the step does not reach — a new one traced, an outline added, a number
changed — since it would change nothing on show; an edit at or before the step keeps it. Short of the last step
the strip is drawn in the complaint colour, and **Show all** returns it to
the whole stack.

**What the stack built is on the board as a shaded height map under contours**, on by default in this phase
and offered as the *Contours* chip in every other. `POST …/sketch/relief?heights=true` returns each group's
built surface (`SketchRasterizer.BuiltSurfaces`): the highest top of each column it forms, read off the build's
own columns with every layer stacked and every modifier run, as one block height per cell of the group's box
with the lines traced half a block above each top. The ramp runs dark-low to light-high over each group's own
range, and the group fill stands down underneath it.

**Icons.** The dock, the list and the inspector draw each operation with a `terrain-*` glyph (`terrain-hill`,
`terrain-ridge`, `terrain-river`, …) from `wwwroot/js/studio/icons/terrain-icons.js`, a hand-written script that
registers them into the vendored lucide set after it loads. `tools/vendor-icons.mjs` generates the vendored file
and leaves that script out of its scan.

#### The modifier stack

**The stack runs inside the build every read takes.** `SketchTerraform.Run`, called from
`SketchRasterizer.RasterizeColumns`, runs every modifier not switched off over the top of each column among the
layers that are not things, as a world y, so a Level's height and a Hollow's floor are heights a player would
read off `column`. The contours, the paint, the 3-D preview, the export and `column`, `transect`, `slopes` and
`walk` all answer it. A column holds, and no modifier moves it, under a play room, under a shape whose
`relief_scope` is `hold`, under a `level` shape and where a held line's lofted side raised or cut it. A mesh
is moved, by a share that fades in from held ground (*A polygon stating `points` is a mesh*). A `raise`, `sink`
or `drape` shape rides, and so does one
whose `relief_scope` is `ride`: it moves with the change the stack made to the ground under it (*Groups and
layers*).

Eighteen operations run. Mound, Hollow, Level and Roughness are ported from pgmvox's ground layer
(`pgmvox/document/layers.py`, `_ground_layer`), Shatter from its broken-ground primitive (`pgmvox/geom/shapes.py`,
`shatter`), and the other thirteen from its landform library (`pgmvox/ground/landform.py`), where each takes a
centre and a radius that the mask supplies as its centroid and `scale`:

| `op` | The screen calls it | What it does to each column inside its mask | Its numbers |
|---|---|---|---|
| `mound` | Mound | raises it by `rise × (1 − e^power)`, `e` 0 at the mask's deepest point and 1 at its rim | `rise` 8, `power` 1.6 |
| `crater` | Hollow | lowers it to a bowl `floor + slope × max(0, e × scale − flat)`, the seam rounded over `melt` blocks | `floor`, `flat` 0, `slope` 1, `melt` 0 |
| `level` | Level | holds it at `top` out to `inner` and eases it back to the ground by `outer`, both in the mask's units | `top` (absent: the median of the ground it holds), `inner` 1, `outer` 1.5 |
| `noise` | Roughness | adds each of its `sizes[]`, `{cell, octaves, rise}`, as value noise from `seed` | `sizes`, `seed` |
| `ridge` | Ridge | raises it by `rise × (1 − e²)` along a `polyline` or the spine of an area; the outline may be `rough` | `rise` 8 |
| `butte` | Butte | holds it at `top` out to the mask's rim, then a cliff `cliff` blocks wide and a talus apron `talus` blocks wide from `apron` of the way up the cliff down to the ground; only lifts, and the cliff and apron lie outside the mask | `top` (absent: the median ground inside + 12), `cliff` 1.5, `talus` 6, `apron` 0.3 |
| `spire` | Spire | raises it to `base + (top − base) × (1 − e)^(1 / taper)`, `base` the ground at the mask's centroid; only lifts | `top` (absent: the median ground inside + 20), `taper` 1.6 |
| `scarp` | Scarp | on a `polyline`: lifts the ground on the `side` hand (1 right, −1 left, walking along the line) by `height`, rising over `cliff` blocks on the line, and eases the other hand up by `apron` of `height` falling to nothing over `talus` blocks; the lift ends at the mask's edge | `height` 6, `side` 1, `cliff` 2, `talus` 5, `apron` 0.3 |
| `canyon` | Canyon | on a `polyline`: cuts a floor `bed` of the half width across, `depth` under the ground the line follows, its walls climbing to the rim as the distance across to the power `wall`, in steps of `ledges` blocks when it states any; only cuts | `depth` 12, `bed` 0.35, `wall` 2.5, `ledges` 0 |
| `river` | River | on a `polyline`: cuts a bed `depth` under the lowest ground across its channel that never climbs, held level in reaches and stepping down in falls (two blocks or more, after ten of reach, and sooner wherever holding would stand its water above its banks), water an earlier modifier left being ground at its surface so a river leaving a lake leaves at its level; on a line the symmetry runs back onto itself the bed holds one level the whole way, a canal; banks climb from the water by the river's depth over `bank` blocks and on at a block a block to higher ground, so a river below its banks runs in a valley rather than a slot; **makes water** | `depth` 2, `water` 1, `bank` 4 |
| `road` | Road | on a `polyline`: grades the ground along it to climb or fall no more than `grade` blocks a block, its ends holding the ground they stand on, level across the mask's width with shoulders easing into the ground over `shoulder` blocks | `grade` 0.25, `shoulder` 4 |
| `gullies` | Gullies | in an area: cuts `count` grooves running outward from its centroid between a quarter of `scale` and `scale`, each up to `depth` deep, bent by `wander` and narrowed by `sharpness`; only cuts | `count` 8, `depth` 3, `wander` 0.9, `sharpness` 3 |
| `warp` | Warp | resamples the ground inside at positions shifted by noise, up to `amount` blocks, in swirls `cell` blocks across | `amount` 6, `cell` 24 |
| `profile` | Profile | on a `polyline`: sets the ground by its distance from the line. Out to the first step the floor is the ground, or `floor` where stated; each of `steps[]`, `{start, end, rise}` in blocks out, eases from the level before it to `rise` over the floor and holds there beyond, so the first cliff rises out of the floor and never cuts it. The nominal floor a `rise` counts from is `floor`, or the median ground along the line. `talus` lifts the floor over that many blocks before the first step by `apron` of its rise, a `rough` line moves the edges of every step and of the band, the farther from the line the more, and `side` (1 or −1) keeps one hand of the line. The last step's plateau holds to the band's edge and stops there, so a Profile wants ground at that height behind it — land drawn that high, or a Level, Butte or Mound under the band's far side — or a `cut` Profile carved into higher ground; drawn over low ground with nothing behind, each edge is a free-standing wall | `steps` (absent: two, from a quarter to two fifths and from three fifths to three quarters of the half width, rising 6 and 12), `talus` 0, `apron` 0.3 |
| `coast` | Coast | in an area, the sea: the floor falls from the shore `slope` blocks a block to `depth` under the surface; outside, the land within `shelf` blocks eases down to a beach one over the sea, low land beside it lifted to the beach; **makes water** | `level` (absent: one under the ground a tenth of the rim stands at or below), `shelf` 10, `depth` 6, `slope` 0.35 |
| `lumps` | Lumps | in an area: strews up to `count` lumps whose middles fall inside it, each a hill on an ellipse `across` blocks long, its short axis `stretch` of that, turned at random or within 25° of `angle`, its foot as `rough` as the modifier states, `heights` blocks high and falling as `1 − e^power`; overlapping lumps add; only lifts | `count` 12, `across` [6, 16], `heights` [2, 5], `stretch` [0.5, 1], `power` 1.8 |
| `shatter` | Shatter | breaks the ground inside into pieces about `cell` blocks across, their seams bent up to `wander` blocks; each piece is lifted or dropped up to `amount` and tilted up to `tilt` blocks a block, and within `gap` blocks of a seam the ground is cut up to `depth` into a cleft | `cell` 10, `amount` 3, `tilt` 0.25, `gap` 1, `depth` 4, `wander` 3 |
| `tunnel` | Tunnel | on a `polyline`: **carves** a passage twice the line's `radius` across over the floor its points state — a point's third number `[x, z, y]` is the floor there, the floor runs straight between two points that state one, and an end without one stands on the ground there — so a level mouth is two points of one height and a dip one lower point, as wide at each place as the `rough` of the line says. The line itself bends with a `bend`, which moves the points sideways and keeps their floors. The default `brush: boulder` cuts the passage as a boulder of air every block along the line, each its width and its corners moved by up to a quarter, so its walls and roof are lumpy; `tube` cuts a smooth tube whose axis runs 0.45 of its radius over the floor. Where the roof would be thinner than `cover` blocks it is cut open to the sky: `tube` judges each column by its own roof, and `boulder` opens a column only where its boulder is thin at the middle and the column is thin too. So it enters a rising hill as a cutting and is never shut, and within `mouth` blocks of an end it is open whatever its roof, so a tunnel that ends under a hill stays roofed unless a mouth is stated | `cover` 3, `mouth` 0, `brush` boulder |
| `chamber` | Chamber | in an area: **carves** a dome `height` high over its `floor`, falling to the rim, its wall as `rough` as the outline, never nearer the surface than `cover` | `floor` (absent: `height` and `cover` under the lowest ground inside), `height` 6, `cover` 3 |
| `shaft` | Shaft | in an area: **carves** a well from its `floor` up to the sky, a `ladder` up the south wall of the drawn shaft, which every copy turns with it. `ladder reached` complains where more than one block of air lies under the ladder | `floor` (absent: 16 under the lowest ground inside), `ladder` true |

**Which masks an operation reads.** Scarp, Canyon, Profile, River and Road read a `polyline` and nothing else; Butte,
Spire, Coast, Lumps and Gullies read a rectangle, a polygon or an ellipse; Shatter reads those and the board;
Ridge reads those and a line; Warp reads any. An operation
handed an outline it does not read changes nothing and raises no refusal. Mound, Hollow, Level and Roughness read
every kind, a line included: their distance `e` is measured from it. Canyon, River, Road and Tunnel follow a line as
the centripetal Catmull-Rom curve a polyline is drawn with, not as straight segments. Heights an operation states
(`top`, `floor`, `level`) are world y in the unit of a column's top: a Level at `top` 12 and a Coast at `level` 12 meet flush. A
range (`across`, `heights`, `stretch`) is `[least, most]`, one number standing for both.

**A Butte, a Spire, a Ridge, a Profile, a Tunnel and a Chamber read a `rough` edge from each area of their mask**:
`{"cell": 8, "share": 0.12, "seed": 3}`, the words of a line's edge (*Shapes*). `share` is a share of the distance from
the middle, so the edge of a butte 10 blocks across its half moves by about 1 block at a share of 0.1. An area without `rough` has
a straight edge, and any other operation refuses it.

**Lumps state `rough` on the modifier**, beside `across` and `heights`, since the area only says where they are strewn: each lump has the
edge, a share of its own size.

An ellipse is measured in its
radii here and from the shore in a pool, so the same ellipse gets another edge in each: here a long one moves farther at
its far ends than at its sides.

**`seed` is a field of the operations with noise of their own**: Roughness, Gullies, Warp, Lumps, Shatter,
Tunnel, Chamber and Shaft, 1 where it is absent. It strews the Lumps. A `rough` edge has its own `seed`.

**Every modifier states the same five things around its numbers.** `id` is what the list and every read name
it by. `name` is what the author calls it. `off: true` switches it off and keeps its numbers. `mode` keeps half
of the change: `lift` only what raises, `cut` only what lowers, and absent both; a Hill with a negative `rise`
and `cut` is a dish of its own shape. `soft` fades the whole change in over that share of the mask, measured
in from its rim.

**A mask is one or more areas, and the map's symmetry fans them.** An area is a `rectangle`, an `ellipse`, a
`polygon` or a `polyline` in the fields of a ground shape (*Shapes*, above), its curved edges included, or the whole
`map`, which states its `type` alone. Its distance `e` is
0 at its middle or deepest point and 1 on its rim, and `scale` is how many blocks one unit of `e` spans: the larger
radius of an ellipse, the deepest point of a polygon. A line is an open polyline: its `e` is the distance to it over
its `radius`, so `e` is 1 at `radius` and `scale` is `radius`, and the operations that vary along a run
(River's fall, Road's grade) read the arc length of the nearest point on it, and Scarp the hand a column lies on.
With `mask.mirror` (the default) each area also stands at its images under the map's symmetry, through
`PgmStudio.Geom.Fold`; an image that falls on an area the mask already holds, as a centred ellipse does under a
half turn, counts once. A Scarp's image lifts the mirror image of the ground its original lifts, so a line lying
on a mirror axis is two areas, one lifting each hand. A line some image carries onto itself run backwards — one
crossing a mirror, or through the centre of a half turn, its points drawn as their own images
(`Fold.RunsBack`) — **runs both ways** (`MaskArea.RunsBothWays`), and a River on it is a canal: one level
for the whole run, under the lowest ground anywhere along it, so the bed reads the same from either end and a
river down the middle of the board is as fair as the map. A River lying *along* a mirror is its own image run
the same way, and falls. **An image carries the same noise and the same pieces as the
area it is an image of**: every operation that reads noise or scatters by seed reads it at the point of the drawn
area the column is the image of (`MaskArea.ToDrawn`), so a Roughness, a Lumps or a Shatter is as fair as the map.

**An outline that lies on its own image reads one part of itself for all of it.** The `map` outline does, and so does an
ellipse round the centre of the map, with `mask.mirror` or without (`MaskArea.On`). Only the turns that keep the
outline count: an oblong on a quarter-turned map repeats after a half turn, and its quarter turn is a second area. Where
a Hill's or a Hollow's areas overlap, `join` adds them: 0 keeps the larger change, and above 0 they sum as a
p-norm, so the saddle between two hills fills into a ridge. Any other operation keeps the larger change of its
areas column by column.

**A carve cuts the built world, after the paint, and keeps the ground over it.** Tunnel, Chamber and Shaft move no
column's top, so the stack passes over them — they read no step and count no changed columns — and the world build
cuts them in list order once the painter has finished the ground (`CarveReader.Of`): a cave's walls are the
theme's fill, and the relief over it stays.

**A carve is one piece an image.** The carve is `carve:<id>` after the modifier's id (`carve:2` for the second carve
where it states none). Each is cut in the frame of its image by `CarveRecipe`, and each is a step of the build record,
so the record and the stage worlds say which carve emptied a block.

**A carve never cuts what is held.** The masks of its recipe leave water, lava, the block under water, bedrock and a
course another piece holds, so a tunnel runs under a monument. A wool room's or a spawn's
protection holds its whole column, since its region runs from the world's bottom to its top and no enemy could
cross a tunnel there.

**A carved cave is bare, and paint rules dress it.** A rule's mask names what the carves opened by `"of": "carve"`, or
one cave by its modifier's id. A floor is the block whose `above` side is that air; ore is stone `around` it; mushrooms
and hanging stone are rules that lay into the air, held by `ground` above and below. A shape that states its own
material keeps it under a cave, as it does under the sky. The sketch's 3-D view draws the ground's top and so does not
show a carve; `render/eye`, `column` and `transect` read the built world and do.

Example: [`dressed-cave`](../examples/look/dressed-cave.json).

**Snow is a block like any other, and paint rules lay it.** Block 78 with the data 0 to 7 is one to eight layers. A
rule takes `air` with `ground` below, a `height` for the snow line and a `path` mask to spare the roads. A rule with
`ground` `beside` within 1, 2 or 3 lays deeper snow beside a step, and states first, since a block with snow is no
air for the next rule. A rule that asks no `ground` above within 16 lays none under a deck or in a tunnel. A rule
`of: "house"` below lays it on roofs, and a ground rule that asks no `house` above within 16 lays none in a house
drawn from blocks or under its eave. Plants stated before it keep their place.

Example: [`snow`](../examples/look/snow.json).

**River and Coast make water, and the world build fills it.** Each wets the columns it cut and states the
height its water surface stands at: a River's channel stands at its bed plus `water`, a Coast's sea at its `level`. A wet column is dry again where a later modifier raises its ground to the surface
or above, so the stack answers only the cells that hold water at its end (`SketchRasterizer.WaterOf`), cached with the columns so a read of the water and of the ground
cannot disagree. Each cell answers its surface and the id of the modifier whose water it is (`WetColumn`). The world
build hands that map to the decoration pass, which fills it before any piece is placed and
through the routine a `basin` fluid uses (*Decoration*): each wet column takes water from its ground top up to the
block under its surface, writing only into air. Water is therefore part of the world every read sees — `sketch/columns`, `column`,
`transect`, the export and the walk's swim set — and a later River over the same columns replaces the water, and
the ownership, of an earlier one. The cells carry the fan of the map's symmetry already, so nothing is mirrored a
second time.

**Water only fills.** A river, a coast or a fluid lays no bed and no beach: the ground under and beside it keeps what
its theme laid. A paint rule colours both, with a mask `blocks` that names the water by its `of` (*A paint rule is a
material, an outline and masks*).

**No grass lies under water.** Grass, podzol, mycelium and farmland under a fluid take the first block below them that is none of these, and dirt where
there is none. A block under a building turns to dirt instead, since a house has no theme to show. Lava counts as
water does, and a paint rule that would lay grass under either lays that first block instead.

**Water that runs off the ground falls.** A wet column with a side that has no ground — a cell no layer built
terrain on, the board's edge or a hole in it — pours a column of flowing water (id 8, data 8) into the cell past
it, from the block under its surface down through air to the lowest floor of the ground the board built, and stops
on whatever stands in its way. A River drawn out to the edge therefore ends in a fall rather than a wall of
still water. Only the stack's water does this; a placed `basin` or channel piece meets the void as a
wall, and the falling columns are in the void, so no read-back counts them as the water's cells.

**Water that touches is one body, and the stack settles it before it answers.** A body is one modifier's water at
one surface, so each reach of a River is a body and its falls stand. Where a River crosses a Coast, or any two
bodies meet at different surfaces, the lower takes the higher as far as its own wet columns reach, so the junction
stands at one level rather than a step of water hanging over a channel, and each column that takes a surface takes
the modifier it came from with it, and with that modifier's bed. A River reach above that River's lowest one is a
fall rather than a level: it spills into the water it meets and raises nothing, so a stream run down a fell into a
tarn leaves the tarn at its own level and keeps its own falls. Then every dry column beside
water is raised to that water's surface, so no water stands over its bank where a later modifier — a Roughness,
a second body's cut — left the bank lower. Both run after the whole stack, whatever order the modifiers take.

**A mask can leave shapes out.** `mask.leaves` is a list of shape ids: the columns of those shapes, and of their
images under the map's symmetry as a held shape's are counted, are out of that one modifier's run, so it neither
moves them nor reads them (a Level's median ignores them). Every other modifier still shapes them, which is what
separates `leaves` from `relief_scope: hold`. An id the document does not hold leaves nothing out.

**The stack can be read a step at a time.** `?step=N` on `POST …/sketch/relief` and `POST …/sketch/columns`
reads the bare ground after the first N modifiers that are not switched off, before its fixes: 0 is the shapes alone. The
count of them all, or a number past it, is the finished ground, which `columns` answers with everything standing on it. `POST …/sketch/modifiers/changes` takes the layout and answers
`{ "modifiers": [ { "id", "columns" } ] }`, one entry per modifier in list order: how many columns its own run
moved, a column counting when its top, rounded to a block, differs from what the modifiers before it left. A
modifier switched off, or a word this build does not know, answers 0. The stack runs once for all the counts.

Example: [`modifier-stack`](../examples/sketch/modifier-stack.json).

### Theme

One step: the map's paint, picked and placed. A theme is not authored here — that is the library's, and
`library.md` is where a part, a material and the fourteen material kinds are written out. This phase takes
one of the board's themes in hand and puts it on the ground.

**The board's themes are a strip at the foot of the canvas**, above the dock,
because a theme belongs to the board rather than to the phase and every click in the phase is addressed to
whichever one is in hand. Clicking a swatch takes it in hand; clicking it again puts it down; `[` and `]` step
through the registry with the empty hand as one of the stops, so one pair of keys reaches every theme however
many there are. The strip is labelled *Themes*, each theme a bordered pill, and the map default carries a
*default* badge inside its own. The trailing `+` opens the inspector's **Add from the library** panel,
which takes the column while it is up: a library theme copied in lands as a snapshot under its library name,
and the snapshot records the row it came from (`themeSources`, keyed by the board's theme id). That note is
what a second copy of the same row matches by, so copying it in again refreshes the copy it already made
rather than defining a second theme beside it — and it holds whichever of the two has since been renamed,
where a match by name would have made a renamed pair into two themes with nothing saying they are one. A row
the board has a copy of is badged with the name that copy carries, and its action reads **Update** rather
than **Add**.

**With a theme in hand the canvas is a brush**, and the modifiers are read against what is held rather than
against the grouping. A click paints the shape under it and puts the brush down, leaving that shape selected;
`Shift` held keeps the brush in hand for the next stroke; `Ctrl`+click widens the stroke to every shape the
group holds; `Alt`+click lifts that shape's own theme back into the hand. A click on no shape puts the brush
down too. There is no apply button and no
scope control — with an empty hand the usual selection rule applies unchanged, and the tree reaches a group
either way. A shape carries the assignment (`shape.theme`), a group stroke writes it to every member, and a
cell that carries none falls to the map default, so the resolution is shape, then map. `Escape` puts the brush
down — a thing in hand is the first thing it lets go of — and so does leaving the phase.

**The inspector says what is in hand, what the selection carries, and — with neither — what the board falls
back to.** Theme, badged **in hand**: where the theme was copied from and whether it still says what that
row says — the row is read and the two documents compared, so a snapshot that has been edited on either side
says so instead of reading as current — the sample plateau the theme finishes, and **Delete**, which takes it
off the board. A theme is edited in the library, never here. Selection: what that shape or group is painted
with, `mixed` where a group's shapes disagree, and **Unpaint**. Map defaults, when nothing is selected and
nothing is in hand: the default theme, the board's biome and the two room shells, in one section rather than
two. **Every row there is one library row bound to
the whole board** — the same statement four times over — so each row carries its own button through to the
library that holds it and each says what it is bound to by name. The pictures are the library's, and a section
describing what the board falls back to is a list of bindings rather than a gallery — no row of it draws what
it is bound to. The order is the order a column is built: the paint under everything, the tint over it, then
the finish stamped where a room stands.

**The paint rules are a list in the sidebar, under the groups, and the picked one is the inspector.** The list
(`SketchPaintRuleList`) holds the board's `paint[]`, a lower row over a higher one, each row a rule's name with
the same tools a modifier row carries — *Move up*, *Move down* and the eye that switches it — shown on hover or when
picked; under each name stands what the rule paints, *ground, houses left out*, *house mill: wall* or *tree oak: crown*, and for a rule on the
ground what the last paint gave it, *claims 1,240 columns*, or in the complaint colour *claims
none* and *claims none: a later rule lies over it* where the rules under it in the list cover all it lays; hovering a row tints its
columns on the canvas. *+* adds a rule at the end and opens it, and how the rules lie over each other is the section's help, behind
the `?` beside its heading, as the glossary's *mask* is behind the inspector's *Mask* heading.

**Picking a rule closes any group or shape and opens the rule's inspector (`SketchPaintRuleInspector`).** It holds its *Name*, with the eye in its header; its *Material*, a block or a library
pattern, reading *Choose a material* until one is picked; its *Ground*, all of it or that of one of the map's
modifiers, with the *Smallest patch*, the fewest connected columns the rule lays on; and its *Masks*, one section each,
added and deleted by hand. The list and the inspector write through `SketchPaintRuleSet`, so
every edit replaces the list in one undo step and the Blocks overlay repaints.

**A paint rule is a material, an outline and masks.** The rules lie after the caves and the water, in the order of the list, a later one
over an earlier one. The bed of a river is ground like any other.

Example: [`scree-shore-and-adit-paint`](../examples/sketch/scree-shore-and-adit-paint.json).

**A rule may state a `biome`, with a `material` or without one.** It takes the form of the map's biome, so `{"kind":
"solid", "id": 4}` is a forest. Its columns take that biome, and the others keep the map's. A column takes it where the
masks hold at a block the rule reaches, so under water, under a tree and on a shape with a `material` of its own too.
A column without ground, such as one under a crown over the void, is asked at its lowest course, 0. A
rule on a hall or on a thing painted by its id takes none. The inspector offers the biomes of the library. A rule with neither `material` nor `biome` is refused, so the editor switches a new rule off until it has one. A rule whose biome no column takes raises a complaint.

**The `outline` says on which ground a rule lays.** It is a `rectangle`, a `polygon`, an `ellipse` or a `polyline`, whose
line is curved through its points, and it is set on every image. `{"of": "beck"}` takes the outline of a modifier or a
place. Without an outline a rule lays on all ground whose shape states no `material`. With one it also paints the shapes
that state theirs.

**A `polyline` states a `radius`, half its width, and may state its `ends`.** They are `square` where nothing is stated,
`round`, or `tapered`, which is 0.35 of the width at both ends and all of it in the middle. A line wanders by `POST
…/sketch/shapes/{id}/bend`, which takes the id of the rule.

**`"label": "path"` makes the painted ground a path.** The path checks judge it, pieces keep three blocks off it, a building may end it but
not stand across it, and snow and plants stay off its whole width. The read `path` walks its line, and the checks along a line are silent
for a path drawn as a polygon. A path owns no block: its blocks are the ones it coloured and no later piece took.

**A placement line keeps things off painted ground.** A line with a `blocks` mask that names the rule by its id in `of`, with
`not`, refuses a tree or a rock there, as before a monument. Without it a rule is a finish, and trees and houses stand on it.
The line takes no `side`.

**The `masks` say which blocks of that ground it lays, and all of them have to hold.** A rule lays the top block, unless
a mask says where else: `depth`, or `blocks` with a `side`. A mask without a side, or one with `not`, only takes blocks
away. Both `from` and `to` are included, and either may be left out.

| `kind` | asks | other fields |
|---|---|---|
| `depth` | how far down the ground the block lies, the top one being 1, as far as the first gap | |
| `height` | its y | |
| `slope` | the degrees of the ground's top, also for a block inside a cave | |
| `blocks` | which block stands there or near it, or whose | `blocks`, `groups`, `of`, `side`, `within`, `not` |
| `cell` | a number from 0 to 1 drawn once for each cell | `seed`, `cellSize`, `jitter`, `warp`, `rise` |
| `voronoi` | how many blocks it lies from the seam between two cells | `seed`, `cellSize`, `rise` |
| `noise`, `turbulence`, `electric` | the noise there, from 0 to 1 | `seed`, `scale`, `octaves`, `rise` |
| `checker` | 0 on one square of a checkerboard and 1 on the other | `cellSize`, the side of a square |
| `stripes` | where it lies across one stripe and its gap, from 0 to 1 | `cellSize`, the width of both; `angle` in degrees, at 0 running along z |

Examples: [`mask-checker`](../examples/mask/mask-checker.json), [`mask-stripes`](../examples/mask/mask-stripes.json) and, for a rule with a biome, [`swamp-shore`](../examples/look/swamp-shore.json).

**A `blocks` mask looks for blocks by name, by group or by their owner.** `blocks` takes names of `GET /api/blocks`; `water`
and `lava` stand for still and flowing, and the group `full blocks` for every block that fills its cube. `of` takes the id of a ground shape, a modifier or a fluid, and counts what it
dug as well as what it laid. So `of` a cave finds its air, and `of` a river its whole valley.

**Names beside `of` narrow it.** `"blocks": ["water"], "of": "beck"` finds the water of `beck` alone, which is what a shore
is measured from. With the `side` `above` it is the bed alone, and with `around` the bed and the shore. An id that two things have is refused.

**`of` also takes a word, which then never names an id.** A kind (`fluid`, `shape`, `house`, `enclosure` and the other
ground kinds, `tree`, `boulder`, `object` or `cloud`) counts every piece of it and its copies. `ground` without `parts` counts every block the ground's own
pieces hold, shapes, modifiers and rooms alike. A place (`spawn ground`, `wool ground`, `door approach`,
`goal marker`, `kept clear`) is read with `side` `across` alone. `goal` without `across` is every block of every goal, without what a monument stands on,
and `wall`, `spawn` and `woolRoom` are those walls and rooms. Built pieces are never painted over, so such a mask is
used with `not` or a `side`. An id that is also such a word is answered with a complaint
to rename it. A rule with no `side` paints what it names, so `enclosure` is refused there.

**`of` a house, with no `side`, paints the house's own blocks.** `parts` keeps it to some of them, the words of the build
record, listed below. A rule that names no house leaves every house out by itself. A `height` mask of such a rule counts courses up from the house's
floor, which is 0, as in a style's own `paint`. A material that goes by height, such as `banded` with the axis
`height` or `wallDiagonal`, counts from that floor too. With a `side` the mask looks at the house from outside, so a yard of
gravel is `of` the house, `around`, `within` 3 and `depth` 1.

| Parts of a house | |
|---|---|
| `foundation`, `footing` | the plate it stands on, and the course round it |
| `floor`, `border`, `inlay` | the floor inside the walls, its rings along them and its middle |
| `wall`, `head`, `gable` | the wall of a storey, the course that closes it, and the wall over the last storey |
| `post`, `bay`, `beam` | the posts at the corners, the posts between them, and the beam ends past the corners |
| `window`, `gableWindow`, `door`, `wayUp` | the openings and the ladder |
| `roof`, `verge` | the roof, and its edge with a capped ridge |
| `canopy`, `canopyVerge`, `porchPost`, `rail` | the roof of a porch, its edge, its posts and its rail |

Example: [`paint-on-a-house`](../examples/sketch/paint-on-a-house.json).

**`of` a tree, boulder, cloud or recipe, with no `side`, paints that thing on every copy of it.** The word of a kind,
`tree`, `boulder`, `house`, `object` or `cloud`, paints every piece of that kind. The building of a spawn or a wool room is not reached, since its own style paints it,
though with a `side` the word `house` counts it. `parts` takes the
words of the build record: `foot`, `trunk` and `crown` of a tree, `foot`, `bed` and `rock` of a boulder, `lobe` of a
cloud, and what a recipe states. The lowest course of a tree or a boulder is its `foot`, so a whole trunk is `foot` and `trunk`. A `height` mask of such a rule is the height in the world.

Example: [`paint-on-pieces`](../examples/sketch/paint-on-pieces.json).

**A rule that names a placed thing is laid after everything stands, and so is every rule below it.** A `label` of `path`
has to stand above the first such rule. Whole blocks take the material, and every other block keeps its kind and the way it lies. A stair or a slab takes the
same form of the material, a pane takes a pane, a fence a fence and a door a door; one the material has no form for stays. Such a rule states no `slope` and no `depth`, and the bans of a house style hold for its
material on a house. Goals, spawns, chests, defence walls and lines are no such thing.

**A rule lays into the air where a mask of it takes `air` at the block itself.** That is how plants are stated: grass,
flowers, crops, cacti and mushrooms. Such a rule is laid last, after houses, trees and objects, wherever it stands in the
list. It lays only at blocks of air that touch another block, in a cave and on a roof too. Inside a house it lays nothing.

Example: [`plants-in-the-air`](../examples/sketch/plants-in-the-air.json).

**A rule into the air names what its blocks grow on or hang from.** One `blocks` mask with a `side` says so, such as
`{"kind": "blocks", "blocks": ["grass block"], "side": "below"}`; a rule without one is refused. It states no `depth`, no
`label` and no `biome`. `of` may take the id of an earlier rule into the air, so a cactus of three blocks is three rules,
each standing on the one before.

**What Minecraft would drop is left out.** Grass, flowers and saplings need a grass block or dirt, a dead bush also takes sand
and clay, a lily pad still water, a crop farmland, and a cactus sand with four free sides. A mushroom stands on podzol, on
mycelium and under a cover that is no leaf. The finding `plant stands` counts what was left out, and it is a complaint
above a tenth of what the rule wants.

**A vine or a ladder is not checked.** Its `data` has to name the side it hangs on, and one that names a side without
a block drops as soon as a block beside it changes.

**A torch is checked.** The criterion `torch held` complains of one that hangs on no opaque full block, and of one that
stands on none, nor on glass, a fence, a wall, an upper half slab or an upside-down stair. Glass, leaves, ice, glowstone,
sea lantern, beacon and TNT are not opaque.

**A rule names the lower half of a double plant.** The upper half comes with it, or neither is laid.

**The placement lines for `flora` are asked of such a rule at each block's own height.** They keep plants off kept clear ground and
game pieces, and a line of the map takes the rule's id in `for`.

**`of` `ground` with `parts` paints what those rules of the themes laid.** A word is the `id` of a theme's rule, and the rule reaches the whole column: `{"kind": "blocks", "of": "ground", "parts": ["wall"]}`.

**`of` a hall with `parts` paints those parts of it.** The hall's floor is `{"kind": "blocks", "of": "<hall shape>",
"parts": ["floor"]}`. A hall is ground, so such a rule is laid where it stands in the list. It takes `treads`,
`plates`, `floor`, `roof` and `cheeks`, each part from its own top, and paints a hall that states its own `material`
too. `roof` is the ground over the slab. Without `parts` the rule takes all five.

**The `side` is where that block stands, seen from the painted one.** `at` is the place itself and the default. `above`
finds the floor of a cave, `below` its roof, `beside` its walls and `around` the whole hull. `within` is the distance in
blocks, from middle to middle, 1 where it is left out: at most 8 `beside` and `around`, 16 `across` and 16 up or down.

**`north`, `east`, `south` and `west` look at the one block that way.** North is toward low z, west toward low x. The word
holds for the side the author draws, and each copy of the shape turns with it. A shape drawn once across the middle is
turned on its other halves too: the drawn half is the one toward low z, then low x. A wall that crosses the middle is
split there, one half taking the word and the other its turned side. A wall that faces west is `{"kind": "blocks", "blocks": ["air"], "side": "west"}`. These
words take no `within`, and a placement line takes none of them.

**`countsFrom` says where a rule counts from.** It is a field of the rule, `"map"` where it is left out. With `"shape"`
every block counts from the shape it belongs to: stripes, checker and noise start at the drawn shape's corner with the
lowest x and z, and `inward`, `wallRun`, `wallDiagonal` and `wallFrame` run along that shape's own edge. One rule of a
theme then lays the same pattern on every court that states it, and on each copy. Heights still count from the world.

**`recipe` lays a block list into the walls in place of a `material`.** It has the form of a piece's recipe, `parts` of
`blocks`, drawn as a wall that faces north: x runs along the wall, y up and z into it. On each other wall it is turned as
a placed piece is turned. Places start every `every` blocks along a wall, the recipe's width where it is left out, and
count from the shape's corner with `countsFrom` `"shape"`, else from the map. A place takes the whole list at the lowest
height where it fits, or nothing: every face block has to pass the masks and stand open to the air, and every block has
to be ground of the same shape.

**`cut` lays what the wall holds of a place, like wallpaper.** It is `false` where left out. With `true` the list hangs
from the highest face block at its place that passes the masks, and each block is laid on its own test: the end of a wall
takes the first columns, a low wall the top courses. A stair or a slab of the ground beside a block is no open side for a
cut list. A block behind the face is laid only where the face block in front of it is, and where no side of its
own is open.

At a corner the wall that comes later in north, east, south, west takes the column, and a later rule lies over an
earlier one. Rules of the map lay it; a theme and a house take none. A list with an air row is refused, and a list that
reaches no wall is a complaint.

**`across` counts blocks over the ground, whatever the height.** A diagonal step is one block, and `within` 0 is the column
itself. It names a thing in `of` and takes no `blocks`. A thing is found where it has blocks no higher than one over the
asked block and no ground covers them.

**Two masks that leave things out keep both out.** Every mask of a rule has to hold, so no mask takes a list:
`[{"kind": "blocks", "of": "goal", "not": true}, {"kind": "blocks", "of": "wall", "not": true}]` passes where a block
is neither.

**`of` `void` finds a column that holds no block at all.** It takes the `side` `beside` or a compass word and no names:
`within` 1 is a wall over the void and 1.5 its corners too. `"blocks": ["air"]` with the same `side` also finds the air over lower ground.

**A mask that draws may leave out its `seed`.** It then draws by the id of its rule and its place among the masks, so
two rules draw apart. A `cell` without a `cellSize` is one draw for each block.

**Every mask is asked before the rule lays its first block.** A rule that lays gravel around gravel therefore adds one ring.

The painted preview has no caves, no water and no blocks of other rules. A rule that looks for blocks is not judged there,
and its row reads *looks for blocks, not previewed*. Where all its `blocks` masks state `not`, it is drawn as if they held.

**The map default is the board's; the built-in is stone.** Every part of `TerrainTheme.Default` is stone —
what unpainted ground already is — so a board that names no theme exports as a board that names no theme, and
a part a theme leaves unbound resolves to stone rather than borrowing a finish it never asked for. The
finishes worth starting from are named themes: the library's seed folder holds eight — `meadow`, `dunes`,
`ashfall`, `firnline`, `claybed`, `oldstone`, `clay grassland` and `clay mycelium` — and the seed puts them in the
library, where they are picked like any other (`docs/tools/library.md`, *The seed*).

**The map's biome sits with the default theme**, because it is the same kind of statement: what every column
falls back to. A biome places no block — it is the byte a client reads to tint grass, leaves and water — so it
is neither a piece nor a per-shape choice, and what the phase offers is a **select over the biome library**.
The kinds, the scale and the theme are the library editor's; picking one here copies its field onto the
board and records the row it came from (`biome`, `biomeSource`), so editing the library afterwards retints
nothing. The select resolves what is held by that note first and by the field's own content after it, so a
field written straight to `PUT …/sketch/biome` reads as the preset it is; one the library does not hold says
so rather than reading as none. With no field the select reads *Plains*, which is what a board that never
opened the question exports as; with no default theme it reads *Stone*, for the same reason.

**Room shells** are two more of those bindings, and they are a fallback in the same sense the default theme
is: one shell for every wool cage and one for every spawn cube. What separates them from the theme and the
biome is reach, not kind — a shell finishes only where a room stands — which is why they are rows in the same
section rather than a section of their own, and why a bound shell says its name and draws nothing: a shell's
picture is the house library's card, and a house in a posted sketch is drawn by `POST /preview`. Two bindings and no more — rooms are fanned
across the symmetry orbit so both sides face the same building, and a per-room shell would be a sightline that
differed between teams. What is stored is a **copy** of the form and the paint, `{style, paint}`, not the library ids they came
from, so editing the library afterwards cannot rebuild a shipped map's rooms. Each binding has three states,
and they are genuinely distinct: absent stamps that kind's bedrock box, an object stamps the bound house,
and an explicit null means no building at all — a pad on open ground. The finish records the house but not
the rows it was copied from, so the selects say which rows are held by matching the copy against each
library row's **document**, the way the biome select does: a board read back after a reload, and one written
straight to the endpoint, resolve the same way one bound in the phase does. A snapshot no row matches reads
as `(a shell the library does not hold)` rather than as the bedrock box.

Example: [`no-spawn-shell`](../examples/recipe/no-spawn-shell.json).

That map stamps its wool cages as the bound house and gives its spawns no building at all. Leaving `spawn`
out entirely — rather than writing `null` — is the third state, and stamps the spawn bedrock box.

**All three are one select per kind**: *Bedrock box*, *No building*, then every house form the
library holds, with the house paints in a select of their own beside a form. The row's ✕ appears once a kind is off the bedrock box and returns it there, which is the state
with no snapshot to store. A binding is a wish rather than a guarantee — a footprint too small to carry walls
raises nothing whatever is bound, one under 5 blocks across is complained of (`WX2`), and the room's pad, chests and
monuments are stamped either way.

**The Blocks overlay is on when the phase opens**, so the phase shows the real paint: the live layout is
posted to the server, the actual painter runs over it, and one colour per footprint cell comes back as a
bitmap, so a Voronoi reads as its cells and a noise field as its patches rather than as one representative
colour. The contour overlay is not offered here — the painted ground already carries the height, and contours
over it draw the same fact twice.

**A theme per shape, over a map default, is the pattern the phase exists for.** The stepped area takes a theme
that reads as built and the ground around it inherits the default, which a single blanket theme cannot do. A
`subtract` shape standing taller than the board over a floor of zero cuts a channel clean through it: a
subtract's height is a statement of intent rather than a depth.

**A theme is a list of paint rules, and each block goes to the last one that holds.** The four rules most
themes use stand in `library.md`, *A theme is the paint of the ground*. A course is asked by itself, so the soil goes on under a rim that is one course deep. Ground another
block stands on takes no rule that states a `depth`.

**A pattern counts within the blocks its rule keeps.** The height of a wall counts from its own lowest course. In a
rule with a `depth` mask, a material's own depth counts from the top of the ground. In any other rule it counts from
the highest course that no such rule lays. The theme a cell paints with is its shape's own, else
the map default, and a stamped structure is never painted. A room shell and the Decoration phase's building piece are both stamped from the library's house forms and paints
(`docs/tools/library.md`).

### Decoration

One step, because decoration has nothing to define up front: every part of it is a thing put somewhere. The
sidebar is the list of what is placed, and the inspector edits either the selection or — with nothing selected
— the settings the next piece of that kind will start from.

**The *Placed pieces* list is grouped by kind, and a row says what its piece is.** Each kind sits under a heading that
counts it — *Paths and paint*, *Channels*, *Buildings*, *Trees*, *Boulders*, *Ground cover*, *Chests*, *Clouds*, in that
order — with the total beside the section's title, and a heading folds its rows away. Inside a heading the rows
keep the order they were placed in. A generated tree reads as its species and height (*Spruce · 17*), a hand-built
one as the library name it was pulled under and the courses it stands, a boulder as its form and size (*Round
boulder · 3*), a cloud as its form and base course (*Heap cloud · y96*), a painted line as its name and its width, and a building as its shell;
the tag beside a marker is its position, beside a line its length, beside a building its footprint
(`SketchDressingList`, naming each kind from `PieceKindNames`). A piece picked on the canvas opens its heading and
scrolls its row into view, and a row under the pointer or the keyboard's focus rings its piece on the board in the
accent colour (`hoverPiece`); Tab reaches the rows and Enter picks one.

**The inspector's header says which of the two it is editing, and stays in view.** It is pinned above the
pickers as they scroll. With a tool in hand it is banded in the accent colour and says how the board places what
it shows — a click for a tree, a boulder or a chest, a drag along the map for a painted path or a channel, a ring for
ground cover, a rectangle for a building's footprint — and that holding Shift places several; a building in hand
asks for no picture and raises no refusal until its rectangle is down. With a placed piece selected it says a change
applies to that piece and carries to the next one of its kind placed — `updateSelected` keeps the patch as the
kind's starting values, the storey aside.

**Decoration is authored, not sprinkled, and that is the whole design.** A tree is cover and a boulder is a
wall, so *where* each one stands is a decision about how the map plays and belongs to the person making the
map: the pass places exactly what was placed and nothing else. There is no scatter, no density pass over the
board, no "fill this group with forest". Within a drawn area the individual blades are a noise field, because
nobody places nine hundred of them by hand — but the area itself was drawn.

**One piece of ground answers back.** A monument and a core keep the ground they cover, grown by four
blocks, clear of anything that hides them (`OB19`). Grass may grow across it and under a floating monument. A rule for tall
plants keeps off by a mask of its own, `of: goal`, `side: across`, `within: 4`, `not: true`. Every piece is then fanned across
the symmetry orbit, so one half of a map is dressed and both halves match. Each carries a `seed`, so two pieces
of the same kind and knobs differ from each other while any one piece re-exports identically.

The decoration pass this phase feeds runs last over the built world, after the painter, and raises the `DR*`
rules `GET /api/rules?family=DR` serves. The building piece stamps a house from the library's forms and paints, which
is why what it can be made of runs past what this phase can state.

Seven things can be placed, in three placement geometries.

| Tool | Kind | Placed by | Starts as |
|---|---|---|---|
| Painted path | a paint rule | tracing a line | gravel, 5 blocks wide, labelled `path` |
| Fluid | `fluid` | tracing a line | water, radius 3 with a straight edge, cut 2 deep; `fluid: lava` fills the bed with lava, `shape: pool` fills the ground inside an `outline` instead, `shape: basin` fills only the ground in its `outline` lower than its `level` and cuts nothing, and `level` states the world Y the fluid stands at |
| Ground cover | a paint rule | tracing a ring | grass and ferns on 45 % of the grass blocks, none under a tree's crown |
| Building | `house` | dragging a rectangle | no style of its own until one is picked from the library |
| Tree | `tree` | a click | the built-in recipe, an oak 12 tall, until a tree is picked |
| Boulder | `boulder` | a click | the built-in recipe, a round boulder of size 4, until it is tuned |
| Chest | `chest` | a click | on the ground, unturned so it fronts north, holding nothing until its stacks are listed |

**A fluid states an `outline`, the words a shape is drawn with.** A channel's is a `polyline`. A
pool's and a basin's is a `rectangle`, a `polygon`, whose edges may curve, or an `ellipse`. One without an outline, or drawn as anything else, is refused `DR-DOC`.
Tracing a ring in the editor stores a polygon.

**A picked route or area is reshaped a point at a time, the way a mask is.** A painted outline, a fluid or a ground cover
wears a grip on each of its points, and a grip drags that point alone, the handles of a curved edge with it. A
rectangle and an ellipse have no points to grip and move whole. Hovering an edge offers a point at its
middle, which the press that adds it then drags; a painted line and a fluid channel are routes, so neither has an edge
from its last point back to its first, where a ground cover and a fluid `pool` or `basin` are rings, drawn closed,
and do. A press on a grip that does not move
picks that point, and `Delete` takes it out while a ring keeps three and a route two; with no point picked,
`Delete` removes the piece.

**A building grows a wing the way an outline grows a point.** A picked building shows the outline editor's round
insert marker at the middle of the free wall nearest the pointer — a run of wall no other wing stands against, at
least 5 blocks long — and a press on it adds a wing along that wall, the wall's length and 5 blocks deep, shrunk
short of any building it would run into (`shared/building.js`). The new wing is picked, and the transform box on it —
a grip on each corner, and a handle along each edge that shows while the pointer is on it — resizes it; a drag
never adds one, and a press inside another wing picks that one. The inspector lists the wings, deletes any but the last or one the others meet
through, and sets the picked wing's **Storeys**, **Roof**, **Ridge** and whether its roof crosses the wing it meets
(`SketchHouseWings`). A room's house in Layout is the same building and takes the same gestures (Layout, below).

**A path is a paint rule, drawn here because it is drawn on the canvas.** The tool traces its line and stores a rule with a `polyline`
outline in the layout's `paint` list, named `path-1` and on. The inspector is the one of the *Paint* phase: width, ends, use, material and
masks (*A paint rule is a material, an outline and masks*, above). A worn or broken path is a mask, and the skill `paths` of the mapgen
repository holds examples.

**Each end of a road lies at a place.** A place is a house, a spawn, a wool room, the
protected ground of a room without a building, a monument, a core, a control point's pad, a flag's post, a cave mouth, another road, the edge of the land where a build zone begins, or the part
named `door` of a stated recipe on a piece of kind `object`. At least half the width of the road touches the place side to side, so a
corner is not enough. At the edge of the land it lies on the last column before the void. The complaint `road ends at place`
(`DR-END`) names each end that stops short with the nearest place and the blocks between.

**A building cuts a road only where it meets the paving or the 3 blocks of air over it.** A road on a bridge passes over the
house below, and a high eave leaves the road under it open (`DR-CROSS`).

**A road repaints the ground and other roads, and no other block.** The floor of a room, a control point's pad, a house, a
boulder and an object keep their blocks where the band of a road crosses them, so its line may run onto any of them. The kinds
are `PieceKinds.Paved`. The report `road laid whole` names the blocks a road did not lay and the piece that kept them.

**A road keeps a share of 0.66 of its stated width beside everything that stands on it.** The complaint `road keeps its width` counts the
road's columns across its line and those a player cannot walk at the height of the road, one step up included. It
names the piece that takes them, whether the piece or the road was built first. The last stretch of a road at a house is
left out for the blocks of that house, as long as the road is wide, because a road docks at a door. An approach wall is left out too, because it
bars its lane on purpose. Two thirds is `PathCriteria.WidthLeft`.

**A road does not cross water or lava.** Its rule colours the bed, and a mask `{"kind": "blocks", "groups": ["water"], "side": "above", "not": true}`
ends it at the bank. In both cases the complaint `road stays dry` names the water a channel or a pool dug across it and how many of its columns lie in the way. Lead the road round a pond, or
state a bridge over it as a stated recipe with the label `bridge`, with its piers in the water if it has any. The complaint goes
once the bridge stands there, and a road below the water's surface is named as well as one level with it.

**Fluid** is the one piece that changes the ground rather than the surface: it cuts a bed and fills it to a
level line with water or lava, because water laid flat on a surface reads as blue paint. Its `shape` says how it is
drawn, and its `outline` where it lies. A `channel` runs along a `polyline`, whose `radius` is half its width. A `pool` fills the area
of its outline, and `shallows` is how far in from the shore the bed reaches its full depth. A `basin` lies in an area too and cuts nothing: every column
inside it whose ground stands lower than its `level` fills to that level and every other is left as it stood,
so the ground draws the shore and a ring drawn loose round a dug hollow floods exactly the hollow. A basin
states its `level`, and one that does not is refused `DR-DOC`. It fills round whatever stands in it and never cuts under it,
so a ship moored in a harbour floats rather than sitting in a dry hole. Absent a `level` the line is
derived — a pool's the lowest surface it crosses, a channel's the reaches a River's water holds
(`Reaches.Floors`), flowing from its first point to its last, never climbing and never standing over the lowest
surface beside it, one line the whole way where the symmetry runs the channel back onto itself — and the piece
only ever carves existing terrain: the cut
stops at the surface it crosses and never fills what was already air. **`level` states the world Y instead**,
and then the fill reaches it whatever the column beneath is doing, which is what fills a basin dug out in the
shapes: a lake, a harbour, the water a ship floats on has no surface up at the line for a derived one to find.
**The basin is a low floor and not a hole** — the pass skips any column the surface map does not carry, so a
subtract leaves nothing to fill and a harbour is an override add laying a floor at the depth the fluid reaches
down to. The footprint bounds it either way — the pass never floods outward, so the rim is the author's. `depth` is how deep
the bed is cut in the middle. A channel may state its `ends`, `square` (the default), `round` or `tapered`.

**A shore is straight unless its outline states `rough`.** The words are those of a rough line (*Polylines*): `cell`, `share` and `seed`.
In a pool or a basin the share counts from the middle, which is as far from the shore as its deepest place, so a pool 40
by 20 with a share of 0.2 moves its shore about 2 blocks on every side. The bed follows the moved shore and is one block deep there.

**A tree and a boulder are recipes in the document, tuned in the sidebar.** What is placed is a point plus a
`recipe` key; what stands there is a recipe in the document's own registry. The sidebar writes that recipe: picking
a tree's card pulls the library row in under a key read off its name (`docs/tools/library.md`), and moving a
generated tree's **Height** or a boulder's **Shape**, **Size**, **Width**, **Height**, **Rough edge** or **Stone** pulls the tuned recipe and
names it on the placement. A pull of a recipe the registry already holds answers that key, so forty oaks of one
height are forty positions and one recipe.

**A tree is two different things rather than one thing with a switch.** A `template` tree is vanilla: its
`species` — oak, birch, spruce, jungle, acacia, dark oak or willow — names its wood, its canopy profile and its
proportions together, since a notched cone is a spruce, a flat umbrella on a leaning trunk is an acacia and a
low dome hung with curtains is a willow,
and neither is a knob setting of the other; `height` scales the lot. A `copied` tree is one an author built by
hand and cut out of a world, carried as its own `body` of `[x, y, z, id, data]` offsets: it states no species
and no height, because what it looks like is what was built. Each form reads only its own fields, so the
others are inert rather than wrong. The sidebar lists the library's trees in two groups, **Generated** (one
card per species) and **Hand-built**, the hand-built folded after the first nine. A hand-built tree has no
knobs: its card names who built it, and it shows no Height and no Seed.

**A boulder** is a glacial erratic: a mass standing on the ground, bedded a quarter of its height into it and
laid at the ground's angle up to 45 degrees. Every form is parts of the one boulder brush, an icosphere with a
size, a stretch per axis and a share its corners move by, where 0 is a clean ball, egg or disc.
No block of a rock touches it at one side only: such blocks are taken off until there is none.

A boulder takes a `form`:
`round` (one lumpy erratic), `outcrop` (two wide flat parts with their
middle at the surface, a low shelf) or `cairn` (three shrinking stones stacked). It also takes a `size` from 2 to 10 blocks of reach, default 4, and `rock`, a full terrain
material like a paint rule's. All of these are the recipe's.

**`"rough": {"share": 0.25}` says how far a boulder's corners move**, as a share of its size from 0 to 0.5. Absent, a `round` rock
has 0.25, an `outcrop` 0.3 and a `cairn` 0.15. `cell` is refused, since the bumps are as wide as the
triangles of the rock, and so is `seed`, since each placement has its own.

**A boulder's width and height reshape its form.** `width`, from 0.25 to 1, narrows every part of the form
against its own width, and `height`, from 0.25 to 3, raises or lowers every part and the height its centre
stands at, so a cairn stays stacked and an erratic stays bedded by the same share; both default to 1, the form's
own shape (`BoulderShapes.Proportioned`). The brush stretches each part, then turns it to a heading drawn from the
placement's seed, so narrow rocks on one board lie every way.

A `round` rock of size 6.5 at width 0.85 and height 0.25 is a slab 16 or 17 blocks across and 3 tall. At size 2,
width 0.75 and height 3 it is a standing stone 10 or 11 tall over a foot 5 or 6 across.

A rock's material resolves in the
**boulder's own frame** rather than the map's, so a mottled stone carries the same mottling to every image of
its orbit instead of sampling whatever the world pattern says where each image happened to land.

**Ground cover is a paint rule that lays into the air.** The tool draws its ring and gives it the first setting above, under
the id `cover-1` or the next free number. The rule's own inspector changes the plants, the ground they grow on and how
much of it they take, as for any other rule.

**The inspector draws no picture of the piece.** Every kind is picked from cards that are pictures of the thing
itself — a tree's, a boulder's form, a channel's form, a building's shell —
so the inspector shows the card in use instead: a tree's picker opens on an *In use* card, or an empty *No tree
picked* one. The inspector still asks `POST /preview` about the piece as it changes — one request in flight, the
newest asked when it lands — because its answer carries the refusal the build would raise.

**A slider moves its readout and waits to move the board.** While a knob is dragged its readout follows it, and the
canvas takes the value once, on release, as one patch. A push re-renders the whole tool and marks the board
for saving, which is why it waits for the release rather than following every step.

The pickers show **your** piece rather than a stock one. `GET /terrain/boulder-forms?rock=…` draws the rock shapes in the author's
stone, so the question answered is
"what would mine look like", not "what does the catalogue contain". A tree and a boulder are picked from their
library instead, each row drawn through the pass that builds it; a boulder's four shapes are labelled with
the names the library's seeded boulders carry: Erratic, Shattered, Outcrop and Cairn. A
channel's **Bed** and a boulder's **Stone** are each picked as a single block or a library pattern and copied
onto the piece; a material that is neither
reads as **Custom**. **Seed** is offered only on the kinds that read one: a hand-built tree, a chest and a
building build the same whatever it is. `POST /preview` builds one
on flat grass, so a placed piece is drawn there whatever storey it names, and a building whose wings make no building
answers the `HP*` findings the build acts on rather than a picture.

Two reaches are bounded rather than free, and it is load-bearing: a tree's height is held to 5–40 and a
boulder's size to 2–10. Cost is superlinear in reach — the ground a picture stands on is quadratic in it — so
a height of 999 would not draw a tall tree, it would ask for a patch hundreds of blocks across and never
return.

The two clicked kinds are **markers**, and a marker seats on the ground: it can only be dropped where there is
terrain, and dragging one across the void simply does not follow, so it stays on the last real cell it was
over. The cursor shows in advance whether a spot will take it. A **building** is the only piece placed as a
rectangle, because a stamper takes a box: it must be at least three by three to hold two walls and an inside,
and no larger than 192 blocks of footprint, and a drag outside that range places nothing. A side under 5 blocks is
complained of (`HP2`).

**Two buildings are joined into one with `mod+g`, and the same chord takes a joined one apart.** Shift-click
picks a second building beside the first; joining keeps the earliest-placed one — its id, its style, its door
edge, its seed and its layer — and gives it the others' wings, and taking apart is the exact inverse, one
building per wing, each keeping what the whole one stated. A joined building draws as the **union** of its
wings rather than as a box each, because the union is what the stamp takes and a box each reads as two
buildings with a seam down the middle; wings that do not touch still draw an outline each, because that is
what they are. Every wing wears its own grips, so a joined building is reshaped a rectangle at a time. The
inspector's Wings row does the same thing for an author who would rather press a button.

**A building is not dragged onto another building's ground.** A plan states its ground once, so the drag stops
against a standing building the way a marker's stops at the void, leaving the piece on the last legal cell. It
is the necessary half of what `DR-CLAIM` asks at export, applied in the pointer because a drag cannot wait for
an answer; the server stays the authority, and claims what it stamps grown a block outward, which is wider.

**Whether the wings make a building is the joint model's to say, and it is asked rather than copied.** The
`mod+g` gesture refuses only the two cases no reading is needed for — two buildings standing on the same
ground, and two that do not touch at all, since a building is one shell under one roof and a corner is not an
edge to build a joint on — and every
other verdict comes back from `POST /api/preview`, which answers `HP1`–`HP4` for the piece's own
shape and `HJ1`–`HJ4` for how its wings meet. The inspector shows the findings as an open row of rules, each
with its own sentence, so an author who joins two ranges lying side by side is told they meet in a gutter and
to turn one across the other. A join is
one undo step, so an unwanted one is taken back with `mod+z` or by pressing the chord again.

**A building piece states one or more touching rectangles, and what each one is.** Its `wings` field is a list
of entries — `corners`, the two opposite corners a drag always stored, and an optional `spec` holding
everything the wing states about itself — and `HousePiece.Plan()` composes them into a `BuildingPlan`
(`src/PgmStudio.Build/Recipes/Houses/BuildingPlan.cs`) — **one or more touching rectangles**, the same shape `HouseStamper`
has always taken. An L, a T or a U is therefore one house under one style rather than two standing beside each
other: the outline is walked as a single landmass, so an L answers six runs of wall and a T eight, a wall ends
wherever the building turns, and the cell where two wings meet is an inner corner carrying a post of its own.
Each wing may stop short of the building's full height and may override the roof form, pitch, slab and ridge
axis, and a storey is then its own plan over the wings still standing — which is how a one-storey hall with a two-storey
cross wing gets the wall it needs against the hall's roof with no rule written for it. A wing under 3 blocks across has
no inside and is refused, one under 5 is complained of, and so is a whole plan over `MaxFootprint` (192 blocks)
measured over the ground the wings actually cover rather than the box drawn round them, so an L takes no more
of the cap for reading larger on the corner it never stood on (`G177`).

**Wings touch and never overlap**, and where they touch they share the edge whole — the shorter edge lying
within the longer. A pair standing clear is two buildings; a pair sharing blocks, or meeting over part of an
edge only, is neither, and the plan is built and complained of. Which of the two is the **hall** follows from the ridges: the
hall's runs along the seam and the wing's runs into it, both along it is two ranges side by side and
both into it is one longer range. The four are the criteria of `JointCriteria`, asked of
the rectangles the plan states before a block is laid, so the criteria read of a built map counts none of them.
The least width of a wing and the ground a house covers are criteria too, of `SizeCriteria`, as are the size of a room and
its region; `HeightCriteria` holds a door, a porch and a goal's height, and `RoomPlaceCriteria` a spawn and a pad in their room.
`StatedCheck` asks all three lists of the rectangles a document states. `PlayCriteria` holds the criteria on control
points, score boxes, water lanes, build zones and floors raised in a hall, and each check that states those rectangles
asks them.
`HousePiece.Check()` names the rule a plan broke — `HJ1` overlapping, `HJ2` a partial touch, `HJ3` a gutter, `HJ4` one
longer range — each a complaint beside a building that is raised.

**A building's roof is the union of its wings' roofs, and only the highest surface over a cell is written.** Each
wing is roofed as the whole building it would be alone. `RoofMeeting` says how a wing's roof ends at its hall:

| How it ends | When | What is built |
|---|---|---|
| Marches | the hall's ridge stands at least as high | each course runs on into the hall's roof until that roof stands as tall |
| Crosses | the wing states `projects` over walls no lower, or its ridge stands higher over walls no taller | the roof runs across the hall to a second gable on the far wall |
| Ends | the wing's walls stand taller, or the hall's roof is flat | the wing keeps the roof of a building that stands alone, its gable over the hall closed |

A wing that projects over a hall with fewer storeys carries its upper storeys across too, so their walls, windows
and floors stand on the hall's far wall. The hall's eave stops where a wall of the wing stands
over it and runs on below the wing's side overhang.

Whether two wings make a junction at all is whether their **ridges cross**, and a wing's proportions cannot
know that: a roof pitches across the shorter side, so a 10 × 5 hall and a 7 × 6 wing both ridge along x and
meet in a gutter, and a **square** wing ties toward x and can never cross anything. `ridge` states the axis
where the proportions should not decide it.

Every image of a building carries the statements of the authored one. A quarter turn and a diagonal mirror turn the
ridge, the porch's edge and the front with the rectangle. The tie of a square wing is settled on the authored
building, so its copies have their roofs turned with them.

**A wing's `spec` is the five things it can say about itself**, every one optional, and a wing that says nothing
is a rectangle wearing the building's own everything — which is what every wing meant before there was
anything else to say, and why a stored document whose wings are bare corner pairs reads unchanged.

| Field | Is |
|---|---|
| `storeysHigh` | how many of the style's storeys stand on this wing; nought takes them all. Deliberately not `storeys`, which on a **style** is the list of storeys a building is made of |
| `form` · `pitch` | the roof this wing wears where it does not wear the building's |
| `ridge` | `alongX` or `alongZ`, where the wing's own proportions should not decide |
| `projects` | whether the wing carries its roof across the hall instead of marching into it |

Example: [`house-piece`](../examples/recipe/house-piece.json).

Three things follow from the junction being one building rather than two roofs in one place (`G179`–`G181`).
The loft over it is **one space**: the side of a wing standing against a neighbour is a doorway rather than an
outside face, so no gable rises there and a marching T carries **three** gable faces where a projecting one
carries four. A **verge** climbs and an **eave** does not, so the cells beneath a verge overhang are air while
an eave overhang is a solid course — and where the two meet the verge crowns higher and the eave gives way,
which keeps a gable end reading as a roof hanging past its wall instead of a filled panel. And the **rim is the
building's**: a verge is the outer edge of the roof plan as a whole, never the edge of whichever rectangle
happened to lay the block.

**The overlap rule tells two buildings colliding from one building's own wings meeting.** Two pieces whose
plans share a cell are still refused — the second is dropped rather than raised through the first's walls — but
a plan's own wings never reach that test against each other, since the whole plan is composed and checked as
one `BuildingPlan` before anything is placed. A second wing is drawn as a building of its own and joined to the
first with `mod+g`, so what the canvas drags is always a rectangle and what it stamps is the plan they make
together.

The document is the list of what was placed, in placement order, each entry carrying its own knobs, and beside
it the recipes a tree, a boulder or a building names by key. One of each:

Example: [`dressing-one-of-each`](../examples/recipe/dressing-one-of-each.json).

The three geometries are visible in the shape of the entries: a marker carries `x`/`z`, a traced piece carries
`points` for a channel's line or an `outline` for a pool or a basin — and a building carries its
wings, each the two opposite corners of a rectangle.

**What a piece is *made of* is named once, beside the placements.** A tree, a boulder, a building and a stated recipe each carry
a `recipe` key into the document's own `recipes` registry, and the registry states each recipe once — a board
carrying hundreds of trees over a few dozen recipes stores the recipes and not the repetition, and changing one
changes every placement wearing it. A recipe names its kind the way a placement does, so one registry holds all
four; the key is read off the recipe (`oak-10`, `tree-716`, `object-40`, `outcrop-6`), so it says what
it is rather than counting, and two recipes that read the same way are numbered rather than collapsed. The key of
a stated recipe is its label and its number of blocks.

**A stated recipe is a list of parts.** A recipe of kind `blocks` is described block by block, and a placement of kind
`object`, `tree`, `boulder`, `house` or `bridge` naming it stands it on the board, one piece of the build record per symmetry image.

| Field | Takes | Says |
|---|---|---|
| `label` | `house`, `tree`, `boulder`, `object` or `bridge`, absent `object` | what it is; the build record lists its pieces under this kind, and the criteria of the kind are asked of it. A `bridge` is an object a road is led across: it may stand on and beside a road, keeps none of its blocks, and a player walks on its top |
| `parts` | a list of `{name, blocks, contents}` | what it is built of; the record keeps each block under its part's name, and a road may end at a part named `door` of an `object` |
| `blocks` | rows of `[x, y, z, id, data]` | the blocks in the recipe's own frame: 0, 0 is the anchor, `y` 0 stands on the ground, facing north |
| `builder` | a Minecraft name | who built it, credited in `map.xml` |
| `cut` | `{world, x, y, z, at}` | where in a world it was taken from |

**A block says what it holds in `contents`.** Each entry of a part's `contents` states `at`, the `[x, y, z]` of a block of that part, and what that block holds. The field has to fit the block, and anything else is refused.

| Block | Takes | Says |
|---|---|---|
| sign | `lines`: up to four `{text, color, bold, italic}` | its text; `color` is a chat colour or `team` |
| head | `head`, and `turn` on the floor | the hash of a picture on Minecraft's texture server; `turn` is degrees clockwise with 0 north, in steps of 22.5 |
| banner | `color` and `patterns` of `{pattern, color}` | the cloth in a dye or `team`, and Minecraft's pattern codes |
| chest | `items`, as a chest piece states them | its stacks |

A copy on another side turns a floor head with its block, and a mirrored copy mirrors a banner's one-sided patterns. `team` is the colour of the team whose land the block stands on; on land of no team the cloth is white and the text has no colour.

A sign line wider than the 90 pixels a sign holds is complained of (`WE297`). A block that something later takes loses what it held. The text of `POST /api/preview?format=text` lists what every block holds.

**A part stands armour stands in `stands`.** Each entry states `at`, the `[x, y, z]` of its feet in the part's frame with
fractions, so `[0.5, 0, 0.5]` is the middle of block 0, 0, 0. `turn` is free, with 0 south. A part may stand figures and
state no block.

| Field | What it states |
|---|---|
| `pose` | three angles in degrees for `head`, `body`, `leftArm`, `rightArm`, `leftLeg` and `rightLeg`; a limb not stated keeps the game's own |
| `hand`, `head`, `chest`, `legs`, `feet` | an item as a chest states it, without `slot` and `count`; `head` takes a helmet, a `skull` or a block |
| `name` | one line as a sign states it, shown over the figure |
| `small`, `invisible` | half as high; only what it wears, holds and is called shows |

A piece of leather takes `color`, `#rrggbb` or `team`, and a `skull` takes `head`, the hash of a picture; a chest takes
both too. A figure is written without gravity and base plate, unbreakable, with its arms shown and its slots locked. A
turned or mirrored copy turns its place and look and keeps its pose. A visible figure inside a full block is complained
of (`WE298`).

**A picture from the eye shows each figure**, in `POST /api/preview` and of a stored map: the wooden frame, armour and
dyed leather over it, a head with its skin, what the right hand holds and the name above. An invisible figure shows what
it wears, holds and is called. Isometric views and plans show no figures.

**A stated recipe that states `mirrors: false` stands once.** The placement says it, with the word and the meaning a
shape group has; absent, it is copied onto every side of the symmetry. What players reach still has to match its image,
so it serves a piece off the play, as the floor of the observer spawn is, or a piece that is its own image.

**An object takes the place of a standard piece with `for`.** `for` is `goal marker`, `spawn point`, `wool spawn` or `observer`, and the recipe of
the object, which states at least one block, is laid where the standard piece would be, on every team's copy, or once for the observer. It states no
`x`, `z`, `height`, `turn` or `mirrors`, and one piece stands for each word. Without one the standard form is laid, a recipe of the studio's library.

**The point of the recipe lies where the standard piece has its own.** Block 0, 0, 0 takes the point, and the recipe turns
with its symmetry copy, as the exact image of the authored one. A marker is moved so that its lowest block hangs where the
standard one does. A spawn point and a wool spawn need a full block at 0, 0, 0 and air at 1 and 2 above it, and a wool
spawn needs a full block under every chest that stands on its pad. Its courses above 0 stand
beside the point, leave it on its height and lay only into air, so walls and boxes that stand there stay.

**One recipe can stand for all three pads.** Each of three pieces names it, with `for` `spawn point`, `wool spawn` and `observer`.
A wool spawn's team tint takes the colour of the wool there.

**An own pad's point is its block 0, 0, 0.** The wool's location is that block, and the spawn point is the middle of its top
face, whatever else the recipe lays. The standard pads keep the point in their middle.

**An observer recipe is the floor of the stand.** It takes the place of the bedrock pad, under the same rule for its point,
and the signs stay. The stone square goes, and stone lies only under a sign holder the recipe gives no block at course 0.
A sign holder takes the place of a block of the recipe, which a complaint names. Its paint covers only its own blocks.

**The team's colour comes from a paint rule.** `paint` names a key of the document's `paints`, and a rule with a
`teamTint` material paints the wool the team's colour. A rule states `masks`, not `of`, `side`, `parts`, `slope` or
`depth`. `GET /api/library/standard-pieces` answers the standard forms as recipes with their paint.

**A piece of kind `house` built of blocks can stand for the house of a room.** Its placement states `for`, the id of a spawn or a wool.
The room itself states `house.style` null, so the studio builds none of its own. The object's piece has the room's house as its parent in the
build record, and every image of the object belongs to the image of the room it stands in.

- **What is asked of it.** The house criteria read the object, the pad and the room as one house, and a road may end at its walls.
  A criterion that needs a named door or wings, such as *door off wall*, has nothing to read in it.
- **Where it may stand.** It may stand on its own room's ground. Every other room, goal and way to a door keeps it off as it
  does any piece.
- **What the room still places.** The pad, the marker, the chests, the iron, the redstone line and the wool monuments with their signs keep
  their blocks, and the object yields to them. The seats inside a house count from the footprint the room states in `house.wings`,
  so state the object's own rectangle there, or state the cells in `house.chests` and `house.monuments`.
- **What a player can break.** The room's protection covers the object as it covers a house the studio builds.

Storing a piece is refused for a `for` that names no spawn, wool or standard piece, where the write brings it: the piece a
piece route writes, one that `PUT /sketch` adds or changes, and every piece of `PUT /source`. One the map already holds is a
complaint, so a drawing whose spawn was deleted can still be saved. A read that builds such a world answers 422. The document is refused (`DR-DOC`) for a `for` that no spawn or wool has, a recipe with another label, a room that still builds its own
house, and an image of the object with no room to stand for. An object of one side states `mirrors: false`.

**An object may stand in water or lava, as a boulder may.** Its lowest course lies on the bed under the fluid, its blocks take the
place of the fluid in their own columns, and the fluid round them stays. An object whose lowest course reaches from the bank over the fluid stands on the bed as well,
so a deck needs piers as long as the fluid is deep, or a placement with a height of `{"at": y}`, which keeps that course. A tree,
a house and a chest are declined there.

The document is refused (`DR-DOC`) for a label outside the four, a part with no name or no blocks, two parts of one name
and two rows for one block. A leaf block stands without decaying. A copied tree is a recipe of blocks, placed as a `tree`, with the parts
`foot`, `trunk` and `crown`; a recipe of kind `tree` is always grown from its species, and one stating a block list is refused.

A key naming no recipe is a **refusal**, not a fallback: a tree built as a stock oak because its recipe went
missing is a map that differs from the one the author drew, and nothing downstream could tell. A document
stored before recipes had names states them on every placement, and reading it forward is what names them —
identical recipes collapse onto one key and each placement is left carrying it.

**The registry is the document's, not the library's.** The export reads a stored layout and has no database to
resolve a library row against, and a shipped map must build the same way next year as it did today. A library
row is *pulled in* — copied into the registry under a key — and editing that row afterwards changes the next
pull rather than a map already written. That is the same rule a bound house follows, kept by referencing
inside the document rather than by copying onto every placement.

**So a recipe is identified by what it is made of and named by what an author reads it as.** A library row's
name is the key it is pulled in under, and no library table makes that name unique: two rows an author called
the same thing are two recipes, and the key has to tell them apart. Pulling a recipe the registry already
holds is therefore the entry already held, whatever the row pulling it is called — a grove stays one entry —
while a *different* recipe arriving under a name already taken is numbered (`oak`, then `oak-2`), so what a
placement already on the board is made of is never rewritten by a later pick. The row id is deliberately not
the key: a map holds a snapshot and never a foreign key into the library, and a number that looks resolvable
and is not would read as one.

**Every thing placed at a point states one placement.** A tree, a boulder, a stated recipe, a chest and a cloud each
store `x` and `z` for the anchor column, `turn`, and `height` (`IPointPlacement`). `turn` is 0, 90, 180 or 270 degrees
clockwise as the canvas draws it, absent 0, and any other value refuses the document (`DR-DOC`). The body's cells
swing about the anchor and every block with a direction turns with them (`BlockGeometry.Turned`). A symmetry image
stands in the image of that frame (`Fold.Images`), so each image keeps the same turn against its own half of the board. A chest fronts
north before its turn. The inspector offers the four turns as chips.

**A missing height stands the thing on the ground.** `height` is `{"over": n}`, a height difference over the
ground, or `{"at": y}`, an absolute course. A chest at a course stands exactly there on whatever holds it up, and a
cloud states the course its base floats at. A stated recipe takes either: `over` counts from
the lowest ground under its lowest course. At a course nothing under it is asked, and it keeps clear of rooms and of what is
kept free as any piece does. A thing raised off the ground, at a course or over it, looks 3 courses below its bottom, so a roof or a tree
deeper down keeps it no distance. A height difference other than 0 on anything else, a grown tree or boulder at a course, and a
cloud with no course each refuse the document (`DR-DOC`).

**The record finds a game piece by its id in the map.** `piece=spawn-red` answers the steps of its pad and of everything built
for it, on its own side only, and the first line names the ids of the record that the name stands for. An id with its `#`, as the record prints it, is that one piece. A thing that lies on its
own image is whole: what the image laid is where it stands.

**A clipped tree names every block it did not land.** A body is written wherever it meets air, so
a block meeting terrain, a boulder or another piece is skipped. The decoration reports each skipped block with its
piece, its image, its position, the block wanted and the block that stood there (`DressingPlacement.Clips`), and
`GET /api/map/{slug}/record` lists them. Eight blocks or more cut off from the piece's footing, or half its blocks
or more inside something standing, is a `DR-CUT` report. A building, a boulder and an object are stated whole: the
criteria *piece stands whole* and *object stands whole* report each block the finished map lacks of them.

**An object reports its first lost block and names who holds it.** *object stands whole* is a complaint, and it also
counts a block another piece holds where both state the same block. The observer's platform does not count. A line with
`"id": "object stands whole"` and no masks lets a named object be, one that is meant to stand in the ground.

**A tree is judged by its parts.** The record names three: `foot`, the lowest course; `trunk`, the wood from there up; and
`crown`, the leaves with the wood that branches among them. A stated recipe names its own parts. On a copied tree the trunk is
the wood under the lowest leaf and the wood stacked on the foot. A cloud names each lobe, `lobe/1` the main one.

**A cloud is a closed body.** Its lobes are filled whole over the flat base, and the fix `single blocks` of the ground
(`Levelling.OfSingleBlocks`) runs over its top once, which takes the lone block off each dome. The outer layer is clear
glass, the inside white and the underside light grey.

**A tree keeps its trunk.** Where another piece would take a block of the trunk the tree is not placed (`tree keeps its
trunk`). A trunk block in the ground is a complaint (`trunk over the ground`), and so is a crown that loses more than half to
other pieces (`tree keeps its crown`). The foot may stand in the ground.

**A cloud and a goal marker stand clear of the ground.** A cloud floats at the course its `height` states, and a goal marker hangs
`BuildCeiling.MarkerOver` (5) blocks over the build ceiling, the stated or the measured one, whichever is higher. A wool, monument,
core or control point states `markerHeight` to hang its marker elsewhere: `{"over": n}` over the ground under it or `{"at": y}`
at a course, as a goal's `height` is stated. Both are pieces of the build record like any thing. Their height
difference to the ground (`HeightDifference`, measured from the record) is positive, so every read takes them alike:
the top-down picture reads the column under them, and the walk takes their blocks as a piece's and never as ground. The
criteria `cloud over ceiling` and `marker over ceiling` (`DR-SKY`) complain where the lowest block lies at the map's max build height or under it.

**On a stacked board a piece says which storey it rests on.** Every entry takes an optional `layer` — the id of
the layer whose surface it sits on, as the tree above states it. Naming none takes the board's **ground** —
the tops of everything that is not a thing, which is where a flat board's pieces all are and where
everything authored before the stack landed stays. It is the ground and not the highest thing standing,
because a thing is not a storey to rest on: a cloud or a balloon over a cell would otherwise be that
cell's answer, and the goal beneath one was stamped eighty-three blocks up on it.
`BuildSite.GroundFor` answers that layer's own surfaces, and it is the same storey reading
`BuiltTerrain.SurfaceFor` gives a stamped thing, so a piece and a monument on one floor cannot disagree about
where that floor is. Naming a layer the board has no ground at is **declined** (`DR-LAYER`) rather than seated
on the top, because the top is exactly the storey the author was saying they did not mean.

**A thing stands on ground that is still there.** The row *piece over ground* asks the record, column by column under the
foot, whether the highest block of the drawn ground is still there. A cave or a shaft that took it leaves no ground, the
thing's own digging aside, and water laid in the place keeps the column. A thing with a height stated `at` a course is
not asked; one stated `over` the ground is.

**In the Decoration phase a piece takes the layer being drawn on, and the inspector moves it.** A placement
records the active layer, the one lit in the sidebar's layer list (`DressingDoc.add`); a piece that already
names one keeps it. With a piece selected on a board of more than one layer, the inspector's **Layer** field offers
the list's own layers and writes the pick as `layer` through the same `updatePiece` patch every other knob takes. Unlike
the other knobs it is not carried into the next placement's starting values, because the next piece takes the
active layer. The field offers every layer and filters none: one with no ground under the piece is declined
`DR-LAYER` by the pass, which is what `POST …/sketch/dressing` and the export's complaints report.

**A piece on another layer is drawn dimmed.** `dressing-render.js` draws a piece whose `layer` is not the active
one at `OFF_LAYER_ALPHA` of its strength, fill, outline and route alike, so a gallery-floor tree and the roof
tree over it read as two floors. Like another layer's shapes it is context rather than a target: a click on
the canvas picks only pieces on the active layer, and the placed-pieces list still reaches any of them. A piece
naming no layer, and every piece of a board with no active layer, draws at full strength.

**Every word above is written in camelCase, and that is the canonical form** — what `POST .../sketch/finish`
and the export always write back, and the form every example in `docs/examples` is in. The reader is more
forgiving than the writer: a piece's own enum fields (`style`, `form`) are matched case-insensitively, so
`"Worn"` or `"WORN"` reads the same as `"worn"`, and `kind` — the discriminator that says which piece or which
material an object is — no longer has to be an object's first key (`DR-DOC`). What `kind` cannot be is a word the
reader does not know: `"boulderr"` or a missing `kind` both refuse the document by name rather than being
silently misread — in a placement and in a recipe alike, down to a material inside a house recipe's shell, whose
refusal names the recipe and the field (`shell.storeys[1].deck`). A document that fails to parse anywhere — one bad field, one unrecognized `kind` — refuses
the whole export rather than exporting with fewer pieces than it was asked for. The refusal fires at export,
not while the sketch is merely saved.

**A buried cell takes the ground's own blocks and nothing built.** A piece's cell under the surface writes over
what the ground laid, never over a course a stamp stage set or a thing's layer's run
(`BuildSite.Held`), and *piece stands whole* names the blocks it could not write. A rock bedded in the cover over an
enclosure's roof therefore leaves the slab bedrock.

**A door's kept-clear lane starts at the first column outside the wall** and spans exactly the face's own
columns, so the column directly in front of the door is in it. A room's frame holds its far edge out, so on a
`+x` or `+z` face that first column is the frame's `MaxX` or `MaxZ` itself.

Decoration does not repaint the Blocks overlay, which shows the painter's surface colours — a piece adds blocks
*above* the surface. Its **Next** leads on to Review, where what was placed is seen standing.

### Review

**Review is the board as a player sees it**, drawn by `render/eye` with Minecraft 1.8.9's own block sprites
(`docs/world-scan/read-backs.md`, *Seen from a player's eye*). It is the one phase that asks whether the finish
works rather than where it is: two noisy blocks of one colour are static on the ground and one calm grey from
above, and only a picture in the game's own sprites shows which. The server needs the sprites to draw it; one
without them answers the list with the reason, and the Notes step says so instead of showing a gallery.

**Review is two steps, Cameras and then Notes, and it opens on Cameras.** Cameras is the canvas, where the views
are placed, kept, removed and the map's picture is chosen; Notes is the gallery of what those cameras see, with
the author's notes beside it. On Cameras, **Back** goes to Decoration and **Next** to Notes; on Notes, **Back** goes
to Cameras and **Next** is the finish, since Notes is the last step of the work, and the rail reaches either step directly. A link to a note — `?note={id}`
on the route, or a thread opened from History — lands on Notes, on that thread.

**The finish is how a drawn board reaches Configure.** Notes' **Next** reads *Build & open Configure*: it
flushes the layout, builds the world where the map has none — the same `POST …/sketch/finish` Download runs the
first time — and opens the map in Configure, which the progress switcher offers only once the map holds a world.
Until then the switcher's Configure entry is disabled and titled with what makes it. The button reads
*Building…* while the build runs, needs an account on the whitelist as Download does, and a refused build stays
on Notes and opens the check list with the build's refusal.

**Entering it saves the board's unsaved edits first**, because every picture is of the board as stored. A board that has
changed builds a new world, and every picture is drawn again the first time it is asked for; a board that has
not answers from the pictures already drawn, which the studio keeps on disk across restarts. The gallery's
thumbnails are drawn at 480 × 270 and the enlarged picture at 1280 × 720, so the enlarged one is a drawing of its
own: until it arrives, the thumbnail of the same view stands in for it, scaled up, with *Drawing…* in its corner.
A picture the studio is too busy to draw (`429`) is asked for again after the `Retry-After` it names, up to four
times, before the gallery says why.

**Every board keeps one view of its own: the whole board straight down.** The eye stands over the board's
middle, north at the top, high enough that the board's width fits across the frame and its depth down it, so
almost nothing is hidden and a mark on it reads like a mark on a map while still showing the board as it is
built. It is the first picture in the gallery and the first camera on the canvas, and it is framed from the
built board every time the views are listed, so it follows the board as the board grows. It can be changed like
any kept view, and the change is kept in its place; it is never let go, and deleting a changed one puts the
framed one back.

**Then come what the studio suggests, and then what the author kept.** The suggestions are read
off the built board (`WorldViews`): the whole board from above the middle of its long side; every team's spawn seen
from its front, and the view from it — the spawn as the map's `<spawn>` states it, the eye at its point a
player's height up, facing its `yaw` and level, since the studio writes no `pitch` and PGM's is then 0; every
wool room, monument, core and control point; the first four buildings
the decoration placed; and the first two boulders. Spawns and goals are shown for every team, since each is
a different team's first sight of the board; a piece is shown once, at the first image of its orbit.

**A building is framed from its footprint rather than by the eye.** The eye finds its own place for a small
thing — a boulder — but what it reads as a thing's ground and top is the columns around it, and inside a
building those are its roof, with a wool room's marker floating over that. So a spawn, a wool room or a house is
looked at from the terrain outside it, on the side facing the board's middle (a spawn's front), far enough back
that its width and height fit the frame, and tipped to the middle of its body. A side whose sight line meets a
hill, a rock or a wall is passed over for a nearer stand and then for the next side round, and so is a stand
so far below the thing that the eye would look up at it more steeply than 20°.

**A goal is framed from the box it was built in.** A monument or a core is seen from its box and a control
point from its pad, the ground under it to the box's top, so the sky marker hanging over the goal is never what
the eye aims at. Where no stand on the ground sees a building or a goal — a monument down in a crater — the eye
rises into the air over the same stands and looks down at 25°, 45° and then 65°; where none of those is clear
either, it is left to find its own place.

**Cameras is the canvas with the camera tool armed, and every view on it.** Each
view is drawn as a camera where its eye stands, and nothing more — the views kept in full, the studio's
suggestions faint. A suggestion that leaves the eye to find its own place is drawn where the eye resolved to on
the board as built, which `GET …/views` answers as each view's `eye`. The same cameras are listed beside the
canvas, kept first and then suggested, each with the block it looks at.

**A press on empty ground places a new view.** It stands the eye and a drag turns it toward what it looks at; a
click without a drag names only what to look at, and the eye finds its own place. The inspector then states the
camera whole, in the terms and ranges PGM's spawn `yaw`, `pitch` and `angle` are written in, with every field
filled from where the studio resolved the eye to. **Position** is X, Y and Z, the Y being the eye's own
height. **Facing** is a yaw from −180 to 180 (south 0, west 90, north 180, east −90, as the game's `F3` screen
shows it) and a pitch from −90 straight up to 90 straight down; a yaw typed outside the range is wrapped into it.
**Angle** is the block the camera looks at: it is read off the middle of the picture, and stating one turns the
camera onto the middle of that block from where it stands, the way PGM's `angle` overrides a spawn's yaw and
pitch.

A line under the stand says what its height is: at a player's eye over the ground, so many blocks over it, or
over the void, and **Move to eye height** puts a raised eye back at a player's height. A line under the angle
says where the middle of the picture lands when that is not the angle stated — the block is open, or something
stands before it. Changing any field draws the
picture again, and **Keep** stores the camera as stated and lists it, with the tool still armed for the next.

**A press on a camera picks it up.** Pressing it and dragging stands it elsewhere; a click, or choosing it in
the list, opens it as it is. Only the camera in hand shows the line it looks along and the target at its end,
and dragging that target turns it. The inspector opens with
the view's own name and camera — for a suggestion that found its own place, the camera it resolved to — and the
canvas follows what the fields state. A kept view is changed in place with **Save** (`PUT …/views/{viewId}`), while a suggestion is kept as a
new view of its own, since a suggestion is not stored and cannot be changed.

**One view is the map's picture: the `map.png` a server lists the map by**, and it is chosen here. An export
draws it at 290 × 246 through the same eye, from the view marked as the picture or, where none is, from the
whole board seen above its long side (`docs/world-export/sketch-world-export.md`, *Delivery*). A row's picture
button marks its view — a kept one in place, a suggestion by keeping it — and so does the camera in hand's
**Use for the map picture** box when it is kept or saved; unticking it on the view the picture is drawn from
hands the picture back to the overview. The view the picture is drawn from wears a *map picture* badge in the
list, on the line under its name beside the block it looks at, and over its thumbnail in Notes.

**A kept view other than the board's own is deleted here**, from its row in the list or with **Delete** on the
camera in hand. Where the studio refuses that, or refuses drawing the map's picture from a view, the refusal is
said under the list.

**Cameras draws the board as it is built, and nothing over it.** The canvas shows the **Board layer** —
the full build from straight above, one pixel a column in the colour of the block on top of it, so the trees, the
houses and the fluids are in it — shaded the way the game's own map item shades, each column against its
northern neighbour, with a light height term over that. It is drawn from the same columns the 3-D preview
meshes (`sketch/columns`), asked for once when the step opens. The shapes, the blocks, the mirror, the chunk
grid, the work bounds, the axis, the group outlines and the goal labels are all left off whatever their
chips say, and so is the symmetry centre's cross; the cameras and the one in hand are what the canvas adds. No chip is offered over it: the shading already reads the lie of the ground, and a
contour traced over the built columns would run round every tree and house as readily as round a hill. Cameras
is 2-D only; the 2-D / 3-D switch is not offered.

**Notes shows one picture large, with the gallery under it.** The enlarged picture is drawn at 1280×720 under
its name; choosing a card in the gallery shows it instead, `←` and `→` step through the gallery, and **Full
size** opens the 1920×1080 picture in a tab of its own. The camera it is drawn with is printed over its top-left
corner the way the game's debug screen prints one, as two lines of values: `XYZ: 0.5 246.6 1.5` and `Facing:
180.0 90.0`, yaw then pitch. Where an open thread compares its pictures, the camera printed is the note's own.

**The phase follows the board while it is open.** It reads the board's changes again every 30 seconds and
whenever the tab comes back into view, and the notes with them. Where a change has landed that the pictures do
not show, a line over the picture names both changes and offers **Draw the pictures again**, before anything is
marked on a picture of a board that is gone.

#### Notes

**An admin leaves a note pinned to exactly the place it is about; an agent answers it on the note; the author
closes it.** Nobody types a coordinate: the anchor carries them. The notes column sits beside the picture for a
caller who may read and answer notes — an admin, or a token an admin issued with the notes permission
(`docs/access.md`) — and nobody else sees it. Notes exist in Review's Notes step, Draw's Places step, where a picked
place's panel carries that place's one thread, and History, which lists the threads written in a
span; no other phase, page or rail item shows them, and the sketch surface never draws them.

**A note is one piece of text with one anchor**, and the anchor is what makes it directed. A note written in Review
is written on the picture in view, so every anchor there but `map` is a picture, and each of those keeps the
exact camera the picture was drawn with and the picture's size; a note written in Places is pinned to a place:

| Anchor | Made with | What it keeps |
|---|---|---|
| `point` | the **Point** tool: a click on the picture | the pixel, the block its ray hits and the ground under that block — the leaves of a floating tree, and the grass it should stand on |
| `box` | the **Box** tool: a drag | the two corners, every ground column the rays through the rectangle's pixels hit, and the void they cross |
| `lasso` | the **Lasso** tool: an outline | the outline, every ground column the rays through the pixels inside it hit, and the void they cross |
| `view` | a new note with no mark | the camera and the picture |
| `map` | **Pin to the whole map instead** | nothing spatial |
| `place` | the first message written in a picked place's panel, in Places | the place's id, under `place` |

**A note on ground is tagged with the place the ground falls in.** A `point` takes the place its block stands in,
and a `box` or a `lasso` the place holding most of the columns it hit — inside a box or a ring, or within two
blocks of a point or a line, the last place listed first (`PlaceLookup`) — so the studio stores that place's id
under the anchor's `place`. Such a note stays a thread of its own in Review; the place's thread is only the
`place` one. Review's
Cameras step draws the places over the board, so a camera is stood with them in sight.

**The area is what was seen.** The studio does the projection, not the browser: the column sends the mark in
the picture's pixels, and `render/eye/pick` re-casts the ray through each pixel against the world the picture
was drawn from, answering the ground columns hit as `[x, y, z]`. Ground hidden behind a hill is not selected,
because no ray reached it — which is the honest reading of "I looked at this", and why the straight-down view
and an aerial shot matter.

**A mark over the void still says where it is.** A pixel whose ray hits nothing and points down is met with a
level plane at the median height of the ground the same mark hit, or of the board's ground where it hit none,
and the column it crosses that plane in is kept under `overVoid` as `[x, y, z]` at that level, where the column
holds no block. So "an island here" drawn beside the board names the cells it means, at the height the ground
beside them stands, and `columns` keeps meaning ground that was seen. A ray pointing up selects nothing. The camera is answered exactly, because a view
that leaves the eye to find its own place may find another once the board changes; `render/eye?eye=x,y,z&yaw=&pitch=`
draws it again.

**A picture note keeps the picture.** The board changes after the note, and a view draws the board as it is now,
so the note stores the image it was written on: the browser encodes the picture on screen as WebP at quality 85
and posts it to `POST /api/notes/pictures`, which keeps it once under its hash. A 1280×720 picture is about
100 KB that way, a sixth of the PNG. An agent's reply carries the same camera drawn after its change, and the
two are the before and after. A note whose picture cannot be kept is not sent: the box keeps its text and says
so, since a note on a picture it does not carry points at a board nobody can see again.

**A note is written at the change its picture shows.** `GET …/views` answers the change the board stood at when
the pictures were listed, and every pick answers the change it read. A mark whose pick read a later one — a
drive landed while the phase was open — names no ground on the picture in view, so it is refused with both
numbers and **Draw the pictures again**, which lists the views afresh, draws every picture again, keeps the
note's text and arms the tool the mark was drawn with. The note states that change as its `change`, so a
thread's count of the changes since starts where the author's picture did.

**The tools sit in the dock at the bottom centre of the picture**: Point, Box and Lasso, and a switch that hides
the notes' pins and marks. Arming a tool opens a new note; the column arms none. A mark is projected as soon as it
is drawn, and the new note says what it landed on — the block and its ground, or how many columns and how much
sky — before it can be sent.

**Send is off until there is something to send, and says what it is doing.** It reads *Sending…* from the press
on, and *Note sent* or *Reply sent* beside it once the message lands; a press is one note however many clicks
follow it, and Ctrl+Enter (⌘+Enter) in either box sends it.

**The column works in two steps.** The overview lists the notes on the picture in view under four filters — All,
Waiting on you, With agent, Resolved, on one line — then the notes on the whole map, then any on a picture the gallery no
longer offers. Choosing a note, by its row or by its pin on the picture, opens its thread, and **All notes**
goes back. A row reads the way a chat app previews a thread: what the note is pinned to, then its status as a
muted word and as much of the last message as fits, then at its foot the note's pin and how many messages the
thread holds. A pin is an empty speech bubble, one colour in the column and on the picture, carrying no number;
the status is a word, never a hue. A
thread is a head — the pin, what the note is pinned to in at most two lines, and its status under that — then its
messages top to bottom with their pictures, and the reply box at the foot.

**A thread reads as a chat.** It opens on its newest message and follows each one that lands. A message is a
bubble beside its writer's mark, under their name, when it was written and the change it was written at; a
message following one by the same writer within ten minutes, with no change landed between them, continues it
as a bare bubble under the first. A
person is their head and their name, and the reader's own messages sit on the right in the accent's tint. An
agent is named by its token's label beside the agent mark — a robot on a violet disc, the same mark the
maps page draws for an agent's credit — in a violet bubble on the left, and the hover says
whose token it wrote with: a token acts as the person who issued it, and naming the agent by that person would
show one writer answering itself. A new note shows
what it is pinned to over its text box. The gallery counts each view's notes that are not
resolved, and choosing another view switches the overview with it. `?note={id}` on the route opens Notes on
that note's thread, which is the link a ruling written into `docs/gameplay/approaches.md` carries back to where it
was decided. The link is opened once and then leaves the address, so coming back to Review shows what the
author was reading.

**The reply box is the field, with a footer under it.** The footer holds what the thread can be closed as —
**Resolve**, **Won't do** or **Reopen** — on the left and **Send** on the right, so neither scrolls away with the
thread. A line naming the mark sits over the field only while a reply carries one, and *Reply sent* shows there
once the message lands.

**An open thread compares its pictures on the big picture.** A note written on a picture shows that picture in
place of the gallery's, with **Before**, **After**, **Now** and **Wipe** over it: the picture the note was written
on, the after the latest reply carries, and the note's own camera over the board as it stands. Wipe lays the
after over the before up to a seam dragged across the picture, and is what a thread with an after opens on; one
with none opens on Now. All of them are one camera at one size, so the note's mark lands on each where it landed
on the before.

**A reply can point as well as say.** With a thread open, Point, Box and Lasso mark the reply rather than start a
new note: the mark is read on the picture in view — the note's own camera over the board as it stands where the
thread compares its pictures, the gallery's view otherwise — and the reply box says what it landed on, with
**Clear mark** beside it. The reply keeps it as `mark`, in the shape a note's anchor is kept in, so "no, *this*
one" arrives as the block or the columns rather than as a sentence. Every reply's mark on the picture in view is
drawn in violet while its thread is open, and its bubble names the mark under the text.

**A thread has one status, and only the author closes it.**

| Status | Set by | Means |
|---|---|---|
| `open` | a new note, the author's reply, or the author reopening | waiting for an agent |
| `answered` | an agent's reply | a change landed, waiting for the author |
| `needs-info` | an agent's reply, or a note an agent opens | the agent could not act without more, and asks what |
| `wont-do` | an agent's reply with its reason, or the author | stays visible, and the author can reopen it |
| `resolved` | the author | done |

The reply box's footer offers **Resolve**, **Won't do** and **Reopen** where each applies. A reply leaves the thread where its `status` says; absent, a reply written with a token is
`answered` and one written in a browser is `open`. An agent never resolves, declines or reopens by `PATCH` — it answers, asks or
declines in a reply — so a fix that looks right in a number but wrong in the game is caught by the person who
asked. An agent may open a note too, as a question in the place it is about, and it waits for the author the
same way.

**A thread marks where the board changed between its messages.** A message records the latest change to the
board's documents when it was written, or the one its writer stated. Where changes landed between two messages —
an agent's pass, the author's own edit, a restore — a rule across the thread between them counts them, so the
count sits right above the reply that came after them; where changes landed after the last message, one more
rule closes the thread. Each is a link that opens History on that span.

**A note carries no tag.** One message often speaks to the ground, the look and the play at once, so what a note
is about is the agent's to read off its text and its mark: work on this map, a fault in the studio that becomes a
task, or a gameplay ruling that holds on every map, which once resolved is written into the gameplay law
with a link to its thread. The agent's reply says how it read the note, so a wrong reading is caught on the
thread.

### History

**History is the board's changes, what each one did, and the way back to any of them.** The column lists every
change to the board's documents newest first — its number, what its writer said it is or which documents it
wrote, and when; hovering a row says who wrote it and with which token. The phase opens on the latest change,
and picking one draws what it did over the board with the canvas as a selection surface and Shapes on: a shape
added in green, taken away in red, reshaped in amber with its old outline dashed beside the new one, and changed
in any other field — a theme, a floor — in blue; a piece placed, removed or moved, a hollow dot where it stood and
a filled one where it stands; and the runs of columns whose ground, surface block or structure the build moved,
boxed in the colours `docs/world-scan/read-backs.md` names.

**The inspector says the rest.** Who wrote the change, when, what they said, and where its documents were built,
linked to the commit and folder where the writer stated an origin, and the earlier changes it dropped where it
was a source that named some; then a legend naming the four shape colours, and every edit it made to the four
documents, one a line, the thing it is about beside the change in words; then how many columns it moved of
each kind, and the steps of the build that laid what moved, most columns first: a modifier, a shape, an enclosure's
part, the paint, the pieces. The edits come first and the columns when both boards are built, which on a large board is seconds.
For a caller who may read notes, the threads with a message written in the span are listed under it — the
replies a change answered with, and the notes written on its board — and each opens its thread in Review's Notes.
Leaving History and coming back draws the span it showed again.

**Putting the board back writes the documents as they stood at the start of what is shown, as one new change.**
For a single change that is the change before it, so the button takes the change back — and every change after
it, which the inspector counts before it is pressed. The tab saves what was drawn in it first, then takes up the
board the restore wrote, so the canvas and the store agree afterwards; a tab whose board is behind the stored one
is refused until it is reloaded. The four routes underneath are `docs/tools/flow.md`'s, *Every change a map
keeps*.

## Driving it without the UI

A sketch is one document, so an agent writes it and puts it. The loop is three calls.

```
POST   /api/sketch                    {"name": "Voidwatch", "width": 160, "depth": 100}
PUT    /api/map/voidwatch/sketch      <the layout document>
POST   /api/map/voidwatch/sketch/finish
```

A map that already has a layout needs only the last two: `GET /api/map/{slug}/sketch` returns it to be edited
and put back. The `PUT` replaces the blob, so a document that omits `themes` deletes them.

### Looking at a design before a map holds it

`POST /api/preview` takes the body of `PUT /map/{slug}/sketch` and stores nothing. It answers one PNG: the four
corners, above with north up, and below, which draws the things alone. A body without layers stands on flat grass,
four blocks thick and 8 blocks past the pieces, and a piece's `height` and `layer` are not read there. A body with
layers is built as it is and framed whole.

`yaw`, `pitch`, `look`, `from`, `eye` and `cut` draw one large picture in the words of `render/eye`.
`picture=isometric` draws the four corners as isometrics, which is also what a studio without block textures draws.
`format=text` answers the size of each piece, its lowest and highest block, its count of blocks and every complaint.
Where nothing stands the answer is 422 with what the build declined.

A recipe is named from the document's `dressing.recipes`: a piece that states one inline is refused.

### Answering the notes an author left

**An agent starts a revision by reading the open notes, and it is not done while one is still open without a
reply.** It holds a token an admin issued with the notes permission (`docs/access.md`), and every step after the
read is an instrument the studio already has; the note only says where to point it. An agent is started by the
author's hand-off (below) or by the author in a chat; `GET /api/notes?status=open&since=<instant>` answers the
threads that moved since a given moment, for a caller that keeps one.

```
GET   /api/notes?status=open[&since=<instant>]                 the open notes, on every map
GET   /api/map/{slug}/render/eye?<anchor.camera as eye=…>      stand where the author stood
GET   /api/map/{slug}/column?at=<anchor.hit x,z>               what is at a point
POST  /api/map/{slug}/notes/{id}/replies   {"body": …, "status": "answered"}
```

**The studio draws the after picture.** An agent's `answered` reply on a note written on a picture, written at
the board's latest change and naming no `picture` of its own, carries the note's camera drawn over the board as
stored, which is the after the Review phase compares with the note's before. Drawing it takes a turn in the
build queue, so a reply refused `429` is asked again after its `Retry-After`; a studio with no block textures
keeps the reply without one, and a reply stating an earlier `change` is not drawn, since the board it names is
no longer the one stored.

A note's `anchor.camera` is drawn again exactly by `render/eye?eye={x},{y},{z}&yaw={yaw}&pitch={pitch}&fov={fov}&width={width}&height={height}`;
an area's `anchor.columns` are the ground it names, each `[x, y, z]`. The reply says what changed, the change
it landed as — change numbers count on across every rebuild, and the reply records the latest by itself — and
the number that moved; where the remark
could mean two places or two things, the reply is the question, with `"status": "needs-info"`, and nothing is
built on a guess. A declined note is `"status": "wont-do"` with the reason in the body.

Example: [`note-reply`](../examples/notes/note-reply.json).

### Handing the notes to an agent

**Nothing listens between hand-offs; the author starts the agent when the notes are written.** A studio naming a
Claude Code Routine's API trigger — `Notes:Agent:Fire` and `Notes:Agent:Token`, `docs/deployment.md` — offers
**Hand to the agent** at the head of the notes column, counting the open notes on every map and how many were
written or answered since the last hand-off. Pressing it calls the Routine's `/fire`, which starts one session
that reads the open notes and answers them; the column then says when they were handed over and links the
session. With nothing written since, the button is **Hand over again**, for a session that stopped short.

**The hand-off carries no instruction.** Its text names the maps and how many notes each holds, and the
Routine's saved prompt is what says to answer them: the Routine receives the text as untrusted context, and it
reads the notes themselves from `GET /api/notes?status=open`. The last hand-off is held for as long as the
studio runs, so a restart makes every open note new again. The Routine's own limit is 30 fires an hour.

```
GET   /api/notes/handoff               {ready, waiting, fresh, handedAt, session}
POST  /api/notes/handoff               the same, after the Routine is fired
```

Example: [`notes-handoff`](../examples/notes/notes-handoff.json).

### Reshaping ground a compile drew

A plan compiles to a staircase of rectangles. That is the board's *arrangement* — which ground is where, at
what height, next to what — and it is not the board's *shape*. Turning the one into the other is the work this
tool exists for, and there are two ways to do it that do not involve redrawing the ring by hand.

**One point at a time is the primary one, and it is what a hand does.** `PATCH
.../sketch/shapes/{id}/vertices/{index}` moves the vertex it names and nothing else; `POST
.../sketch/shapes/{id}/vertices` adds one after the vertex `after` names, at the midpoint of that edge when
the body states no `x`/`z`, and answers the index it landed at; `DELETE .../vertices/{index}` takes one out.
Every other point of the outline is exactly where it was drawn after each of the three, and `anchor_heights`
stays in step with the points (above). That is the whole
property: a board's shapes abut, and an edit that drags a ring's other points opens ground between two that
were flush — which is what happens when a whole-ring transform is used to pull one corner.

The loop an agent runs is: read the outline, pick the edge the new corner belongs to, state where it goes.
`after` and `x`/`z` in one call is the form to reach for, because it is atomic — a point that would fold the
ring leaves the outline untouched, where splitting first and moving second leaves the midpoint behind.
Omitting `x`/`z` is the other case, and it is the midpoint anchor: a corner half way along a wall, placed
before it is decided where it goes.

```
GET    /api/map/{slug}/sketch/shapes/island-12
       →  {"vertices":[[-100,-60],[100,-60],[100,60],[-100,60]], …}
POST   /api/map/{slug}/sketch/shapes/island-12/vertices   {"after": 0, "x": -40, "z": -84}
       →  {"id":"island-12","index":1,"vertices":5}
PATCH  /api/map/{slug}/sketch/shapes/island-12/vertices/1 {"x": -44, "z": -80}
       →  {"id":"island-12","index":1,"vertices":5}
```

Nine such calls take a one-piece plan's compiled rectangle — `island-12`, 4 vertices, 24,000 blocks² — to a
12-point outline of 28,084, **+17%**, with all four of the compile's own corners still exactly where the plan
put them. That is the whole workflow: a small plan for the arrangement, and the shape drawn on top of it.

Three things are refused, and all three for the same reason — the edit would leave a shape nothing can build
from. A `role` shape is a room's rectangle, which the intent places and a stamper seats a
building on. A rectangle or an ellipse has no points to address. And
a move, an insert or a delete that folds the ring across its own far side is refused rather than clamped,
because a folded outline rasterizes as ground with a hole nobody drew. An index the outline does not carry is
refused with the range it does, since a caller acting on a stale copy needs to know how long the ring is now.

**The bend is the second way, and it is a roughener rather than a resizer.** `POST .../shapes/{id}/bend`
resamples the outline's long edges every `step` blocks and pulls each inserted point off its edge by up to
`wander`, then fits Bézier handles over the result. The outline's own vertices never move, so a corner stays
where the plan put it and the neck a spur hangs off keeps its width. `side` says which way the cut points go:
`out` — the default — bloats the outline slightly, which is what makes a compiled rectangle read as land;
`in` keeps the plan's footprint, which is what a board whose shapes abut on a measured strait asks for; `both`
wanders across the line the plan drew, with the reach falling to nothing where the side turns over.

**A coast is a bend named to the edges that are shore.** `edges` lists them by the vertex each leaves —
edge 0 runs from vertex 0 to vertex 1 — counted on the outline as the point edits leave it. An edge not named
keeps no cut point and no Bézier handle, so it stays the straight line it was even where a named neighbour
rounds into its end, and a shape flush against another along it stays flush. `{"side": "in", "edges": [2]}`
is the statement a board makes for ground that meets water along one face and its neighbours along the rest:
the bank wanders, inward and tested against the ring's own inside, and every seam keeps the line the plan cut.
An `edges` entry the outline does not have is refused with the count it does.

**A shape on the axis bends into a coast that is still its own image.** An outline the board's symmetry
carries onto itself — a mid island no group's fan copies — would otherwise come out lopsided, since the wander
is a field over the board and reads differently at a point and at its image. So the wander is read at each cut
point's canonical image instead, a named edge's images are drawn with it, and both teams meet the same coast;
`fan: false` draws the outline from its own coordinates.

**A line bends between its two ends, which stay.** The same route takes a polyline shape, a paint rule, a channel
or a modifier whose mask is one line, and draws it anew with one point about every block. A floor stated at a point
`[x, z, y]` stays with the place it was stated at. `wander` is at most 8 blocks, and `step` is the length of one bend, 4 to 64
blocks. `side`, `edges`, `tension` and `fan` belong to a closed outline and are refused on a line.

**Which of the two to reach for is not a preference.** A bend moves every cut point on the ring at once by a
formula, so it is right where the whole edge should read rougher and wrong where one place should be
different from the others. Pulling a bay, widening one flank, cutting a notch a lane runs through — those are
one point each, and doing them with a bend produces a board that is uniformly wobbly and locally unchanged.

The scale a hand actually works at is worth stating, because it is larger than a bend's. `rockymine-map-experiment`
is the reference: its four ground shapes are the plan's four rectangles reshaped by hand, from 4 vertices each
to 6, 9, 10 and 11, and **every one of them grew** — 3850 → 3920, 5500 → 6351, 3325 → 3962, 1575 → 1774, which
is +1,758 blocks² or +12.3% over the compile. Of the 36 drawn vertices, 19 sit outside the rectangle they came
from, by 2 to 20 blocks, 7 sit inside it by 4 to 8, and 10 stay on the edge. The document carries **no Bézier
handles at all**. A board reshaped that far outward, that unevenly, is not reachable by any whole-ring
transform, and it is reachable one point at a time.

### Gauging the result

Everything below runs on the **working layout posted as the body**, so a sketch can be checked before it is
saved and without a browser. What matters for an agent is which of them answer in numbers, which answer in a
drawing, and which answer in a raster it can actually open.

**Three read the sketch itself.** `POST .../sketch/paint` runs the real painter and answers the surface as
palette-indexed runs — the exact colour of every footprint cell, which is how a Voronoi reads as its cells
rather than as an average — and beside them the columns that show each paint rule and the columns a later
rule lies over. `POST .../sketch/relief[?interval=][&step=]` answers the traced contour lines per group
over the built columns, with every modifier run, as flat `[x, z, x, z, …]` runs. The terrain in **numbers** is
read off the stored board: `slopes`, `transect` and `column` (`docs/world-scan/read-backs.md`).
`POST .../sketch/columns` answers the whole built world as per-column runs; it is the heaviest of the three (it builds the map, and the answer is kept with the built
world, so the same layout and intent asked again is read rather than rebuilt) and the only one that reports
what stands *above* the surface, so it is the read for asking what a structure or a marker actually occupies.

**The finish previews draw, in SVG or as PNG on request.** `POST /terrain/material-preview` and
`/terrain/theme-preview` answer a material and a theme as they will paint, the theme as a cut-open sample
plateau. The default is **SVG text inside JSON**, which the client renders
inline, and both also answer **`?format=png&view=…`** with one named view as raw `image/png` bytes:
`view=plan|section` on `material-preview`, `view=section` on `theme-preview`. Both
encodings come off one `CellRaster` per picture, so they cannot disagree; a view name an endpoint does not have
is a 400 naming the ones it does.

**A thing that stands is drawn as a picture or turned in 3-D.** The card sets (`/terrain/boulder-forms`,
`/terrain/species`) and the library cards answer a picture of it, textured where the studio has sprites and
isometric where it has not. `POST /house-styles/preview`, `/tree-styles/preview` and `/boulder-styles/preview` answer the stamped blocks as
columns for the editor to turn. To look at one as an agent, post it in a sketch to `POST /preview`.

**After the first build**, the map holds rasterized world geometry and three more reads open up:
`GET /map/{slug}/top-surface` for the per-column surface colours, `GET /map/{slug}/segments` and
`GET /map/{slug}/column-floor`. Data again, not pictures.

**The pictures of a stored sketch are the world reads.** `GET /map/{slug}/render/…` builds the world the
stored layout and intent describe and draws it — from above, in the round, in section, walked, or from a
player's eye in the game's own sprites — each with a `?format=text` twin; `docs/world-scan/read-backs.md` is the
catalogue, and `GET /map/{slug}/views` lists the eye's views the Review phase shows.

**`GET /map/{slug}/report` is every one of those reads at once**, off one build: the three numbers first, then
each reading beside the route that answers it alone, then the pictures by route — drawn too on
`?pictures=true`, and the whole as one document on `?format=text`. It is the read an agent takes after a store.

## Where the rest is

The layout document's fields, every route, its body and the codes it fails with are in the schema at
`/api/openapi/v1.json` under the `Sketch` tag, and every refusal and complaint is in `GET /api/rules`.

## Limits

Sketch draws the ground and everything on it, and it does not know what any of it is *for*. It has no teams,
no spawns, no goals, no build zones and no protection: a map begun here reaches Configure with geometry
and nothing else, and a map that came from a plan carries the plan's intent unchanged through this tool.

**An enclosure is stated over the API.** The canvas draws an enclosing shape's outline as the ground it is and
has no control for `clearance`, `cover`, `entries`, `added_void`, `no_void`, `openings` or `cores`; its build
and carve switch would turn the shape into a `subtract`.

**An enclosure has one roof and the lower roofs of its rooms.** A roof higher than the enclosure's over part
of the floor is not stated, and the lining is one theme's wall. Only the debug world of `GET …/stages?wool=true`
paints by the ground stage that wrote a course.

**`frames`, `sides` and `points` are stated over the API.** The canvas draws a lofted shape's or a mesh's
outline and has no control for any of the three; an edit of the shape in the browser writes them back as they
were read, so points moved on the canvas leave the frames and the mesh's points where they were stated.

**A Tunnel's brush is stated over the API.** The Carve inspector has no control for `brush`, and edits the
modifier as the JSON it was read as, so a save from the browser keeps it.

**A cliff's shelf is drawn station by station.** The share of stations that carry a shelf, where a shelf lies on
its frame and how far the top line may wander are drawn afresh at every station, so neighbouring stations can
disagree by the whole range (`TS245`). A cliff with no laid ground behind its
top drops sheer on its far side to the ground that was there.

**A mask is a traced outline.** The canvas draws a mask by tracing it and edits it by its points; an ellipse area
is written in the document and has no drawing tool, nor has a rectangle.

**The stack shapes one height per column, and its water stands only over drawn ground.** The carves cut space
under that height in the built world, which the walk and every world read see; the column reads and the 3-D view
read the column's top and do not.
A Coast's sea floods the columns its mask covers that some shape built, so a sea meant to reach the board's edge is
a shape drawn out to that edge with the Coast over it; past the last drawn column is void.

**A solid is made in the inspector, not dragged out in the dock.** The dock draws a rectangle, a
polyline and a polygon, by its corners or freehand with the Lasso; a box, cylinder or sphere is that footprint read as a solid by the Form row. A dock tool that drags a chosen solid out is open (`TS212`).

**Only Draw edits geometry.** Theme and Decoration run the canvas as a selection surface: a group or a shape
can be picked, and the view panned and zoomed, but nothing can be moved, resized, rotated, reshaped or given a
vertex. Terraform draws and edits the masks of the modifier stack and no shape. Theme and Decoration reach the
ground the Draw phase owns by *picking* it — one to assign paint, one to place things on it — so an edit offered
there makes the gesture that selects a group the gesture that reshapes it, from a rail with no snapping and no
height controls to make sense of it. Decoration was the one that did not, and the way it showed was a plinth
dragged out from under a spawn: the piece the plan projected stayed where it was, the ground under it did not,
and the ground it left behind fused into an island of its own.

**Notes are an admin's alone.** A member reads and writes none, and a token carries the notes permission only
where its person is an admin, so the author's feedback is not a channel anyone on the whitelist can post to.
Nothing tells an agent there are new notes; the author does. A lasso drawn in the column sends at most 300
points of its outline, which keeps the pick's query inside a request line — the outline is thinned evenly, not
cut short. The pictures sit in a folder beside the database rather than in it, so a backup of the database
alone is not a backup of the notes (`docs/deployment.md`).

The rooms are drawn in from the intent, and **no shape edit reshapes one**. A spawn or wool room and the
building inside it are rendered so they stay visible while the ground around them is refined; a vertex, bend
or shape patch on one is refused, and a room is moved and resized as a play piece instead.

**Every other play piece is drawn too, from `GET /map/{slug}/intent/pieces`**: each monument and core at its
structure's footprint, each iron cube at its rectangle, each build area and water lane at the rectangle round
it with its corners as `ring`, each approach wall as the
band two blocks thick along its line, each defence chest at its block, and the
observer at the block it stands in, and each room's point — where a spawn's team arrives (`spawnPoint`) and where
a wool is dispensed (`woolSpawn`) — at the block-wide square centred on it, its id the room's with `-marker` after
it, in its kind's colour (`PlayPieces`). Unlike a
room none of these is ground, so none is a shape of the layout: the canvas holds them beside the rooms and
writes none of them into a save. An image the symmetry draws that the intent does not store, and an iron cube
seated in a spawn room, is drawn dashed and cannot be picked, since it moves only with the piece it is an image
of or the room it stands in.

**Any of them can be picked and moved, and a room corrected.** In Layout a click lands on the piece under the
cursor and never on the ground under it, a double-click reaches no shape, and a click on empty canvas or Escape lets
the pick go; in Ground a click lands on the ground and never on a piece. Changing step lets go of what the other
step picked. The picked piece is ringed on the canvas and opens a rail of its own: what kind it
is, whose it is, its extent, and — for a **region** — its height. A room
stating no height stands level on the ground the modifiers leave under it, its field reads *Auto* and its note says so; one the layout
states a height for stands at that height. Correcting it writes the number, the author's-height flag and `hold`
together on the room's record, so the room stays at the number whatever the modifiers do around it (*How a room
meets the stack*). A **building**
footprint carries no height of its own — the region it stands in is what the room's ground is held at —
so its rail states that and offers no field, and a piece that is not a room has a rail of its kind and extent
alone. Picking a piece drops whatever terrain selection was standing,
chrome included: one click selects one thing, and a room and the ground under it are two.

**A picked piece drags, and where a room is belongs to the intent.** The drag is block-granular and snaps to
nothing — a region's edges answer to the plan's grid rather than to the shapes drawn beside it — and the
release **asks** rather than tells: it writes through `PATCH /map/{slug}/intent/pieces/{id}`, addressed by
the play piece's id — a region's shape id is its piece's, a wing's is that id with `-building` after it and
`wing` naming which —
and a refusal puts the rectangle back where it stood and says why on the rail. That is the whole of what keeps the
two from diverging, since the sketch draws these rectangles out of the intent in the first place. Moving the
**region carries the room seated on it** — the marker players or a wool arrive at, the building raised on it,
the iron beside it, the entry seams its doors are cut on — because the region *is* the ground rather
than a zone drawn beside it, and leaving any of them behind puts it off the ground it belongs to. Moving the
**building** — any wing of it — moves the whole house alone, and one carried outside its region is refused
under `WX12`. Moving a
room's **point** moves the point alone, by whole blocks, and one carried outside the room's building — or its
region, where the room states no building — is refused; its rail shows the point's `X` and `Z`, and it turns
and is deleted only with its room. A wall's **end**, dragged by its grip in Layout, moves alone and is the one
drag that snaps, to the outline of a drawn shape (Layout, above). **A room's region, a build area and a water lane also resize**: a placed rectangle of another span is the
piece's new size. A room keeps its marker, its building, its iron and its doors at the same fraction across the
region — a point on the half-block it stood on, a wing on whole blocks — and is refused where a wing would come out
under 3 blocks or its marker outside its wing. A room under 5 blocks across (`WX2`) or over 20×30 (`ST10`) is
complained of. A
goal is centred on its anchor and a building is reshaped whole through its house, so either refuses a span other
than its own. **The whole orbit
moves**: every image of the piece's authored unit — the pieces of one kind sharing its stamp — moves by the
drag's displacement turned through the symmetry, so dragging red's spawn five blocks east across a mirror in x
moves blue's five blocks west, and a building is held inside its own region on every image it carries. A piece
stating no stamp is its own unit and moves alone, and the route's `alone` moves one image without the others.
The rest move the same way, block by block for the pieces that stand on whole blocks, and a build area or a
water lane, which carries no stamp, moves the areas standing where the symmetry carries it. Where the intent
states no symmetry — a compiled intent states none — the route takes the board's from the sketch's
setup. The same route **turns a room** a quarter at a time about the middle of its region, its doors and the way
its players face turning with it, and a mirror image turns the other way (`docs/tools/configure.md`); the rail of
a picked room, building, build area or water lane turns it with its two turn buttons.

The layout model carries one shape type the **Draw** dock cannot draw: an `ellipse`, which rasterizes as a 64-gon
and arrives only in a document written outside the editor.

A placed building's `wings` can state an L, a T or a U, and the build composes them into one house under one
style the way the stamper always could (`G177`). On the canvas each wing is drawn as its own rectangle and the
rectangles are joined with `mod+g`; the joined building is filled as one silhouette with each wing outlined
dashed inside it, the picked wing in the selection ink and wearing the transform box.

Symmetry here is a **preview and a mirror flag**, not a constraint. Shapes are drawn on one side and copied at
export for every group that opted in; nothing stops an author drawing across the axis, and nothing checks that
the two halves agree.

Almost nothing refuses a sketch. The only questions that stop one are whether anything was drawn at all and
whether a bound house form is one its own geometry can be built from; the board rules above are complaints a
map's findings carry, and there is no score over the drawing itself. What a board plays like is Configure's pre-flight and, past that, a human's.

**Only a stored board is pictured.** The world reads and the Review phase draw the world the *stored* layout
and intent build, which is why the phase saves before it draws. A working layout posted as a body — what
`Gauging the result` checks before saving — answers only in data: theme runs, contour polylines, the built
columns, and SVG for the finish previews.

**The pictures that do exist are now built to be read.** They used to imitate what a map looks like — grass
green, leaves green, stone grey — and a green tree on green ground was invisible in a picture meant for
reasoning; the top-down world read-backs and their per-layer isolations (ground, structures, foliage,
goals) now paint deliberate false colour instead, one high-contrast hue per category, and the plan render
carries a key naming each ink and draws a build zone as a dashed outline, so a build zone is never read as water
(`B90`'s pictures, `B98`/`B95`'s legibility and key). The rule to work by is unchanged either way: **a render answers "did what was authored come out", not
"what is this"**: it is a check against the document, never a source of meaning on its own.
