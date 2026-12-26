# The Library tool

## What it is

The library is where a material is authored once and reused. It is the only tool in the studio that knows
nothing about maps: no slug, no progress, no map row anywhere in it. What it holds is recipes, and the tools that
build worlds reach into it to pick one.

Nine kinds, in three families. Six **compose upward**: **Styles** (*Patterns* on screen) — a style is one
pattern, a material mixing blocks; **Themes** — a terrain finish made of styles; **Roofs**, **Storeys** and
**Porches** — the parts a building binds, each made of styles; **Houses** — a whole building made of parts and
styles. Two are **recipes a click puts down**: **Trees** and **Boulders**, which compose nothing and are what a
placement names. One places nothing at all: **Biomes**, the byte each column carries, which tints the ground
without adding a block. A style is browsed by what it looks like, everything above it by what it composes to, a
recipe by what it builds, and a biome by the ground it colours. A house's row is a `room_style` and composes to a
`HouseStyle`; the surface calls it what the thing is.

Three routes, and the rail carries the nine kinds and nothing else. `/library` is the chooser, reached by the studio bar's *Library* and the crumb — one card per kind, grouped as
*Ground* (styles, themes, biomes), *Buildings* (houses, roofs, storeys, porches) and *Nature* (trees,
boulders), each over the pictures of the newest three entries it holds and its count, which `GET /api/library` answers
in one request without any kind's rows. `/library/{kind}` browses that kind: a strip carrying a name search,
whatever else the kind filters by, and **New**, over a grid of cards. `/library/{kind}/{id}`, or
`/library/{kind}/new`, opens one entry on a page of its own.

Two tools consume the library. The Sketch tool's Theme phase pulls a theme in and pushes one back out, binds a
room style as the shell every wool cage and spawn cube is stamped with, and picks the biome the board's columns
carry; the Decoration phase names a room style, a tree recipe or a boulder recipe on each placement, pulling the
row it picked into the map's own registry. Nothing else reads it.

## What it writes

Twelve tables, one group per level: `style`; `theme` with `theme_bucket`; `roof_style` with
`roof_style_band`, `storey_style` with `storey_style_band`, and `porch_style`; `room_style` with
`room_style_band` and `room_style_storey`; and `chest_loadout`, the stacks a stamped chest holds.

**Two directions, and the difference between them is the whole design.** *Inside* the library, everything is
bound **by id**: a theme names the pattern that fills each of its parts, a room style names the bands and
parts it is built from. So editing a style reaches every theme and every room style binding it — the editor
says so when it saves — and deleting one is refused rather than allowed to break them.

*Out of* the library, everything is **copied**. A theme applied to a sketch is stored as the painter's own JSON
in that sketch's registry; the room shells bound in the Theme phase are snapshots; a placed building carries its
style rather than a library id. So a library edit can never rebuild a map that already shipped, and there is no
mechanism by which it could — which is the guarantee, not an omission.

**A map's source may name a row rather than copy it, and what lands is still a copy.** A refinement states
`{"library": "dunes"}` wherever it states a material, a theme, a room style, a prop style, a biome or a chest
loadout, and the
studio copies the row in when the source is applied, so a library edit still never rebuilds a stored board. The
refinement the map keeps records the row each name resolved to and a hash of what was copied, and
`GET /map/{slug}/state` names the ones whose row has moved on since; the next apply takes the row as it is then.
*Driving it without the UI* has the shape.

**A slot holds one block or one pattern.** Every theme part and every band of a house, a roof and a storey
is filled either by a block written in place — `block_id`, `block_data`, and `block_laid` for a log lying along
its run — or by a `style` row bound by id, never both. A single block is not a pattern: a block is named by its
id and variant, which the block catalogue (`GET /terrain/blocks`) already answers, so it takes no row and no name.
What the library lists as patterns is therefore only what mixes blocks, or tints one by team.

**A document states a block by its numbers, by its name, or by both.** `GET /api/blocks` lists every Java 1.8 block
with its id, data, game name, the Bukkit name `map.xml` uses, its groupings and what its data value means. A name
stands in `name` beside a material's `id`, and in `slabName`, `stairName`, `railBlockName` and the like beside the
field it names. It is the game name, read without regard to case, and the studio stores the numbers. A name no block has, or one
that is not the block its numbers state, is refused at that field.

**A name is letters, digits, spaces, dashes and underscores, and names one row of its kind.** A source names a
row by it, so it is one a person types — no space at either end, none doubled — and two rows of a kind never
carry it, compared without case; every table holds a unique index over its names. A save naming a row otherwise
is refused, `LB4` for the characters and `LB5` for a name taken, and the seed counts a seeded name on, `-2`,
where a row of the author's already carries it. A seeded biome takes the game's name made one:
`Mesa (Bryce)` is `Mesa Bryce`, `Extreme hills+` is `Extreme hills plus`.

**A row the seed folder states is the folder's, and is changed there.** Every start rewrites each seeded row to the
entry it holds and retires one whose entry has left (*The seed*, under *Driving it without the UI*), so an edit
made to it in the studio would be gone by the next start. A seeded row therefore answers `seeded`, refuses an edit
or a delete with **409** `LB6`, and opens in its editor with *Save as copy* in place of *Save changes* and
*Delete*: an author changes one by saving a copy of their own, or by changing the folder.

**The library holds each pattern, roof, storey and porch once.** Two rows holding the same material are one
pattern, so a save of a material the library already holds is refused, naming the row that holds it (`LB3`),
and a theme import binds that row rather than adding a copy. A roof, a storey or a porch many seeded houses
share is one row, which every house stacking it binds.

## The four levels

### A style is a pattern, and a block is not one

`style` rows carry a name, a kind and `params` — the serialized `TerrainMaterial` the painter itself reads,
any of the kinds below but the two that lay one block: a `solid` and a `laidLog` are what a slot holds in place,
and saving either as a pattern is refused (`LB1`). There is no second model of a material anywhere: the same editor authors a library style and a theme part in
the Sketch tool, and the kind is read back off the JSON node the editor rewrote, so the row's kind and its
params cannot disagree.

**A style may be filled with another style, because a style is a material and materials nest.** Every slot the
material editor draws — a layer of a stack, a band of a voronoi, a patch of a cell field, a tint's neutral
fallback, a frame's panel — offers *Fill from a pattern…* beside the control naming its kind, and the two answer
the same question: a kind gives an empty recipe of that shape, a style gives one already written. It is how a
theme of small styles becomes a large one, which is the reason the level exists.

What lands is a **copy**. The material tree is the wire format the painter deserializes and the form a map
snapshots, so a slot holding a style's *name* would have to be resolved by everything that reads one, and a
map's paint would change under it whenever the library did. Once filled, the material is ordinary JSON edited
like any other — the style is where it came from, not what it is — which is why the control goes back to
reading as an offer rather than staying on the name it was given. Editing the source style afterwards does not
reach what was filled from it.

