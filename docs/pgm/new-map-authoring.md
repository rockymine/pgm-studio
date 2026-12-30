# The declarative intent model

Why authoring a map runs **meaning → structure** rather than the other way, and the laws that follow from
it. This is the rationale record for `MapIntent`; it does not describe the tool that edits one — that is
`../tools/configure.md`, and the type itself (`Intent/Match/MapIntent.cs`) is the specification of what an
intent holds.

Read alongside `region-categorization.md` (the reverse mapping, structure → meaning — the generator here is
its mirror image) and `filter-region-wiring.md` (the wiring templates the generator emits).

---

## 1. The inversion

The app's original direction is **structure → meaning**: parse XML → `regions` / `filters` / `apply_rules` →
*derive* category, subtype, owner, build areas (`RegionCategorizer`). It has to be, because the corpus only
ever gave structure, and intent had to be recovered from it.

Authoring runs the other way. The author states intent and the system *generates* the graph, which then
serializes to PGM-loadable XML. The generator is the mirror of the categorizer, and the mapping was already
understood in both directions before it was built — categorization and the wiring templates are the proof.

**The corpus was the sample, not the target.** Over-fitting the generator to reproduce a specific map's exact
structure is the failure mode. It is driven by author intent plus round-trip validity, and it is allowed to
emit a *different*, simpler, canonical structure than a human wrote, as long as the map parses and plays.

That inversion is what the whole studio rests on. Before it, authoring meant editing the region graph by hand,
and the corpus is the argument against that. `annealing_iv` states "players may not build in a spawn, except
on the monuments that stand in one" as
`negative not-spawns → union spawns → complement → union of four spawn rectangles, minus twelve monument
blocks` — five levels, one of them subtracting a dozen leaves from a union. It is faithful to the data and
hostile to an author. Stating the spawn and the monuments and deriving that graph is what made a wizard
possible at all.

## 2. Why regeneration is free

`region-data-flow.md` §2 establishes the load-bearing constraint: **every save drops and recreates all
region / filter / apply-rule rows** (`MapWriter.SaveDocAsync` = `DeleteEntities` → `FromDict` →
`WriteEntities`), and editor-only state must therefore live outside the codec or the next save wipes it.

That constraint is what makes the declarative model cheap rather than expensive.

**Intent is a `map_artifact` blob** (`map_intent_json`), like the region-draft sidecar. It survives
`SaveDocAsync`, and the codec and categorizer never see it — it is not part of the PGM document. Its presence
is also what *makes* a map intent-authored, which is how the export gate knows to apply itself and how a
corpus map is left alone.

**Regions are a derived projection.** The generator turns intent into a document dict and persists it through
the normal codec path. The generated regions are fully canonical — they round-trip, they categorize, the tree
and canvas render them unchanged — they are simply output rather than the source of truth.

**Idempotent regeneration is the existing save path.** Because every save already wipes and rewrites every
row, "the author corrected the team count" is just: mutate intent → regenerate → save. No duplicate regions,
no orphaned filters, no diffing. Define once, correct anytime — obtained for free from behaviour that already
existed.

```
author edits ─▶ intent blob (source of truth)
                   │  generate
                   ▼
              PGM document dict ──SaveDocAsync──▶ region/filter/apply_rule rows (canonical, derived)
                   │                                   │  read + RegionCategorizer
                   └──────────── mirror check ─────────┘  (should recover the intent — §6)
```

## 3. Where orbit happens, and why it happens in more than one place

Every orbit in the studio computes the same transform through the same type (`PgmStudio.Geom.Fold`), but
it is asked three different questions, and conflating them is what makes the code look scattered.

**The composer fans.** A composed board *is* one orbit unit by definition, so `BoardCompiler` reads each
placement once and emits one per orbit image, taking the team from the orbit index. Every kind it lays fans there:
spawns, wools, build zones, redstone lines, walls. Nothing about it is ambiguous, because the board is laid in the
frame the orbit is defined in.

