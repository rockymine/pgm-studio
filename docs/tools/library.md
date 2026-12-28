# The Library tool

## What it is

The library is where a material is authored once and reused. It is the only tool in the studio that knows
nothing about maps: no slug, no progress, no map row anywhere in it. What it holds is recipes, and the tools that
build worlds reach into it to pick one.

Seven kinds, in three families. **Styles** (*Patterns* on screen) — a style is one pattern, a material mixing blocks —
and **Themes**, a terrain finish made of styles, are the ground's. **Houses** are the forms of a building, its parts and
their sizes, and **House paints** the rules that give those parts their blocks. **Trees** and **Boulders** are recipes a
click puts down, which a placement names. **Biomes** are the byte each column carries, which tints the ground without
adding a block. A style is browsed by what it looks like, a theme by what it composes
to, a recipe by what it builds, and a biome by the ground it colours.

Three routes, and the rail carries the kinds and nothing else. `/library` is the chooser, reached by the studio bar's
*Library* and the crumb — one card per kind, grouped as *Ground*, *Buildings* and *Nature*, each over the pictures of
the newest three entries it holds and its count, which `GET /api/library` answers in one request without any kind's
rows. `/library/{kind}` browses that kind: a strip carrying a name search, whatever else the kind filters by, and
**New**, over a grid of cards. `/library/{kind}/{id}`, or `/library/{kind}/new`, opens one entry on a page of its own.

Two tools consume the library. The Sketch tool's Theme phase pulls a theme in and pushes one back out, picks the form and
the paint of the house every wool cage and spawn cube is stamped as, and picks the biome the map's columns carry. The
Decoration phase picks a form and a paint, a tree recipe or a boulder recipe on each placement, pulling the row it picked
into the map's own registry. Nothing else reads it.

## What it writes

One table per kind: `style`; `theme` with `theme_bucket`; `house_style`, the form of a house as one document;
`house_paint`, a list of paint rules as one document; `tree_style`, `boulder_style` and `biome_pattern`; and
`chest_loadout`, the stacks a stamped chest holds.

**Two directions, and the difference between them is the whole design.** *Inside* the library a theme names the pattern
that fills each of its parts **by id**. So editing a style reaches every theme binding it — the editor says so when it
saves — and deleting one is refused rather than allowed to break them. A house form and a house paint name nothing: any
paint goes on any form.

*Out of* the library, everything is **copied**. A theme applied to a sketch is stored as the painter's own JSON
in that sketch's registry; the room houses bound in the Theme phase are snapshots; a placed building carries its
form and its paint rather than a library id. So a library edit can never rebuild a map that already shipped, and there is no
mechanism by which it could — which is the guarantee, not an omission.

**A map's source may name a row rather than copy it, and what lands is still a copy.** A refinement states
`{"library": "dunes"}` wherever it states a material, a theme, a house form, a house paint, a prop style, a biome or a chest
loadout, and the
studio copies the row in when the source is applied, so a library edit still never rebuilds a stored board. The
refinement the map keeps records the row each name resolved to and a hash of what was copied, and
`GET /map/{slug}/state` names the ones whose row has moved on since; the next apply takes the row as it is then.
*Driving it without the UI* has the shape.

**A slot holds one block or one pattern.** Every theme part is filled either by a block written in place — `block_id`, `block_data`, and `block_laid` for a log lying along
its run — or by a `style` row bound by id, never both. A single block is not a pattern: a block is named by its
id and variant, which the block catalogue (`GET /terrain/blocks`) already answers, so it takes no row and no name.
What the library lists as patterns is therefore only what mixes blocks, or tints one by team.

**A document states a block by its numbers, by its name, or by both.** `GET /api/blocks` lists every Java 1.8 block
with its id, data, game name, the Bukkit name `map.xml` uses, its groupings and what its data value means. A name
stands in `name` beside a material's `id`, and in the same way beside any other field holding a block. It is the game name, read without regard to case, and the studio stores the numbers. A name no block has, or one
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

