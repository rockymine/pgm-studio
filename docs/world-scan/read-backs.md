# Reading a built world back

Everything a caller does with the studio runs through the API, and the API describes itself — except the one
thing done *after* building, which is looking at what was built. Nine renderers sit in
`PgmStudio.Build/Render/` and `PgmStudio.Export/`, and until `WS6` they reached a caller only through
`PgmStudio.RoundTrip`'s flags: a capability no schema named, so a brief had to carry a table of them and an
agent had to know a .NET binary existed at all.

They answer over HTTP now, one route each, and what each one draws is written once — in
`WorldReadCatalog` — and served twice: as the endpoint summary the schema publishes, and as
`PgmStudio.RoundTrip --help`.

## What it reads, and where the world comes from

**The world is built from the stored documents, once.** A map that ships its own region files has one on
disk; a sketch-authored map's exists only as the layout and the intent it derives from, which is the same
position `GET /map/{slug}/export` is in. `BuiltWorlds` builds it the first time it is asked for and keeps it
keyed on those two documents, so every read of one board and its export share one build, and an edit is a
different key rather than a stale answer. A map with no stored sketch layout is a **404** — not a fault, but
a statement that there is no world here to build.

**The build runs no gate, deliberately.** A board that fails one is exactly the board somebody needs to look
at, and a read-back that refuses the broken case is never there when it is wanted. `OB17`, `EX1`, `OB24` and
the rest belong at the door a map ships through, not at the window somebody looks in through.

**The map document is projected from the resolved intent** rather than composed through the export. The
overlays need one — the spawns, goals and apply rules a picture draws on top of the terrain — and the
projection is the version that agrees with the world the build just made: spawns snapped to the structures it
placed, goal locations filled in from the cubes it cast. Going through the export would lose the world to the
first gate that fired. A document that will not project costs the overlays and not the picture.

## The reads

Every route is `GET /api/map/{slug}/…`, every picture is `image/png`, and every one takes `scale` — pixels a
block, 1 to 16, default 4, clamped rather than refused — except the two drawn in the round, whose `scale` is
half a cube's width, 1 to 8, default 3.