**A pattern is named for what it contains.** A seeded pattern, and one a theme import lifts in, takes the name
`PatternNames` describes it by: the blocks it lays in the order it first lays them, then the kind laying them —
`cobblestone-andesite-noise`, `stone-bricks-andesite-polished-andesite-cells`, `team-stained-clay-gray-neutral`
— with the words for what tells it apart where two would read alike, `cobblestone-andesite-columnar-noise`
beside it. The author's own ground patterns keep the names their author gave them. A seed rearranges which block
lands where and leaves what a wall looks like, so two seeded patterns never differ by their seed alone.

**The house styles boards are built with are in the seed folder.** Sixty-one styles are kept as the stamper's
own JSON, a file of each name under `Build/Library/houses` (*The seed*, under *Driving it without the UI*),
and seeded into the room library under those names. A board names one as
`{"library": "brick-roofed-stone-and-dark-oak-house"}` wherever it states a room style or a house prop's style,
and gets the building the file describes: each composes back out of the store to exactly the style the file
states, which `LibrarySeedTests` asserts style by style, and each passes the house gate and the name rule
(`HouseStyleValidationTests`, `HouseNamesTests`). They stand on no row of the showcase, since a style carries no
footprint.

**A house style is named for what it is** (`HS19`): describing words — its materials, its roof, how it is put
together — then the kind of building, `brick-roofed-stone-cottage`, `oak-stilt-house`, `hay-gambrel-barn`.
Every word comes from one of two closed lists in `HouseNames`, which `GET /api/room-styles/name-words` answers,
and neither holds a board's name, a role a room plays on a map, an occupation or a place: those say where a
style was first used rather than what it is. The name is checked when a room style is saved, so the seeded
names, the presets' included, are held to the rule a person saving a row is.

**A card is its own picture, named before it is drawn.** A library is browsed by what its entries look like, so
every row a list answers carries its card, as an `<img loading="lazy">` of `GET /api/cards/{name}` rather than as
the picture. The name is the picture's in the one store the render routes keep theirs in
(`docs/world-scan/read-backs.md`): the SHA-256 of the drawer, the build of the studio, the sprites and the row's own
stored document — a style's `params`, a theme, a composed house or part, a tree's or boulder's prop, a biome field.
Naming a card costs a hash, so a list draws nothing and a browser asks only for the cards it scrolls to.

**A card never changes under its name, so it is answered with a year's cache** (`public, max-age=31536000,
immutable`). An edited row is a different name, and a deploy that changes a drawer renames every card, so a stale
picture is never served. A card no file holds yet is drawn when it is first asked for, on at most half the cores at
once, so a page of cold cards leaves the rest to the requests beside it. A row whose document will not draw lists
without a picture once it has been tried. A name no list has offered is a 404, after a fresh listing of every
library at most once every 30 seconds, which is what finds a card a browser named before the studio restarted.

**Every card is drawn before it is asked for, where the studio has the time.** Ten seconds after start the studio
lists every library and draws each card no file holds, one at a time, and a card a list offers later — a row just
saved or edited — is drawn when it arrives. The seeded library is about 420 cards, eight seconds of one core, so a
deploy's cards are kept before most of them are asked for.

**A pattern is drawn with the game's own block sprites.** A style's, a theme's and a biome's card, and the
material, theme and biome editors' views, show each block as its 1.8.9 sprite face — the top seen from above in a
plan, the side in a section, grass and leaves tinted for the biome — as a PNG at 12 pixels a block on a card (5
for an area pattern's wider patch, 10 and 4 in an editor), served at the card's own route and embedded in an
editor's markup as an `<img>`. The sprites are
the ones `render/eye` draws with (`BlockSprites`), so a card and an in-game picture show one block one way. A
studio without the sprites draws the same blocks as an SVG of palette colours, and the kept picture's name says
which it is. Measured over 53 seeded styles, sprite cards came to 446 KB against 2.1 MB as SVG.

**A structure is drawn with the same sprites, seen from outside.** A house, a roof, a storey, a porch, a tree and
a boulder are volumes, so their card is a three-quarter view of the structure on its patch of ground rather than
a cell grid: the stamped building (cut to its part where the card is a part's), or the prop grown on the sample
patch, drawn by `EyeScene` — the renderer `render/eye` uses — from an eye `StructurePicture` places by the
volume's size (30° round from south, 28° down, the bounding sphere fitted to the frame). Both stand on one
course of grass over dirt (`DressingPreview.GrassGround`, and the house sample's own ground), so the picture
shows the structure and not a theme's ground cover. It is a 160 × 120 PNG
on a browse row, shown as `<img class="block-render">` so it is smoothed rather than drawn cell for cell, and
320 × 240 embedded in a tree or boulder editor's stage; both are kept under `Drawings:Folder` by the row's
document and the sprites' identity, exactly as a pattern's card is. A studio without the sprites answers the
flat side-view SVG, so the same card is a picture or an SVG according to the studio's `Textures` configuration. A house editor's own
stage is unchanged: it already turns the building in the WebGL scene.

The editor previews two views of one material: a **plan**, one course
seen from above, which is where a voronoi and the three noise fields vary, and a **section**, one row of
columns cut open downward, which is the axis a layer stack varies along and the elevation a wall material is
seen as. A stored style's `params` is exactly one of the nodes below, and a saved row is that node plus a name:

```json POST /api/styles
{ "name": "quartz and diorite rim", "kind": "noise",
  "params": "{\"kind\":\"noise\",\"seed\":4021,\"scale\":2,\"octaves\":1,\"stops\":[{\"kind\":\"solid\",\"id\":155,\"data\":0},{\"kind\":\"solid\",\"id\":1,\"data\":3}]}" }
