# Map generation — the vocabulary (every type, by concept)

This is the **living catalog of the types** the box-model generator introduces, each described as a
*map-generation concept* — what it **means**, not its fields or signature. It sits between two other things:
`model.md` **§1** defines the abstract *terms* (form, interface, width, budget…); `model.md`
**§9** is the *code map* (which file); **this doc names the types that embody the ideas**, in the order the
concepts appear in the pipeline, so a newcomer can read top-to-bottom and learn the vocabulary once.

**It is a living document.** When a task adds, renames, or retires a type, update the matching row here in the
same commit — the same discipline as the task board. A type without a plain-language meaning here is a type
that will confuse the next person. Planned-but-unbuilt types are listed *italicised* with their task id.

The pipeline these are ordered along (from `model.md` §1):

```
budget → boxes → interfaces → shapes → fill → compose (grown unit) → plan → derive → evaluate → realize
```

---

## 1. The budget — what sizes everything

The budget is **two currencies that must both balance** (§2): **land** (walkable terrain area, set by the
player count) and **footprint** (total box area — terrain + build + gap, set by the partition). A build zone
costs footprint but not land; that difference is what fragmentation spends.

| Type | What it means |
|---|---|
| `ComposeEnvelope` | The per-compose budget in one value: the size band, its land-per-team and that budget split into the unit's share and the mid's, the map and wool corridor widths in cells, the board extent, the symmetry mode and the cell size. Everything downstream is sized from it. |
| `Envelope` | The step that *derives* a `ComposeEnvelope` from a request: player count → band → the band's measured land, coverage and aspect draws → board extent. |
| `ComposerNumbers` · `Chance` | **Every number the composer works with**, each with its name: the sizes and shares of each role as `Limit`s (`ByRole`), and the share of draws that come out one way (`Chances`). A share is of the land one team spends on its own side. |
| `ComposeRequest` | The whole input to a compose: players, teams, symmetry, seed, cell size. |

## 2. The boxes — the coarse scaffold

Before any piece is filled, the budget draws a **coarse partition of typed boxes** (§6). A box is a *bounding
envelope, not a fill target*: its contents must touch its edges and stay connected but need not fill it solid —
that is what lets one shape take many footprints inside a fixed envelope. Boxes exist only during composition;
no finished map carries them.

| Type | What it means |
|---|---|
| `Box` | A typed bounding envelope the partition allocates — a rectangle a fill lives inside — carrying its **footprint** (its rectangle) and its **land target** (how much walkable land it should hold). The two-currency budget's per-box half. |
| `TeamRoles` | What a box or a size limit is for: **team · hub · spawn · wool · front line · crossing**. The role decides which forms may fill a box and which limits size it. |
| `BoxRef` | A piece's **box ownership** — which box's fill it belongs to. With the piece's part it forms the full label (`wool-a/entry`) every compose-side rule binds to. |

## 3. The interfaces — how boxes touch

An **interface** is always a shared **edge interval** — a position and a width — where two boxes meet (§6);
never a point. The **interface width** is the master variable of generation (§2): it sets connectivity,
classifies the joint, and gates the fill menu.

| Type | What it means |
|---|---|
| `EdgeSpan` | One **stretch along a side of a rectangle**: the `Side` it lies on and the `Span` it covers along that side. It lives in Geom; `ShapeRelation.SharedEdge` answers the stretch two rectangles share, and `LocalTo` counts it from a rectangle's first cell on that side, the frame the composer's boxes read their edges in. (B42) |
| `RectLayout` · `RectJoint` | Rectangles laid beside each other and the **joints** where they abut, read off the rectangles alone: a joint names the two rectangles by index and the `EdgeSpan` of the first one's side they share, and `Whole` says whether that stretch is a whole side of one of them. `Lay` stands a rectangle on a stretch of another one's side, the one way a box is built from its joint. It lives in Geom; the composer reads the joints of a team's boxes through it, and a house plan's wing joints are judged over it. |
| `BoxEdgeInterface` | The **facts** about one box edge: its length and its **intervals** — the per-piece stretches on the edge, ordered along it, each an `EdgeSpan` beside the piece's part (the room included), so two pieces on one edge are two disjoint intervals with the gap between them. It **observes, it does not judge** — whether the edge may *dock* is judged by `Docks`. Read off the compound, so it moves with it. |
| `Docks` · `DockCriteria` | Whether a form may lie against its hub at one side, judged as two criteria over stated rectangles: **every entry lies on the docked side**, and **the room keeps off it**. The roles are the `LayoutRoles` words entry, form room and docked side. |
| `ContactKind` | The raw **piece-to-piece contact** reading, straight off the terrain rectangles: `Land` (they merge into one walkable mass) · `Narrow` (a thinner walkable seam) · `Corner` (a bare point — never connects) · `Overlap` · `None`. |
| `Contact` | One classified contact between two named pieces (its kind, its border length). |

## 4. The shapes — what fills a box