| Route | Also | Answers |
|---|---|---|
| `render/topdown` | `--topdown --subject …` | the board from above, one question per image. `subject` = `ground` · `structure` · `prop` · `schematic` · `foliage` · `objectives` · `combined`; `material` colours by the real palette rather than by category, a flooded column in water's own colour darkened by its depth rather than in its bed's; `ymax` looks under a roof or a canopy; `layer` draws one storey of a stacked board |
| `render/section` | `--section` | a vertical cut with a Y scale. `axis` = `x`\|`z`, `from`/`to` its extent, `at` the other coordinate, `ymin`/`ymax` the courses drawn, `depth` how far behind the plane to project; `?format=text` answers the same cut as characters, `every` blocks a char |
| `render/heightmap` | `--heightmap` | elevation as tone, contour lines every `contour` blocks (default 4); `grey` drops the tone where a board's own palette fights the height reading; `layer` draws one storey. `?format=text` answers the same reading as a height-banded grid, `every` blocks a character, with the spawns, goals, houses and fluids overprinted |
| `render/debug` | — | the one picture a rule or a finding is judged on, as an SVG: see *The debug board*, below |
| `render/surface` | `--surface` | the paint, as the tone families `TerrainPalette.Families` names; `layer` draws one storey |
| `render/traversability` | `--traversability-map` | the navigable components, with the spawns and goals on them |
| `slopes` | — | the worst step to a neighbour per sampled cell, as JSON digit rows or, on `?format=text`, `.`/`:`/`#` — the tiers a walk is priced in. `faces` names the barrier runs worth checking, largest first |
| `incline` | — | how steeply the ground is inclined per sampled cell, as `text/plain`: the glyph is the **tens of degrees**, so `0` is under ten from level, `4` is forty to fifty, `8` is a face. Below the grid, how much ground stands in each ten degrees. The angle a slope band is picked by (`TP24`), read through the painter's own formula. `window` widens the gradient from the 2 cells either side the painter reads at |
| `artefacts` | — | the small-scale artefacts of the built ground, each with the build step that laid it: a `hole`, a `lone-block`, a `spur-tip`, an `indent`, a one-wide `ridge` or `trench`, a `finger` or `gully` one or two blocks wide, a `straight-edge` of eight blocks or more, `even-stairs` of three equal treads or more, a `seam` where two build steps meet at a step no walk takes, a `lip` the land does not lead into and a `flat-face` where a large flat meets ground far above or below it. Counts by kind and by step, then one line per artefact with its middle cell and box. `kind`, `box` and `limit` narrow it; `?format=text` answers a table (*What the artefacts read finds*, below) |
| `reach` | — | which standing ground **no player can get to**, and why, as `text/plain`: the patches, their column counts, their lowest standing course and the box to stand in. The traversability picture's own partition read as numbers — the navigable components, less the one the board is played on, less every component a spawn or an objective sits on, less every component the map opens to bridging (the columns `Editability` finds a block may be placed on by the map's grant — the template's `not-build-area` idiom reads as the build area it negates) — plus ground above the map's `maxbuildheight`, which cannot be built up to. **It names nothing as wrong**: scenery, a side observer island and a shelf over the ceiling read exactly like a shape stranded by accident, and only the author can tell them apart |
| `editability` | — | which columns a player may edit and **what makes each one editable**, as JSON: digit rows over a bounding box, the four `EditZone` words, a colour each, the counts, and `findings`. The zones are `build_zone` · `ground` · `filtered` · `sealed`, read by following PGM's own resolution — the first region-filter application that does not abstain settles the column, and place and break are the separate scopes PGM makes them |
| `render/structures` | `--structures` | the building census by block material, `minarea` the smallest counted (default 16); `layer` draws one storey |
| `render/mirror` | `--mirror` | the board against its own symmetry; `mode` overrides the one it was laid to |
| `render/isometric` | — | the board from above at 2:1, a cube a block in the 3-D preview's colours; `corner` = `south-east` · `north-east` · `north-west` · `south-west` stands the camera, `box` = `x0,y0,z0,x1,y1,z1` frames it to one place |
| `render/xray` | — | the underground: only what lines a void the ground roofs, ceilings lifted off; takes `corner` and `box` as the isometric does; `?format=text` answers the void scan — every roofed void, its size, its bounds and whether anything can walk into it |
| `render/walk` | — | what reaching each cell costs from `from`, with the route to `to` over the top. `field` = `blocks` · `distance` · `drops`, `aim` = `travel`\|`reach`\|`comfort`\|`careful`, `team` whose walk it is |
| `walk` | — | the same journey as numbers rather than as a picture, as JSON: `{reachable, distance, blocks, drops, worstDrop, aim, cells, places, steps, rises, falls, worstStep, beside, climb}`, `cells` as `[x, z]` and `places` as `[x, y, z]`, the block the feet are in, and `climb` the steepest climb over 8 blocks of run as `{degrees, from, to}`, null where the route never climbs. `?from=x,z&to=x,z`, `aim` and `team` as above; `?beside=N` (0–6) adds every distinct thing recorded within `N` cells of the route |
| `goals` | — | how each monument, core and wool room of a built board is found, as JSON: per goal its `box`, the `seat` its way ends at, `skyWalk` blocks to open sky with the `roof` block and the build step that made it, the paint over it left aside, as every step a goal read names is, `seenFrom` the share of the `locations` within 48 blocks of walking distance whose eye sees it with the step hiding it most, `ways` into the ground within 4 blocks of its box with their widths, each the columns its doorway holds along the edge of that ground, and per spawn its way in with `seenAhead` and `seenTurningRound` as shares of the way, `roofed` and `skySwitches`, and with `stations=1` every station of the way, and of `skyWay` from the goal out to open sky, each `at` its `[x, y, z]` as the walk read's `places` are, with the yaw its eye faces and whether it sees the goal ahead, turning round, and under a roof; `crowded` gives the crowded share of the space within 4 blocks of the box, a liquid counted as a block in the way, with `crowdedBy` the step that laid most of it, each way its `crowded` average and `mostCrowded` station, its `climb` as the walk read answers one and its `narrowest` stretch of 8 blocks of run as `{breadth, from, to}`, and each station its `grade`, the degrees the way ahead rise or fall, its `breadth`, the blocks of ground across the way square to its heading within 4 blocks either side, and its own share of the space 4 blocks out and 3 up from its feet; `rise` gives how far the ground within 4 blocks of the box lies under the seat (the median), `fallenShare` the share of those columns more than a scramble under it, `voidShare` the share with no ground, and `platform` how many hold ground within a step of the seat; `aim` picks each spawn's way as `render/walk` does, `reach` (the default, and the way the checks judge) placing the fewest blocks and `travel` building up wherever that is shorter; a wool room adds its four `faces` with the share of each that meets the void within 3 blocks. `?format=text` answers the same as one block of lines per goal. These are the numbers the goal checks judge |
| `criteria` | — | every criterion judged on the built map, as JSON: `things` gives each record criterion on each thing or part it names, with the `relation` it reads, whether it is `met` and its `verdict`; `blocks` gives each block criterion with the `count` of blocks at fault and the first `limit` of them (100 by default) as `[x, y, z]`, `bedrockHidden` among them, which finds bedrock facing air save the floor's sides, an enclosure's underside, approach walls, wool monument pedestals and observer stands, `fluidHeld`, which finds fluid facing air beside or under a column that is not void and not falling to fluid below, and `fluidNotAlone`, a fluid block with no fluid beside it; `pieces` gives each group of ground, schematic or enclosure blocks that no face path ties to the world's floor, with the `owner` of most of its blocks, the build `step` that laid them and its corners, failing `pieceHeld` where it touches nothing that is held and `pieceMeetsByFace` where it meets what is held only along an edge or at a corner; `houseEntered` where no spawn reaches any place inside a house, bridging only where building is granted and passing a wool room's door, `houseFloorHidden` where a block of a house's lowest floor faces air beside it, and `houseStoreyAboveGround` where the ground in more than a quarter of the columns round a house rises past the course over its lowest floor, listing those ground tops; `observerHoldersOverMap` where an observer stand over the ground's extent carries fewer than two sign holders, listing its holders; `enclosureHoldsObjective` where no column of an enclosure holds a block of a spawn, wool room, monument, destroyable, core, control point or flag post, listing its corners; `symmetryHeld` where 9 or more touching columns hold air, fluid or a solid block at a height their image under the board's symmetry does not, flora and observer stands aside, listing each column's lowest such block; `chestFilled` where a chest holds no item stack; `groundJoinsWithoutLip` where a lip of the ground runs along 6 columns or more, and `flatJoinsLand` where a flat face runs along 8 or more, each with the step that laid it (*What the artefacts read finds*, below); `pathLevelAcross` where the ground 3 blocks to either side of a ground-claiming path's line differs by 4 or more, and `pathWalkedAlong` where a path block lies more than one step above or below the one before, each listing the path's top blocks at those stations, and `pathOutsideSpawn` where more than 3 stations of a path lie in columns a spawn owns; `woolRoomInCorner` where a wool room no enclosure roofs has fewer than two faces on the void, read as the export's WL23 reads them, listing the walls of its faces on ground, and `woolRoomNotWalkedRound` where a place reached from a spawn lies within 3 blocks outside a face on the void, `woolDoorMeetsGround` where a place on a wool room's floor opens under its roof onto a column with no place one step from it, `woolRoomApartFromSpawn` where a wool room's block shares a face with a spawn's, and `woolDoorMarked` where no redstone line lies within 2 columns of a door; `wallNotRounded` where a place a player stands on lies one block past either end of an approach wall, between its lowest and highest course, and `wallApartFromWoolRoom` where an approach wall's block shares a face with a wool room's; `woolNeckContrast` where, on the shortest walk from an attacking spawn to a wool read from the room outward, the land narrows to a neck at most 0.6 of the land behind it and a sixth or less of the widest land within 30 stations beyond, more than one block from the build zone, breadth being the side of the largest square of ground, build zone or enclosed void holding a station, listing the neck's stretch; `spawnWalksOut` where no place outside every spawn room is walked to from a spawn point placing no block, and `spawnPointClear` where a thing owns a block in the two courses a player spawns into, and `spawnFacesWayOut` where a spawn's yaw turns more than 45 degrees from every nearest place outside the spawn rooms a player walks to placing no block; `goalNearOwnSpawn`, `ownGoalsApart`, `opposingGoalsApart`, `woolsApart` and `woolFromSpawn` where the walk from a monument, core or wool to the nearest thing of the named kind and team lies outside the band its rule states (GO4, GO2, GO3, WL7, WL13), `goalSpawnRatio` where the walk to the nearest enemy spawn over the walk to its own lies outside GO1's band, `goalWalkedTo` where no spawn of a team reaches it at all, or its own team's nearest spawn places a block to reach it, `goalClimbedGently` where the careful walk from that spawn climbs 40 degrees or more over a stretch, and `goalBehindFront` where it stands on land both teams stand on or in the front quarter of its team's land along the line between the spawns; `goalOnAPath`, on a map that lays paths, where no path's line comes within 6 blocks of a column the goal owns; `goalCentres` where a monument or core over a rectangular floor of one owner and height, at most 32 blocks across, has a width the floor's odd or even width cannot centre, and `goalCentred` where it can centre and does not; `padCentresOnDoor` where a spawn or wool room's pad and a door at least 2 blocks wide in its walls, read as the wool room door read finds them, have widths that cannot share a middle; `goalNearOpenSky` where a monument or core is walked more than 20 blocks to open sky, `goalSeenAround` where under 15 percent of the ground within 48 blocks walked sees it, `goalFoundEarly` where an attacking team first sees it ahead past 60 percent of its walk, `goalStandsLow` where it stands 8 or more blocks over the ground round it with under 40 level columns, and `goalUnderNoThing` where a house, schematic, tree, boulder, cloud, wall or room shell roofs it, the export's OB40, OB41, OB42, OB50 and OB51 over the record; each says what it measured; `statements` gives each statement of the intent at fault: `observerStated` where no observer spawn is stated, and `pointNamed` where a control point's name holds no compass word or team, an empty name being the one PGM fills with Hill; `reports` gives each drawn shape with 9 or more places to stand, on land a spawn walks on, that no spawn walks onto (`pieceTopReached`), for the author to judge and never a fault; `zones` gives each build zone criterion at the column it read, with what it measured, and `front` the middle build zone against the front in words. A build zone is judged only where players build over void; whether a zone or a top is reached is walked from every spawn along the route placing the fewest blocks, and counts only where that route places none, a strip of void under 10 blocks between a coast and a zone is the gap the export's EZ2 names, a pit is void at the world's floor that ground closes in on every side and that rings no ground, and `pitWhollyZoned` fails one the build zone covers in part, and the front between teams standing on a slant is read across the line between them. `failing=1` keeps only what is not met. `?format=text` answers one line per criterion and each thing that fails. Nothing here gates an export |
| `record` | — | the build record as `text/plain`: every step of the build in order — `shapes`, each `shape <id>`, each `modifier <id>`, `rooms`, each `fix <name>`, each `enclose <id> <part>`, `ground`, `structures`, `gameplay`, `markers`, `paint`, each `carve <id>`, `spawner pads`, `props`, `snow`, `score boxes`, `observer` — with the columns it wrote, the lowest and highest course it set and the x and z it reached, a `paint` step for each theme, band and rule named `paint (theme band rule id)`; then every route the props stage laid, with its ends, the length of its line and the courses its stroke image still owns; then every block a clipped tree, schematic or chest did not land, with its prop and image, its position, the block wanted and the block that stood there. Each name is a `stage` the renders take; `GET …/stages` stands chosen stages side by side as a world to walk |
| `column` | `--column` | one or more columns bedrock-to-sky, every block named, as `text/plain`. `?at=x,z`, repeated. Beside each block stands what laid it, off the build record: the step, the thing and part that laid it where one did, and for a block the paint laid the theme, band and rule of its paint step. The header also carries the terrain's inclination at the cell, so a slope band can be checked against the angle that chose it |
| `transect` | — | a polyline walked block by block, as JSON: `{stations, rises, falls, worstStep, barriers, scrambles, drops, events, beside}`. `?points=x,z;x,z[;x,z…]`, `every` thins the stations, `beside` lists every claim within that many cells of the line; `?format=text` answers the same walk as a table |
| `stroke` | — | a drawn stroke walked end to end down its own centreline: per block the ground, whether the paving reaches it, what it is made of and the step from the block before, then the worst step, the materials and every stretch the paving misses. `?id=` names the stroke, `image` which of the orbit's roads; `?format=text` answers the station table |
| `themes/census` | — | every ground cell counted by the theme that paints it: cells and share per theme, its distinct surface materials, which theme borders which, and the board's whole palette count |
| `render/eye` | — | the board seen from a player's eye, drawn with Minecraft's own block sprites. `look=x,z` names a thing and the eye finds a place to see it from, `from=x,z` stands the eye there (`yaw`, `pitch`, `y`), both together face the one from the other (`y` and `pitch` still apply), and `eye=x,y,z` stands it exactly, facing `yaw` and `pitch` — 90 is straight down; `fov`, `width`, `height`; `flat=1` draws the same frame in one colour a block. `?format=text` answers where the eye ended up and what fills the frame, by share. 503 (`RQ10`) on a studio with no textures. The Sketch tool's **Review** phase is a gallery of these, and `GET /map/{slug}/views` lists the views it draws (`docs/tools/sketch.md`) |
| `render/picture` | — | the picture a PGM server shows the map by, in the game's own block sprites: the view the map keeps as its picture, else the whole board from above the middle of its long side. `width`/`height` size it (default 960x540). The picture a map card on the landing is headed with, and the one an export's `map.png` is drawn from. 422 where the board has no ground to frame, 503 (`RQ10`) on a studio with no textures |
| `render/eye/pick` | — | what a mark on a `render/eye` picture is on the ground, as JSON: the picture's own query words, and `at=x,y` (one pixel: the block its ray hits and the ground under it), `box=x,y,x,y` or `lasso=x,y;x,y;…` (every ground column the rays through its pixels hit, each `[x, y, z]`, and under `overVoid` every empty column a ray that hits nothing and looks down crosses at the level of that ground). Ground no ray reached is not in it. `query` answers the camera exactly as `eye=…&yaw=&pitch=&fov=`, which is how a note's picture is drawn again, and `change` the map's change the pick read (`docs/tools/sketch.md`, *Notes*) |
| `report` | — | everything a drive reads back, off one build: the three numbers a board is wrong or right by, then every reading below with the route that answers it alone, then the pictures by route; `?pictures=true` draws them too, `?format=text` answers one document. *One read answers everything a drive reads back*, below |
| `diff` | — | what changed between two of a map's changes (`from`, `to`; unasked, what the latest change did): every edit to its refinement, places, layout and intent by the path it lands on (`docs/tools/flow.md`), and with `world=true` the columns the two builds disagree on — `ground` · `surface` · `structure` — each as a count, its largest runs with the box to find each in, and the steps of the build record that laid what changed, a column being the step's that laid the highest block the two builds disagree on. `?format=png` draws those columns over both boards' ground, `?format=text` answers the edits one a line with the runs beneath |

`column` answers characters rather than JSON for the reason the plan grid and the flow account do: it is read
by a person or an agent rather than parsed, and it is the one read a caller with no image reader can act on.

`walk` is the one read here that answers numbers, because what it says is a quantity a rule is stated in
rather than a shape an eye judges. Both ends are given as `x,z` and snapped onto the nearest ground within 24
blocks, since a marker's own coordinates are a block in a room rather than a cell of terrain.

## The debug board

`render/debug` is the picture a measure, a complaint or a finding is looked at on, and the only one an
agent should draw such a thing with. It answers an SVG, so it scales to any size and a crop of it stays legible.

