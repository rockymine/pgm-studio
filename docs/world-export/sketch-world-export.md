# Sketch world-folder export (P9)

Sketch-originated maps have no real voxel world (their "world" is a synthetic `layer.parquet`). To ship a
playable PGM map, the studio synthesises a real Anvil world from the sketch column geometry
(`SketchRasterizer.RasterizeColumns`) + the authored `MapIntent`, and bundles it with `map.xml`.

**Delivery.** At the Configure export point (`GET /api/map/{slug}/export`, `MapExportEndpoint`), a
**sketch-origin** map returns a **ZIP** whose entries sit at its top — a world directory's own contents,
which is what a server is handed, so the archive unpacks into whatever folder the caller chose:

```
map.xml
map.png
level.dat
region/
  r.<x>.<z>.mca
```

**The folder is written by `WorldFolder.Write`** in `Export`: `map.xml`, `map.png` where there is a picture,
`level.dat`, and `region/` with the `.mca` files beside `provenance.json` and, when a prop dropped,
`dressing-report.json`. The endpoint zips the folder it writes; a board script that builds through
`WorldBuilder.BuildOn` keeps it as the world directory.

**`map.png` is the picture a PGM server lists the map by**, 290 × 246 pixels, an overview of the playing area
in the game's own block sprites (`MapPicture`). It is drawn by the eye `render/eye` draws with, from the kept
view the author marked as the map's picture or, where none is marked, from the whole board seen above the
middle of its long side, raised and framed on the built extent (`WorldViews.PictureOf`). A studio without the
sprites — where `render/eye` answers `RQ10` — exports the world without it, and the `RQ10` finding rides in
`Pgm-Warnings` as a complaint.

**Normal Configure-imported maps export XML only** (they already ship a real world). Sketch origin is detected
by the presence of the `sketch_layout_json` artifact (durable signal — `MapProgress.Sketch` advances to
`configure` on finish).