**Configure assigns by coverage.** An imported world is not authored half-first; the author drops a spawn on a
real island. Which team an orbit image belongs to is then a *spatial* question — the island it lands on — and
only the client has the islands. So the spawn, protection, wool-spawn and wool-room steps compute the orbit
through `OrbitAssignment` and **store the copies as real intent entries**, keyed by the anchor each image
covers rather than by orbit order. Storing rather than deriving is deliberate: the assignment is a judgement,
so it must be visible and hand-correctable.

**Generation fills what is still missing.** `SymmetryExpander` runs at the top of every build and projection and
completes an intent that carries only one unit — the property that makes "a symmetry plus one spawn" a whole
map. It maps orbit position to team *in list order*, which is the weaker rule, so it never overwrites: an
authored or already-assigned team is left alone. On a plan-built or fully-configured map it therefore does
nothing at all.

**A team left out is filled whole.** A team stating none of a kind has the image of every piece of the team that does:
every spawn, wool, monument, core, flag and score box. A team stating any piece of a kind keeps only its own. An
image wool takes its team's colour, and a further one the next dye no wool has.

**A wall, chest, iron cube or redstone line belongs to no team, so it is filled by place.** One stated on one side
stands on every side, unless a stated one is within a block of the image already. One placed in the Sketch tool is
stored with its images, so an image deleted there stays deleted.

**An image is named for its side.** A team or a side of the compass in the name turns with it: "East Barrow" gives
"West Barrow" under a half turn, "Red Monument" gives "Blue Monument".

**Two teams' monuments and cores may share a name.** An image keeps "Front Monument" as it stands, and is numbered only
where its own team already has that name. A flag naming no side has its team put in front, and a control point or flag
post is numbered.

**A fanned room records whether its image is a reflection.** Both fans — the plan's and the expander's — set
`reflected` on every spawn and wool they produce, from `Fold.Reflects(image)`: true on the far image
of a `mirror_*` board, false under a rotation and on the authored unit. A room's stamp takes each choice its
walls cannot centre from a hand, and a reflection swaps the hands, so the export reads the flag onto the room's
frame and lays the image out as the mirror of the original. Configure's
coverage assignment stores separately placed spawns rather than images of one, so those carry `false`.

**The canvases only draw.** The JS ghosts — the sketch mirror layer — and the
Configure copies drawn as `ghost` author regions are previews. They store nothing and decide nothing.

**A position and a cell do not turn the same way, and the leaf answers both.** A board whose extent is even
turns about a **cell boundary**, not about a block: the rot_180 image of the position `x` is `−x`, but the
image of the *cell* `x` — the unit square from `x` to `x+1` — is the cell `−1−x`. Anything with a footprint
therefore takes `Fold.ImageCell`/`Fold.Image` of a `ColumnRect`, which reflect the cell's middle and floor, while
`Fold.Point`/`Fold.Image` of a `Rectangle` stay for what is genuinely a position: a piece's offset from its own anchor, a
drawn outline, a facing. A caller holding one turn and no symmetry takes the same images from
`Turn.About`, `Turn.CellAbout` and `Turn.RectAbout`, and image 0 is the identity under every mode.
Reflecting a footprint as a position and flooring the result afterwards lands its
image one block short of where the terrain puts it — the ground mirrors and the stamp does not, nothing fails,
and the map is a block asymmetric in play. That is what a goal's anchor and a building's wing rectangle each
did until `B250`; both now convert to the cell first and turn the cell, and `ObjectiveFootprint.AnchorCell` is
the one conversion the compiler's fan and the world's stamper share so the two cannot round apart.

**A goal's anchor names the block that holds it.** 31 and 31.5 are both block 31, and −31.5 is block −32, its image.
A wool or a spawn stated without a region is different: its marker is a point, and its default room stands round the
block corner nearest to it (`RoomFrames.MarkerCorner`). The criterion `goal mirrored` complains where a monument, a core, a control
point or a flag has no copy at its image. Where the middle is a block edge, a control point
on it needs an even size and an anchor one block before that edge: size 8 on −1 covers −4..3.