**The library holds each pattern once.** Two rows holding the same material are one pattern, so a save of a material the
library already holds is refused, naming the row that holds it (`LB3`), and a theme import binds that row rather than
adding a copy.

## The kinds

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

**The houses maps are built with are in the seed folder.** Sixty-one forms are kept under `Build/Library/houses` and
sixty-one paints under `Build/Library/house-paints`, a form and a paint of each name (*The seed*, under *Driving it
without the UI*). A map names one as `{"library": "brick-roofed-stone-and-dark-oak-house"}` wherever it states a house's
`style`, and one as the same words wherever it states a `paint`. `LibrarySeedTests` asserts that each row holds what its
file states.

**A house form is named for what it is** (`HS19`): describing words — its materials, its roof, how it is put together —
then the kind of building, `brick-roofed-stone-cottage`, `oak-stilt-house`, `hay-gambrel-barn`. Every word comes from one
of two closed lists in `HouseNames`, which `GET /api/house-styles/name-words` answers, and neither holds a map's name, a
role a room plays on a map, an occupation or a place. A paint takes any library name.

**A card is its own picture, named before it is drawn.** A library is browsed by what its entries look like, so
every row a list answers carries its card, as an `<img loading="lazy">` of `GET /api/cards/{name}` rather than as
the picture. The name is the picture's in the one store the render routes keep theirs in
(`docs/world-scan/read-backs.md`): the SHA-256 of the drawer, the build of the studio, the sprites and the row's own
stored document — a style's `params`, a theme, a house's form or paint, a tree's or boulder's prop, a biome field.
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
a cell grid: the stamped building, or the prop grown on the sample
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

Example: [`noise-style`](../examples/material/noise-style.json).

### A theme is a terrain finish made of styles

A `theme` binds a style to each of the four parts and carries the geometry that is not a material.

**What a part is.** The painter reads a column of stone top-down and hands each block to exactly one part,
and the four are read in that order:

- **`rim`** — the cap on the top course of every **edge** column: what the ground reads as from across the
  void. It claims a stated `depth` of top courses.
- **`surface`** — the stack finishing the top of **interior** columns, claimed downward, also to a stated
  `depth`. Grass over two dirt is a surface three deep.
- **`wall`** — the exposed **riser** under the rim, every block with air on one of its four sides. A team tint
  here is what makes a team's ground read as theirs. Its depth is not a knob: the riser it finds is its depth.
- **`fill`** — every block no other part claimed, the body of the terrain under the surface and behind the
  wall. It takes what is left, so it has no depth either.

**Ground something rests on has no rim and no surface.** Where another layer's stone stands on a column — a
tunnel wall on the ground it rises from — or a stamp is set down on it, that column's top course is not open
ground: the wall takes it where its face shows and the fill where it does not, so a cliff under a wall reads as
rock rather than as a buried stripe of turf. Its open neighbours keep their surface right up to it.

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
it, so no part ever recolours bedrock. Only ground that starts at the bottom of the world has it. **`rimEdges`** decides which edges the rim caps at all: `void` caps
only where the ground borders the void, so a staircase of stacked plateaus takes one rim around its outside
rather than a lip on every tread; `drop` and `boundary` cap wherever air stands beside the top, so neither
caps ground at the foot of higher ground or against a building. The void is a column that holds no block at all: a deck
over other ground has no `void` edge. **`wallOnTerrainFaces`** decides whether risers inside the
terrain are painted as wall or left to the fill.

That is the whole of a theme, and this is one written out — the form `GET /themes/{id}/json` returns, the form
a sketch stores in its `themes` registry, and the form the export consumes:

Example: [`quartz-theme`](../examples/material/quartz-theme.json).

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

Example: [`cell-biome-pattern`](../examples/material/cell-biome-pattern.json).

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
how `rough` it is, and the material it is cut from, which is a full terrain material and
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

### A house is a form and a paint