A wool box is filled with a **compound ending in a room**. Shape identity is its **turn count plus the wool's seating**,
read *width-independently* (§4).

| Type | What it means |
|---|---|
| `CompoundForm` · `CompoundForms` | The **one list of forms** a compound takes (`model.md` §4), read by topology alone and never by width: `I · L · Z · Scythe · Clamp · U · H · Donut` for a compound ending in a room, `I · L · U · Donut · E · P · G · DoubleHole · TwoU` for one without — one word naming one shape whichever box holds it. `G` is a ring + an L, one enclosed void plus a three-walled bay. `ShapeEmitter` and `ShapeClassifier.Classify` build and read the forms ending in a room, `CompoundEmitter` and `ClassifyCompound` the room-free ones. `CompoundForms.Word()` is each form's stored token (`double-hole`, `two-u`, otherwise the lowercase name), `Arms()` and `SpineWith(arms)` the spine forms L/U/E by arm count. An isolated wool — no ground reaching it — has no form: `Classify` answers null. |
| `CompoundParts` | The **parts** a compound's pieces play (`model.md` §4): **structural parts** `run · bar · leg` (shared by every box kind), `entry` (the docking rect) and `room` (the piece the compound ends in), qualified `entry-run`/`room-run`/`entry-bar`/`room-bar` when a form has two. A part is a **template position**, not a property of a rectangle — a scythe's `entry-run` and a donut's `leg` can be the same rectangle in different parts. Each form is an ordered template of these, the room last. |
| `RoomPlacement` | Where the room sits relative to the last segment: `Inline` (caps it straight) or `SideTuck` (ducks off its side — still reads as the straight form). |
| `Side` | A side of a box (`Geom`): `North` (low z), `South`, `West` (low x), `East`. Names a form's **mouth** (the side its entry docks a host through), and is the same value a room's wall and a door's edge are. |
| `Turn` | One of the eight ways a square lands on itself (`Geom`): none, a flip side to side or top to bottom, a mirror across either diagonal, a quarter turn either way, or a half turn. It lays a box-local shape back onto its own box, and every symmetry image is one. Every orientation in the composer is one: the emitter's flip, the turn taking a form's mouth to the top, and the turn laying a mouth-up approach or a spine-up compound onto the edge it docks (`Side.NorthOnto`: North the identity, South a vertical mirror, West and East a quarter turn). `Compound.Turned` carries piece and vacancy rects, the marker and every vacancy mouth through the same turn, so per-form geometry is written once instead of four times. |
| `SizeBands` | The **four sizes a CTW map is built at**, in `PgmStudio.Vocabulary` as words rather than an enum since the composer keys its budget on one, the compose surface answers which a board was built to, and the client offers them as the sizes a caller may ask for: `nano` 6–13 players a team · `micro` 14–21 · `milli` 22–31 · `centi` 32 and up. `Of(players)` is the one statement of the ladder and `Rank` orders by size rather than alphabetically; `Players(Centi).High` is the ceiling a request is clamped to, since centi is the top. A map is built for a range, not a count, so the band is what the land budget and the corridor width read (G8, G2). |
| `NegativeSpaceKinds` | The **wall-count escalation of negative space**, in `PgmStudio.Build.Composition.Shapes` as words rather than an enum, since the composer and the plan lint both spell them: `notch` (wrapped by two edges — the L's corner) · `bay` (three — the staple's recess, the hook's bay) · `hole` (enclosed — the ring's void) · `open` (at most one wall — plain outside, not a feature). `Of(walls, enclosed)` is the one statement of the escalation and `Rank` orders by it rather than alphabetically. The classes that decide which voids are publishable, which edges remain offerable, and which gaps `WL12`, `WL20` and `LN6` measure. |
| `NegativeSpace` · `ClassifiedEdge` | One connected negative space read off a compound or off a board's own terrain (its kind, cells, wall count, parts, `Crossings`, and its **own compound `Form`** — the void read as a compound: the uneven branch's bay is a `U`, a spine-less space has none), and its `Mouths` — one `EdgeSpan` per open direction (bay 1, notch 2, hole 0) — and one maximal straight boundary run classified on **three independent axes**: the space it **faces**, its **owner** (`OnRoom` — the room's own wall), and the **guard** (`Guarded` — inside the room's clearance margin). Runs split where any axis changes; the free offerable surface = `Open` ∧ ¬`OnRoom` ∧ ¬`Guarded`. Ownership/guard are facts; the never-attach verdicts over them are the docking gate's rules. |
| `NegativeSpacePart` | One rectangle of a space's **slab decomposition**, classed by its **own** compound walls (siblings count as open) — the layer that lets rules reach an inset feature: the uneven branch's six-edge bay is a U whose mouth-spanning bar part reads notch-grade and borders the short arm's tip, while the space-level bay class stays correct. Under a clearance read a part also splits against the room's margin, the covered piece `Guarded` (non-publishable). |
| `SpaceCrossing` | One straight line over a negative space that terrain closes at **both** ends — its length in cells, the owner walling each end, and where it starts. This is what a player crosses: a run open at one end is a way out of the space rather than a gap over it, so only closed runs are measured. `BoardStructure.Spaces` carries them for an authored plan and `WL12`, `WL20` and `LN6` read them against a floor in blocks. |
| `CompoundEdges` | The **edge-taxonomy reader**: classifies any rectangle set's negative spaces and boundary edges from geometry alone — the derive-side, shape-relative generalization of the emit-time `ShapeVacancy` publication (works on wool and spawn compounds, the hub's and the front line's, and a board's own terrain). |