**The expander turns each field by what it names.** A position turns as a point: a spawn's point, a wool's spawn
(the middle of its pad), a generator's drop point, a rectangle's edges. A block box turns cell by cell (`Fold.Image`): a goal's
resolved box, a score box, a flag's net and banner, a control point's pad. A goal's anchor turns by its
footprint, `Images.AnchorImage`, the plan compiler's own call, so an even-sided structure reverses
its lean. A coordinate naming a block — a monument, a flag post — turns as that block when
it is a whole number and as a point when it is the block's middle, which comes to the same block. On a board
mirrored across the grid line `x = 0`, a box over blocks −60..−56 lands on 55..59, the columns the terrain puts
there.

**A control point orbits by position, because it belongs to nobody.** Every other goal is fanned by
*team* — the image takes the next team in list order and the position follows — but a hill is neutral, so the
image is a position and the orbit's own order decides how many there are. One consequence makes the author's
rule authorable and is worth stating plainly: a point standing on the centre of symmetry is **its own image**
and stays one point, which falls out of comparing each image's pad against the pads already placed rather than
being a case bolted on. About a centre on a grid line no block is its own image, so the middle pad's image is
the same pad one block over, and an image overlapping a placed pad is that pad. State the middle and one side, and a two-team board comes back a middle and a matched
pair, a four-team board a middle and a ring of four (`control-points.md` §6). A point whose image another
authored point already occupies is likewise not added twice.

The rule that keeps this coherent is that **coverage is a property of the entity, not of the tier**. Every
goal orbits in all three, or the answer to "is this map fair?" changes depending on which tool the author
happened to use. That rule was broken once and cost a whole class of map: `Expand` rebuilt the intent by
naming its fields, so the four slices added after it was written — monuments, cores, island teams and the
plan's stamped structures — were deleted on any intent carrying a symmetry, silently. It now expands with
`intent with { … }`, so carrying is the default and only a transform is spelled out.

One consequence is worth stating because it surprises people: **a compiled intent carries no symmetry on
purpose.** The field is what switches the expander on, and the expander rebuilds an intent from a fixed
property set; setting it on an intent that is already fanned would delete the structure directives it exists
to deliver. So a map stored from a compiled plan confirms its symmetry in Configure.

## 4. Coordinate flooring — match how PGM parses each field

Do not normalize blindly. The wool slice floors the wool `<location>` to a block but passes the monument block
coordinates through **raw**, and the asymmetry is grounded in the PGM parser (`/media/sf_repos/PGM`):

| Field | PGM parse path | Floors? | So the generator… |
|---|---|---|---|
| `<wool location="x,y,z">` | `XMLUtils.parseVector` → raw `Vector`, kept for proximity distance | **no** (never block-snapped) | **floors it** — keep the wool's goal reference block-aligned |
| `<monument><block>x,y,z</block>` | `BlockRegion(Vector)` → `new Vector(getBlockX(), getBlockY(), getBlockZ())` | **yes** (PGM floors itself) | **leaves it raw** — re-flooring would be redundant |

**A `<block>` states its vector two ways, and a reader that knows one resolves the other to the origin.**
PGM's `RegionParser.parseBlock` reads the **`location` attribute first** — a back-compat spelling it still
takes — and falls back to the element's own text; `parsePoint` reads text alone. The corpus uses both freely:
`<block location="165,18,-1"/>` and `<block>165,18,-1</block>` are the same monument. `Xml.BlockVector` is
the one place that order lives, and both readers take it — the named region (`RegionParser.ParseBlock`) and
the inline `<monument><block>` (`MapParser.ResolveMonument`).