The ground is a lit height map. Tone follows the terrain's height and light falls from the north-west, so a
hill face reads as a face and a flat as a flat; colour belongs to the overlays, and a block's own colour is drawn
only where `tone=blocks` asks for it.
Each block prints its height as a number, one per block in a close crop and one per few blocks over a wide one.
The numbers sit at absolute multiples, so two crops of one board print the same block's number.

Every block with a solid block over
a standing player's head is hatched as roofed. A ruler along the top and left edge names x and z at multiples of a
step, and a heavier grid line marks every sixteenth block.

The overlays are the map's own spawns, destroyables, cores, wool rooms and apply regions, each a rectangle of
the blocks `RegionBoxes` gives, and with `from` and `to` the walk between two places, labelled with its length in
blocks and drawn thicker where it runs under a roof. `box=x0,z0,x1,z1` crops (both corners included) and `cell`
sets the pixels a block takes; unasked, a crop up to 48 blocks across is drawn at 28 pixels a block.

Switches turn parts off: `numbers=0` the heights, `legend=0` and `labels=0`; the block grid is off unless `grid=1`.

`steps` draws the way each spawn walks to each goal one segment per station, coloured by one measurement of that
station, the same stations the goal checks read: `sight`, `roof`, `grade`, `breadth` or `crowded`. `highlight` tints block
rectangles and `path` draws a route through stated blocks, so a caller can point at any set of columns or any line
without a new route.

`shapes=1` outlines every shape the sketch is drawn from, each symmetry copy apart and labelled with its id, on
the boundaries of the blocks it covers. A shape that takes ground away is dashed.

`outline` marks block rectangles, `x0,z0,x1,z1` each with both corners included, by a line drawn inside their
blocks, so a window a measure read is shown without covering the blocks around it.

`tone=blocks` draws each column in the colour of its top ground block, with its biome's tint, and keeps the light,
so a slope still reads. It is asked for a rule judged on blocks, such as ground painted in too many blocks; unasked,
no block colour is drawn.

`cut=z:N` draws an upright cut along x at z N, and `cut=x:N` one along z at x N, with the heights rising up the page
and the ruler printing them. Every block is coloured by who owns it in the build record: the thing, the ground,
another thing, a fluid, or no claim at all. `thing=x,y,z` names a block, and the thing owning it is the one drawn
as the thing; unasked, `box` frames the cut around it, `a0,y0,a1,y1` along the cut and up. With `tone=blocks` the
cut draws every block in its own colour and outlines the thing.

The renderer is `PgmStudio.Geom.Render.DebugBoardSvg` over a `DebugBoard`, which holds data only: the heights
or, at a stage with no height, ground rectangles, and then any number of layers. A column set tints any set of
blocks, such as ground too steep or a hole. A region outlines a rectangle. A path is a route whose segments each
take their own colour, so a walk can turn from red to green where a goal comes into sight, and whose roofed
stretches are thicker. A distance is an arrow with a boxed label, and `Gap` draws the clear blocks between two
rectangles. A mark is a labelled point. Edges draw block edges on the boundary between their two columns, so
`Outline` draws the edge of any column set and a seam between two shapes is one stroke. Every outline is stroked
inside what it outlines: an edge's line lies on its inside column and a region's rectangle within its blocks, so no
stroke covers a block beyond the ones it names. Every colour is the caller's.

Tones give cells colours of their own in place of the height tone, and the plane says whether the board looks down
or is a cut, whose second coordinate is a height drawn rising.

A sketch, a footprint or a measure that has no built world builds a `DebugBoard` directly and gets the same
picture, flat where there is no height. `DebugView.Bare` draws the ground alone, edge to edge, with no numbers,
labels, legend, grid or rulers; `LayoutPicture` draws a layout's ground, shape edges, spawn and wool rooms and build zone that way for the Generator's and the shape
catalog's cards. A region given as a PGM rectangle is converted by `RegionSpan` inside the
board, so a caller never converts one.

`DebugMosaic` puts many boards in one SVG. Each tile carries a large red number and a caption, and one legend
under the whole sheet names every colour used, so a reader can say "on 7 the gap is too wide".

`POST /api/render/debug/mosaic` serves it. Each tile names a map, the query words `render/debug` takes and a
caption, so one request draws the same scene on many maps, and a refusal names the tile it came from.

```
POST /api/render/debug/mosaic
{"tiles": [{"map": "<slug>", "query": "box=-54,15,-30,39&tone=blocks&numbers=0&outline=-43,26,-41,28", "caption": "window"},
           {"map": "<slug>", "query": "cut=z:10&thing=-62,30,10", "caption": "core"}],
 "columns": 2, "tileWidth": 380, "title": "two scenes"}
```

```
GET /api/map/{slug}/render/debug?box=-20,-20,20,20&from=-18,0&to=18,0
```

## What a walk costs, and in which unit

The walk is `PgmStudio.Minecraft.Movement.Walk`, and it is the one traversal every distance is measured with. It is
**eight-connected**, counting a diagonal as the 1.41 blocks a player crosses rather than as one step, and it
answers four things at once, each in its own unit and **none of them weighed against the others**:

| answer | unit | what it is for |
|---|---|---|
| `reachable` | yes / no | whether there is a way at all |
| `distance` | **blocks** | how far it is, and so how long it takes |
| `blocks` | **blocks placed** | the climb and the bridging — the number a kit budget is compared against |
| `drops` · `worstDrop` | **falls, and blocks** | a fall is free, and still a delay |

**A choice belongs to a door, and a door belongs to a side.** A journey's decisions are read one per hole it
may pass either side of, measured against its own shortest route: where the choice is made, where the two ways
meet again, how far apart they run and what the other costs. One span from the first parting to the last merge
is an envelope over all of them and describes none — on townside it covers 177 blocks of a 266-block walk
where the approach has two decisions, 123 blocks apart at the crossing and 59 by the wool. And the same hole
answers differently to each side: townside's run home chooses at (20, 110) where the walk in chose at (−5, 60),
and a defence that may not round the crossing has one decision where the attack has two.

**Two sides arrive together somewhere, and that somewhere is an origin.** The places both sides reach at the
same cost are the line they meet on; it breaks into one stretch per way across, and each stretch's widest cell
is the seat players actually use rather than the corner where the line clips a wall (`Walk.Crossings`). A
coverage read starts an attacker's journey there, and a flow read starts a **chase** there — the defence that
was already out when the attack came, which is a different origin from the one a respawn starts at and on half
a corpus of boards a nearer one. The slack and the stretch floor are the caller's, because a cell is one block
at the built tier and several at the plan tier, so one number would mean two distances.

**A scanned world's ground keeps what is built out from it and drops what floats free.** `WorldWalk.Ground`
reads a column's lowest block as its base, and a mass whose base stands a clear twelve blocks over the map's
middle is floating over the void (`IslandDetector.SplitBase`). Such a mass stays out of the walk unless one of
its places is a free step from a place on the ground beside it, as a beam over the void is from the stairs that
reach it; a lobby in the sky, touching nothing it can be walked onto from, stays out. A mass that joins can carry
the next one.

**A walk is narrowed to the side making it.** An `enter` rule keeps a team off ground, so the ground one
side walks is not the ground another does: `WorldWalk.For` narrows a built world's walk by the rules the map
states, and `CellNav.For` narrows the cell tier's by the two the studio writes into every map it compiles —
a team may not enter another team's **spawn**, and may not enter the **wool room it defends**
(`docs/pgm/filter-patterns.md` §1.1, §1.2). A marker is snapped on the shared ground and looked up on the
narrowed one, because snapping on the narrowed one slides a barred objective sideways and reports the walk to
wherever it landed as the walk to the objective. So a defence's walk ends at the door of the room it defends,
which is the distance that side can actually make.

**A diagonal step needs ground on both of the cells it squeezes between.** One of them being a drop makes it
a corner the player goes round rather than across, so the step is refused and the L through the solid side is
the route — at the two blocks that L costs rather than the diagonal's 1.41. The refusal never disconnects a
board, because that L is made of two ordinary orthogonal steps; what it removes is a way past a corner nobody
walks. Where *both* squeezed cells are void there is no L either, and two cells touching only at their corner
are not joined at all.

**A column offers a place for every surface in it carrying two clear blocks above, and the walk's node is a
place rather than a cell.** A cell is `(x, z)`, a column seen from above; a place is `(x, z, y)`, a cell and
the storey of it. A gallery under a deck is one cell and two places, and they are different somewhere to be —
which is the whole reason the walk cannot be keyed on the cell. A column offering no such surface anywhere is
not walkable at all, and a column with nothing stacked over it offers exactly one place, so a board drawn on
flat ground is a stack of one the whole way through.

**A step between two places of different heights needs the height it climbs or drops plus two blocks clear over the lower place.** So a player on ground one block above a doorway's sill meets the lintel and does not step in, and a stair climbed under a ceiling needs three clear blocks where it starts.

The headroom test is what makes a building a building: the terrain under a wall has no headroom, so the wall's
own top is the surface, and crossing it costs the climb. Without it a walled cell reads at the floor the wall
stands beside, which is how a route comes to walk through a house for nothing.

**A block a player's body passes through is air to the walk, not ground.** One reading,
`BlockRoles.WalkedThrough`, is what every walk stands on and every headroom test clears: the built walk's
runs (`WorldColumns.ForWalk`), the scan's segments and the traversability picture. It holds what grows except
a cactus, what lies flat or hangs on a face — a torch, a sign, a carpet, a banner, a cobweb — what is climbed
(`BlockRoles.Climbable`: a ladder and a vine) and what is opened (`BlockRoles.Openable`: every door and fence
gate). So a tuft of grass does not lift the ground a block, a ladder against a wall is not a pillar to stand
on, and a doorway is a way through. A fence, a wall, iron bars and a trapdoor stop a player and stay solid.