```

### A theme is a terrain finish made of styles

A `theme` binds a style to each of the four parts and carries the geometry that is not a material.

**What a part is.** The painter reads a column of stone top-down and hands each block to exactly one part,
and the four are read in that order:

- **`rim`** — the cap on the top course of every **edge** column: what the ground reads as from across the
  void. It claims a stated `depth` of top courses.
- **`surface`** — the stack finishing the top of **interior** columns, claimed downward, also to a stated
  `depth`. Grass over two dirt is a surface three deep.
- **`wall`** — the exposed **riser** under the rim, down as far as the shallowest drop beside it. A team tint
  here is what makes a team's ground read as theirs. Its depth is not a knob: the riser it finds is its depth.
- **`fill`** — every block no other part claimed, the body of the terrain under the surface and behind the
  wall. It takes what is left, so it has no depth either.

**Ground something rests on has no rim and no surface.** Where another layer's stone stands on a column — a
tunnel wall on the ground it rises from — or a stamp is set down on it, that column's top course is not open
ground: the wall takes it where its face shows and the fill where it does not, so a cliff under a wall reads as
rock rather than as a buried stripe of turf. Its open neighbours keep their surface, and a `boundary` rim lips
them along it the way it lips a room.

They **fall through** in that order: an unpainted rim falls to the surface, an unpainted surface or wall to the
fill, and the fill to nothing — which is why the fill alone cannot be switched off. Only the rim and the
surface carry a `depth`. Both, and the wall, may be disabled outright, and disabled is not the same as unbound:
a theme that binds no rim keeps the built-in one, while a theme whose rim is *off* paints no rim at all. The
surface may instead state `soil`, its depth by slope — `[{"below": 25, "depth": 3}, …]`, the first entry the
column's slope is under giving the depth and none steeper than the last — which the editor's *On steep ground*
row, set to *Thins out*, fills with three, two and one course under 25°, 38° and 55°.
It is stored on the surface's `theme_bucket` row and travels on `ThemeBucketDto.soil`.

**The rim and the surface take a band, and the wall and the fill take a material.** A band is
`{"material": …, "depth": N}`, because those two are the parts with a depth to state; the other two are a
material written directly. A part key left out entirely keeps its default, and a part stated with the
wrong one of those two shapes is refused, naming the field. A part stated with `enabled` false needs no material.

**A map stores no theme and no biome that does not read.** The source, the whole layout and each of its parts
answer 400 with `RQ1` at the member, such as `themes.meadow.fill`. A map that already holds one is refused every write
of its layout until the entry is replaced or deleted.

Three knobs sit beside the parts rather than in them. **`bedrock`** is the floor course, either an absolute
thickness or a terrain-relative depth, and the band resolver always clamps a part's depth to the stone above
it, so no part ever recolours bedrock. **`rimEdges`** decides which edges the rim caps at all: `void` caps
only where the ground borders the void, so a staircase of stacked plateaus takes one rim around its outside
rather than a lip on every tread; `drop` caps wherever the ground falls away; `boundary` caps every plateau
boundary, a face against a structure included. **`wallOnTerrainFaces`** decides whether risers inside the
terrain are painted as wall or left to the fill.

That is the whole of a theme, and this is one written out — the form `GET /themes/{id}/json` returns, the form
a sketch stores in its `themes` registry, and the form the export consumes:

```json POST /api/terrain/theme-preview
{
  "bedrock": { "relative": false, "value": 1 },
  "rimEdges": "drop",
  "wallOnTerrainFaces": true,
  "rim":     { "material": { "kind": "solid", "id": 155 }, "depth": 1, "enabled": true },
  "surface": { "material": { "kind": "banded", "stack": { "ending": "hold", "bands": [
                 { "material": { "kind": "solid", "id": 2 }, "thickness": 1 },
                 { "material": { "kind": "solid", "id": 3 }, "thickness": 2 } ] } },
               "depth": 3, "enabled": true },
  "wall":    { "kind": "teamTint", "blockId": 159,
               "neutral": { "kind": "solid", "id": 159, "data": 8 } },
  "wallEnabled": true,
  "fill":    { "kind": "solid", "id": 1 }
}
```

Note the shape: the rim and the surface are **band objects** — a material plus a depth plus a toggle — while
the wall and the fill are **bare materials**, the wall's toggle riding beside it as `wallEnabled`. That is the
seeded `meadow` finish, near enough: a quartz rim, grass over two dirt, a team-tinted clay wall, a stone
body.

In the library the same theme is a row of bindings rather than a document — each part holding a block or naming a
pattern id, with a depth and a toggle — and `GET /themes/{id}/json` is what assembles the row into the above. The
theme above is two blocks and two patterns: the quartz rim and the stone fill are not rows of their own, and the
grass-over-dirt stack and the team-tinted clay are.

**Unbound is a real answer, and so is switched off.** A part holding neither a block nor a pattern resolves to stone — what
`TerrainTheme.Default` states for every part, and what unpainted ground already is — and is stored by being
left out, which is what makes the library worth having for the case it was built for —
a rim and a fill bound once and reused, with only the surface and the wall differing between themes. A theme
needs neither a rim nor a wall, so the toggle is offered whether or not a style is bound: an unbound part
that is **off** keeps its binding, because it says a great deal, and only an unbound part that still paints
is dropped on save, because that one says nothing.

The preview is a sample plateau painted and cut open, plus a top-down swatch per part.
`GET /themes/{id}/json` assembles the row into the painter's own theme JSON — the form the export consumes and
a map snapshots — and `POST /themes/import` runs the other way, lifting a whole theme JSON into the library: a part laid in one block
holds the block, and a part laid in a pattern binds the library's own copy of it, or a new pattern named for
what it contains where the library holds none. That import is also what the editor's **JSON import**
offers while a theme is being started: a whole painter theme pasted in — what an agent writes over the API,
what a board saves out — lands as an editable row rather than a stored blob. It creates a row, so it is
offered on a new theme and not on one that already exists.

### A part is a roof, a storey or a porch

One composer serves all three, because they are the same act — pick a kind, fill that kind's parts with blocks
and patterns, turn that kind's knobs — and what differs between them is data rather than a third editor.

A **roof** is everything above the eave: its form, pitch and overhang, whether it carries a hole and a ridge
cap, the `roofSlab` a half-course rise steps on every odd course or the `roofStair` a whole-course rise steps
in, and a material for each of its `roof`, `verge` and `gable` parts. It has no thickness: a band stack counts upward from its part's own base, which a
wall has and a roof does not, since a slope's depth at a cell is however many courses close the step down to
its neighbour. The slab is the roof's own rather than the house's, which is what lets the slab/pitch pairing be
checked here as well as on a whole shell — and what makes a house binding a roof take that roof's answer, the
way it takes its form and its pitch.

A **storey** is one room: the `clear` a player stands in — never under three, because a room has to be stood up
in — the floor's border width and inlay inset, its windows, and bands for the `wall` (which does stack) plus
`post`, `head`, `deck`, `field`, `border` and `inlay`. The `head` is one course laid round the walls over the
clear, such as a laid log marking where the storey ends; a storey naming one is drawn a course taller, since the
topmost storey spends a course of its own on it. A house stacks storeys in
order, so a shop under two flats is three bindings of two presets.

A **porch** is the strip of footprint the walls give up and what stands on it: depth, inset, edge, roof and a
rail block. It carries no bands at all — its deck is the house's floor, and its canopy is the house roof's
material unless the house binds its `canopy` part — so what is left to it is its shape. Its roof is a gable
unless it names another, and a shed is complained of on a porch saved here as on one bound to a house (`HS14`).

Every part's picture stands it on a plain sample building, so what differs between two cards is the part and
never the house around it.

**A seeded part is named for what it is laid in.** The roofs, storeys and porches the seed cuts out of its houses
are named by `PartNames`: a roof by its body's blocks and its form, `spruce-planks-gable-roof`; a storey by its
wall's blocks, `cobblestone-andesite-spruce-log-storey`; a porch by its rail and edge, `jungle-fence-front-porch`.
Where two would read alike, each takes the fewest words for what tells it apart — its pitch, its verge, its
windows, how high it stands — so `dark-oak-planks-gable-roof-pitch-2-oak-log-verge` sits beside
`dark-oak-planks-gable-roof-pitch-1-oak-log-verge`.

### A biome is the colour a column carries

A `biome_pattern` row carries a name, a kind and `params` — the serialized `BiomeField` the export itself
reads. It is shaped like a style and stored beside one because it is the same kind of thing: one recipe, named
once and reused. What it states is not a block but the byte a client reads to tint grass, leaves and water, so
a board wearing one changes colour without a single extra block being placed.

The three kinds are the three a field takes. **`solid`** is one biome over the whole area — the plainest thing
to say, and what the seeded presets are: one per biome, so a board that is simply desert is a
pick rather than a document to write. **`cell`** is jittered regions each taking one biome from a palette,
which is the shape a biome map actually has, and states a `seed`, a `cellSize` in blocks and a `jitter` from 0
(a grid) to 100 (a fully wandering boundary). **`noise`** is a fractal field cut into bands, one biome per
band, so regions wander into one another rather than meeting on a cell wall; it states a `seed`, a `scale` in
blocks and `octaves`.

```json POST /api/biome-patterns/preview
{ "kind": "cell", "seed": 91, "cellSize": 45, "jitter": 85, "palette": [1, 4, 5] }
```

**The card is a patch of grass seen from above, under the field.** Grass because it is the block a biome moves
most and the one a board is mostly made of, so the picture shows the difference an author is actually choosing
between — a `solid` row reads as a flat green and a `cell` row draws the regions it will lay down. It is
measured in blocks at the size an area pattern's style card uses, since a biome field is read in blocks
exactly as one is, and it is drawn through the export's own palette and biome tints, so a card cannot promise
a colour the game will not show.

**A map takes a copy, never a key.** Picking a pattern in the sketch's Theme phase copies the field onto the
board (`biome`) and records the row it came from (`biomeSource`), the same doctrine a theme and a room shell
follow: editing a library pattern must never silently retint a shipped map. Nothing binds a row, so forgetting
one asks no question and changes no board.

### A tree and a boulder are recipes a click puts down

A **placement is a position; what stands there is a recipe.** A path and a fluid channel are *traced* on the
canvas, so pre-authoring one is authoring a shape without its place and their knobs stay in the Decoration
phase. A tree and a boulder are a *click* — there is no geometry to draw — so what is placed is a point plus a
name, and the name is a row here (author).

A `tree_style` is one of **two trees**, which its form picks. A `template` tree names a **species**, whose row
carries the wood, the canopy profile and the proportions, and scales it by height. A `copied` tree is one an
author built in a world and the cutter took out of it, and it carries its own **body**: every block as
`[x, y, z, id, data]` from its foot, the lowest log, which stands at the origin and rests on the ground. Its
height is read off the body rather than stated, and it has no knob — it is retuned by cutting it again. Beside
the body it carries its **cut**, `{world, x, y, z, at}`: the world directory it was cut from, the foot's world
coordinates there and the time of the cut (UTC), which a template never carries. A copied tree states **no
species**: it is made of the blocks it was cut with, so its row stores none, and a
template saved without one is refused `RQ1` at `species`. Each form reads only its own fields, and the editor
keeps every field while the form is switched: a body survives a look at what the same recipe would be as a
template, and the species chosen for it is still chosen on the way back; the save keeps only what the form
reads. A `boulder_style` is six statements — form, size, width and height against the form's own,
whether moss specks a tenth of its sky-lit faces, and the material it is cut from, which is a full terrain material and
so may be any of the fourteen kinds.

**A copied tree is cut out of a world, not typed in.** `dotnet run tools/seed-trees.cs <worldDir>`
reads a world where every tree stands clear of every other, takes each connected body of logs, leaves and
carpentry — wooden slabs and stairs, fences, vines — that rests on something, and writes it into the seed
folder's `trees.json`, which the seed files into the library. A body
hanging in the air is a fragment of a tree that broke and is reported rather than filed.

**A copied tree is named for what it is.** The trees sort into rows by the z they stand at, placed along x,
and what each row is — a willow, a large pine, a tiny oak — is the author's statement, in `kinds.json` beside
the world's `region/`: `{"rows": {"17": "willow"}, "trees": {"7-4": "sequoia"}}`, the second for a tree its
row does not describe. A tree is filed as `<kind>-<n>`, counted through the world in row order and along x,
so two rows of one kind share one count — `oak-1` to `oak-10` over three rows. A world with a filed row the
file names no kind for is refused, since nothing in the blocks says what a tree is: the showcase's willows are
dark-oak log under oak leaves. A library row is matched by its **cut** — the world it came from and the foot it stood on — so a re-cut updates
the same rows at the next start and a relabelled row renames them. A wool tree opens a row of
its own whether or not `--wool` files it, so one flag does not move every row behind it. The 94 trees of `pgm-studio-mapgen/corpus/tree-showcase` are the corpus it was
written for, and
cutting them is the only way a `copied` row comes to exist: the seed files the folder's cut beside the seven
template species and the four erratics, and reads no world itself.

**A cut can name who built the tree.** `--builder=<name>` records a Minecraft name on every cut the run files,
answered as `cut.builder`; a pull carries it into the map's recipe as `builder`, beside the cut itself as
`cut`, and a map the tree stands on
credits them as the original builder of the copied trees (`docs/world-export/sketch-world-export.md` §4a). Every tree of
the showcase was built by rockymine, so a showcase row names them and a cut from another world names nobody
until it is filed with the flag. The editor shows the name under the cut.

```
dotnet run tools/seed-trees.cs ../pgm-studio-mapgen/corpus/tree-showcase --builder=rockymine
```

**The cut is a file, and a re-cut of an unchanged world writes the same bytes.** Every tree the run cuts is
written with its name, the foot it stands on in the world, its builder and its body — one row to a line, so a re-cut diffs by
the block — to
`src/PgmStudio.Build/Library/trees.json`, or to `--json=<file>`. That file is the one copy of the cut: a
board asks the studio it is driven against for a tree by its name — `GET /tree-styles` lists them and
`GET /tree-styles/{id}/json` answers the recipe — and since a seeded tree row is the folder's and refuses an edit
(`LB6`), what a board reads there is the cut.

**A `copied` save without a cut is refused.** The cutter is what writes a cut and nothing else does, so a
row claiming the form states one or is turned away with `DR-COPY` at **400** — a block list typed into a
request, a dead-bush cluster, a log pile or a crate is not a tree cut from a world, and the library files no
such thing as one. There is no form word for a hand-built body: a prop that is not a tree cut from a world is
not filed here at all. A re-save carries the `cut` the recipe's `GET` answered, which is what the editor sends.
A row filed before the cut was recorded loads, browses and places as it did and answers no `cut`, so it cannot
be saved again as `copied` until the cutter files it again — the next start files every tree of the seed folder again with the cut recorded.

**The card is the whole picture, and that is the point.** Seven woods differ in colour and seven species differ in
*shape* — a notched cone is a spruce, a flat umbrella on a leaning trunk is an acacia, a dome hung with curtains
is a willow — and neither reads off a
number; a copied tree has no number at all. So both kinds browse as one card each, drawn through the pass that
builds them, and the editor's own stage draws the draft larger for the same reason: a recipe is tuned by
watching one knob move the picture.

**A pull copies the row into a map's own registry.** A copied tree is answered as a recipe labelled `tree` with its foot, its
trunk and its crown as parts, and its placement has the kind `recipe` (`docs/tools/sketch.md`). `GET /tree-styles/{id}/json` answers the recipe as a
decoration document states it, and picking a card in the Decoration phase files it under the row's name in the
sketch's `dressing.styles` and names that key on the placement. The registry is the **document's**: the export
reads a stored layout and has no database to resolve a row against, and a shipped map must build the same way
next year as today — so retuning the library row changes the next pull, not a map already written. Retuning
the *registry entry* changes every placement in that map wearing it, which is what naming a recipe is for.
Nothing asks before a recipe is deleted, because nothing binds it.

### A loadout is what a stamped chest holds

**A `chest_loadout` row is a list of stacks, named for the chest role it fills.** A stack states its item,
count, damage, enchantments and optionally its slot, as a decoration chest states its own; a save holding more
stacks than a chest's 27 slots, a slot taken twice or an item no stack can be is refused with the decoration
parse rule naming the stack. The seed holds one row per role: `defense` for the chest under a goal and beside
an approach wall, `wool lower` and `wool upper` for the two chests of a wool room's stack.

**A map holds its own copy, and a role it states nothing for takes the seed's.** The layout's `loadouts` maps a
role to its stacks, a refinement states it there or names a row with `{"library": …}`, and the build reads the
copy (`ChestLoadouts`). A layout stating no `loadouts` builds the chests the seed folder states, so a seed edit
reaches every map that never chose its own.

### A room is a building made of parts and styles

A `room_style` carries the extents and knobs of a whole shell — floor depth, wall height, roof form, pitch,
overhang, border and inlay, the doorway's fill, width, height and head, beams, windows and gable windows, an
optional porch — plus three ways of composing: per-part **band stacks**, optional bound **roof and porch style ids**,
and a **storey stack**, `storeys`, whose position in the list is the position in the building, ground first, so there is no
ordinal on the wire. Reordering the list reorders the house.

**Every field the row stores has a control, and each sits at the part it belongs to.** Beams are the wall's
timber frame, so they are a wall knob; the slab a roof steps in and the openings cut into the gable are roof
knobs; the door's width and the lintel over it are the doorway's. The one shape written once is the window:
a wall's opening, a storey style's and a gable's are the same seven knobs, so they are one `WindowFields`
component rather than a copy per surface — which is also where an opening's **host block**, the band it is set
into, became reachable. What a control offers first is a state that passes: a beam starts as a log (`HS1`), a
head as stairs over a slab of the same material (`HS4`), a gable's opening as the wall's own.

**An editor loads a row through `RoomStyleDetail.AsSaveRequest()` and never through a field list of its own.**
A house is loaded into a draft and the draft is PUT back, so what the load leaves out the save writes away —
and a field with no control is exactly the one a hand-written list forgets. The mapping lives in one place so
a field added later is added to it rather than around it.

A band names its part, its ordinal (0 being the band nearest that part's own base), what it is laid in — a
`block`, or a pattern's `styleId` — and how many courses it runs. `post`, `head`, `verge` and `canopy` take one material rather than a stack — a post
is a post all the way up, a head course is one course round the walls, and a canopy is one block rim and all — so only their first band is read. A part
with no bands keeps the built-in finish, exactly as an unbound theme part does, which is what makes a room
style that only changes its roof worth storing.

**A style states its own paint** in `paint`, a list of the map's paint rules with `of` left out. A `blocks` mask
with `parts` names the house's own parts, and a `height` mask counts courses up from the floor, which is 0.
`{"id":"moss","material":{"kind":"solid","id":48},"masks":[{"kind":"blocks","parts":["wall"]},{"kind":"height","from":1,"to":2}]}`
mosses the lowest two courses of the wall on every house built from the style. A map's rule on the house lies over it.

**No house carries a footing** (author). A style's `foundation` is what it stands on: a `plate` claiming downward
from the course players walk on, that plate's `surface` zoning, and a `footing` ringing it one block proud. The
footing is complained of on every style saved (`HS7`), so a house's walls meet the ground flush; it is a state
rather than a block that happens to be air, and absent is the one the author asks for. The `sill` part is what binds
one, and the editor offers its slot only to a row that still carries it, so the binding can be taken off.

**Windows and rails are picked as a block, not as a style**, and the reason is worth keeping: their metadata is
*geometry* — which way a stair climbs, which half a slab fills — while a material resolves its own data from
where the cell sits, which would turn every stair in a wall the same way. A window's `hostBlock` names the
block it may be cut into, so a seat chosen by spacing on a banded wall does not land half in one band.

**Six fields name a block for that geometry rather than for what it is made of, and `GET
/room-styles/block-kinds` is the catalogue of them.** It answers, per field, the kind of block it takes
(`stair`, `slab`, `log`), the other statement that puts it in play — a door head's `fill`, a window's `form` —
and the sentence saying what the geometry does with it; then, per kind, every id that carries it with the
material it is cut from. Both halves are the table `HS1` refuses from, so a block it offers is one the gate
accepts, the `means` a field carries is the sentence the refusal names it with, and the `material` shown is
the one `HS4` pairs a head's stair and its slab fill by. The kinds are membership by id alone: `stair` is the
thirteen stair ids, `slab` the three **single** slabs (a double slab is a full cube wearing the name), `log`
the two id pairs the six woods split across.

A room style previews in four views — the building standing up, and a plan, a section and a cutaway of it —
and the editor shows them as the building over a row of the three cuts, because what a building looks like and
how it is made are two questions. Any one can be asked for alone, which is the only way to read a cut at the
size the stage can give it; the chips over the picture say which. A library card carries one picture alone — the textured view of the building where the studio has sprites, the
section where it has not — since a grid of rows can afford one picture each and not a world each.

All four are drawn on the shell the `footprint` word names, asked in the dock at the foot of the stage rather
than among the views: which view and at what proportion are two questions, and a row of nine capsules in one
corner reads as one long list of neither. Neither is part of the building a map stamps. The view is the
editor's alone; the footprint a house editor's dock chooses is the row's `footprint`, saved with it, and the
house's card is drawn on that shell — so a long hall is browsed as the long hall its author judged it at
rather than squeezed onto the 8×8 default. A roof, storey or porch editor's dock saves nothing, and their
cards stand on the default shell.

### A seeded house, written out

`brick-roofed-sandstone-house` is one of the presets the seed puts in: end stone and sandstone under a brick
roof, between pillars of smooth sandstone. Two courses of end stone run under five of sandstone, and at each
corner a smooth sandstone pillar stands the wall's height, the same stone dressed. The roof and its verge are
one material, which is what a roof laid in a single thing looks like, and the gable face comes back down to the
end stone the base is in so the two ends of the building answer each other. Its doorway wears a door head:
birch stairs in the two corners of the opening's top course, so the doorway loses its square top.

This is what `GET /api/room-styles/{id}/json` answers for it, unwrapped from its `styleJson` string — the form
the stamper takes, a sketch's Theme phase stores, and a placed building carries:

```json POST /api/room-styles/preview-snapshot
{
  "foundation": {
    "plate": { "extent": 1, "stack": { "ending": "hold", "bands": [
        { "material": { "kind": "solid", "id": 24, "data": 0 }, "thickness": 1 } ] } },
    "surface": { "field": null, "border": null, "borderWidth": 1,
                 "inlay": null, "inlayInset": 2, "isPlain": true },
    "footing": null },
  "roof": {
    "form": "gable", "pitch": 1, "overhang": 1,
    "slab": -1, "slabData": 0,
    "ridgeCap": false, "hole": false,
    "body":   { "kind": "solid", "id": 45,  "data": 0 },
    "verge":  { "kind": "solid", "id": 45,  "data": 0 },
    "gable":  { "kind": "solid", "id": 121, "data": 0 },
    "gableWindows": { "form": "none", "block": 102, "data": 0,
                      "hostBlock": -1, "hostData": 0,
                      "sill": 2, "width": 2, "height": 2, "spacing": 3 } },
  "wall": { "extent": 7, "stack": { "ending": "hold", "bands": [
      { "material": { "kind": "solid", "id": 121, "data": 0 }, "thickness": 2 },
      { "material": { "kind": "solid", "id": 24,  "data": 0 }, "thickness": 5 } ] } },
  "post": { "kind": "solid", "id": 24, "data": 2 },
  "windows": { "form": "stairLattice", "block": 135, "data": 0,
               "hostBlock": -1, "hostData": 0,
               "sill": 4, "width": 2, "height": 2, "spacing": 3 },
  "doorway": {
    "door": "air", "width": null, "height": 3,
    "head": { "form": "arched", "block": 135,
              "fill": "upperSlab", "fillBlock": 126, "fillData": 2 } },
  "storeys": [], "porch": null, "front": null,
  "beams": { "block": -1, "data": 0, "reach": 1, "any": false }
}
```

Read it against the levels above and the whole model is visible in one object. **A part the building has more
than one statement about is an object of its own**: `foundation` is what the building stands on — its plate,
the footing round it and how the plate's top course is zoned; `roof` is everything above the eave, its three
materials and the seven numbers that shape them; and `doorway` is the way in, its size, what fills it — open,
cobweb, glass, panes, or an oak, spruce or dark oak door, the choices `GET /api/room-styles/doors` serves — and
the beam over it. A `width` of `null` is the default — two on a house, the wall's own on a room — and a
width of 1 is a single door, a wooden leaf in the opening whatever fills a wider one. None of the three appears as a field beside the rest. Which wall the doorway is cut through is
**not** one of them: that is `front`, the wall the whole building fronts on and the one a shed roof falls
toward, which is why it is the style's own. `wall` and the foundation's `plate` are **band stacks** — a
material and how many courses it runs, counted from the part's own base, with an `ending` saying what happens
past the last band — while `post`, `head` and the roof's `body`, `verge` and `gable` are **single materials**, which
is why the two end-stone-and-sandstone courses are a list and the brick roof is not. `footing: null` is the
absence of a part, not an empty one — the course a building would otherwise stand proud of the ground on, which
no style is saved with. `storeys` is empty because the shell is one room rather than a stack, and `porch` is
null for the same reason.

## The editor page

Every kind opens an entry in the same three-column layout. The **outline** sits on the left, the document's
name above it. The **fields** of whichever piece the outline has picked sit beside it — the widest column,
since it is the one being authored — with the save, copy and delete bar against its foot, out of the scroll,
so a document long enough to scroll is exactly the one whose save should not have to be hunted for. The
**preview** is a fixed-width companion on the right (`.lib-preview`, `420px`), resizable by the same handle
every other panel in the studio carries. There is no inspector on the route: the fields column sits directly
off the outline instead of across a canvas from it. Below 960px the three stack, each at the window's width: the
preview first, with its view chips above the picture and the sample sizes under it, then the outline, then the
fields. The preview is a build from the draft, so for a caller the studio will not build for (a signed-out
visitor) the editor draws no preview at all.

**An entry that has not arrived says it is being read, and a refusal is the header's.** The two states look
alike from the fields column — there is nothing to draw either way — and they are not alike at all, so the
column says only the one the header cannot: that the document is still coming. A row that genuinely will not
read sets the header's note and the fields column then says nothing, rather than repeating it. Worth stating
because the client boots cold: the first entry opened after a page load waits on the whole WASM app, which is
seconds, and a failure worded into that gap accuses the library of losing a document it is in the middle of
handing over.

**The outline is the document, not a menu.** Each row carries what its piece states without being opened — a
part names its block or pattern or keeps the *Default* look, a stack says how many courses it runs, a theme
part names its block or pattern, says *Stone* while unbound, or says it is *Off*. Every slot is filled through one control, `SlotSelect`:
one list offering the unset value (*Default look* unless the slot names its own), *Single block* or a saved pattern by kind, with the block picker under it once a
block is chosen and, for a log, whether it is laid along the run. A material's outline is its own nest: a voronoi's bands, a
stack's layers and a field's stops are each a row, indented by how deep they sit, so a five-entry pattern is
five rows rather than five boxes inside one another.

**`LibraryEditor` takes one parameter that decides how the outline and the fields meet, `Nests`.** A
**nesting** document — a style's recursive material tree, a house's parts, a house part — draws the node the
outline has picked, under a header naming it: its kind, its scalars, its own entries as the rows the outline
is already carrying. A **flat** document draws every section at once in a responsive grid instead, and the
outline becomes a way to reach a section rather than a way to choose which one exists. A theme is the one flat
kind: its whole document is fourteen controls across four parts plus the geometry that places them, and
hiding eleven of those behind a click would buy nothing a document that already fits a screen needs. Picking a
theme's outline row scrolls the fields column to that part's section and marks it with a ring, so a scroll
that lands mid-column still says which row was asked for; each part carries the swatch of what it alone
paints, from the same preview call the composed picture answers.

**What the outline shows, the preview answers.** A style draws its plan and its section side by side; a house and a part draw the sample building four ways, and add a dock beneath the picture for the shell
size — 6×6, 8×8, 10×15 or 16×16 — the sample stands on.

**Three of those four are pictures and the fourth is the building.** The plan, the section and the cutaway are
SVG the server drew. What the building *looks like* is not drawn on the server at all: the preview answers the
stamped world's own per-column runs and the browser meshes them into the same WebGL scene a plan and a sketch
are turned in, so a house is drawn by the one renderer the studio has rather than by a second one free to
disagree with it — and it **turns**, a quarter at a press, which is the whole reason a building is worth
drawing in 3-D rather than in projection. It zooms the same way the sketch's preview does: the wheel at the
pointer, a drag to pan, a double-click for the whole building. The turn sits over the picture and appears on hover, because the
canvas fills its box and a control in the flow would push the box the scene measures. Where WebGL cannot run
the box says so and the three cuts still read. A theme's preview is the single composed picture, the
plateau its parts and edges finish. The chips above the picture and the dock beneath it answer different
questions — which view, and what the view is taken over — so they sit in different chrome rather than one row
of capsules answering neither clearly.

The draft **is the save request** — for a style, the material's own JSON node; for the rest, the request value
itself — so the preview re-renders from the same value the save would post, and a picture cannot promise
something the save would not build. Saving a style says which way it reaches: adding one is "Added to the
library", editing one is "Saved. Every theme binding it now paints this." A save that creates a row lands on
that row's own route, so the URL always names what is open.

## Driving it without the UI

Composing a theme is three calls and a hand-off: `POST /styles` for each pattern the theme needs, `POST
/themes` filling each bucket with a block or one of them, with the geometry knobs, then `GET /themes/{id}/json` for the painter-ready
form — which is what goes into a sketch's own `themes` registry, keyed under a name, with `mapTheme` or a
shape's `theme` pointing at it. `POST /themes/import` collapses the first two when a theme JSON already exists.

A building is the same shape one level up: `POST /roof-styles`, `/storey-styles` and `/porch-styles` for the
parts, `POST /room-styles` binding them with the shell's own knobs and bands, then `GET
/room-styles/{id}/json` for the stamper's form — which a sketch's Theme phase stores as its `wool` or `spawn`
snapshot, or a placed building carries as its `style`.

Both `/json` endpoints answer a **string in a field** rather than the document — `{themeJson: "…"}` and
`{styleJson: "…"}` — so what a sketch stores is the parse of that string, not the response.

**A map's source names a row by what it is called.** `{"library": "dunes"}` — or `{"library": 12}` by id — stands wherever a refinement states a thing the library holds, and what it names is
decided by where it stands. An entry of `themes` is a theme, of `roomStyles` a room style, a house prop's own
`style` a room style too, of `dressing.styles` the prop style its `kind` says, the `biome` a biome, an entry of
`loadouts` a chest loadout, and anything else a material. The schema publishes a name
as `StatedName`, offered beside the type it stands for at a refinement's `themes`, `materials` and `biome`.

**The fields stated beside a name are laid over the copy**, an object member by member and anything else
whole, so a theme can be the library's with one part changed. A name stated inside those fields is resolved
in its turn and replaces what it stands in:

```json Refinement
{"themes": {"heath": {"library": "dunes", "rimEdges": "boundary", "wall": {"library": "sandstone"}}}}
```

**A room style is stated as the shell's own fields beside its name.** Under `roomStyles.<part>` and a house
prop's own `style`, the `{library, kind: "house", shell: {…}}` a `dressing.styles` recipe takes refuses the
source, `422` with `RQ1` naming the path: its `kind` and `shell` would be laid over the shell as two members
nothing reads, and the room would be built from the bare row.

**A name that names no row refuses the source**, `422` with `SR6` naming the nearest names the library holds.
A name is compared without case, as the library keeps it one row of its kind. A theme or a biome copied this way is recorded in the layout's
`themeSources` and `biomeSource` as one copied in the Sketch tool is, and the kept refinement carries each name's
`row` and `hash` (`docs/tools/flow.md`, *A map's source*).

### The seed

**What a fresh library holds is one folder, `src/PgmStudio.Build/Library`, read by one seeder.**
`patterns.json` is every pattern, the author's own ground patterns first, `shore` among them as the bank a
channel starts with; `themes/` holds a finish per file and
`houses/` a house per file, each in its own document's form — the painter's theme, the stamper's style;
`boulders.json` is the boulder recipes, `trees.json` the trees cut out of the showcase world and
`loadouts.json` the chest loadouts by role. `SeedFolder`
reads it, and nothing else states a seeded row. Every pattern a seeded house or theme lays is one of
`patterns.json`'s, every block it lays is written into the slot, and the folder's own test holds it to that:
no pattern is one block, no two hold the same material, none differs from another by its seed alone.

**Two seeds are computed rather than stated, and stay code for that reason.** A template tree per species at
its natural height is read off the species table, and a flat biome pattern per biome off the biome table, so
a board that is simply desert needs nothing authored and the select that picks one is never empty. The roofs,
storeys and porches the libraries list are the seeded houses' own, cut out of them and named by `PartNames`.

**A seeded row carries the key of the entry it holds, and is the folder's.** `seed_key` is a pattern's, a
house's, a theme's, a boulder's or a loadout's name in the folder, a roof's, storey's or porch's content hashed, a copied
tree's cut (`tree-showcase 8 1 -493`), a template's species (`template oak`) and a biome's id (`biome 2`); an
author's row carries none, and no two rows of a kind carry one. `LibrarySeed` runs as the API comes up and
rewrites every keyed row to what its entry states, keeping its id, which is what everything binding it depends
on. The studio refuses to edit or delete one (`LB6`), so a seeded row is changed by changing the folder.

**An entry no row carries takes the row already holding it.** A row with no key, or one whose entry has left the
folder, that holds the entry is keyed to it rather than a second row added beside it: a pattern holding the same
material, else carrying the entry's name; a part holding the same content; a house, a theme, a boulder, a
template or a biome under the entry's name; a tree cut at the same foot. Where a name the entry wants is an
author's row's, the seeded row counts on, `-2`. A library stored before the keys existed comes to carry them this
way on its first start, and a second start changes nothing.

**A row whose entry has left the folder is retired.** It is deleted where the studio would let an author delete it
— a theme, a house, a tree, a boulder or a biome always, a pattern or a part nothing binds — and handed to its
author, key cleared and content kept, where a theme, a house or a part still binds it. A map that copied the row
keeps its copy, and its state lists the name under `behind` as gone (`GET /map/{slug}/state`,
`docs/tools/flow.md`). The houses,
themes and recipes go before the parts and patterns they bind, so a row the folder no longer lays is unbound by
the time it is reached, and a start that deleted a row runs once more, so a name the deleted row held goes to the
entry that wanted it.

A seed that fails is logged rather than fatal — an empty library is a usable studio and refusing to serve over
one would be worse. `LibrarySeedTests` asserts that a fresh library is the folder: each pattern under its name,
each house and theme composing back to its file, each copied tree to its cut, every row keyed; and that a row
whose entry left is deleted or handed over.

**What the seed cannot do to a stored row is a migration's.** `M0055` gave
the house styles the names the author's review gave them, each with the parts filed under its name, and took out
the twenty-four the reviews rejected together with the parts nothing else binds; the refinement each map last
stated names a renamed style by its new name, and its change history keeps the name it was written with.
`M0056` makes a gable the database's default porch form, as it is the code's. `M0058` moved every single block
out of the pattern library into the slots that lay it, merged the patterns, roofs, storeys and porches holding the
same thing into one row each, and gave each seeded pattern the name the folder states it under; a map's current
refinement naming a block's row holds the block instead, and one naming a merged pattern names the row kept.
`M0059` gives a room style the wall its doorway faces, which a house style could state and the row had nowhere
to keep. `M0095` made a doorway width of 2 the default it always was: `door_width` turned nullable and its 2s
null, and every snapshot a map, a composed board or a recorded change keeps had its `doorway.width` of 2 written
as `null`. `M0096` gave every room style the `footprint` its card is drawn on, `8x8` for every stored row. `M0060` made every stored name a library name — a `+` spelled `plus`, any other character a name may not
hold a space — gave each later row sharing a name, compared without case, the first free count after it, put a
unique index over every table's names, and made each map's current refinement follow a renamed row. `M0061`
gave the nine tables `seed_key`, empty, which the next start fills. `M0114` added `chest_loadout`, which the
next start seeds. Nothing stored is rewritten for the
review's rules, which complain rather than refuse: a row keeps what it states, and a map keeps the houses it
was built with, so an old board keeps the houses of its day (author).

`dotnet run tools/seed-library.cs` runs the same seeder against a database of the caller's choosing, says what it
added, updated, deleted and handed over, and
finishes by composing each seeded room style back out of the library and reporting any field that came back
different — the only honest way to say whether a house survived being stored.

## Where the rest is

Each style kind's fields and defaults are served by `GET /api/terrain/patterns`. Every route, its body and the
codes it fails with are in the schema at `/api/openapi/v1.json` under the `Library` tag, and every refusal is
in `GET /api/rules`.

## Worked requests

Each request below is posted by a test and served as its route's example in the schema.

```json POST /api/terrain/material-preview
{ "kind": "solid", "id": 1, "data": 0 }
```

```json POST /api/terrain/material-preview
{ "kind": "banded", "stack": { "ending": "hold", "bands": [
  { "material": { "kind": "solid", "id": 2 }, "thickness": 1 },
  { "material": { "kind": "solid", "id": 3 }, "thickness": 2 } ] } }