**A form is the parts of a building and their sizes, and names no block.** Everything the stamper builds from it is oak:
planks, logs, stairs, slabs, fences and glass panes. A form with no paint is therefore a plain oak house, which is how
the form's own card shows it. A `house_style` row holds one such document, the same one a map states:

| Field | Is |
|---|---|
| `foundation` | how deep the plate goes, and whether a footing rings it |
| `storeys` | the rooms from the ground up: `clear` height, `open` courses, `posts`, `bays`, `head` course, `windows`, and the `border` and `inlay` of the floor |
| `roof` | `form`, `pitch`, `overhang`, `ridgeCap`, `ridgeSlab`, `hole`, `gableWindows`, and whether it is `laid` in blocks, stairs or slabs |
| `porch` | `depth`, `inset`, `edge`, `roof` and `rail`, or null |
| `doorway` | the `door`, its `width` and `height`, and the `head` over it |
| `front` · `beams` | the wall the building fronts on, and how far beam ends stand out |

**A `clear` is never under three**, because a room has to be stood up in. A storey naming a `head` is built a course
taller. A doorway `width` of null is the default: two on a house, the wall's own on a room. A width of 1 is a single
door. `GET /api/house-styles/doors` answers what may fill a doorway.

**A paint is a list of the map's paint rules with `of` left out.** A `blocks` mask with `parts` names the house's parts,
and a `height` mask counts courses from the floor of the house, which is 0. A later rule lies over an earlier one, and a
part no rule reaches stays oak.
`{"id":"moss","material":{"kind":"solid","id":48},"masks":[{"kind":"blocks","parts":["wall"]},{"kind":"height","from":1,"to":2}]}`
mosses the lowest two courses of the wall. A map's own rule on the house lies over the paint.

**A painted block keeps its form.** A stair or a slab takes the same form of the material, and so do a fence and a door.
One the material has no form for stays as it was. Which way a stair climbs is therefore the form's, and what it is made
of the paint's.

**The parts are the ones the form builds.** They are `foundation`, `footing`, `floor`, `border`, `inlay`, `wall`, `head`,
`post`, `bay`, `beam`, `door`, `window`, `roof`, `verge`, `gable`, `gableWindow`, `canopy`, `canopyVerge`, `porchPost`,
`rail` and `wayUp`. `door` includes the head over it. A rule for a part
the house does not have paints nothing.

**No house carries a footing** (author). A form stating one is complained of when it is saved (`HS7`), so a house's walls
meet the ground flush.

**The form's editor and the paint's are two pages.** The form's page shows the house in oak, on the sample shell its dock
picks: 6×6, 8×8, 10×15 or 16×16, saved with the row as its `footprint`. The paint's page shows its rules on a form the
page picks, which is saved nowhere. A paint's card is drawn on the form of the same name, or on the sample where no form
has it. `POST /house-styles/preview` takes a `style`, a `paint` or both.

Example: [`seeded-house-style`](../examples/recipe/seeded-house-style.json), a gable-roofed sandstone house as a
map states it.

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
**nesting** document — a style's recursive material tree, a house's parts, a paint's rules — draws the node the
outline has picked, under a header naming it: its kind, its scalars, its own entries as the rows the outline
is already carrying. A **flat** document draws every section at once in a responsive grid instead, and the
outline becomes a way to reach a section rather than a way to choose which one exists. A theme is the one flat
kind: its whole document is fourteen controls across four parts plus the geometry that places them, and
hiding eleven of those behind a click would buy nothing a document that already fits a screen needs. Picking a
theme's outline row scrolls the fields column to that part's section and marks it with a ring, so a scroll
that lands mid-column still says which row was asked for; each part carries the swatch of what it alone
paints, from the same preview call the composed picture answers.

**What the outline shows, the preview answers.** A style draws its plan and its section side by side. A house, a
paint, a tree and a boulder draw the sample standing in 3-D, and a house adds a dock beneath the picture for the
shell size — 6×6, 8×8, 10×15 or 16×16 — the sample stands on.