**Anvil format = the 1.8–1.12 *numeric* block format** the `AnvilRegion` reader already understands
(`Blocks`/`Data`/`Add` nibble-packed sections; matches the studio's supported range, proto ≥1.4.0 / pre-1.13).
The writer is the mirror of the reader.

**The build is two halves joined at the ground.** `WorldBuilder.Build(layout, intent)` lays the sketch's ground
(`BuildGround.OfSketch`: the rasterized columns, the terrain laid from them, and which layers are made things)
and hands it to `WorldBuilder.BuildOn(ground, intent, options)`, which runs every stage after the ground in
this order: the **structures** (the houses the spawn and wool rooms are, their foundations, the walls and the
iron cubes); the **gameplay** a match is played with, into the structures standing (each room's contents — the
wool pad, chests and entrance line, the team's spawn pad and its monuments — the defence chests and entrance
lines, the build-region outline, the goals, the capture points, the flags and the sky markers); the **paint**;
the **carves**; the **spawner pads**, laid into the painted surface; the **props** (trees, boulders, flora,
paths, the houses the dressing places); the **snow** a theme states (`terrain-painting.md` §3.1c); the **score boxes**; the biome; and the **observer** platform. `BuildOn` reads the map besides its intent only through `BuildOptions`: the room
shells, the symmetry, the paint resolver, the carves, the props, the cells kept clear, the stack's water and the
biome field, which `BuildOptions.OfSketch` reads off the layout. A ground made by anything other than the
sketch is built on the same way, by handing `BuildOn` a `BuildGround` of its own: `BuildGround.OfSteps` is the
second source, a ground made in steps and handed over as one box of blocks per step
(`docs/world-export/stepwise-ground.md`).

**The build keeps a record of which stage wrote which courses.** Beside the column claims (which pass took a
column last, and which stamp; `WorldProvenance.HeldAt` answers every identified claim the column held, in
order, which the record's file does not keep), `WorldProvenance.Steps` lists every step in build order, each with, per column,
the lowest and the highest course it wrote. A sketch's ground arrives with its own history
(`SketchRasterizer.GroundHistory`): `shapes`, the drawn layers before any standing shape settles and before any
modifier, then `shape <id>` for each shape stating a `height_mode`, in the order they settle, with the courses
its settling raised or cut, then `modifier <id>` for each modifier that ran, with the courses its own run raised
or cut, then `rooms` and `fix <name>` for each run of the ground's fixes, counted where a fix runs again (`fix corners #2`), with the columns it moved, and the parts of each
enclosure (`docs/tools/sketch.md`, *What the rasterizer makes of it*). Then come `ground`, the laid result, and the
stages `BuildOn` runs — `structures`, `gameplay`, `paint`, `carves`, `spawner pads`, `props`, `snow`, `score boxes`,
`observer` — noted by the world as each writes (`VoxelWorld.BeginRecording` /
`EndRecording`). The record is written into `region/provenance.json` with the claims, as runs along each row, and
read back with them.

**The record holds what the paint stage decided for every column.** Per layer and column, `WorldProvenance.Paint`
files a `ProvenancePaint`: the theme whose band stack painted it (a theme id the layout names, the map default's
id or `default`, or `material:<shape>` for a shape stating what it is made of), the band its top course fell in,
and the id of the paint rule that laid its surface, or none where no rule met it. `provenance.json` writes each
distinct triple once into a `paints` table and every layer as runs along each row naming a slot of it, so a board
of a few hundred thousand columns costs a run per stretch painted alike rather than a string per column.

**The record holds every route the props stage laid.** Each stroke image the dressing paves is a
`ProvenanceRoute`: its owner (`stroke`, the prop's id, the orbit image), whether it claims its ground, its `line` —
the cells its own centreline runs through from one end to the other — and its `paved` courses, in order along the
stroke, keeping only those that still carry its block when the stage ends. A course a later prop wrote over, a
house's floor or a boulder's foot, belongs to that prop and is not the route's. `From` and `To` are the line's
ends. Routes are written as their owner's slot of the id table and flat lists of integers.

**One block still has one owner.** The paint entries and the routes stand beside the column claims and the
stage spans and claim nothing: the claims answer which pass and which stamp took a column last, the paint
entries what the painter decided under it, and a route only the courses that are still its own.

**A build can be replayed to any of its stages.** `BuildOptions.StopAfter` names a stage of `BuildOn` (or
`ground`), and the build answers the world as it stood when that stage finished; the record ends there too. The
build is deterministic, so the same map built to two stages differs only by what the stages between them wrote.
A stop inside the ground is a cut of the layout (`SketchSteps.Through`): after any stage of the history by its
name, or after the first N modifiers as the layout reads' `?step=N`.

**A map's stages can be walked side by side.** `GET /api/map/{slug}/stages?stages=shapes,modifier hill,rooms`
builds the map once per stage named, each stopped there (`StagedWorld.BuildAt`; a stage of the ground's history — `shapes`,
`shape <id>`, `modifier <id>`, `rooms`, `fix <name>` — cuts the layout with `SketchSteps.Through`, a counted name sent with its `#` as `%23`, and `StagedWorld.StagesOf` reads those
names from the history), and stands the copies along x, sixteen blocks apart, each signed with its
number and stage two blocks past its south edge — on as many wall signs side by side, left to right, as the whole
name takes at four lines of fifteen characters (`StagedWorld.Signs`), so a long name is read whole. The answer is a ZIP of the world folder — `level.dat`,
`region/*.mca` and `stages.json`, each copy's stage and how far along x it was moved — with the spawn on the first
copy's. No map is played on it: it is what a person or an agent walks to see what each step changed. 404 for a map
with no stored sketch layout, 400 (`RQ1`) for no stage named or a stage the map does not have.

**The row is one method over any ground.** `StagedWorld.SideBySide(stages, buildAt)` stands whatever `buildAt`
answers for each stage — a world and its spawn (`StagedWorld.Stood`) — and the sketch form above is that method
over `StagedWorld.BuildAt(layout, intent, stage)`. A stepwise ground passes `StagedWorld.BuildAt(steps, spaces,
intent, options, stage)` instead, so its steps stand in the same row ahead of `ground` and the stages of `BuildOn`,
each signed the same way (`StagedWorld.StagesOf(steps)` lists them).

**The export runs one leg after the build, whatever the ground.** `MapExportComposer.ComposeBuilt(doc, built,
intent, layoutJson?)` asks the `World` station of the world, projects the resolved intent, asks the `Xml` station of
the document and the `Walk` station of the world, asks the `Document` station and writes the XML. `BuildAndCompose` is
the sketch's way in: it refuses a board past `SK2`, builds the layout and hands the world to `ComposeBuilt`; a board script
that built its own world with `BuildOn` calls `ComposeBuilt` directly, with no layout.

**Every render draws any stage, and the record reads as text.** The renders built on the world read (`topdown`,
`section`, `heightmap`, `surface`, `traversability`, `structures`, `mirror`, `isometric`, `xray`) take
`?stage=<name>` and draw the world as it stood after that stage; a name the map does not have is 400 (`RQ1`) naming
the stages it has. `GET /api/map/{slug}/record` answers the build record as a table — each step's columns, courses
and reach, then one row per layer, theme, band and rule the paint stage decided with the columns it holds, then
one row per route with its ends, the length of its line and how many courses it still paves — so an agent sees
which stage changed what without drawing a picture.

**A lofted board is a stored sketch map, and the export builds it with nothing beside the layout.** pgmvox's
`map-snow-r8`, 94 by 236 under a half turn, is stated as one mesh polygon over the land, level polylines for the
road, two cliff feet and three crests, level polygons for five flats, a polyline with one frame for the middle and
eleven modifiers, and stands in `pgm-studio-mapgen` as `maps/dtm/map-snow-r8` beside its
`specs/map-snow-r8/build-spec.py`. Its build raises no `GS` finding. The mesh's stated points for the board's
edges stand on the outline's own columns every 3 blocks: a point 4 blocks past the outline leaves the derived
point of the edge in, and the land falls to its floor course there.

**Its ground was measured once against pgmvox's, top course by top course.** Of 22,184 columns 7,911 are equal,
6,509 one course apart, 3,323 two apart and 4,441 further, the studio 0.82 courses higher in the mean. The road
and its sides, the hamlet, the monument's flat, the plateau and the shelf stand within 2 courses on every column
but 2 of 2,132. The differences further than 2 lie where the two builds differ by rule: behind the spawn, where
pgmvox lets a flat aim at the board's edge; on the lakes' shores, where the studio's `lake` brings ground down
to the water a block a block; in the pit, a bowl against pgmvox's rings of ledges; and on the ridges, whose rise
pgmvox lets fall along the line.

**An underground section is stated as polygons that enclose, and the export builds it with the rest.** pgmvox's
first hybrid board, `map-hybrid-r5`, 74 by 196 under a half turn, is stated as one mesh polygon over the land, a
polygon with a height at each corner for the ramp, four flats, six crests and the road taken over from places, one
`lake` modifier, and six polygons stating `operation: enclose` for the section: the landing, the low lane, the
lane's step, the high lane, the crossing and the wool room, one enclosure under one roof at y 24 with the wool
room under a lower roof of its own at y 17. The landing
states the void the floor adds east of the forecourt, the void it holds back, the two west openings, the pillar's
core and the theme that lines the hall (`docs/world-export/terrain-painting.md` §3.2b). It stands in
`pgm-studio-mapgen` as `maps/mixed/map-hybrid-r5` beside its `specs/map-hybrid-r5/build-spec.py`, and its build
raises no `GS` finding.

**Its ground is measured against pgmvox's, top course by top course.** Its crests are lines 1 block wide, as
pgmvox draws them. Against pgmvox's bare ground, the last stage of its stepwise build, 4,120 of the drawn half's
6,195 columns are equal, 1,753 one course apart, 268 two apart and 54 further. The flights, their cheek walls and
their flat places stand where pgmvox's do. The largest patch of the 54 is x -2..1, z 22..28, 14 columns where the
road's west side rises up to 2 along its whole length and pgmvox's band rises 0 there (`TS245`), 6 courses at
(-2, 23); the land on the attackers' pit rim south of the crest along z 35 falls up to 4 lower than pgmvox's over
12 columns of x -37..-28, z 30..32. Against the hand-over world, which stands
pgmvox's houses, boulders and stone masses on that ground, every patch of 40 columns or more is one of those,
read with trees, plants and water left out:

| Column | Studio top course | Hand-over top course | Where |
|---|---|---|---|
| (1, 81) | 22 | 36 | a stone mass with boulders over the ramp, 205 columns |
| (27, 27) | 12 | 19 | boulders by the pond, 101 columns |
| (-14, 50) | 33 | 38 | boulders on the hill over the section, 75 columns |
| (27, 64) | 22 | 36 | a house east of the main road, 72 columns |
| (18, 89) | 24 | 34 | the spawn house, 64 columns |
| (29, 73) | 23 | 37 | the second house east of the main road, 55 columns |
| (7, 56) | 20 | 25 | a boulder south of the defenders' flat place, 41 columns |

---

## 1. Terrain

From `SketchRasterizer.RasterizeColumns` → `ColumnSegment` solid runs, `(X, Z, YFloor, YTop, Layer)`:

- **y = 0 = bedrock** (id 7), under a column whose ground reaches it and nowhere else. A slab standing over
  open void — a bridge across a strait, a deck overhanging a court — lays no floor beneath itself, so a fall
  off it meets the void and the column stays out of the Y0 set a void filter reads.
- The solid span above (`[YFloor, YTop)`) = **stone** (id 1).

Flat materials for now — a later task may add a surface palette. Handle stacked disjoint segments per `(x,z)`.

**Structures sit on top of the existing terrain** — a cube/monument base rests on the terrain surface Y at its
footprint, never embedded in or floating above it.

---

## 2. Room shell template (the shipped styles)

Both the **wool cage** and the **spawn cube** are one shell whose footprint comes from the room's resolved
frame — its plan piece inset one block, or the 8×8 marker-anchored default
(`docs/world-export/structures.md`, WX1: the shipped 10×10 piece yields the original 8×8 shell) — finished by
a `RoomStyle` (that file's §7: a course stack per part, plus the pad and doorway stamped over them). Layers
are numbered **from the floor** (floor = layer 0, roof = layer 8).

What follows is the two **shipped** styles, not a law about shells: a cage and a spawn differ only in their
band material, their door and their contents (chests vs monuments), and everything below is one course stack
away from being something else.

| Layer (from floor) | Wool cage | Spawn cube |
|---|---|---|
| 8 (roof) | bedrock, **centred hole** (proportional, capped 4×4) | bedrock, **centred hole** |
| 7 | bedrock | bedrock |
| 6 | **missing** (light slit around all four walls) | **missing** (light slit) |
| 5 | bedrock | bedrock |
| 4 (colour strip) | **wool** (room colour) | **stained clay** (team colour) |
| 3 | bedrock | bedrock |
| 2 | bedrock | bedrock |
| 1 (doors begin) | bedrock + door opening | bedrock + door opening |
| 0 (floor) | bedrock, **wool pad** (room colour) — wool spawn point | bedrock, **wool pad** (team colour) — player spawn |

**Doors** (begin at layer 1; widths per `structures.md` WX7 — 4 on a roomy even wall, 3 on an odd wall, 2 at
the 4-across minimum, or the width the room's house states):
- **Wool cage:** one door per **stated door** — the plan states one at each entry interface, a land seam or an
  abutting build zone (WX6) — **3 tall**
  (layers 1–3), made of **stained-glass panes (id 160) in the room's wool colour**. The marker-anchored
  default cage takes one door, on its face toward the middle. The material is one of the `Domain.DoorMaterials` choices — air,
  cobweb, stained glass, panes, or an oak, spruce or dark oak door — and no more: the wool room's block rule is
  a whitelist, so a door it does not name cannot be broken, and a wooden door is opened by hand
  (`structures.md` §7).
- **Spawn cube:** a door **4 tall** (layers 1–4) on each wall the hall opens through — one, or two where its
  piece meets the board on two sides (WX6) — **open (air)** — pinned
  there whatever the style says, since a player spawning in has to be able to walk straight out.

Colour: the layer-4 strip + the 2×2 floor wool follow the **room colour** (wool cage: wool, **no stained clay**)
/ **team colour** (spawn cube: clay strip, wool floor). Dye slug → data nibble (0–15) via `BlockColors`
(wool 35, clay 159, glass 95 all key off the same data value).

### 2a. Wool-cage chests

Each chest stack is **2 chests stacked** (bottom + top), one in each of the **4 interior corners** unless the room's
house states the cells they stand on (`docs/world-export/structures.md` §1). A "row" = 9 slots.

- **Chest A** — row of **planks ×16**; row of **Speed I potions (3:00)**; row of **golden apples ×16**.
- **Chest B** — row of **diamond leggings**; row of **Power I + Infinity bows**; row of **planks ×16**.

### 2c. The goal's buried plate, and the chest under it

Every destroyable stands over a **one-block-thick 5×5 bedrock plate**, buried **three courses** beneath the
surface block of the ground the goal resolved on, and centred on the goal's anchor. The depth follows the
goal's own box rather than the plate's square, because the square is fixed and reaches whatever is beside the
goal: a plate reading its own footprint takes the tallest column in it and lands under the street over a
sunken hall instead of under the monument in it. Its job is a shaft: the goal's foundation is
ordinary terrain, so without the plate a tunnel driven up from below reaches daylight under the monument and
the ground it stands on is mined out from under it. One course is the whole of the plate — a thicker slab
reads as a wall grown out of the floor rather than as a plate under it — and the span is fixed rather than
matched to the structure, because what it stops is a shaft rather than the goal.

**Every build reads the plate back** (`ST6`, a complaint). The `World` station's
`WorldChecks.MonumentsHavePlatforms` takes each destroyable the build resolved, asks `StructureStamper.Platform`
for the square the stamper laid, and names every column of it with no bedrock at the plate's course, with the
first one's coordinates. A carve that cut the plate after it was laid is heard there, and so is a goal
whose ground is too shallow to bury a plate under, since the stamper lays none.

**A core takes no plate** (the author's ruling). A core is won by digging under it until its lava leaks, so
bedrock at a fixed depth would be a floor laid across the objective's own rules: the dig a `float`/`leak`
pair asks for is bounded by the terrain the board has, not by a slab the stamper put there. The chest below
is a core's all the same.

**A defence chest stands on the ground under the goal**, at the footprint's centre, in the air the goal
floats over, with the block over it left air so the lid opens (`StructureStamper.StampDefenseChest`); a defender
reaches it from any side of the monument. It is the same 27-slot loadout an approach wall carries
(`DefenseChest`, `docs/generator/rules-history.md` ST4): dark-oak and spruce planks and crafting tables to build with,
end stone and a redstone block to reinforce, and two Efficiency II iron pickaxes. Both places are ground a
team holds, which is why it is one chest rather than two designs.


### 2b. Observer stand (standalone — not a cube)

The observer/default spawn (`ObserverIntent.Point`) gets its own template, `ObserverStandStamper`: a **2×2
bedrock pad** the observer stands on the middle of, and **one, two or four sign holders** beside it. The pad
covers the four cells round the integer corner the point snaps to, so a board whose middle is the corner (0, 0)
gets a pad on x and z −1..0. It is placed at the observer's **authored, floating Y** — *not* terrain-snapped,
§5 — and lifted above the highest block in its own footprint where the board builds something there, since the
floor course is bedrock written through whatever occupies those cells; a lift is reported as `EX5`.

**A holder is a 1×2 bedrock wall one row out from the pad, and the row between them carries its two signs.**
The signs hang on the holder's face toward the pad at the floor plus one, and the floor course runs under the
sign row and the holder, so a stand over the void is walkable to its signs. Top-down, a stand with a holder to
the north and one to the south (`H` = holder, `s` = sign, `P` = pad, the floor course under every cell):

```
HH
ss
PP
PP
ss
HH
```

**Which sides carry a holder is read off the map, not stated.** The observer is **on the middle** when every
image of its corner under the board's symmetry lies within a block of it — a mirror board's mirror line, a
turned board's centre. There:

- a **two-team** board gets two holders, toward the two teams: on the cardinal axis nearest the line between
  their spawns, so the holders stand across the mirror line and the view along it stays open;
- any other board gets **four**, one on every side.

**Off the middle the stand has one holder, on the side toward the board's centre**, and the observer's yaw is
turned to face it: the observer spawns looking at the signs with the middle of the map behind them, and the
resolved intent, and so the `<default>` spawn's `yaw`, carries that turn. A board with no symmetry has no middle
to read, so its one holder stands in front of the yaw the observer was given, and the yaw is kept.

Each holder's two signs are **split by role** — viewed from the pad, the **left sign = map name**, the
**right sign = author info** (map name + authors from the map meta):

- **Left sign:**
  ```
  ===
  [{gamemodes}]
  {map name}   (bold)
  ===
  ```
- **Right sign:**
  ```
  made by   (italic)
  {author 1}
  {author 2}
  {author 3}
  ```

Every holder carries the same pair; the stamper places each one's left and right sign and their facing from the
side of the pad it stands on.

**Both signs say what the map says, and neither invents anything.** The label is the map's own gamemode set —
`MapIntent.Gamemodes`, the one rule (`Gamemodes.From`) the `<gamemode>` elements are also written from — joined
with `/` where a board carries more than one, so a map with a wool and a monument reads `[CTW/DTM]` and a map
with only cores reads `[DTC]`. A board with nothing to win leaves the line out rather than naming a mode it
does not have. The authors sign is **left off entirely** when the map names nobody: a heading over three blank
lines reads as a map whose author is called nothing, and the studio has no name of its own to put there. That
silence is `EX6`, a complaint, so the omission is stated rather than merely visible.

(Spawn cube has **no chests**.)

---

## 3. Wool monuments (inside the spawn cube)

Monuments are **part of the spawn cube**, placed in its **corners**. Geometry (bottom-up): a **bedrock
pedestal elevated one block** off the cube floor (it is *not* the floor) → an **air placement cell** above it
(the wool goes here) → a **stained-glass cap in that monument's wool colour** above that. A **sign** is mounted
against the pedestal side.

Monuments are **fully auto-wired** — the exporter derives every monument from the wool set + spawn-cube geometry.
There is **no manual monument authoring step** (it is removed from the Configure wizard for sketch-origin maps);
positions are *not* read from a freely-authored `MonumentIntent.Location`.

**Placement by wool count** (per capturing team):

- **1–2 wools:** corners **against the wall that has the door**; sign parallel to the door wall.
- **3–4 wools:** the **other** corners, mirroring the sign position — parallel to the **back wall**.
- **5+ wools (rare):** **fill the back wall** with monuments.

Because positions are derived from the cube geometry + wool count, the exporter computes monument coords from the
spawn cube, not from a freely-authored `MonumentIntent.Location`.

**Sign label** (always, 4 lines):

1. `Place the`
2. *colour name* — **bold**, in the wool colour (e.g. bold red "Red")
3. `Wool` — in the wool colour
4. `here!`

---

## 4. `level.dat`

Gzipped NBT `Data` compound: world spawn (`SpawnX/Y/Z`) at the observer/default spawn, flat generator,
`LevelName = {slug}`, and 1.8–1.12 version tags. **Gotcha: a correct creation timestamp** (`LastPlayed` / the
world's date field). Crib the exact tag set from a real 1.8-era CTW `level.dat` —
`OvercastCommunity/CommunityMaps/ctw/…` (e.g. `outback_outback_edition/`).

---

## 4a. Credits in `map.xml`

**A map the studio builds credits the builders of its trees and schematics, beside the people it states, and nobody else.**
`map.xml`'s `<authors>` and `<contributors>` are the map's own people, stated in Configure's Identity phase
(`docs/tools/configure.md`). The studio is a tool the author uses and is not one of them, so it never names
itself in the document. The contributors the export adds after the stated people are **the builder of every
copied tree and every schematic that stands in the world** (`BuilderCredits`), read off the map on its way out
and never stored.

The credit is `Original builder of the copied trees`, and it covers the copied trees only, since a vanilla
tree on the same map is not theirs. A copied tree cut from a world whose builder was named carries the name as
`builder` (`decoration.md` §6), and the dressing pass reports the builders of the trees that landed. A tree
declined everywhere credits nobody, since it is not in the map. A schematic's builder is credited the same way
as `Original builder of the schematics`, and a person who built both a tree and a schematic on one map is
credited once, for the trees. A corpus map is left as its authors credited it.

A person the map already credits, in either role and by name or account, is not credited a second time. A
builder whose name an account answers is written by `uuid`, which `GET /map/{slug}/xml` and
`GET /map/{slug}/export` look up before the build; one that answers nothing is written as a pseudonym. Both
routes are open to anyone and a map's recipes may name anyone, so one export looks up at most four builders
(`BuilderCredits.MaxResolved`) and the rest are credited by name. With the showcase's trees on a board, the
block reads:

```xml
<contributors>
    <contributor uuid="…" contribution="Original builder of the copied trees"/>
    <!-- rockymine -->
</contributors>
```

---

## 5. Placement anchoring & coordinate constraints

**Scope: this whole document applies only to maps that land from the sketch endpoint
(`POST /api/map/{slug}/sketch/finish`) into Configure.** Normal Configure-imported maps ship a real world and
export XML only — none of the structure synthesis or the constraints below touch them.

- **The room's plan piece sizes the structure; the marker places the pad.** A wool or spawn marker on a
  role piece takes the shell its piece resolves to (`docs/world-export/structures.md` — the frame rules,
  WX1–WX7); a marker with no piece (hand-authored / sketch-origin intents) keeps the marker-anchored 8×8
  default shell. The exported spawn/wool point is the **pad centre**, following any clearance shift (WX5).
- **X / Z live on the half-block lattice.** A whole coordinate is a grid line (the 2×2 pad straddles it); a
  `.5` coordinate is a block centre (a 1×1/3×3 pad). Parity must match on both axes — the pad is always
  square (WX3).
- **Y snaps to the column top (`ymax`).** Player and wool spawns are forced to the **topmost layer** — the
  layer-segment `ymax` at that column (the DB blob is `ymin, ymax`) — so the cube floor rests on the terrain
  surface (structures sit *on top of* terrain, never embedded / floating).
- **Spawn yaw → door orientation.** The spawn cube's single 4×4 door must face the intended entry direction: the
  player spawns facing out through the door. The spawn `Yaw` and the door wall are derived together so the entry
  faces the right way; monuments then sit against that door wall / the back wall per §3.

## 5a. A stamp switched off, and the float check

**Every stamp the build lays for a piece runs unless the piece switches it off.** A piece states the stamps it
switches off in `stampsOff`, words of `StampSwitches`, and a piece stating none runs every one. Six are switchable,
each on the pieces it belongs to (`StampSwitches.Of`): the **marker** hanging over a wool room, a destroyable, a
core or a control point; the redstone **outline** round a build area; a wall's own bedrock (**wall**); the
**loot** chests of a wool room; a destroyable's or a core's say in the kit's pickaxe (**kitPairing**,
`DestroyKitPairing`); and the **floatCheck** below. A switch is what a world built elsewhere asks for — its own
marker, outline or wall already stands — and the piece stays a piece: it is placed, moved and read by every rule
as before, and only the blocks of that one stamp are not laid. A control point with its marker off has no owner
display region, since the marker is what that region names.

**The float check asks the built world that every monument and core floats** (`OB37`, `OB38`). Under each
column of the structure there is at least its `float` of air before whatever stands below, and a block at y 0,
or PGM's void rule refuses breaking the goal's block and placing the lava a core lets out. It is asked by the
export after `OB17`, over the world just built (`MapExportComposer.CheckGoalsFloat`), so a tree, a house or a
wall standing under a goal is seen, and both refuse the export. The goal's own defence chest (§2c) stands in that
air by design and is counted as part of it. A goal meant to rest lower switches its
`floatCheck` off.

Each switch is a setting of its piece, written by the rail's *Stamps* section or the settings route with a flag:

```json PATCH /api/map/{slug}/intent/pieces/{id}/settings
{ "key": "marker", "flag": false }
```

## 6. Resolved decisions

- **No stained clay in the wool cage** — clay is spawn-cube-only (layer-4 strip). Wool cage uses wool only.
- **Monument** — bedrock pedestal (elevated one block) · air placement cell · **stained-glass cap in that
  monument's wool colour** · sign against the pedestal.
- **Doors** — wool-cage doors are **stained-glass panes (id 160) in that wool's colour**; the spawn-cube door is
  **open air**.
- **Slit** — the layer-6 course is a true gap (air), not glass.
- **Layers numbered from the floor** — floor 0 (spawn + 2×2 wool marker), doors from layer 1, colour strip at
  layer 4, light slit at layer 6, roof hole at layer 8. Colour-strip size is identical across both variants; the
  only differences are door count/size and chests (wool cage) vs monuments (spawn cube).

- **Observer stand (§2b)** — a 2×2 bedrock pad and one, two or four 1×2 bedrock holders, each one row out with
  its sign pair in the row between, read off the board's symmetry and teams; per holder the **left sign = map
  name**, **right sign = authors**; placed at the observer's **floating authored Y** (not terrain-snapped).