```

```json POST /api/terrain/material-preview
{ "kind": "banded", "axis": "slope", "stack": { "ending": "hold", "bands": [
  { "material": { "kind": "solid", "id": 2 }, "thickness": 20 },
  { "material": { "kind": "solid", "id": 3, "data": 1 }, "thickness": 15 },
  { "material": { "kind": "solid", "id": 4 }, "thickness": 55 } ] } }
```

```json POST /api/terrain/material-preview
{ "kind": "banded", "axis": "height", "stack": { "ending": "cycle", "bands": [
  { "material": { "kind": "solid", "id": 24, "data": 0 }, "thickness": 3 },
  { "material": { "kind": "solid", "id": 24, "data": 2 }, "thickness": 6 } ] } }
```

```json POST /api/terrain/material-preview
{ "kind": "checker", "size": 2, "even": { "kind": "solid", "name": "Andesite" },
  "odd": { "kind": "solid", "id": 1, "data": 3, "name": "Diorite" } }
```

```json POST /api/terrain/material-preview
{ "kind": "teamTint", "blockId": 159, "neutral": { "kind": "solid", "id": 159, "data": 8 } }
```

```json POST /api/terrain/material-preview
{ "kind": "voronoi", "seed": 1, "cellSize": 10, "rise": 0, "bands": [
  { "material": { "kind": "solid", "id": 155 }, "depth": 1 },
  { "material": { "kind": "solid", "id": 3 },   "depth": 2 },
  { "material": { "kind": "solid", "id": 1 },   "depth": 1 } ] }