**A wool's `monument` is a region reference, and the region is not always a bare block.** The corpus points
it at a `union` of the blocks a team may score at, at a `mirror` of another team's, and at a `translate`;
`MapParser.BlockOf` walks all four to the position they name — the first block a composite holds, and the
reflected or offset one for a transform, through `Geom.HalfPlane.Image`, the one place that formula stands.
A mirrored `<block>` is placed by the image of its centre. A
reference that names no block at all resolves to **nothing**, which the caller reports as a reference the
document cannot answer; it must never become a monument at `0,0,0`, because the origin is a real block
somewhere and every check downstream then measures it.

**A region's bounds hold a block when they hold its centre.** PGM puts a cuboid's or rectangle's two corners in
order and holds a point when `min ≤ p ≤ max` on every axis (`RectangleRegion.contains`, `Vector.isInAABB`), and
tests a block at `BlockVectors.center`, so a block `b` is inside when `min ≤ b + 0.5 ≤ max`. At integer bounds that is blocks `min` through `max − 1`:
`<rectangle min="-10,-10" max="15,10"/>` covers x −10..14 and z −10..9. At fractional bounds the first block is
`⌈min − 0.5⌉` and the last `⌊max − 0.5⌋`, so a bound of 3.3 stops at block 2 and one of 3.5 holds block 3.

**`PgmStudio.Geom.RegionSpan` is the one place that rule is computed.** Every reader of a region's blocks takes
them from it: `RegionBoxes` reduces a parsed region through it, and a Configure step, a sketch check, the world
build and a report each ask it for the blocks of a `Rectangle`. A `Rectangle` carries a region's bounds as PGM reads them
and is written out unchanged, so at whole blocks its `MaxX` is one past its last block. `Rectangle.Contains` is the
same point test, both edges included.

The rule: **floor a coordinate iff PGM will not.** A `<block>` or `<point>` region is already block-snapped by
its region constructor; a bare proximity `Vector` is not. Verified by static read of `wool/WoolModule`,
`regions/RegionParser` and `regions/BlockRegion`; the generated XML exports valid.

The block holding a point is `Column.BlockHolding`, its column `Column.Holding` and one axis `Column.AxisHolding`,
each the block from its corner to one past it, as PGM's `getBlockX` reads it. `ColumnTests` fails on any source that
floors a point's coordinate by hand.

## 5. The buildable substrate is the terrain, not a region

PGM's void filter — `block = not(void)` applied to the *negative* of the build group — makes any column with a
block at the surface automatically editable. The islands' terrain therefore **is** the buildable area, and
**no region rows are generated for it** (PGM `regions/VoidFilter` + `BlockRegion`).

So `BuildIntent.Areas` are **only the over-void extensions** — the bridges and platforms the author wants
buildable *across* the void between islands — never the islands themselves. Each is a ring of block corners,
written as a `rectangle` where it is one and otherwise as rectangles intersected with `half` regions
(`../tools/configure.md`, Build). `Holes` are the no-build cutouts
subtracted from that union, emitted as a PGM `complement`, and they are genuine authored intent rather than an
incidental overlap: the region-categorized corpus survey found **16 of 233 build maps (~7%)** using a real
inner complement, which is why the shape has to be expressible and preserved rather than re-decomposed.

Two consequences follow, and both are load-bearing elsewhere. The y=0 footprint is what `/editability` reads, and on a drawn
map what `/traversability` walks. And **build must precede the goals**, because
on a drawn map traversability is computed over the build and bridge geometry: a wool's reachability is undefined until the
bridges exist, so a failed gate sends the author back to Build rather than to the wool.

## 5a. Four invariants the emitted contract must hold

Whatever produces a map — the intent generators, the editors, a hand-written document — the same four things
have to be true of what comes out, because the readers below assume them.

**Wools are grouped by colour, with deterministic ids.** PGM's `<wools>` block nests by colour, and a map's
wool ids are derived from the colour and the index rather than minted per session, so re-emitting the same map
produces the same document rather than a diff of renamed ids. This is also why the wool codec is the one entity
that bypasses the flat `MapXml` path (`destroyables-and-cores.md` §9): the grouped shape carries wool-level
fields the flat row cannot hold.