**A wool room's door is open where the map lets a player break blocks in its column.** The house stamper answers
the blocks it filled a doorway with — a pane, glass, a web, a leaf — and the build keeps a wool room's on the
built world (`BuiltWorld.WoolDoors`). The built walk takes them out of the runs it stands on wherever
`Editability.Result.BreakableAt` allows breaking in the column, which the room's block rule does for the
materials it whitelists (`WoolGenerator`), and keeps them shut where breaking is denied or no document is given.
It is the rule a scanned map's door runs open by (`docs/tools/configure.md`); the built world knows its door
blocks exactly rather than finding them by material. A room under a low roof with no space over its walls is
reached through its door, where the walk would otherwise have priced a climb over the wall.

**A seal's blocks are open to the built walk too.** A destroyable the intent states as a `seal` is a barricade
in the way to a wool room, and players break part of it to get past, so the walk
passes every block of its box (`BuiltWalk.Monuments`). Every other monument is a wall the walk stops at, since
the attackers break it to win it and never walk through it.

**A ladder, a vine and a water column are climbed, and the climb is distance, not blocks.** Each is a
`WalkLift` on its cell: the feet heights a player moves up and down through, a climbed run's own blocks and a
water run's blocks with its surface over them. A step leaves a place from any height on the lift it stands on
and arrives at any height on the lift of the place it reaches, and of those it takes the one placing fewest
blocks, then falling least, then climbing least. So a ten-block wall with a ladder against it is crossed for no
block and ten blocks of distance where the bare wall costs nine placed, a fall a ladder catches is no drop,
and a tunnel at the foot of a water column swims up to its surface. Where neither place is on a lift the step
is priced exactly as before. On a built world the lifts come from the world's own runs
(`WorldColumns.ForWalk`); on a scanned one they are read in the import's single world pass
(`FeatureExtractors.LiftRuns` → `lift_run`, `lift_runs.parquet`), and a map scanned before that store has
none until it is scanned again.

**A gap a sprint jump clears is crossed for no block.** On ground read from a world's blocks the walk
takes running jumps (`PgmStudio.Minecraft.Movement.Jump`, the 1.8 sprint jump a tick at a time): from ground at a gap's rim
to ground at most a block higher, across up to four blocks edge to edge where the jump's reach for that rise
less the player's width allows it — 3.85 blocks level, 2.78 a block up, 4.52 a block down. The line between
has to be a gap, nothing to stand on at or a block under the lower end, and clear of every solid block up to
three over the higher end, a crown hanging over it included. A jump costs the straight-line distance across.
It is from ground to ground: a crossing bridged part way and jumped the rest is priced as the bridge. A plan's
cells take no jumps, since a cell with no place there may be a wall.

**A prop's volume is out of the walk** (the author's ruling). A tree's trunk and crown and a boulder are
solid — they take the headroom of the ground they stand on and roof what is under them like any block, so a
player does not walk through a trunk — but no place is ever offered on them: their blocks are neither
somewhere to stand nor ground under somewhere to stand. So a crown hanging past a board's rim leaves those
columns void to the walk, exactly as `column`, `transect` and the census read them, and a crown over a field
leaves the field under it walkable up to the crown's underside. Which blocks are a prop's is read off the
build's own record rather than off their material: in a column whose highest claimed course is a `tree`
or `boulder`'s (`WorldProvenance.TopAt`), every block outside the spans the rasterizer laid is the prop's
(`WorldColumns.ForWalk`). A path, a fluid's bed and a bed of flora are laid on or into the ground rather than
standing on it, so their blocks read as ground — save lava, which nobody stands in and which reads as a
prop's volume.

**A step between two places has to fit under the lower one's clearance** — how many blocks are open over it
before the next solid one. A player builds up through open air and falls down through it, so a gallery roofed
sixteen blocks up is not a step from a deck twenty-six blocks over it, while the same gallery where the roof
is cut away is. A place with open sky over it has no ceiling to fit under, so on a board with nothing stacked
the rule never refuses a step.

**A cell with no storey stated means its lowest place**, which is where a player walking in at terrain level
ends up. `from` and `to` take `x,z,y` to say otherwise, and the storey nearest the stated `y` is the one
walked from. A marker the document places says its own: a spawn box states its floor, a wool its `y`, a goal
region its underside, and `NavPoint.Seat` resolves that against a board so the readers cannot disagree about
which storey a spawn is on.

**A climb of Δ costs Δ−1 blocks.** One block up is a step; anything higher is ground the player first has to
make. **A drop is free to 3 and counted beyond it**, because 4 is where fall damage starts — a fall hurts
rather than stops, and a built-on board's kit carries a water bucket to break one, so a fall walls off no
route, but the damage or the bucket is time the distance does not show, which is why it is reported as a count
of falls rather than as blocks. **Choosing a route, every aim charges a fall that hurts as walking**: each
block past 3 is worth 2 blocks of walking (`Walk.FallWeight`), so a fall is taken only where it saves that
much. A cheek wall that climbs a block a row beside a flight is not a way into a hall: walked up and dropped 13
blocks from, it saves 4 blocks of a 67-block route and is charged 20. The charge moves the choice and never the
answer, which is the route's own distance and its falls. **Void inside a build zone
costs one block a cell**, and a bridged cell is given the height of the ground nearest it, so a crossing is
level and the climb is charged where the player steps up onto the far side. **Water costs no block and blocks
no route**; it is slower, so it doubles the distance of the cells it covers.

`aim` picks which of those the route minimises. `travel` takes the shortest way and reports what it costs to
build; `reach` takes the way asking for the fewest placed blocks and reports how far round it goes. **They
disagree on any board worth the question** — on a 60×140 test board with a ridge across it, travel
walks 121 blocks placing 41, and reach walks 144 placing 24.

**`comfort` is the third, and it exists because standoff costs distance.** Both aims above break a tie by
preferring the route whose worst moment is furthest from an edge, but a tie-break sits after the aim's own
quantity and can therefore only buy standoff that is free. Standoff is rarely free: on the flat test board
the route out of spawn crosses a ten-cell neck at a clearance of **1**, and crossing it at its widest **5**
costs **2 blocks on a 121-block walk** — a price no tie-break can ever pay. So `comfort` is a separate
question: among the routes no more than `Walk.Detour` (**10 blocks**) longer than the shortest — the same
ribbon a corridor is claimed with — the one whose worst exposure is least. On that board it answers 123
blocks at a worst clearance of 5.

**`careful` is the walk a player who will not risk a fall takes.** It is the shortest way once every placed block, every block dropped past the first and every sprint jump is charged as walking: `Walk.CarefulBlock`, `Walk.CarefulDrop` and `Walk.CarefulJump`, **30 blocks** each. So it takes a stair or a ramp down where travel and reach step off a cliff, and the difference between the two routes shows how far round the stair is.

**`team` decides whose walk it is, and a board with protections has no single answer.** Ground an `enter`
rule bars a team from is taken out of what that team may stand on and what it may bridge onto, so a route
through an enemy protection is not offered. Naming no team walks the ground everybody shares, which is the
right question about a board's shape and the wrong one about whether a player can get somewhere: widen a
spawn's protection until it swallows the approach to its own wool and the shared walk still answers
**reachable in 121 blocks**, while `?team=red-team` answers **unreachable** — which is what the export gate
refuses under `EX1` where the goal is one that team must take. A goal the team *defends* is asked a weaker
question there, since its own wool room bars it by design: the walk only has to reach the barred ground's
border, where the barred ground is the protection the goal stands in — the innermost union the author named
around it, so a room and the lane into it are one border even where a row between them was missed. A wool stated on
its room's edge — 128.5 against a rectangle ending at 128 — stands in the barred cell nearest it within the
3-block snap every point takes. An `enter` rule bars only the heights its region covers
(`RegionGeometry2d.Heights`): a cuboid wool room above a spawn bars the room's storey and not the spawn under
it, while a rectangle bars every height. And a door a player may break — glass, a pane, a nether brick fence
on solid ground — is open wherever the map allows breaking in its column (`docs/tools/configure.md`). Both ends are snapped on the shared ground before the team's is walked, so a barred
objective answers unreachable rather than sliding sideways to the nearest cell the team may stand on.

**A control point is a goal the reads count, and it is the one nobody owns.** `NavPoints` resolves the places
a match is played between from every objective family — a wool, a destroyable, a core, a control point and a
flag post — and the reads that quantify over goals (`traversability`, `coverage`, `reach`, the export gate's
`EX1`) take that one set, so a capture board is measured rather than being read as two spawns and a dead
field. A hill belongs to whoever is standing on it, so it carries **no owner**: the weaker question above is
a defender's, and every team is simply required to reach a point. It is seated on its capture region, which
is the pad and the air a body occupies, falling back to the pad alone on a map that states only that. Its
name is PGM's own — the author's where they wrote one, and `Hill`, `Hill 2`, `Hill 3` off a counter only an
unnamed point advances (`ControlPointNaming`), so the document's points and an intent's are recognised as
the same points rather than counted twice.

**A flag post is a goal the reads count too.** `NavPoints` reads every place a flag stands its flag at — a
post's point, each region it names, and every post of a composite — whether the flag holds its post inline or
names one declared beside it in `flag_posts`. Each is a goal of kind `flag`, named for its flag and owned as the
flag is, so an owned flag's attackers must stand at it and its defenders walk up to it, and every team must
reach an unowned flag's posts; it is seated on the storey its point or its region states, which on a
studio-built board is the banner's own block. The export's `EX1` refuses a board whose post cannot be walked to,
as it refuses an unreachable wool, and the dressing pass's waypoints take the same posts.

**A score box is a goal as well.** Each box of the `<score>` module is a goal of kind `scorebox`, seated on its
region and owned by nobody, since what a box asks is that a player can walk into it at all; `EX1` refuses a board
whose box no spawn reaches.

**A wool is judged where it is, which is not always where the map says.** A wool's point is its stated
`location`, and on a map whose author never set one that coordinate can lie outside the world entirely — ten
corpus CTW maps do this and play fine, because the wool reaches players from a spawner, a chest or blocks in
its room. `traversability` and `--goldens` hand `Traversability.Check` the wool sources the scan found
(`FeatureData.WoolSourcesAsync`, the same set wool availability reads), and a wool stated outside the world's
columns is seated at its colour's source instead: its PGM `<spawner>`, or failing one a spawner block or a
chest of the colour. Loose wool blocks are no evidence, since they spread over a map as decoration, so a wool
with none of those stays where it is stated.
The export gate and preflight judge studio-authored maps, whose wool locations the studio writes, and pass
none.