## 5. The fill — emitting a shape into a box

**Emit** fills one box with one base shape (forward); **fill** is the profile-gated entry point over it. "No
shape fits" is a *signal*, answered by changing the box — never a crash.

| Type | What it means |
|---|---|
| `FillMenu` | **The forms a box of each role takes**, `FillMenu.For(role)`: wool `I · L · Z · U · H · Donut · Clamp`, spawn `I · L`, hub `I · L · U · Donut · P · DoubleHole · G`, front line `I · L · U`. A draw picks by index, so the order decides boards. |
| `BoxFiller` | The **one profile-gated fill entry point** over a positioned `Box`: validate/pick a legal form that fits, emit it, and report the **land** the fill spent against the box's land target (the two-currency balance). The spine the partitioner (G63) drives. |
| `ShapeEmitter` | The **pure geometry of the forms ending in a room**: `Emit` fills a box with one of `ShapeEmitter.Families` as a `Compound` ending in its room, with the marker. No roles, no ids, no plan types. |
| `Compound` · `Piece` | A **shape combined out of rectangle pieces**: each `Piece` a `ColumnRect` of plan cells with its part, the bays, holes and notches they leave (`ShapeVacancy`), and — for a wool or spawn compound — the room as its last piece and the `Marker` point inside it. `Room` and `WithoutRoom()` read the two halves. `ShapeEmitter.Emit` builds one ending in a room, `CompoundEmitter` one with no room, each for a `CompoundForm`. |
| `CompoundEmitter` | Emits the **compounds with no room** the vocabulary names but `ShapeEmitter` can't build, as `Compound`: `SpineArms` (a spine with K arms — L, U or E, capped at 3, arm placement a knob), `Rectangle` (the solid I), `Donut`, `DoubleHole` (a ring + a docked U — holes equal or variant, the U slides), `P` (a ring on a longer bar — the loop slides), `G` (a ring + an L — the ring's hole plus a frontline-sealed bay, the asymmetric cousin of DoubleHole), `TwoU`. Each classifies back through `ClassifyCompound` — the compound mirror. Standalone (not docked or composed); the compounds the hub and front line take. |
| `RingWalls` | The **four wall widths of a ring**, in cells (top/right/bottom/left) — the widening knob every ring-bodied form shares (the `Donut`, the `P`'s loop, the `G`'s ring, the `DoubleHole`'s, the donut's). `Uniform(laneWidth)` is the equal-walled ring; a wider side is how an author says more play flows through there. Widening **spends the box's slack**: the walls thicken and the hole narrows, the box does not grow. Emitters bound it by geometry only (every wall ≥ 2, walls must leave a hole); how far the widths may differ is the **sampling law** the composer owns — `TeamUnitAllocator.ChooseHubWalls` widens **one** side, drawn evenly from the four, capped so the widest is never more than twice the narrowest (the frontline arm law's spread), and only where the hole keeps a corridor's width. Attached parts keep a plain lane width (the `P`'s bar overhang, the `G`'s L-upright, the `DoubleHole`'s U), which is why the widened overloads take both. |
| `WoolBoxEmitter` | The **wool binding** over the emitter: fits a form to a box — its minimum box in the dock's frame and the turn that lays the mouth-up emission onto the edge the box docks — and returns the box-local `Compound`. |
| `SpawnBoxEmitter` | The **spawn binding** (the second box kind): `Fill` over the spawn's menu ({I, L}, small boxes), the room a `spawn`-role piece and its marker the spawn's, mapped into the growth frame. |
| `ShapeVacancy` | **Negative space** a fill leaves inside its box, exact by construction, box-local: `bay` (open toward one edge) · `notch` (a corner remainder) · `hole` (enclosed by the shape). |

## 6. The grown unit — the composed pieces

Composition produces one team's **grown unit** in a relative frame, which the symmetry then fans into every
orbit image. Pieces carry their labels here and drop them at assembly.