**The browser draws it, not the server.** The preview answers the stamped world's own per-column runs and the
browser meshes them into the same WebGL scene a plan and a sketch are turned in, so a thing is drawn by the one
renderer the studio has and it **turns**, a quarter at a press. It zooms the same way the sketch's preview does:
the wheel at the pointer, a drag to pan, a double-click for the whole of it. The turn sits over the picture and
appears on hover, because the canvas fills its box and a control in the flow would push the box the scene
measures. Where WebGL cannot run the box says so. A theme's preview is the single composed picture, the plateau
its parts and edges finish.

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

A house is two calls: `POST /house-styles` for its form and `POST /house-paints` for its paint. `GET /house-styles/{id}`
and `GET /house-paints/{id}` answer the documents as a map states them: the `style` and the `paint` of a room or a
placed building. `GET /themes/{id}/json` answers a **string in a field**, `{themeJson: "…"}`, so what a sketch stores is
the parse of that string.

**A map's source names a row by what it is called.** `{"library": "dunes"}` — or `{"library": 12}` by id — stands wherever a refinement states a thing the library holds, and what it names is
decided by where it stands. An entry of `themes` is a theme, the `style` of a room and of a house prop is a house form and
their `paint` a house paint, an entry of `dressing.paints` a house paint, of `dressing.styles` the prop style its `kind` says, the `biome` a biome, an entry of
`loadouts` a chest loadout, and anything else a material. The schema publishes a name
as `StatedName`, offered beside the type it stands for at a refinement's `themes`, `materials` and `biome`.

**The fields stated beside a name are laid over the copy**, an object member by member and anything else
whole, so a theme can be the library's with one part changed. A name stated inside those fields is resolved
in its turn and replaces what it stands in:

Example: [`refinement-themes`](../examples/material/refinement-themes.json).

**A form's own fields stand beside its name.** Under `roomStyles.<part>.style` and a house prop's own `style`, the
`{library, kind: "house", shell: {…}}` that a `dressing.styles` recipe takes refuses the source, `422` with `RQ1` naming
the path. A paint is a list, so a name takes its whole place: a map that changes one rule copies the list.