The bound is what keeps it honest in both directions. Unbounded, a standoff route wanders; ordered after
distance, it never moves. And the exposure term is the route's **worst** shortfall rather than its total,
because a sum charges a longer route for its own length and would rank a safe detour below the edge it
avoids. `comfort` has no field of its own — the bound is the journey's own length, so it is answered between
two cells; `render/walk?aim=comfort` shades the travel field and draws the comfort route on it, which is the
pairing that shows what the standoff bought.

**`walk` goes through carved space.** It reads the built world's own spans, so a carve's floor is a place to
stand like any storey's: a Tunnel through a hill that is a wall from edge to edge is walked with no block placed,
where without it the same journey pillars the wall (`CarveWorldTests`).

**`walk` also says which storey it stood on at every place, which steps it left a walk for, and what stands
beside it.** `places` carries the route's own `y` at each cell — the storey the walk chose, not the ground a
deck or a gallery roofs it with — and `steps` names every consecutive pair whose rise is not a plain walk: a
scramble, a barrier or a drop, classed the way `PgmStudio.Minecraft.Movement.Step.Word` classes any signed step, with
the totals `rises`, `falls` and `worstStep` over the whole route. A step onto or off a plan's `wall` claim
reads `wall` instead: the bedrock courses are stated across the lane on purpose, so the climb is the wall's
and `worstStep` leaves it out, answering the worst step the ground makes. `?beside=N` (0 to 6 cells, Chebyshev) adds
every thing a player meets that the provenance record names within `N` cells of any cell the route passes
through, with the first cell it is met at and its distance. Those are a `wall`, a wool room's `redstoneLine`,
an `ironCube`, a `spawn`, a `woolRoom`, a `destroyable`, a `core`, a `controlPoint`, a `house`, a `tree`, a
`boulder`, a `chest` and a `fluid`, which is every kind a stamp claims but the ground cover (`flora`) and the paint
(`stroke`). `?format=text` answers
the same reading as characters: the route's own numbers, a station at every place it stood with the word and
the signed step where it left a walk, the totals, and what stands beside it.

## A stacked board is drawn one storey at a time

Four reads project a column to one cell — `topdown`, `heightmap`, `surface`, `structures` — so on a stacked
board they draw the topmost storey and whatever shows past it. **`layer` names one instead**: the sketch layer
by its id, drawn as its own ground and everything standing on it, up to whatever the next layer starts at.
A layer the board does not carry is a **422** naming the ones it does, rather than an empty picture; a board
drawn in no layers at all says that instead.

**A storey is the span plus what stands on it**, because keeping only the span would drop the houses, the
trees and the goal markers, which is most of what a picture of a storey is for. The window runs from the
layer's floor to the block below the next layer's floor in that same column, and to the world ceiling for the
topmost. A column the layer never drew contributes nothing, which is what makes a gallery under a deck read as
its own footprint rather than as the whole board. A span is **half-open** — `[YFloor, YTop)` — so the layer
above begins *at* this one's top: a storey whose rock meets the landmass over it with no gap between them
ends at its own last course and not at the world's.

**The provenance record is narrowed with the world.** A storey read keeps the claim that owns the course the
storey shows: at or below the layer's own top that is the ground claim owning the block, and above it something
standing on the storey, kept only where this storey shows the column's own top. A course that is neither carries no claim, and the picture's own
legend says which reading it used — `RECORDED PROVENANCE` where any column took its category from a claim,
`MATERIAL ESTIMATE` where none did.

`ymax` keeps the whole record, because a cut taken to look under a roof is still inside the claimed building
and the room under it belongs to the same claim.

`ymax` is the older cut and stays, but it is a single height and separates two storeys only where the upper one
happens to be flat. On `opus5-mineshaft` the deck roofs all 6,400 cells and `ymax=19` does reach the gallery —
because that deck is level, which is a property of that board and not of stacking.

`section` and `column` take no `layer` word: they keep Y and show every storey already. Neither do
`traversability` and `walk`, which run over the ground rather than draw it and answer per storey without being
asked.

## A drawn stroke is read as the paving it is, not the way a walker would go

`walk` answers the journey a player finds between two points; a stroke marked `claimsGround: true` is the way
the **author** drew, and until it was read back the only thing that ever looked at one was `DR-ROAD`, measuring
every other prop's standoff to it. `stroke` walks the stroke itself: the route the dressing laid for that
image, whose line is the stroke's own centreline taken through the same spline and the same orbit fan the pass
laid it with, so a curve is followed rather than cut across and the mirrored image is the road that image
actually stands on.

Three answers come off it that no column read gives. The **step** between neighbouring blocks, classed the
way every step in the studio is — a road with a `scramble +2` in it is a road a player hops up, and one with
a `BARRIER` is a road that stops being one. What it is **made of**, as the blocks under its paved stations,
most of it first, with the number of unbroken runs beside them: one run is a road of a single block, and a
count near its own length is paving speckled over a patterned ground. And where the paving **does not
reach** — each stretch from its first block to its last, which is ground the map keeps clear, coverage the
style left out, a building standing on it, or the line running off the board. Whether a block is paved is read
off the courses the record says the stroke image owns, because the style, the coverage and the seed decide which cells of a band take
surface and none of the three can be reasoned about from the document. An id the dressing laid no route for is
422 naming the strokes it does hold.

## What a theme census counts

`themes/census` counts every ground cell of the built board by the theme that painted it, read off the build
record's paint step that set the column's highest painted block under its surface: a shape's own theme where one
claims the cell, `material:<shape>` where the shape states what it is made of, the map default everywhere else,
and `unpainted` where the paint set no block of the column, a ground its bands leave stone or bedrock. `render/surface` already reads a board against the tone families it was authored
from, but only as a legend baked into a picture; this is the number a board that mashes its themes has no
gate for.

Per theme it answers `cells` and `share` — that count over the board's whole ground — and `materials`, the
distinct surface blocks its cells carry in the finished world, as `id:data name`, most frequent first and cut
at twelve, with `materialCount` holding the true count whether or not the list was cut. `adjacency` is every
pair of themes that shares a border: for every 4-neighbour pair of cells painted in different themes, one
count per unordered pair, largest first — the number that says a hillside painted in three unrelated themes
is three themes mashed together rather than one graded slope. `palette` is the board's own distinct
`id:data` count, over every theme, the same reading `render/surface`'s legend gives a single board without
naming which theme spent which block.

`?format=text` answers `THEMES  n themes over c ground cells, p distinct surface blocks`, one row per theme
with its cells, share and materials, then `borders:` and one row per bordering pair with the cells that cross
it.

## What the artefacts read finds

**`artefacts` names the small-scale shapes a built ground is judged by, and the build step that laid each.** Eleven
kinds, every one a local predicate over the ground's top course, with a column a structure or a prop claims read
as missing. Eight make a ground noisy: a `hole` is lower than all four neighbours, a `lone-block` higher than all
eight, a `spur-tip` higher than three of four and an `indent` lower than three of four. A `ridge` or `trench` is
one block wide along an axis, and a `finger` or `gully` is an arm one or two blocks wide that a 3×3 opening of its
level removes.

**Two kinds make a ground too regular.** A `straight-edge` is a terrace edge whose pair of heights holds for 8
blocks along an axis, or whose corner holds for 6 cells along a diagonal (`GroundArtefacts.StraightRun`,
`DiagonalRun`). `even-stairs` are 3 treads or more of one length, each 2 or longer, rising a block at a time
(`StairTreads`, `StairShortestTread`); a run of one-block treads is a 1:1 ramp, which an author asks for, so it is
not counted. Cells of one kind that touch, corners included, are one artefact. A column on the board's outline,
its fourth neighbour off the surface, is a `spur-tip` where it stands above its other three and an `indent` where it
stands below them; every other kind needs all four neighbours, and a column beside one that is not ground is not
judged, so nothing is found against a house.

**A `seam` is where ground two build steps laid meets at a step no walk takes.** Its cells are the upper columns of
every block edge between two steps whose tops differ by more than `Step.MaxWalk`, the one step function the
spawn door, the wool room entry, a flight's end and a flat entry plate's rim are measured with. One seam is a run of
equal step between the same two steps, `size` is the step, and `beside` names the step that laid the lower side.

**Two kinds find shaped ground that does not join the land around it.** A `lip` is the upper column of a block
edge that drops 3 blocks or more (`GroundArtefacts.LipDrop`, one more than `Step.MaxClimb`) where the drop passes the
steeper of the two inclines beside it by 3 or more (`LipExcess`). Each incline is the mean fall over the 2 blocks
past the edge on its own side (`LipReach`). A hillside falling 3 a block has no lip, and a pad raised 5 over level
ground has one round its whole rim. `size` is the drop.

**A `flat-face` is the rim of a large flat where the ground close by stands far above or below it.** A flat is 40
columns or more at one height (`FlatLeast`), each with all eight neighbours at that height, joined by their sides.
A rim column is a face where the ground 3 blocks out across the rim (`FaceReach`) stands 5 or more above or below
the flat (`FaceRise`). `size` is that rise. It finds a spire or an organic hill standing on dead flat ground, and a
flat pad pasted into steep land.

**The two separate the hand-made boards measured so far by the length of a run.** Over three boards whose cliffs
have roll the longest lip ran 5 columns and the longest flat face 3. Over six boards built from boxes, cylinders,
pads and enclosures every board had runs of 6 columns or more of lip, the longest 139, or 8 or more of flat face.
The `criteria` read holds a board to those two lengths.

**Each artefact is attributed to the last ground step that wrote its middle cell.** That is a `shape <id>`, a
`modifier <id>`, a `fix <name>`, an `enclose` part, or `shapes` for ground no single shape took, read off the build record
(`record`). The step is what tells a fault from an intent: a straight edge on a level place or an enclosure is what
was drawn, and the same edge laid by the land's mesh is the flat triangle it came from. A road's band and its sides
are one step, so the read cannot tell which of the two laid a spur.