```

```json POST /api/terrain/material-preview
{ "kind": "cell", "seed": 1, "cellSize": 10, "jitter": 50, "warp": 4, "rise": 0,
  "palette": [ { "kind": "solid", "id": 1 }, { "kind": "solid", "id": 24 },
               { "kind": "solid", "id": 3, "data": 1 } ] }
```

```json POST /api/terrain/material-preview
{ "kind": "noise", "seed": 1, "scale": 16, "octaves": 3, "rise": 0,
  "stops": [ { "kind": "solid", "id": 1 }, { "kind": "solid", "id": 2 },
             { "kind": "solid", "id": 3 }, { "kind": "solid", "id": 24 } ] }
```

```json POST /api/terrain/material-preview
{ "kind": "wallRun", "runs": [
  { "material": { "kind": "solid", "id": 155 },           "length": 3 },
  { "material": { "kind": "solid", "id": 159, "data": 8 }, "length": 2 } ] }
```

```json POST /api/terrain/material-preview
{ "kind": "wallDiagonal", "slope": 1, "runs": [
  { "material": { "kind": "solid", "id": 155 },           "length": 2 },
  { "material": { "kind": "solid", "id": 159, "data": 8 }, "length": 2 } ] }
```

```json POST /api/terrain/material-preview
{ "kind": "wallFrame", "angle": 45, "thickness": 1,
  "edge": { "kind": "solid", "id": 159, "data": 15 },
  "fill": { "kind": "solid", "id": 155 } }