| Type | What it means |
|---|---|
| `UnitPiece` · `UnitPieces` | **One rectangle of a team unit** with its id, its map-level **role**, its **part** in its compound, and its **box** ownership — `(box, part)` is the full label (`wool-a/entry`) the compose-side rules bind to. Labels ride every compose move and drop only at assembly. `UnitPieces.Lay` moves a filled compound from its box onto the board and works out each piece's role once, from its part and the box kind; `UnitPieces.AsPlan` lays one compound as a standalone plan for the classifier and the shape pages. |
| `TeamUnit` | **One team's half of the board**: its pieces, the `Marker` its spawn stands at and the way the spawn faces, and the markers its wools stand at, in plan cell coordinates — what filling the boxes of a team produces for the composer to assemble. |
| `Marker` | A **point inside a piece**: the piece by id and the offset from its minimum corner, in cells. The spawn and every wool stand at one; `Composer` turns it into a plan marker's block offset. |

## 7. The plan — the authored artifact

The **plan** is the author-intent layer (§4): only what a machine cannot recover. Everything structural is
*derived* from it, never written back.

| Type | What it means |
|---|---|
| `ComposedBoard` | The composer's **working board**, in memory only: the unit's pieces, their roles and heights, the declared voids, the mid band, the spawn and wool markers and the walls. `BoardCompiler` compiles it to the sketch and intent a composed board is handed over as. |
| `BoardPiece` | **One piece** of a composed board: its rectangle (cells), its role, its height where it differs from the board's. |
| `PieceRoles` | (`PgmStudio.Vocabulary`) The **map-level piece roles** (the *role* taxonomy, distinct from parts): `piece` (anonymous) · `wool-room` · `spawn` · `buffer`. `piece`/`wool-room`/`spawn` make terrain; `buffer` is the one annotation. |
| `BoardZone` | A **build zone** of a composed board, in cells: the mid band. |
| `SpawnMarker` · `WoolMarker` · `BoardWall` | Where a composed board's **spawn and wools** sit (piece, block offset, facing), and the seams its defence walls stand over. |
| `BuildCeiling` | The two numbers a finished map's vertical frame is: **20** blocks of build clearance over the **mean** top of the built terrain columns, and **5** more to a goal marker's floor. `Surface` takes the mean and `Of` adds the clearance; nothing standing on the ground is in either. In `Build`, applied in `WorldBuilder` as soon as the terrain is laid (`G6` amendment 42). |
| `ReadMap` · `PieceReader` · `ReaderTable` | A map's documents read once: the intent on every team's side, the ground (`BuildGround`), the build options, the symmetry and the **piece list** in build order. `ReaderTable` has one row for each field a piece is stated in, of the intent or of the layout. In `Build/Reading`. |
| `MapPaint` | What a map is painted with: its themes by name, and the theme of every column of a layer. The settings of every paint piece and every snow piece. In `Build/Paint`. |
| `Recipe` · `RecipeCatalogue` | What one piece word takes: its settings types, its size or how the size is found, its form, and whether a team colours it. One row for each word. In `Build/Place`. |
| `OperationRow` · `OperationTable` · `BuildLoop` · `BuildSite` | The stage a piece word is built in, the operation the log records and the function that builds it; `BuildLoop` runs them, and `BuildSite` is what that function writes to and reads. In `Build/Builder` and `Build/Place`. |
| `PropCopies` · `DressingSite` · `PlacedCopies` | One prop with its **copies** on every side, the dressed ground they are placed on (the claims, the roads, the answers), and what placing them laid. In `Build/Place`. |
| `Finding` · `Findings` · `Severity` | **One thing wrong with something an author wrote**, in the one shape every gate in the studio answers in (`docs/refusals.md`): a stable rule id, a sentence carrying the measured numbers, and what it is about — a document field, the ids it indicts, or neither. A refusal stops the work, a complaint rides along with it, and a finding with no severity is a report. `Findings` is what a gate answers — every gate is `Check`, and `Refuses` rather than `Count` is the question, since a gate reporting complaints answers a non-empty list for a good document. Lives in `Vocabulary`, a leaf referencing nothing — the only project a gate below `Api`, the HTTP surface and the WASM client all reach, which is what lets the record be serialized rather than mirrored. |
| `BoardRules` | The rule ids cited for the ground's own structure: ground meeting at a single point (`PC-C`), a sketch board check, and an approach wall against a wool room (`PL13`) or with ground past its end (`PL17`), both criteria on the built map. |
| `BoardEdges` · `ZoneReach` · `ApproachWall` | The **board rules a structure answers** whatever ground it was derived from, so the sketch's `SketchBoardCheck` asks one code: `BoardEdges` holds the narrowest run of a gap beside a goal (`WL12`, `WL20`); `ZoneReach` a build zone running past the last ground it docks (`BZ9`); `ApproachWall` the standoff numbers an approach wall is held to (`ST11`) and the mouth the criterion `approachWallMouth` states (`ST8`), which the composer's `WallPlacer` reads too. |

## 8. The derived reads — reading structure back

**Derive** reads structure back out of geometry (the inverse of emit). Two derivers read *different things*
(§6): the **shape deriver** reads one wool box's form; the **board deriver** reads the whole board's
connectivity.