**`size` is the one number that sizes it.** A hole's depth, a lone block's height, how far a finger or gully stands
proud, a straight edge's length in cells, a staircase's tread and a seam's step; 1 for the rest. `y` is the top block at the middle
cell, the one `column` names first. A symmetric board lists every artefact once per image, so `box` over the drawn
half halves the list.

```text GET /api/map/{slug}/artefacts?format=text&limit=8&kind=spur-tip,indent,straight-edge,even-stairs&box=-30,20,30,120
=== artefacts of placed-moor: 29 over 7066 ground columns ===
     kind            found  cells  what it is
     spur-tip            8      8  higher than three of four neighbours: a spur's tip
     indent              6      6  lower than three of four neighbours: a notch in an edge
     straight-edge       9     86  a terrace edge keeping one line for 8 blocks or more
     even-stairs         6    109  3+ equal treads, 2+ long
=== by the step that laid them: 5 ===
     step                          found  hole lone spur indent ridge trench finger gully straight stairs seam
     shape land                       20     0    0    5      2     0      0      0     0        7      6    0
     shape main-road                   5     0    0    2      2     0      0      0     0        1      0    0
=== artefacts: 8 of 29 ===
     kind           at (x, y, z)       cells  x           z           size  laid by
     spur-tip       (-28, 10, 73)          1  -28..-28    73..73         1  shape orange-apron
     spur-tip       (-4, 7, 29)            1  -4..-4      29..29         1  shape main-road
```

The text above is cut to the rows it is about; the answer names every kind and every step. The JSON answer carries
`columns`, `counts` (every kind, with `found` and `cells`) and `artefacts`, each with its `kind`, `x`, `y`, `z`,
`cells`, `box`, `size`, `laidBy`, `beside` for a seam and every cell it `covered`:

```json ArtefactsDto
{"columns": 7066,
 "counts": [{"kind": "hole", "found": 0, "cells": 0}, {"kind": "straight-edge", "found": 9, "cells": 86}],
 "artefacts": [{"kind": "straight-edge", "x": -7, "y": 9, "z": 48, "cells": 15,
   "box": {"min_x": -14, "min_z": 48, "max_x": 0, "max_z": 48}, "size": 15, "laidBy": "shape land", "beside": null,
   "covered": [{"x": -14, "z": 48}, {"x": -13, "z": 48}]}]}
```

**It names shapes, not faults, and it was checked against an author's hand edits.** On four studio-built boards the
author walked and fixed by hand, holes, lone blocks, spur tips, indents and one-wide ridges lay within a block of a
hand edit two to twelve times as often as the board's own columns did, and 53–76% of the edited columns lay within a
block of something the read finds. Straight edges and even stairs were that close on one board and not on the
others: an equal staircase fails where its edges are also straight, and the read reports the two kinds apart for
that reason. `kind` refuses an unknown word and `box` anything but four integers, both **400** (`RQ1`).

## Two builds of one board, compared

`diff?world=true` builds the board at two of its changes and reads every column the two worlds disagree on —
any course, any block — skipping whole the sections both hold identically. Each changed column is counted
once, under the first of three things that changed in it: **`ground`** where the ground's top rose, fell, came
or went; **`surface`** where it held its height and the block on top of it is another, which is what a theme
changed or a road repainted reads as; and **`structure`** where both held and something else in the column
changed — a building, a prop, a room, a thing, a course under the surface. So ground that rose under a
house reads as `ground` however much of the house changed with it, and a tree moved along a meadow is two
patches of `structure`, the one it left and the one it stands on, at every image of the orbit it is fanned to.

Each class answers its column count and its largest twelve 4-connected runs, each with the box to find it in;
`?format=text` lists them under the edits, a line a run. The picture frames every column either build stands
on, so ground taken away is drawn where it was, shades both boards' ground lighter where it stands higher, and
draws each changed column over it in its class's colour — amber, blue, magenta. Unlike every other picture
here its key names the corner and the extent, because the question it answers is where.

The two builds are two of the four boards `BuiltWorlds` keeps, so the board a caller goes on to read after a
diff is usually already built, and a diff between two changes nobody has read pays for two.

## One read answers everything a drive reads back

**After every store a drive asks the same thirty-odd questions, and the report asks them in one request.**
`GET /map/{slug}/report` builds the board once and answers, in the order a reader meets them: the findings,
the plan's grid and flow, what the build declined, pre-flight, coverage, the heightmap, the slopes,
reach, a section along each axis through the middle of the board, a transect each way through every spawn,
goal, house, fluid, boulder and thing, a walk from every spawn to every goal, the theme census, the
dressing's claims, the seats for a tree, a boulder and a nine-by-seven house, and the void scan. On the
deployed studio, where a build waits its turn one caller at a time, that is one turn rather than thirty.

**Every reading names the route that answers it alone, and is that route's answer.** A reading is made by the
same call its own route makes, with the words the report writes beside it — `transect?points=-37,-28;-21,-28&beside=2&format=text`
— so it can be asked again on its own, and the two cannot say different things. A posted read is named
`POST …` and answers the same when posted the stored layout. The four readings whose own routes answer JSON —
the findings, the declines, pre-flight and coverage — are written as lines here, from the same
call. A reading that cannot be made carries `missing` and the reason in place of its text: a map stored
without a plan has no grid.

**Three numbers come first, because they are what a board is wrong or right by.** How much of the ground
steps further than a player walks — the slope grid's walked, scrambled and barrier cells; how many props the
document names and the world does not hold — the dressing's placed and declined; and the worst step on any
route from a spawn to a goal, with the route it is on. Each is the number its reading carries, so a reader
who doubts one opens that reading.

**The pictures are named, and drawn only when asked for.** The board in the round from two opposite corners —
in x-ray as well where the ground roofs a void of two hundred blocks or more — the board from above one question at a
time, the heightmap, the paint, traversability, the mirror, the two sections, the coverage, and every view of
the board from a player's eye that it keeps or suggests. Each carries the `GET` route that draws it, which is
how a picture is drawn again from the board as it stands. `?pictures=true` draws every one into the answer as
base64 PNG, the same bytes its route draws; an eye view on a studio with no block sprites carries the reason
instead.

```text
GET /api/map/{slug}/report                    the report, JSON
GET /api/map/{slug}/report?format=text        the same as one document
GET /api/map/{slug}/report?pictures=true      with every picture drawn
```

The text answer opens on the three numbers, then each reading under its name and route:

```text
REPORT  fable-mossgill  change 1

  ground   7763 walked, 342 scrambled, 660 barrier — 11.4% steps further than a player walks
  props    42 placed, 3 declined
  routes   worst step 2, on route spawn-0 to destroyable-0

== findings   (findings)
progress configure
EL1 complaint: shapes 'apron' and 'brow' step up to 2 blocks where they meet, more than 1 block, …
```

## One of them misleads, and it has cost a reader a conclusion

A caveat met *after* a conclusion has already cost the conclusion, so each rides in its own route's summary
rather than in a document somebody may not have open.

**`structures` cannot see a town this studio built** (`B149`). It finds roofs by material, and its terrain
list swallows stone, cobble, sandstone, stone brick, quartz and stained clay — so a cottage roofed in any of
them reads as ground. On a studio-built world take `render/topdown?subject=structure`, which reads the
provenance sidecar and draws what the build recorded itself placing.

**Each thing is pictured under its kind.** A ship, a balloon, a crane and a car are things laid on layers of
their own, so a render keyed on the surface alone would draw a balloon flying thirty blocks over a field as that
field's surface. Every claim is owned by a thing id, and its kind says what the picture draws. So
`subject=structure` carries buildings, chests, stamps and enclosures, `subject=schematic` the fixed bodies and
`subject=prop` the grown dressing (water, strokes, flora, trees, boulders, clouds), each over the terrain it
stands on or flies above. A cloud and a goal
marker have a height difference to the ground (`HeightDifference`, a measure over the record), and every picture reads the
column under them.

And one that is not a fault: **`surface`'s magenta is not a material.** It is the honest answer for a block no
tone family claims, and the legend says how many there were.

## Seen from a player's eye

**Every other read draws a block as one colour, and a finish is judged on its sprite.** Two noisy blocks of one
colour are one calm grey in a flat picture and static on the ground, and two quiet blocks of different colours
are a hard seam in a flat picture and one weathered ground in the game — so the pictures above can show where a
material is and cannot show whether it works. `render/eye` draws the built world in perspective, from the
height a player's eye stands at, with the game's own 1.8 block sprites.

**`look` is the word to reach for, because the document already says where everything is.** A boulder, a
spawn, a wall or a house has a coordinate in the layout, so `look=x,z` is enough: the eye tries sixteen
directions at seven to fourteen blocks (farther for a large thing), keeps a place on ground with room for a
player over it that sees the thing's middle, both flanks and its top with nothing solid between and nothing in
the first three blocks, and faces it. Where no ground sees it — a goal over the void, a thing walled in by its
own hill — the eye hovers instead, rising over the thing's top four blocks at a time to about forty and taking
the lowest place in the air that sees it the same way. Only where neither exists is the answer a **422** saying
so, and `from=x,z` stands the eye by hand.

**`from` with `look` stands there and faces the thing.** The eye stands at `y` where that is given, a player's
eye over the ground where there is some, and otherwise hovers level with the thing's middle — the view from over
the void beside a board. It tips to the thing's middle unless `pitch` says how far down to look, which is what a
caller that knows how tall the thing is states.

```text
GET /api/map/{slug}/render/eye?look=-17,-44                 a boulder, framed
GET /api/map/{slug}/render/eye?look=-17,-44&format=text     where the eye stood and what fills the frame
GET /api/map/{slug}/render/eye?from=0,60&yaw=180&pitch=15   standing on the spawn side, looking north
GET /api/map/{slug}/render/eye?look=-17,-44&flat=1          the same frame, one colour a block
```