```

```json POST /api/terrain/material-preview
{ "kind": "checker", "size": 1,
  "even": { "kind": "solid", "id": 155 },
  "odd":  { "kind": "solid", "id": 159, "data": 15 } }
```

```json POST /api/terrain/material-preview
{ "kind": "logChecker", "size": 1, "id": 162, "data": 0 }
```

```json POST /api/terrain/material-preview
{ "kind": "laidLog", "id": 17, "data": 0 }
```

```json POST /api/styles
{"name": "example-field", "kind": "noise", "params": "{\"kind\":\"noise\",\"seed\":4022,\"scale\":3,\"octaves\":1,\"stops\":[{\"kind\":\"solid\",\"id\":1,\"data\":0},{\"kind\":\"solid\",\"id\":4,\"data\":0}]}"}
```

```json POST /api/themes/import
{"themeJson": "{\"rimEdges\":\"drop\"}"}
```

```json POST /api/terrain/material-preview
{"kind": "solid", "id": 1, "data": 0}
```

```json POST /api/room-styles/preview-snapshot
{"roof": {"form": "gable"}}
```

## Limits

The library knows nothing about maps, and that cuts both ways. There is no way to ask which maps use a row: a
map whose source names one says which it resolved to and whether it has moved on, but nothing asks the question
the other way round. And there is no way to push an edit into a map that already snapshotted it. The
snapshot is the guarantee that a library edit cannot rebuild a shipped map, so the missing "re-apply to these
maps" is the price of it rather than a gap. A style filled into another style is the same bargain one level
down: what was filled in is a copy, so editing the source afterwards does not reach it.

**The 3-D view needs WebGL, and there is no fallback drawing.** A browser that cannot give the page a WebGL
context gets a sentence in the box where the building would stand; the plan, section and cutaway are drawn on
the server and are unaffected. A second, server-drawn isometric would be exactly the copy free to disagree
with the app that the live one exists to retire.

A theme and a house's own proportions are still saved as stated — a style, a theme, and every knob that is
not one of the faults above; the previews are the only feedback on those, and they show what would be built
rather than judging it. A room, a roof, a storey and a porch style are checked for the faults the rules name
(Refusals, above) — the kind of block a form needs, a door's clearance, a roof's materials and form, how the
frame, the floors and the walls are put together, and a room style's name — not for whether the composition as
a whole reads well.

**The six shipped themes are a spread rather than a survey.** They are one green, one desert, one ashen, one
snow, one clay and one overgrown stone, written to show what a rim, a wall, a surface and a fill each do to a
plateau — not to cover what a board can be finished in. A sketch's themes still live in the sketch until
someone saves one out to the library, and the library never reaches back into a map that took a copy: bringing
a board's copy up to date is copying the library's in again over the same name.

**A storey's bays are said in a style's JSON and nowhere in the library.** The house and storey rows store their
knobs as columns, and none of them holds a `bays`, so a library house
cannot carry one, neither editor offers a control, and a house that wants them is a prop's or a map's own
style. Closing it is a proposed entry: a `bays` period and post on the storey row, a migration adding the two
columns, and the period and post controls in the storey editor beside its head.

Windows and rails are chosen as blocks rather than as styles, which means the patterns a style can hold are not
available to them. That is deliberate — their metadata is geometry, not material — but it does mean a window
frame cannot be a voronoi.

All fourteen kinds are reachable in the UI, and the editor takes their shapes from the schema `GET
/api/terrain/patterns` publishes rather than from a list of its own, so a kind added to the painter is
authorable without the client being taught it.