**The region and filter registries are id-keyed.** Both are a flat dictionary from id to definition, with
synthetic ids minted for anonymous elements at parse time, so every later reference — a wiring, a compound
member, a goal's region — is a lookup rather than a search. A synthetic id is the studio's and never
PGM's: an anonymous element is written back where it was read, its own anonymous children written inside it,
so no exported map names a synthetic id (`XmlWriter.RegionElemInline`).

**A compound's `children` and a transform's `source_id` are string id references**, never inlined definitions.
A region that contains another names it; nothing is duplicated by value, which is what lets
`RegionBoundsDeriver` recompute derived bounds after a DB rebuild without re-parsing the XML.

**A wool's owner team is derived from its capturing `monument.team`**, not stated twice. The monument says who
captures, and the ownership falls out of it — so the two can never disagree, because there is only one of them.

**A monument's `location` is what the build produced, not what it was asked for**, on a sketch-originated map.
The author's ruling is that a monument is a standalone stamp that sits **inside its capturing team's spawn**:
PGM would allow it anywhere near that spawn, and the studio spends that freedom on having nothing to state,
because a position the build already knows is one an agent does not have to choose, justify or defend
(`docs/design-decisions.md`). So the build's own location wins. The block a wool is won on is one of the
blocks the capturing team's own spawn structure *stamps*, so `WorldBuilder` fills every monument's location
from the air cell that stamp left and an authored one is replaced. Three paths take a location — `POST
/map/{slug}/wools/{woolId}/monuments`, `PATCH …/monuments/{monumentId}` and `PUT /map/{slug}/intent` — and
every read answers it, which is why the replacement is now reported as `OB25` rather than made silently. On a
map the studio did **not** build the location is authoritative: `GET /xml` renders the stored document, and
there a monument naming a region carries its position in that region, so `WoolEditor` moves the `<block>` with
it.

## 5b. One void rule, and it is the template's

**What a board says about the void is a single apply rule, scoped to `not-build-area` where a build area is stated.** `BuildGenerator`
writes the negative of the buildable region and applies `block-place="block-place-void-filter"` with
`block-break="block-break-void-filter"` over it, which is `docs/pgm/template.xml`'s shape down to the two
filter ids. 
**A map played for a wool, a monument or a core that states no build area has the same rule over `everywhere`.** All of
its play is then on the land, and no block is placed over the void. A document that already states a void rule of its own
keeps that rule alone.

**Such a map also states a build ceiling (`EZ10`).** Without one its players build to the top of the world, which is a
complaint. A map the studio builds takes the stated `build.maxHeight`, or twenty blocks over its mean ground where none is stated, so the complaint reaches a map that ships
its own world.

**Nothing wider may ride beside a build area's rule, because PGM stops at the first apply rule that decides.** A second rule
over `everywhere` is not a second opinion but the deciding one: it denies placing over the void *inside* the
rectangles the board declared buildable, which is what a build area exists to permit, and it precedes the
spawn and wool-room protections in the rule list. `IntentGenerator` emits the build slice last for the same
reason — the broad `not-build-area` rule allows editing any solid block, so it must come after the
protections that sit outside the build area. A spawn's rule that lets its ore be broken stands where the spawn's
protection stood, so it is asked before the build rule. A map built in `never` or `only` mode therefore lets the ore
of a spawn be mined, and no other block there.

**The corpus enforces the void about as often by a hard region as by the void filter.** Measured over the 112
`dtcm` maps in `CommunityMaps`: 102 declare a `maxbuildheight`, 68 enforce the void somewhere (56 by the
inline `deny(void)` idiom — 31 as `block-place`, 25 as `block` — the rest through a named `not(void)` filter
referenced indirectly), 82 carry a hard `block="never"` region, and 100 of 112 carry one or the other.