**Every picture a render route draws is kept on disk, named by what it was drawn from.** The name is the
SHA-256 of the route, its query words but `round` and `attempt`, the board's layout, intent and map document,
the block sprites an eye view is drawn with, and the build of the studio. A picture already drawn is answered
from that file without building the world, so it survives the world leaving memory, a second person's board and a
restart; a board that changes, or a deploy that changes a drawer, is a different name and is drawn afresh. The
answer carries that name as its `ETag` with `Cache-Control: private, no-cache`, and a request whose
`If-None-Match` holds it is answered `304`. A picture with nothing to draw is kept too, and answers its `422` as
fast. The folder is `Drawings:Folder` — `pgm-studio/drawings` under the service user's local application data
by default — and is held under `Drawings:Budget` bytes, 512 MB unless set, by removing the pictures least
recently asked for. The text twins are not kept there; they are answered from the built world.

**Eye pictures are drawn one at a time.** A picture holds every core while it is drawn and a gallery asks for a dozen at
once, so a request that finds no kept picture takes a turn in the build queue and then the drawing's own before
the world is built and the picture drawn, and a request that finds one, or the 304 for it, takes neither. The eye's scenes, and the last twenty-four pictures asked of a world for
the report and the text twin, are kept in memory for as long as the world is.

**A pixel is cast four times only where it differs from a neighbour.** Every pixel's first ray is cast, and
the other three only where its colour is more than 8 off one of its eight neighbours' in some channel: an
edge, a leaf, a far stretch of texture is the mean of four rays, and open sky or a calm field is its first ray
alone. What the text twin counts is every pixel's first ray, so the shares do not depend on which pixels were
refined.

**The text twin says where the eye ended up and what it saw.** It names the camera the read chose — its
`x`, `y`, `z`, `yaw` and `pitch`, with the way the pitch looks beside it (the game counts degrees below the
horizon, so a positive pitch looks down), so the same frame can be asked for again with `from` — and every block in the
frame by the share of pixels it fills, with the share that is sky and the share drawn in a palette colour
because no sprite is named for the block.

**The sprites are Mojang's, and the studio never ships them.** It reads them out of the 1.8.9 client jar, from
one of two places: a jar the operator already has, named by `Textures:Jar`, or Mojang's own server, once
`Textures:AcceptMojangEula` is `true` — setting it accepts Mojang's EULA. A download is checked against the
SHA-1 Mojang's launcher metadata declares for that jar and kept under `Textures:Cache` (the local application
data folder by default), so it happens once per machine. What leaves the studio is a picture drawn with the
sprites, never the sprites. A studio given neither answers **503** under `RQ10`, naming both settings.

## The board in the round

**Every other picture is a plan, and a plan cannot say whether a thing has bulk.** A ship is a ship-shaped
patch of planks until it is seen with its masts up. `render/isometric` draws the whole board from above at 2:1,
every block a cube painted back to front in the colour the 3-D preview gives it. A cube's top keeps that colour
and its two flanks fall to 78% and 55% of it, because a top lit brighter would flatten a quartz sculpture into
its silhouette.

**The camera is fixed, and the board turns under it.** It sits at (+∞, +∞, +∞), and `corner` turns the board a
quarter at a time, so the four corners are `south-east` — the default, over +x and +z — `north-east`,
`north-west` and `south-west`. A corner with no name is refused **400**, naming the four.

**A box frames the picture to one place.** `box` is the volume `x0,y0,z0,x1,y1,z1`, both corners inclusive and
read in either order, the same wire form every route that takes a stated volume reads. Only the blocks inside it
are drawn, and the picture fits itself to them, so one place takes the whole frame at whatever `scale` is
asked. A box that is not six whole numbers is refused **400**; one that holds nothing to draw is a **422** that
names it.

**An isometric draws a room under a meadow as the meadow**, because the meadow is nearer the camera and is
painted last. `render/xray` draws the room instead of the meadow.

**A roofed void is air with solid over it in its own column** — the plain meaning of underground, and a test
that finds a room without being told where to look: a chamber, a tunnel, a house's rooms and the shade under a
tree's crown are all of them one. Each column is taken one run of air at a time between its own lowest and
highest block. A run taller than twenty-four blocks is the air under a cloud or an observer platform rather
than a room, and is dropped without dropping a room in the same column; a void of fewer than six blocks is not
named.

**The x-ray draws the underground: what lines a void the ground roofs.** A void is underground where a block of
a sketch layer's ground stands over some of its air — a tunnel, a crypt, a cave — and not where a building or
a tree roofs it, since a house's rooms and the shade under a crown are voids the isometric already shows from
outside. A world with no layer attribution counts every void. A block with a face onto an underground void's
air is its lining — the floor, the walls, whatever stands in it — and of those the ceiling is left out: a block
with the void's air under it and none over it. What remains is each void drawn as its floor and its walls, open
to the camera, with everything round it gone; a lamp standing in a room has the room's air over it and stays.
The voids are found over the whole board before a `box` frames the drawing, so a void the box cuts through is
still the void it is, and the caption names the box beside the scan's count. A board, or a box, with no
underground lining is a **422** that says so.

**The x-ray's text twin is the void scan.** `render/xray?format=text` answers every roofed void, largest first:
its cells, its x, y and z range in the world's own blocks whichever corner was asked, what roofs it — `ground`
for a void the picture draws, `a build` for a building's or a crown's — and whether any air reaching the open
sky reaches it. A void none reaches is `SEALED - nothing walks in`. A chamber with a stair
down to it is open through its own shaft, so a sealed one is a space no player can enter — which on a board
that meant to build a room is a finding.

```text
GET /api/map/{slug}/render/isometric                       the board from the south-east
GET /api/map/{slug}/render/isometric?corner=north-west     from the far corner
GET /api/map/{slug}/render/isometric?box=-20,0,-20,21,256,21   one place, framed
GET /api/map/{slug}/render/xray                            the underground, ceilings lifted
GET /api/map/{slug}/render/xray?format=text                the void scan
```

## Where a map is lived on, and where it is dead

**`GET /api/map/{slug}/coverage` classes every ground cell by whether the match reaches it.** Players move
between waypoints (spawns, wools, destroyables, cores), and a journey is taken between every pair of them. On a
two-team board the middle is a waypoint too: the cells both spawns reach at the same cost within
`MeetingSlack` (2 blocks), one seat per way across of at least `CrossingFloor` (8) cells, at its widest cell.

**A journey claims a corridor, not a line.** Every cell on a walk at most `Walk.Detour` (10 blocks) longer than
the shortest belongs to it, so a corridor carries both ways round a hole and excludes a long detour or a
there-and-back down a spur. Each waypoint also claims its own `PoiRadius` (10) ring. Ground a corridor or ring
covers is **reached**, and `Traffic` counts how many journeys cover each cell. Ground within `PropRadius` (4)
of a placed tree, boulder or building is **decorated**. Everything else is **dead**, clustered into
4-connected patches by `Cells.Stretches`; a patch of at least `PatchFloor` (25) cells is named with its area,
centroid and the walk to the nearest reached ground.

**It is a measurement, not a rule.** Nothing refuses or scores on it. The classes come from
`Analysis/Playability/GroundCoverage.Read` over `Traversability.Ground`'s navigable set, which includes the
granted build zone, and the picture from `Export/CoverageRender`. The JSON carries the class grid, the traffic
grid as one base-36 digit per cell with `journeys` and `busiest`, the dead patches, and `markers` for every
waypoint; `?format=png` draws the same grid. The read is kept with the built world and keyed on the map
document (`Api/Services/CoverageReads`), so the JSON and the picture walk the board once.

**It finds ground nothing goes to; it does not rank lanes.** Against recorded matches a corridor read reaches
a rank correlation of 0.44 to 0.64 with where players stood, because much of a long match happens on what
players build and a rotational board loads one flank (`docs/gameplay/match-flow.md` §6.5, §6.12). Iron cubes
are not waypoints, and an `enter` rule barring one team is not applied, so reached ground around a large
protection region reads slightly high.

## What each read is for

Which read answers which recurring authoring fault is mapgen's guidance, not this document's.

`column` is the workhorse and the only honest answer: every picture beside it is a projection, and this is
what is actually at a coordinate. It is the read to reach for when a picture and a document disagree.

**A claim about a shape — a bank, a wall, a stair, a basin — is read off a transect and not off a column.** A
column answers what is at one coordinate, and a shape is a claim about the *step* between two of them, which
neither a column nor a picture states. A basin whose wall is a sheer eight-block face reads, column by column,
as a set of true numbers that say nothing about the wall; the same two cells as neighbouring stations on a
transect answer `BARRIER +8 at (-52, 0)`, which is unmissable where the numbers alone were not. Every station
carries the ground, the storey a walker stands on, the line of any fluid and the highest block in its column, and the step
from the one before it, classed the way `PgmStudio.Minecraft.Movement.Step.Word` classes every step in the studio —
walked, scrambled, a barrier, or a drop.

`topdown` keeps no Y at all — a riser, a ramp's step heights, a stamped room's floor and a goal's clearance
are none of them in it. `section` and `column` are the two that keep it, which is why every shipped roof fault
was visible in a section and invisible from above.