| Type | What it means |
|---|---|
| `ShapeClassifier` | The **shape deriver**, read on `Columns`: reads one box's terrain (or a `Compound` with its room) back to its `CompoundForm`, or null where no ground reaches the room (width-independently); `ClassifyOpen` reads the corridor's bend as a `LaneRead`; `ClassifyCompound` reads a `Compound` with no room back to its `CompoundForm` (voids · arms · bends). The emitter's mirror, on both the approach and compound layers. |
| `LaneRead` | The **open corridor read**: `I / L / Z / Complex / Plaza / None` — the board-level bend of the lane a wool room caps (distinct from the wool-box *form*). |
| `PartAssignment` | The **part deriver**: re-derives every emitted piece's part from topology alone (path order, adjacency, hole-edge geometry), closing the mirror at the part level. |
| `ContactGraph` | The **composed board's connectivity**, rect layer: every `Contact`, the build regions, the gap links, the islands; what the compiler fuses shapes and cuts doors by. |
| `BuildRegion` · `GapLink` · `InterfaceSegment` · `FrontlineEdge` | The connectivity pieces a board carries: a **build region** (typed by what islands it links), a **gap link** (a void a build region spans, with its hop distance), an **interface segment** (a shared edge), a **frontline edge** (where fanned images meet — a derived edge attribute, not a piece). |
| `BoardDeriver` · `BoardStructure` | The **board deriver, raster layer**: islands (team/objective/neutral), hole classes (encased/gap/frontline/middle), build-zone kinds, the intra/self bridges, the wool lanes, and the mid form — the whole read of a board, taken off a `BoardGround`. |
| `BoardGround` · `BoardWoolRoom` | The **ground a board is read off**, in cells: each standing cell's owner and team image, the build cells, the declared voids, the owners a spawn or a wool stands on, every wool room at every image, and the authored image's own terrain. A sketch states one (`SketchGround`: groups and rooms as owners, a cell's team the image of the spawn nearest it). |
| `Walk` · `WalkGround` · `WalkCost` · `WalkPath` · `WalkAim` | The **one traversal a distance is measured with** (`PgmStudio.Geom`), eight-connected and octile — a diagonal needing ground on both cells it squeezes between, so a corner over a drop is walked round — answering `(reachable, distance, blocks, drops)` — distance in blocks, blocks in blocks *placed* (a rise of Δ costs Δ−1, void bridged costs one a cell), a drop free to 3 and counted beyond it, water doubling the distance it covers. Nothing is weighted: `WalkAim` picks whether the route minimises distance (`Travel`), placed blocks (`Reach`) or exposure to an edge inside a `Detour` allowance (`Comfort`), and outside `Comfort` the clearance breaks a tie rather than being charged. `Field` prices every cell from one origin in a single solve, `Corridor` sums two fields into the ribbon of cells a route within an allowance can reach, and `Crossings` sums two into the seats the sides meet on — one per way across, each stretch's widest cell — so a coverage read and a per-pair distance cost one traversal apiece rather than one each. `WalkGround` is the per-cell answer every reader fills in — `SketchMeasures` from the sketch, `Analysis/WorldWalk` from a scanned or built world, narrowed per team by `WorldWalk.For` where an `enter` rule bars one. |
| `FrontLines` · `HoleWidths` · `IslandGaps` | The width of a front line and its share of the island's side (`FR9`, `FR8`), the narrowest way over a hole (`LN6`), and the void between two islands one build zone joins: between the teams (`CT12`) or on one team's side (`G5`). Measures on the regions of the board reading, in `Measures`, judged by `LayoutCriteria`. |
| `BoardWays` · `WayGround` · `Seated` | The shortest way from each wool or spawn to its team's crossing or nearest spawn (`SP10`, `WL9`, `WL10`, `WL15` to `WL19`), the share of the ground on no way between two spawns or goals (`LN5`), and the share of the defenders' way the attackers walk too (`CT14`). `Seated` is a stated spawn or goal on the ground nearest its point. Measures in `Measures`, judged by `LayoutCriteria`. |
| `StructureSummary` · `StructureNames` | The **unit's structural read as one small fact**: the sorted wool forms (`ShapeClassifier.Classify` per wool box), the hub compound form, and the frontline form or `none` (`ClassifyCompound` per hub/frontline box). Read off the labeled grown unit (box + part), never a finished map, so it works uniformly on a bare unit and needs no labels stored back. `StructureNames` maps it to lowercase display/filter tokens, each a form's `Word()` (`donut`, `u`, `i`, `double-hole`) or `none`; `Canonical()` is the stable bucket key (`wools:donut,l\|hub:donut\|front:none`). The **filter fact** for the browse sieve (G117) and the bucket key for verdicts (G118) / duels (G120). |

| `ShapeCatalog` · `CatalogShape` · `CatalogTier` | The **vocabulary as data the studio renders**: one entry per shape the pipeline can put in a box — every form, emitted once mouth-up, deduplicated by cell pattern, and wrapped as a standalone `symmetry:none` plan. Each carries a `CatalogTier` saying how far it gets: `InMix` (a sampler draws it), `Reachable` (`BoxFiller` fills it and the menu lists it, but nothing asks — Z, G146), `EmitterOnly` (off the menu, or a knob `WoolBoxEmitter.Fill` does not forward — the scythe, G145's five). The reachable set is **collected by running `WoolDesign.Draw`** over seeds and the grid of inputs it reads, never by restating its laws, so retuning a chance or a cap in `ComposerNumbers` moves the catalog with it. Backs the `/catalog` page (G144). |

## 9. The composer — the moves

The **composer** runs the pipeline: budget → grow one unit → carve the mid → optional cut → assemble → gate.

| Type | What it means |
|---|---|
| `ComposeRequest` | The **input**: players per team (6–47, clamped to the ladder's own top band), team count (2 or 4), symmetry, seed, cell size (4 by default). Validated at construction — nothing else is given, and there is no geometry input (`model.md` §2.1). |
| `Composer` | The **entry point** — composes a full `ComposedBoard` from a request, running the design-doc order and gating every attempt against the evaluator on the sketch it compiles to (`Composer.Gate`). |
| `TeamUnitAllocator` | **Lays out the boxes of a team**: sizes and places the hub, the only box given absolute coordinates, draws its form, and has the spawn, the wools and the front line laid against it. Returns the boxes, the hub first; the joints between them are read off the rectangles by `RectLayout`. |
| `UnitPlan` | **Which side of the hub the spawn and each wool take**, and how many wools there are, as the team sees its hub (`UnitSide`). The front is the front line's. |
| `UnitRequests` · `NeighbourRequest` · `HubDesign` · `WoolDesign` | **What is laid round a hub, before any of it has a place.** A request states the role, the side of the hub and the size seen from the hub; a wool's also carries its form. `HubDesign` draws the size and form of the hub, `WoolDesign` those of a wool. |
| `UnitSeating` · `LaidHub` · `FrontLineSeat` | **Gives each request its place against the hub.** A wool with one entry (L, donut) needs only the entry on the hub's ground and may reach past it; any other box lies on it with its whole side; the front line may reach past the corners of the hub, each stretch it shares at least a lane wide. |
| `UnitPlan` · `UnitSide` | The frame-independent **placement plan**: which hub side each neighbour sits on — `Front` (toward the axis), `Back`, `Left`, `Right`. The decision layer under the allocator's geometry; the spawn takes the back or a lateral side, the wools go around it, and the front is the frontline's on every unit. |
| `TeamUnitFiller` | **Lays a form in each box of a team**, the hub first, and faces the spawn into the hub from the side it docks on. Returns the `TeamUnit`. |
| `WallPlacer` · `ComposedWall` | The **defence walls**: one bedrock wall per wool approach, across the attack's route, on a seam with void beyond both ends and `ST8`'s standoff from the room — two on an approach that encloses a hole, one across each way round, the ring's legs first; a straight lane is cut in two to make the seam, its wool-side half taking a `-inner` suffix. `ComposedWall` names the piece on the attack's side and the one on the wool's (`model.md` §5.14). |
| `UnitPlacement` | Re-anchors the finished unit on its **face** before the band is derived: the allocator anchors on the hub, but the face is what the mid docks. |
| `ComposeDescriptor` · `ComposerFingerprint` · `ComposerVersion` | The **reproducibility set**: what a compose was asked for, the recorded structural fingerprint of what it produced, and the version stamp that must be bumped whenever composer geometry moves (a moved geometry with an unbumped version fails `ComposerVersionTests`). |
| `MidCarver` · `MidResult` · `MidStone` · `CrossingDesign` · `MidForm` · `MidGrain` | The **mid**: the neutral build band between frontlines — its form is `f(frontline)`, so it is structured, not carved from solid. Flush and hull-exact, carrying a row of one to three `MidStone`s whose depth and placement two words settle. `MidForm` is where the row stands: `SingleRank` astride the axis, so each stone's own fanned image abuts it into shared ground; `DoubleRank` a hop clear of it, so the image is a second rank facing it across a centre void of two hops; `None` a crossing with nothing in it, which is what a split the face granted carries — a refused one carries the `SingleRank`, as deep as the stoneless gap leaves room for (`MidCarver.RefusedSplitDeepCells`). `MidGrain` is how finely it is cut: `Broad` is the band's own stone depth centred on the band, `Fine` is one corridor deep and keys to the faces of the unit's front row where each carries a stone. `MidResult.Grain` is what the crossing was designed at (which its depth follows) and `KeyedToFront` whether the row landed on those faces — neither is readable back off the rects. |
| `Frame` (`UnitPlacement.FrameOf`) | The **growth frame**: Geom's one frame laid on the symmetry axis, local x across the axis and local z away from it, so one grower serves every symmetry mode. |
| `ComposeRng` | The **deterministic RNG**: a fixed draw order makes the same request reproduce byte-for-byte. |
| `ComposedStages` | Everything **one compose attempt produced**, kept apart so tests gate each step. |
| `ComposedSketch` | What a composed board is **handed over as**: the plan compiled with its pieces fused by box (one shape per box, named for it, all in the mirrored group), and the intent it is played by. |

## 10. The evaluator — judging

The emitter can make anything; the maps' character is **what the evaluator refuses** (§8). `score = Σ
hard-penalty(violated well-formedness) + Σ w · envelope-distance(metric)`.

| Type | What it means |
|---|---|
| `LayoutEvaluator` | The **judge**: validates + scores a plan and returns the score with the **list of violated terms** (each citing a rule id) — the hard gate every composed plan must clear. |
| `Violation` · `TermScore` · `Evaluation` | A **failed term** (why, which rule, the subjects), a single term's **score**, and the whole **evaluation** of a plan. |
| `EvaluationProfile` | **Which terms run, at what weight.** `Composer` runs every term — the composer's gate and the browse feed; `Default` is the same less `ComposerFloors`, the floor only a composed board is held to (`woolOffCrossing`), and is what the sketch check runs. |
| `SpawnFrontFloor` · `WoolFrontFloor` | The two **composer floors on the crossing**: the spawn at least 55 blocks by the walk from the front-front build band (`SP10`), every wool at least 59 (`WL10`) — the author's judgement of composed boards. |
| `ILayoutTerm` · `TermKind` | A **scoring term** — a hard well-formedness rule or a soft metric scored by its distance outside a limit — and its kind. Terms are additive; the set never has to be complete. **Terms read the derived board (`EvalContext`) only — never a shape/form name or a box/interface** (those are compose-internal and gone by evaluation): docking validity is a *compose-side* gate, not a term; the evaluator's hard terms (WL8, the corner law) verify the *symptom* on derived topology instead. |
| `EvalContext` · `BoardGoals` | What every term reads: the derived board, its symmetry order, what it is played for (`BoardGoals` — its wool, destroyable and core counts) its walks and flow. `EvalContext.OfBoard` is its one constructor and reads the board a sketch builds; its `Findings` are the sketch's play check, so a hard term whose measure that check already takes (structural refusals, `PC-C`, `WL14`, `BZ6`) reads the finding raised under its rule. `SketchMeasures` asks the board terms of a sketch, the floors among them, block by block or at the cell a caller names, and reports those `Default` runs as complaints. |
| `BoardWalks` · `BoardMarker` · `GoalDistances.GoalGround` · `GoalSeat` | What the distance terms walk: the authored team's own ground and build cells with its spawns and wools seated on it (`BoardWalks`, each a `BoardMarker` naming the owner a finding highlights), and for a destroy goal the fanned closure with each goal and its orbit image and both spawn sets (`GoalGround`). The sketch states both (`SketchMeasures.Context`). |
| `Evidence…` (`EvidenceRect`/`Marker`/`Segment`/`Measure`) | The **evidence** a term attaches so a failure is legible on the board (the rectangle/marker/segment/number that shows *why*). |
| `Limit` | The range a measured value is held to: a name, the least and the greatest value that meet it, and the unit. Criteria and soft terms state the same type. |
| `FillFindings` · `FillRules` | **Why a box was not filled**, as ordinary findings: the box is too small, its role does not take the form, or the form is not built. |

## 11. Realize — the compile chain

The plan compiles one-way into two downstream artifacts (§2.1), each with one consumer:

| Type | What it means |
|---|---|
| `SketchLayout` | The **sketch** (`layout.json`): the realized geometry — polygons, béziers, per-anchor heights, layers — read by the rasterizer into a world. |
| `MapIntent` | The **intent** (`intent.json`): the concrete objectives — block coordinates, yaws, wool colours, monument wiring — read by the XML generator into `map.xml`. |
| `BoardCompiler` | The **compiler**, the composer's last stage: `ComposedBoard → (sketch, intent)`. |
| `Refinement` | **Everything a board states that its plan cannot** — the paint, the storeys and shapes drawn over the compiled ground, the outlines reshaped a point at a time and bent into coasts, the modifier stack, the theme registry, the biome, the room styles and the dressing, and the intent's date, credits, capture points, generators and shops. `Refinement.Apply` lays it onto the pair the compiler emits, in the order a hand works, and each statement is the one a Sketch route makes, so a board refined here and one edited by hand end the same. A statement reaching nothing is a complaint and one that does not say what it means refuses the source (`SourceRules`, `SR*`). |
| `BoardVoids` | The compiler's first step: **declares the board's negative space**, adding a `buffer` piece over every enclosed void a compound encircles and no piece covers, so a ring's hole survives as void instead of taking the fill its union outline implies. |
| `PieceDoors` | **Which walls a role piece's room opens through**, read off the same abutment for both kinds: a wool cage takes one door per entry segment, a spawn hall the walls its piece meets more board on, widest first and at most two. The one place the composer answers the question. |
| `SpawnFacings` | The **eight directions a player can look on arriving** — the four walls and the four corners between them — as the words a spawn marker states and the unit step each names. A direction only: the doors are `PieceDoors`', so a corner hall's player can look between its two exits and carry a 45° yaw. |

---

## The substrate (below it all)

Pure integer-grid geometry the whole stack reads cell topology through — no map concepts, referenced by
everything:

| Type | What it means |
|---|---|
| `ColumnRect` | The **plan rectangle**: min corner inclusive, max exclusive (`MinX`, `MinZ`, `MaxX`, `MaxZ`, with `Width` and `Depth`), in plan cells for the composer and in block columns for the world, the one rectangle of whole units. Every box, piece, zone and vacancy is one; `FromSize` builds one from a corner and a size, and `Columns.Of` lists its cells. `Rectangle` holds a region's bounds as fractional numbers. (B37, B210) |
| `Rectangle` | The **authoring rectangle**: a PGM `rectangle`'s bounds in world XZ as the `map.xml` states them (`MinX`, `MinZ`, `MaxX`, `MaxZ`), fractional because a region of an imported map may state any bound. `Covers(x, z)` is PGM's point test, inclusive on both edges, `Holds(inner)` asks whether another's bounds lie within its own, and `Around(region)` is the bounds round a region's rectangles; `RegionSpan` turns it into the columns it holds and `RegionSpan.HoldsBlock` tests one block. (B210) |
| `RegionRing` | The **region ring**: a region of the game settings as its block corners in ring order (`Points`, each `[x, z]` on whole blocks). The protection of a spawn or wool room, a build hole and a zone are lists of them, and `PieceArea` is the ring of a build area, with an id and the layers it keeps stamps off. `Cells` lists the columns whose centre it holds; a ring that is a rectangle is written to `map.xml` as a `rectangle`, any other as rectangles and half planes that hold the same blocks. |
| `ColumnRect` | The **column rectangle**: a rectangle of world block columns, min inclusive and max exclusive, so at whole-block bounds its numbers are a `map.xml`'s. What `RegionSpan.Blocks` answers for a `Rectangle`. (RP153) |
| `ShapeRelation` | The **shape relation**: how two shapes on one grid lie to each other. Its `ShapeContact` is apart, corner, edge or overlap; it states the shared edge's length in unit edges, the reach (fewest steps between nearest columns), the gap and straight distance between them, and whether the pair is nearer than a margin. Answered for two `Columns` by their columns, and for `ColumnRect`, `CellRect` and the blocks a `Rectangle` covers from their bounds by the same rule. A polygon, lasso or circle is related as the columns it covers. (G289) |
| `Columns` | The **column set**: an immutable set of block columns with the questions a footprint answers about itself (parts, under a join rule where one is given, the parts holding given seeds, holes, rim, growth, the rings round it, the width across a column, the ground a square of a size fits in, its bends (the inward corners of its outline), the runs along a line and whether it folds back, whether two places stay joined with some columns left out, distance, symmetry image); `Column.NearestWithin` finds the nearest column a test holds within a number of square rings. `Stretches` names the **parts worth naming**, every one at or above a floor, largest first and then by middle, beside a count of the ones under it; the dead-ground read `GroundCoverage` takes it, at a floor in cells. `RegionSpan.Columns` answers one for a region. (RP153) |
| `BlockCuboid` | The **block volume**, a 3-D world box ending one past its last block on every axis as a PGM `<cuboid>` does (`MinX`/`MinY`/`MinZ` … `MaxZ`, so the numbers are the cuboid's), covering every role such a volume plays: the region an author boxed for a scan, the volume a stamper fills, the casing a detector proposes, the frame a view is drawn over. `LastX`/`LastY`/`LastZ` name the last block, `FromLast` builds one from it, `Footprint` is its `ColumnRect`, and `CentreX`/`CentreZ` the half-step centre a marker is placed at. Moved `Domain` → `Geom` by `B210` so the WASM client can reach it, which retired `CoreAuthoring.Box` and `ViewBox`. (B33, B210) |
| `Cells` | The **ground between two places** of a column set: on how many sides of a hole a route passes, the ray that cuts it, the diagonal-pinch corner law, and the **minimum vertex cut**, the cheapest columns that, held, keep two pieces of ground apart, whose count is the funnel capacity, and the shortest walk between two places. `StraightCut` is the shortest straight line across the ground through one column, which is where a lane to a wool room begins. Its ends are sets: a cut against a single column is capped at the four ways out of it and measures nothing. Null where the ends touch, empty where they are already apart. |
| `Symmetry` | The **orbit math**: reflect/rotate a point/rect, the orbit axes and order per symmetry mode — the one canonical copy every C# site routes through. `Image` turns a `Rectangle`, a `ColumnRect` or a `BlockCuboid`. |
| `Polygon` · `Skeleton` · `RectilinearUnion` · `RingRounding` · `CatmullRom` · … | The **sketch/realize geometry** helpers (polygon simplification, straight skeleton, unions, rounding, splines) the roughen and rasterize passes use. |