**Where a map does enforce by the void, it is `block-place`, not `block`.** A player may still *break* a
block hanging over the void; only *placing* one out there is denied, which is what lets a monument float
over open void without its own goal becoming unbreakable. `block-break-void-filter` is the studio's reading
of the same rule: it allows over ground exactly as the place side does, and over the void allows only what
the decoration stage leaves there.

## 5c. A board played for control is not built on

**A map played to complete a goal is built on, and a map played for control is not** (the author's
ruling). A wool, a monument and a core are reached by building — bridges, towers, a way in — while a hill, a
flag and a deathmatch are held by fighting over ground as it stands; where such a board hands out blocks at all
they are a few kit materials for cover. 39 of the 45 corpus King of the Flag maps write `block="never"`.

So `BuildIntent.Mode` is one of `BuildModes` — `void`, `never`, `only` — and null takes `BuildIntent.ModeFor`:
`void` where the intent carries a wool, a monument or a core, `never` where it carries none. `void` is §5b's
rule. `never` is one apply rule over `everywhere`, `block-place="never"` with `block-break="never"`, which
leaves using a block — a door, a button — alone. `only` is the same rule deciding by an `any` of the named
materials. The two are the board's whole block rule rather than a second rule beside the void's, so §5b's
caution about a wider rule does not apply to them; they still come last, after the spawn protections. A map that pays a
score and states no `BuildIntent` is played under the same default.

**Where a map does hand out blocks, its goals still cannot be broken.** On a `void` or `only` board `GoalGuardGenerator`
writes `block="never"` over the region `unbreakable`: the pad of each hill, the block of each flag's banner with the one
under and the one over it, and each score box with its cobweb, its floor and one block of the wall round it. The rule stands
before the board's own, so it decides first.

**The spawn kit hands out the blocks the mode lets a player place, and the tools that work them.** The fighting
half of the Standard kit — sword, infinity bow, arrow, golden apple, armour, the spawn's resistance — is on
every board (`TeamsGenerator.BuildHalf`). A `void` board adds wood, the team's clay, the pickaxe its goals need,
an axe, a spade, shears and a water bucket. An `only` board adds a stack of 64 of each named material — a
`wool:14` is wool at damage 14 — and nothing to dig with. A `never` board adds nothing, since a bucket emptied
is a block placed. The kill reward is derived from the kit's stacks (`MapStandards`), so on an `only` board a
kill pays 16 of each material, and the only blocks in play are the ones the board hands out. Of the 190 corpus
conquest maps with a kit, 143 give a bow, about 30 a pickaxe and 12 a water bucket.

## 5d. A map may state its kits

**`kits` states the kits of a map, and the one with id `spawn-kit` takes the place of the studio's.** Every other
kit is given by a zone (`kit`) or a shop (`action`). The example `studio-spawn-kit` states the studio's own.

A kit states `items`, the four armour pieces, `effects`, `maxHealth` and `gameMode`. A `material` carries its
data after a colon (`wood:5`).

**What a stated spawn kit changes elsewhere follows its stacks.** The blocks of it that a player builds with are
the blocks a wool room takes, the measures count, and a kill pays. The include that ends a long match names its
pickaxe, and is left out where it has none.

A kit PGM cannot read is refused at its field. A `teamColor` on armour that is not leather, a rage map whose
spawn kit has no weapon that kills at once, and a long match without a pickaxe draw complaints.

## 6. What validation proves

Three checks, each answering a different question.

**Round-trip** — `generate(intent)` → document → XML must pass the codec round-trip. A generated map that does
not round-trip is a generator bug.

**Mirror consistency** — `RegionCategorizer.DeriveFacets(generate(intent))` should recover the intent's own
classification: the spawn protection reads back as `spawn/protection`, the wool room as `wool/room`, the build
union as `build`, monuments as `wool/monument`. Generator and categorizer are inverses, and this is the
strongest available test that generation produced *correct* structure rather than merely *valid* structure.