**`traversability` joins two cells only where the ground between them is ground rather than a wall.** A roof
carries two clear blocks of headroom like any other surface, so an unbounded flood climbs a house and runs a
route over it — a road blocked by a building reads as one whole component. The bound is `Step.MaxSlope`:
more than five blocks of rise is a face a player goes round, not up, so a house, a cliff and a wall each stop
the flood at their own foot while a bank, a ramp or a flight of steps still joins what it climbs between. A
bridged cell carries no height of its own and joins whatever it touches, which is what a build zone means.
Which void columns are bridged is not the picture's own reading: `Analysis.Playability.Editability` answers
it once, walking the apply rules first-answer-wins on the place scope — a bridge is placed, so a column only
breaking is permitted on stays void. A column is bridged where placing is conditional, where the map grants
it, or where a void rule passes it over a floor mark — a block-36 marker, a glass sheet or water at y=0, not
void to PGM and nothing to stand on, which is how a map marks its build area over empty space
(`docs/tools/configure.md`). Solid ground the rule passes is stood on, not bridged. A map grants the area a
rule states as its build zone by covering everything else: a void rule's region, or a `never` rule's over an
unbounded region — the `negative` of the build area, the way most DTC/M maps write it, whose edge a cobweb or
redstone line at y 0–1 traces one or two blocks off on the maps that draw one. A `<deny>` answers only
where its filter matches, so one no player's placement matches (a material, ice forming, an explosion)
abstains and the next rule decides; one over the `player` cause refuses, and one that turns on who places
stays conditional. A filter that holds only for another cause, such as a spawn's `all(iron block, world)` that
lets the world renew its iron, refuses a player outright. `Export.BridgeableColumns` hands that set to the render, the same
set a scanned board's walk, coverage and dead-ground reads take, so `reach` and they cannot disagree about it.
The export's reachability gate is deliberately not bounded this way: there the question is whether anyone
*can* get somewhere, and a player carrying blocks pays for the climb.

`walk` and `render/walk` are the two that answer *at what price*, which is the half `traversability` cannot
reach: that picture says whether a board joins up, and every distance under it was a flat step count. The
picture is the one to take first — the field shades every cell at once, so a pad four blocks over its own
approach reads as a colour step exactly on the room's footprint, and a pond reads as the blue it is.

Its key is two-dimensional, because the picture is: **reading across a ramp is how dear a cell is, reading
down the three ramps is what a player is standing on to be there** — ground for nothing, void at a block a
cell, water at twice the walk; lava is not stood in, so a lava bed is no footing at all. One number line serves all three, since the value axis is the same for every
footing. A flat list of swatches cannot say that, and a reader given one reads the hue as a class and the
class as a hue.

`heightmap` answers whether the ground came out in the shape it was drawn as, and shows a flat pad butted
against a hill as the ruled edge it is. Its text twin answers the same question as characters rather than
tone: a neighbour's height is a subtraction rather than an estimate, and the houses, halls, fluids, spawns
and goals overprinted on it say what the ground carries rather than leaving a reader to guess from shape
alone. `surface` answers whether a board's paint is the palette it was authored from — a whole tone family
taken where two members were meant reads as the noise it is. `mirror` answers whether a board somebody
believes is symmetric actually is, and **the fold it compares against is the layout's own**
`setup.mirror_mode` and centre — the mode the rasteriser fans every mirroring group by, so the turn the blocks
actually took. The intent carries a symmetry of its own and it is the fallback rather than the first answer:
that one fans the *intent* (a spawn, a goal) and a board compiled from a plan leaves it unset, so a read
taking it first answers `none`, compares every column with itself and reports a board that does not fold as
perfectly folded — the one read built to catch an asymmetry, silent on the boards it was built for.

`slopes` answers where the ground is too steep to be crossed for free, the way `heightmap` answers its overall
shape: a cliff reads as a line of `#`, a ramp as a band of `.` running through it, and ground graded past
what a player can scramble up reads as a page of `#` rather than one count with nowhere to check it. Its
faces name the barrier runs worth walking to in-game, largest first.

`incline` asks the other question about the same ground, and the two are not the same question. `slopes` is
about a **step** — can a player cross it — and it is priced in the tiers a walk is priced in. `incline` is
about an **angle**, and it is the one an angle mask paints by:
a cell's glyph is the tens of its degrees, so the number needs no key and a mask cut at 30 and 45 has both
boundaries visible on the page as the step from `2` to `3` and from `4` to `5`. Under the grid it says how
much ground stands in each ten degrees, which is what a cut is actually chosen on — a distribution with a
spike in it is a board reporting its own quantum rather than its shape, and moving the cut to dodge the spike
is treating the symptom. It reads the gradient two cells either side, the same as the painter; `window`
widens that, which suppresses an isolated one-block contour further and softens a face, and leaves a
sustained slope reading exactly the angle it did before.

It asks that as **two** questions, and the picture separates them. The first is shape: a column is solid where
its image is solid, at the same heights, taken through the build's own transform about the map's stated
centre, and a mode of order four asks all three images so a column counts as paired only when the whole orbit
closes on it. That is what a player can be disadvantaged by, and a column failing it draws red. The second is
material — whether the two halves are made of the same thing — and it is asked only of the columns that
already pair by shape, since a column standing where its image does not has no material to compare; one that
stands right and is finished wrong draws amber, and the verdict line carries both counts. A block's **data is
skipped where it carries a team's colour** (wool, stained clay, stained glass and pane, carpet), so a red wall
facing a blue one is the same wall on both sides, which is what a team tint is for. Everything else is
compared as id and data both, because a pattern samples the cell folded into the board's primary image and therefore answers alike wherever the orbit lands.

## Limits

The first read after an edit pays for the build, and on a large board that is the cost of an export; every
read after it is answered from the same build until the documents change. Four boards are kept, so a caller
reading a fifth has the least recently read one built again when it returns to it.

**A picture says whether and a text read says where.** Every PNG here but the diff's is framed on the
world's own occupied extent and carries a scale bar naming pixels-per-block and the size in blocks — and never
the corner it started from, so nothing in the image converts a pixel back to an `x, z`. The text reads do carry it:
`TextGrid.Frame` writes an x ruler above the grid and the z of every row beside it, which is why `heightmap`,
`incline`, `slopes` and `section` answer `?format=text` at all. A read whose answer is a coordinate to go and
check — a column to name, a transect to walk, a patch to stand in — is asked in text and read there; the
picture is for seeing that something came out.

**`at` names the other axis, and one outside the world is refused.** A cut along x is taken at a z and a cut
along z at an x, which is the easiest thing about this route to have backwards. An `at` outside the world's
own span answers **422** naming the axis and the range rather than a blank picture, because a coordinate
outside the world is a fault and a blank image is the slowest possible way to be told so.

**`section` reads a plane or a slab, and `depth` picks which.** Without it the cut is one block thick, which
is the right read for a `banded` material — the whole reason that material kind exists is to vary a colour
down a riser — and the wrong one for looking at a map, since a cut through a house that misses its walls
reads as floor, air, roof. With it each column takes the nearest block up to that many behind the plane, so
the walls are in the picture. **Hue stays the material and the depth is carried in the value**: what stands on
the cut reads exactly as the slice draws it and what is behind reads as the same material further away, which
is what makes a building behind the cut read as a building rather than as a lighter smudge. The far end keeps
45% of its brightness rather than fading out, because a ramp reaching the background makes "deep" and "nothing
there" the same pixel. Sixteen blocks is the cap — a chunk, and deeper than any room this studio builds.

`column` is still the only read that keeps Y over a single cell, and `sideview` the only one that reduces a
whole map to a depth map per direction; it reads `segment` rows and so answers only for a scanned map,
which is why the two coexist rather than one replacing the other.

The walk runs over **a place per standable surface**, so an overhang, a tunnel and a deck over a yard are each
somewhere of their own. Every distance the studio reports is this walk: the evaluator's spawn, wool and frontline
terms, the plan tier's route and coverage reads and the destroy-goal ratio all solve over a `WalkGround`,
and the bands they are judged against were measured in its unit.

**`render/eye` is a picture of the materials, not a screenshot.** Slabs, stairs, fences, gates, panes and walls
are drawn in their own shapes — a stair lattice reads as a lattice — and a log lying down shows its sawn end
on the two faces it points out of, with its bark running along it; a stair beside another is drawn
straight rather than turned into the corner the game would join them in. What stands on the ground is drawn
too. A torch, lit or redstone, is crossed quads of its sprite, and one on a wall stands upright in the middle
of its cell rather than leaning off the wall. Redstone wire is a sheet a sixteenth thick on the floor, in the
cross sprite whatever it connects to, tinted by its power the way the game tints it, from a dull red at 0 to
a bright one at 15. A carpet is a sheet of its wool, a lily pad a sheet in the game's one lily green, and a
ladder and a vine a sheet against the side that holds them up; a rail and a pressure plate are sheets on the
floor, and iron bars join their neighbours the way a pane does. Those sheets are seen and never stood on: the
eye stands on the floor under a carpet, and a sheet blocks no line of sight a framing eye is judged by.

Doors, trapdoors, signs, buttons, levers and flower pots are drawn as the boards and boxes the game draws them
as, turned by their data: a closed trapdoor is a three-texel slab at the bottom or top of its cell and an open
one a sheet against its hinge side, a door a three-texel panel that swings about the hinge its upper half
holds, a standing sign a post under a board turned to the nearest of four axes, a wall sign a board against
the wall it hangs on, a button two texels deep on the face that holds it and a lever its cobblestone base. They
share the sheets' treatment — seen, never stood on, never in the way of a line of sight. A hopper, a
cauldron, an anvil, a bed, a cake, a snow layer, an enchanting table, an end portal frame, a daylight sensor
and a skull are boxes with body to them and are stood on like a slab. A lever's handle, an end portal frame's
eye, a cauldron's water, a skull's face and a rail's turn along its run are not drawn, and a skull wears the
`stone` sprite because its texture is not a block sprite.

A chest, a trapped chest and an ender chest are the game's box a sixteenth in from each side and fourteen
sixteenths tall, wearing faces cut out of the jar's `entity/chest` textures — the lid's top, the lid over the
base down each side, and the latch painted flat on the side the chest's data says it looks toward. Two chests
side by side are two single chests rather than the game's double one. A furnace, a dispenser and a dropper are furnace stone with their front sprite on the side their data faces, and none at all when a dispenser or dropper faces up or down. Repeaters,
comparators, banners, brewing stands, tripwire hooks and the lean of a wall torch are not drawn; the only
lighting is a shade per face; and there is no fog —
the game as it is played with fog off at sixteen chunks, so everything within 256 blocks is drawn at full
strength and nothing past it is. The 256 are counted from where a ray enters the built world, so an eye raised
over the board — the straight-down view, an aerial shot — sees as far into it as one standing on it. A block no sprite is named for is drawn in its palette colour and counted in the text twin.