**A name that names no row refuses the source**, `422` with `SR6` naming the nearest names the library holds.
A name is compared without case, as the library keeps it one row of its kind. A theme or a biome copied this way is recorded in the layout's
`themeSources` and `biomeSource` as one copied in the Sketch tool is, and the kept refinement carries each name's
`row` and `hash` (`docs/tools/flow.md`, *A map's source*).

### The seed

**What a fresh library holds is one folder, `src/PgmStudio.Build/Library`, read by one seeder.**
`patterns.json` is every pattern, the author's own ground patterns first, `shore` among them as the bank a
channel starts with; `themes/` holds a finish per file, `houses/` a house form per file and `house-paints/` a paint
per file, each as a map states it;
`boulders.json` is the boulder recipes, `trees.json` the trees cut out of the showcase world and
`loadouts.json` the chest loadouts by role. `SeedFolder`
reads it, and nothing else states a seeded row. Every pattern a seeded theme lays is one of
`patterns.json`'s, every block it lays is written into the slot, and the folder's own test holds it to that:
no pattern is one block, no two hold the same material, none differs from another by its seed alone.

**Two seeds are computed rather than stated, and stay code for that reason.** A template tree per species at
its natural height is read off the species table, and a flat biome pattern per biome off the biome table, so
a board that is simply desert needs nothing authored and the select that picks one is never empty.

**A seeded row carries the key of the entry it holds, and is the folder's.** `seed_key` is a pattern's, a
house form's, a house paint's, a theme's, a boulder's or a loadout's name in the folder, a copied tree's cut (`tree-showcase 8 1 -493`), a template's species (`template oak`) and a biome's id (`biome 2`); an
author's row carries none, and no two rows of a kind carry one. `LibrarySeed` runs as the API comes up and
rewrites every keyed row to what its entry states, keeping its id, which is what everything binding it depends
on. The studio refuses to edit or delete one (`LB6`), so a seeded row is changed by changing the folder.

**An entry no row carries takes the row already holding it.** A row with no key, or one whose entry has left the
folder, that holds the entry is keyed to it rather than a second row added beside it: a pattern holding the same
material, else carrying the entry's name; a house form, a house paint, a theme, a boulder, a
template or a biome under the entry's name; a tree cut at the same foot. Where a name the entry wants is an
author's row's, the seeded row counts on, `-2`. A library stored before the keys existed comes to carry them this
way on its first start, and a second start changes nothing.

**A row whose entry has left the folder is retired.** It is deleted where the studio would let an author delete it
— a theme, a house form or paint, a tree, a boulder or a biome always, a pattern nothing binds — and handed to its
author, key cleared and content kept, where a theme still binds it. A map that copied the row
keeps its copy, and its state lists the name under `behind` as gone (`GET /map/{slug}/state`,
`docs/tools/flow.md`). The themes go before the patterns they bind, so a row the folder no longer lays is unbound by
the time it is reached, and a start that deleted a row runs once more, so a name the deleted row held goes to the
entry that wanted it.

A seed that fails is logged rather than fatal — an empty library is a usable studio and refusing to serve over
one would be worse. `LibrarySeedTests` asserts that a fresh library is the folder: each pattern under its name,
each theme composing back to its file, each house form and paint as its file states it, each copied tree to its cut, every row keyed; and that a row
whose entry left is deleted or handed over.

**What the seed cannot do to a stored row is a migration's.** `M0156` split every stored house into a form and a paint of
one name, in the library and on the maps, and took the separate roofs, storeys and porches out. Nothing stored is
rewritten for a rule that complains: a row keeps what it states, and a map keeps the houses it was built with.

`dotnet run tools/seed-library.cs` runs the same seeder against a database of the caller's choosing, and says what it
added, updated, deleted and handed over.

## Where the rest is

Each style kind's fields and defaults are served by `GET /api/terrain/patterns`. Every route, its body and the
codes it fails with are in the schema at `/api/openapi/v1.json` under the `Library` tag, and every refusal is
in `GET /api/rules`.

## Limits

The library knows nothing about maps, and that cuts both ways. There is no way to ask which maps use a row: a
map whose source names one says which it resolved to and whether it has moved on, but nothing asks the question
the other way round. And there is no way to push an edit into a map that already snapshotted it. The
snapshot is the guarantee that a library edit cannot rebuild a shipped map, so the missing "re-apply to these
maps" is the price of it rather than a gap. A style filled into another style is the same bargain one level
down: what was filled in is a copy, so editing the source afterwards does not reach it.

**The 3-D view needs WebGL, and there is no fallback drawing.** A browser that cannot give the page a WebGL
context gets a sentence in the box where the building would stand; the library cards are drawn on the server
and are unaffected. A second, server-drawn isometric would be exactly the copy free to disagree
with the app that the live one exists to retire.

A theme and a house's own proportions are still saved as stated — a style, a theme, and every knob that is
not one of the faults above; the previews are the only feedback on those, and they show what would be built
rather than judging it. A house form is checked for the faults the rules name — a door's clearance, a roof's form, how
the frame, the floors and the walls are put together, and its name — and a paint for rules that cannot be read or that
name no part, not for whether the two together read well.

**The six shipped themes are a spread rather than a survey.** They are one green, one desert, one ashen, one
snow, one clay and one overgrown stone, written to show what a rim, a wall, a surface and a fill each do to a
plateau — not to cover what a board can be finished in. A sketch's themes still live in the sketch until
someone saves one out to the library, and the library never reaches back into a map that took a copy: bringing
a board's copy up to date is copying the library's in again over the same name.

All fourteen kinds are reachable in the UI, and the editor takes their shapes from the schema `GET
/api/terrain/patterns` publishes rather than from a list of its own, so a kind added to the painter is
authorable without the client being taught it.