**The playability gate** — a valid, mirror-correct document can still be unplayable, because nothing above
asks whether the islands are bridged. `Traversability.Check` does, and `GET /map/{slug}/xml` answers **409**
for an intent-authored map whose spawn↔wool chain is not connected. It is scoped to intent maps on purpose:
a corpus map has no intent, may have no scan layers, and exports unconditionally.

## 6a. A stored intent outlives the shape it was written in

The intent is an artifact on the map row, so a document written months ago is read by today's record — and a
record that has since gained a field cannot read what came before it. That already happened once, silently:
`meta.authors` was a list of usernames before an author could carry a contribution note, and today's
`AuthorIntent` is an object, so every intent from then failed to deserialize **whole**. One map's authors made
everything about that map unreadable — `GET /map/{slug}/intent` answered 400, `POST .../sketch/columns`
answered *could not build layout*, and the sketch canvas reported "no WebGL" for it. Sixteen of the
forty-three stored intents in the development database were in that state.

So the intent reads the retired shape and writes the current one — a bare string is the name it always was
(`AuthorIntentJson`). A migration would have fixed the rows in one
database and still failed on the next document exported before the change; upgrading on read fixes both, and
the document is stored in today's shape the first time it is saved.

**This is not a second accepted format on the wire.** Nothing writes the old shape, no endpoint accepts it as
an alternative, and the writer emits one thing. It is a reader that can still read what the studio itself
wrote.

## 7. Scope

**New maps only.** No migration of existing maps to the intent model, and no intent inferred from a finished
one — recovering meaning from a corpus map's structure is the categorizer's direction, and it stops at
categories.

**Generated structure may differ from a human's.** Canonical output — auto-unions, template filters — is the
goal, not byte-matching an existing map. The author never builds union or complement structure by hand; the
generator unions what a template needs and applies the filter to the union or complement. That is why the
shaping steps show no region tree: there is no author-managed structure to show.

**Partial intent is tolerated.** Null and empty slices are skipped rather than refused, so a half-authored map
still generates what it has — a roomless wool still produces its goal and its monuments, losing only the
room region and its wiring. Completeness is a question the tool asks at its own gates, not one the generator
enforces.

**Symmetric maps first.** The generator targets clean symmetric layouts; a highly irregular map may not be
expressible, and the bar is "a valid map PGM can load" rather than "every map".

**A shop is stated on the intent and its keepers are derived unless it says otherwise.** `shops` carries the
menu — an id, a name, its categories, and per icon the stack, every payment it costs and the action buying it
triggers. A keeper that names no place of its own is derived: one per shop at every team's spawn, beside the
point players arrive on and facing them (`shops.md` §9). One that names a block or a region stands there,
once, which is how a shop building in the middle of a board is stated. A keeper is a piece that lays no block
and holds the two blocks its body fills; PGM spawns the entity itself from the element.

**A board's currency is stated on the intent too.** `spawners` carries the generators that mint what a shop
is priced in — `x`, `z` and an optional `height`, a reach, a rate, a cap and what drops — and the slice mints the three regions around
each drop plus the one rule that keeps its ground from being built in or dug out (`shops.md` §10). A spawn kit and the kill reward derived from it are the only other item sources
a generated board has, so a menu priced in anything else needs one.

**A control point is stated on the intent, not on the plan.** `controlPoints` carries an anchor, a pad size,
what holding it pays and how long it takes; everything else PGM reads off a hill is the studio's one
convention and is written the same on every board (`control-points.md` §7). An agent authoring a KotH board
therefore adds one array to the intent it already posts, and the export does the rest — the pad is cut into
whatever ground the world build solved, and the regions are that pad's own boxes. A plan states a **count**
instead, under `placements.controlPoints`, and the compiler derives every anchor from it and the spawn frame
— which is what a plan-compiled intent needs, carrying no symmetry of its own to fan one side with.
