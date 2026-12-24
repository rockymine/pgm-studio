# The Configure tool

## What it is

Configure turns terrain into a playable map. It is where a world stops being ground and becomes a match:
teams, spawns, the space players may build in, the objectives and what capturing one means. It is the tool
that **shows a map's validation and its `map.xml`** step by step, and the one an imported world cannot do
without.

**It is entered two ways, and they are genuinely different jobs.** A map that came through Plan and Sketch
arrives carrying an intent already — its teams, spawns, wools and build zones were compiled from the plan —
so it exports without a visit: the Sketch tool's **Download** runs the same export gates and saves the
world. Configure is where such a map is changed: the objective colours picked, the observer placed, anything
the plan could not state added. A world built in Minecraft **outside** the studio arrives with nothing: it is
imported, scanned into the database, and configured from an empty intent by drawing the regions over terrain
that already exists. The phases are the same either way; what differs is how much is already filled in.

The routes are `/maps/{slug}/configure` for a map that exists and `/maps/new` for the import, which is phase
zero and has no slug because a map has no identity until its world has been scanned.

**What made all of this possible is `MapIntent`.** Before it, authoring a map meant editing the PGM document
itself — regions, filters and apply-rules, by hand. The intent is a declarative statement of
what the author wants, and a generator projects it into that document. So an author states *this team spawns
here, this wool is red and lives in that room*, and the twenty-odd regions, twenty filters and eleven
apply-rules that make PGM agree are derived rather than typed. Every phase below edits one slice of that one
object.

## What it writes

**One artifact: `map_intent_json` on the map row**, read and written through `MapArtifactStore`
(`src/PgmStudio.Data/Map/MapArtifactStore.cs`), the one store every map artifact goes through. It sits outside the entity-replace codec that
carries the rest of a map, exactly as the plan and sketch artifacts do, so saving the map's document cannot
destroy it.

**And a projection, every time it is saved.** `PUT /api/map/{slug}/intent` stores the intent and then runs
`IntentGenerator.Apply` over the PGM document, writing the teams, kits, regions, filters, apply-rules and
spawns it implies into the real tables. The write is a **wholesale replace** of the stored intent, which is
what makes a deletion in Configure stick, and the projection is **idempotent** — the generator clears its own
prior output first, so re-saving a corrected intent rewrites cleanly rather than accumulating.

**It never touches the world.** No block is placed, moved or removed by anything in this tool. That is not an
omission but the line that decides what is editable here: a core's casing on an imported map is obsidian that
already exists, so its dimensions are read out rather than set, and on a plan-built map they are what the
world export is about to stamp, which is the plan's statement to make.

**An edit reaches the studio within seconds, and never over someone else's.** A phase body patches its slice on
the working intent and marks it dirty; the wizard re-PUTs the whole object three seconds after the last edit, and
whenever a step or a phase is left, and the editor bar's state reads Saved · Saving… · Unsaved. A save that lands
with warnings — `RQ3` naming a field the studio kept nowhere among them — says so in a notice over the wizard,
in the studio's own sentences, rather than reading only as Saved. The intent is read
with its revision and written with it as `If-Match` (`DocumentSave`, the same writer the Plan and Sketch tools
use), so a tab holding an intent someone else has saved over since is refused `RQ13` rather than writing its older
copy back; every thirty seconds the wizard also asks which revision the studio holds, and a newer one puts a
notice over the wizard with a *Reload* button. Two things save immediately instead, because they are not intent:
island exclusion (`PATCH /api/configure/{slug}/exclude-island`) and the import itself.

## What a save produces

`IntentGenerator.Apply` runs the slices in a fixed order, and the order is load-bearing: symmetry expands
first, then meta, teams, wools, destroyables, cores, capture points, water lanes, and **build last** — because
the build slice's broad "not a void block" rule allows editing any solid block and PGM stops at the first
apply-rule that decides, so a build rule emitted before the spawn and wool-room protections would
short-circuit them.

The output is a real PGM document. The intent above generates **16 regions, 18 filters and 10 apply-rules**
from its 2 teams and 2 wools. The Export phase's *All regions* step shows the seven of those regions that carry a name —
`red-spawn-point`, `blue-spawn-point`, `observer-spawn`, `red-wool-spawn`, `blue-wool-spawn`, `woolrooms`,
`not-build-area` — and the rest are the anonymous unions and complements holding them together. None of it is
typed by an author.

**A union gathers two regions or more, never one.** A union of one region is that region under a second name,
so where a team defends a single wool room its enter, block and chest rules are stated on the room itself, and
where one spawn is protected its block rule sits on that spawn; `<team>s-woolrooms` and `spawns` are unions
only when there are several to gather (`RegionEditor.Gather`). **A team id is a filter**: PGM reads `red-team`
as matching that team's members, so the spawn's `enter`, the wool room's `not-red` and the chest lockout name
the team directly rather than through a `<team>` filter restating it. The spawn kit's damage immunity lasts
five seconds, the time a life spends leaving its spawn, and runs out by itself.

Posted to a map with no scanned world, that intent passes *Map file* and *Regions*, skips *Solid ground* and
fails *Reachability*, so its export gate stays shut — which is the tool's shape rather than a fault in the example,
and the rules it cites are in `GET /api/rules`.

**A team may have several spawns.** Its first is written as `<team>-spawn-point` and `<team>-spawn`, and each
further one numbers the stem, `<team>-spawn2-point` and `<team>-spawn2`, because `<team>-spawn-N` names the
rings of the first one's protection. `SpawnNames` holds the ids, and the generator, the XML writer and the Spawn
and Protection steps each read them there.

**A team's further spawn is its own in every step.** The Spawn step lists it as *Red spawn 2*, selects and moves
it by its own id, and the point tool still places one spawn per team with its symmetry copies. The Protection
step keeps each spawn's zone apart, and a spawn no symmetry copy reaches keeps the zone it was stored with. A
score box's portal sends its scorer to the team's first spawn.

## Phases

Eleven phases on the rail, walked in order. A phase unlocks when the phases before it have their slice; the
rail locks anything further on, and jumping back is always allowed. The objective phases open together:
reaching one opens all five, so a flag-only or a deathmatch board goes straight to its own phase. **The rail is
the tool's chapter list**: the open phase takes the accent and, where it has more than one step, its steps hang
under it on a thread, a dot each, the current one filled; a step is opened there, and Back and Next walk them. It
folds by the round control on its edge to its glyphs and the open phase's dots, each name on hover, and is
remembered folded or open in the browser; it opens unfolded. The editor bar holds the path
(*Maps / the map's name / Configure*), the save state and the move, and names no phase.

### Import — phase zero

Only on `/maps/new`, and only for a world that has no `map.xml`. It is the rail's first chapter there, over the
eleven, which wait locked until a map exists. Three steps. **Source** takes a download
link, which is fetched server-side from an allowlisted host and extracted `region/*.mca`-only, so the browser
never sees the archive. On a studio in `open` access mode (`docs/access.md`), the one running on its author's
machine, it also lists the importable world folders under the imports root — a folder with `region/*.mca`, no
`map.xml`, and no map already using its slug. An invited studio does not show them, because nobody but the
server's operator can put a folder on its disk. Next scans the chosen world into MariaDB, which is
what creates the map row. **Found** is the detection brief over the scanned world: islands, wool blocks,
monument candidates, resource blocks, chests, spawners, and the detected symmetry with its suggested team
count, each selectable for a detail explanation. **Phases** hands off to the wizard at Identity.

A folder carrying a `map.xml` is refused with 422 — it is not a new-map candidate. That is the line between
a map being configured and a finished one.

An import always originates a map, and a link imported twice is two maps, the second under the slug suffixed
past the first. A map that already exists takes a new download of its world in the World phase's Scan step
instead (below).

**The scan decides what counts as ground before it counts islands.** Island detection reads each column from
the bottom up for where the ground starts, and three kinds of solid block are left out of that answer. All three
run at ingest, inside the one world pass (`WorldFeatureWriter.WriteAsync` → `SurfaceExtractors.CleanColumns` →
`islands_json`), so a rule change reaches an imported map only through a fresh import.

- **Noise is never ground.** `SurfaceExtractors.CleanBaseExclude` drops water and lava, foliage (leaves, logs,
  saplings, tall grass, vines, lily pads), redstone, cobweb and block 36 wherever they stand, because on a
  decorated world they form masses that merge islands which are not connected.
- **Floor markers are ground only to PGM's void filter.** PGM reads `(x, 0, z)` alone to decide whether a
  column is void, so authors lay stained glass or water at `y=0` to declare a build area over empty space.
  `FloorMarkerIds` leaves those blocks out at `y ≤ 1` (`FloorMarkerMaxY`) and nowhere above, since glass higher
  up is often a map's real walking surface. The scan keeps them as floor marks (`floor_marks.parquet`), and
  `SegmentIndex.Y0Columns` is the segments' `y=0` columns and the floor marks together: the one answer to
  whether a column is void.
- **Erased blocks are what the map removes at load.** A hidden destroyable swapped to air by a mode at `0s` is
  gone before the match starts, so `PhantomErasure.From(map)` subtracts exactly its region and materials. A mode
  that fires later, a swap to anything but air, or a region that does not reduce to boxes leaves the blocks as
  terrain. Only a corpus scan has the XML this needs; a zip or folder import passes `PhantomErasure.None`.

**The walk's segments apply the same floor rule and add what a player passes through.** `FeatureExtractors.Segments`
leaves out floor markers and every block tagged `BlockTag.Passed`: plants, torches, redstone, signs, plates, rails,
carpet, banners, ladders, vines, cobwebs, doors and fence gates. Glass, panes and nether brick fence stay
solid, and a run of them that closes a doorway (two tall or held under something solid, open on both sides in
a line) is kept as a door run (`door_runs.parquet`). The walk opens a door run where the map lets players
break blocks in its column (`Editability.Result.BreakableAt`).

### Identity

One form: the map's display name and its authors and contributors. Beside them it shows what the generator
writes and the author does not: the version, the gamemodes and the objective line, read off the stored map
(`GET /map/{slug}`) and locked, each with a note saying where it comes from. The gamemodes are the map's
`<gamemode>` elements, one tag per gamemode by its full name, because a map is often more than one (a wool and
core map is *Capture the Wool* and *Destroy the Core*); a map whose objectives are not set yet reads *No gamemodes
yet.* A phase is saved before the next opens, so the three are the ones the map's `map.xml` states. PGM takes a person as an **account** — a
`uuid` it resolves to a player — **or** a **pseudonym**, the element's own text, and either alone is a whole
author; `PUT /map/{slug}/intent` and `PATCH /map/{slug}/metadata` both accept either, and so does the editor.

A typed row settles on blur, and the first question asked of it is the shape of the name rather than
Mojang's opinion of it: an account name is three to sixteen of letters, digits and underscore, which is
Mojang's own rule (`AuthorNames.IsAccountName`). A value of that shape is looked up, and where an account
answers the row takes its canonical uuid and spelling — the uuid is what the `map.xml` prefers to carry, so
it is worth the request. Everything else is a **pseudonym**, in three cases that are deliberately one: a
value no account could be called, so nothing is asked; a value that is shaped like one and answers nothing;
and a lookup that could not be made at all. In each the stated name stands, the uuid stays empty, and the row
is saved. An author working with no route to Mojang states the people on their map and the credits hold. A
name Mojang has said nobody has is remembered for an hour (`PlayerMisses`) and not asked again in that time,
while a question Mojang could not answer is asked again the next time.

What the field refuses is narrower, and it refuses out loud. A string that is not a name anybody could be
called — empty, past thirty-two characters, opening or closing on a space, carrying two in a row, or holding
anything outside letters, digits, spaces and `.,-_'` — is marked on the row, and `AuthorNames.Refuse` gives
the sentence under it. That is also the only row the phase drops from what it saves, because there is nobody
in it to credit. The rule is one constant in `PgmStudio.Vocabulary`, read by the browser and by the API, so
the two cannot disagree about what a name is.

A row's mark is the account's head where an account answered, served by the studio itself
(`GET /api/minecraft/player/{uuid}/head`), and a neutral tile with the name's initial otherwise; it carries no
colour of its own, so nothing in it reads as a status (`docs/client/ui-conventions.md`).

A map a signed-in person originates already credits them: the first row is theirs, as an `author`, under their
account (`docs/access.md`). Taking the row out removes the credit and nothing else — they stay the map's owner.
In an open studio the local admin has no account, and the list starts empty.

The people stated here are the map's own, and the studio is not among them: it never credits itself. The
export adds one contributor after them that no row holds — the builder of every copied tree standing on the
board (`docs/world-export/sketch-world-export.md` §4a) — and does not credit a builder a second time where the
phase already names them.

The phase is complete with a name and at least one author, and that is the one gate that blocks the very
first Next.

### World — Scan · Islands · Symmetry

Three read-and-confirm steps over the already-scanned world; only Scan's **World replacement** reads one again. A
map made in Sketch has two: its symmetry is the one its sketch was drawn to (Sketch's Identity › Symmetry), so
**Symmetry** is not asked, the intent takes the sketch setup's mode and centre where it states none, and the phase
is complete without it.

**Scan** is a look at the extracted world on the shared world canvas, with its island-base and surface layer
toggle. On a map imported from a world it also takes a new download of that world: **World replacement**
fetches the link through the same checks the import makes and reads it over the map's scan
(`POST /map/{slug}/import-url`). The new world is fetched beside the old one and scanned before anything is
replaced, and the scan is one write, so a link the import refuses or a scan that fails leaves the map with the
world it had. What the map states stays as it is: its intent, its document, its notes and its changes. What
changes is everything read out of the world — the segments every placement check reads, the island outlines,
the wool, chest, spawner and objective suggestions — and an unconfirmed symmetry, which is dropped to be detected
again; a confirmed one is the author's answer and stays. Island exclusions and the Teams step's island tags
are kept by island number, which a new world can renumber, so both steps want walking again. A sketch map has
no such control: its world is built from its layout. **Islands** is where the strays are excluded — decorative rocks, an observer platform — with the *Included*
and *Excluded* chips on an island selected from the list or by clicking the canvas; excluding one re-runs symmetry detection server-side over
the already-detected islands rather than touching the world. **Symmetry** confirms the mode and centre: the
detection is pre-selected and the author clicks another mode, or `none`, only to change it. That choice is the
World slice, and it is what every later orbit-fill reads.

**Storing the map's source again replaces the intent**, with its symmetry and the island tags from the next phase:
`PUT /map/{slug}/source` stores the intent the source states, and only what it states. A map the Generator made
arrives with both, because the composed intent states its symmetry and `POST /api/compose/map` tags its islands.

### Teams — Teams and islands · Spawns · Protection

**Teams and islands** creates the teams, with the confirmed symmetry suggesting the count (`rot_90` → four,
everything else → two), sets the shared `maxPlayers`, and tags each island to a team by selecting a team and
clicking the island, which tints it. The tags are an authoring aid rather than map data: the spawn step reads
them so a marker takes the team of the island it lands on.

A team **is** its colour: the id is derived from it (`dark purple` → `dark-purple-team`), so a team is added
by picking a colour off the sixteen-swatch row rather than by taking whichever the suggestion order offered
next, and the row offers only the colours no team holds. Recolouring a team afterwards **renames it** — the
id, the auto-derived name, the island tags and every `team` or `owner` an intent slice states, wherever it is
nested. Two teams cannot share an id, so a colour whose id another team already holds recolours alone.

**Spawns** drops team 0's spawn with the point tool and orbit-fills the rest, reassigning each copy by
the island it actually lands in — so a slightly-off rotation still gives the right team its own spawn. The
**observer spawn is placed here too**, as a spawn like any other, and it matters because it is the one thing
no plan authors: a plan puts the observer at the map origin at a computed height and offers no marker, so
unless it is moved here every map's spectators stand at `0, 0`.

Every placed point seats on the terrain column under it rather than floating, and it does so however it was
moved — the point tool and the coordinate inputs both re-seat. A move by coordinate is anchored at the level
the placement is *leaving* rather than at the column's top, because it moves something that already stands
somewhere: a spawn inside a building finds its own storey and not the roof over it. A team spawn hands its
new height to the whole orbit, since partners sit on symmetric terrain and share one; the observer owns its
own. A Y typed by hand is the author's and stands.

**Protection** draws the anti-grief rectangles over a spawn. A zone is a union, so the first rect fixes the
team and further rects extend it; authored rects carry a stable id and resize on the canvas, and the symmetry
orbits them onto the other teams as read-only copies that are listed so the union reads coherently.
`protection` stores each as a ring of its corners, `{ "points": [[x, z], …] }`, the way build areas, holes and zones are
stored; a ring that is no rectangle is listed by the rectangle round it and kept until that rectangle is resized.

### Build — Build ceiling · Build regions

**Build ceiling** is the world y above which nothing may be placed, set on a side-view of the terrain or typed,
and left empty a map with its own world has none, while a drawn map takes twenty blocks over its mean ground.
On a drawn map a stated ceiling under 20 or over 30 blocks above the mean ground raises the complaint `ceiling near ground`.
**Build regions** draws the over-void bridges as `areas` and the no-build cutouts as `holes` with the
rectangle tool. The islands' own terrain needs no rectangle — it is buildable through the void filter — so
what is drawn here is the crossing: the places a player may bridge a gap. The generator unions the areas,
subtracts the holes as a complement, and wires the void enforcement over the result (`not-build-area`,
`block-place=block-place-void-filter`, which is `not(void)`). Under the map's symmetry every rectangle has its
images, which the list shows beneath the drawn ones with a *Copy* badge and the canvas draws as ghosts; only
the drawn ones are stored, and the generator orbits them as the step shows.

**A build area is a ring of block corners, and a slanted edge is written as a PGM half plane.** An area states
`points`, its corners in order on whole blocks, so a band laid along a diagonal front is one area. An area of four
corners on two axes is written as a plain `rectangle`. Water lanes take the same `points` and are written the same
way, bounded by the lane's cuboid at `y=0`.

**A slanted ring is written as convex pieces.** `HalfPlanes.Cover` cuts the ring into convex pieces, and
`RegionEditor.CreatePolygon` writes each piece as its bounding `rectangle` intersected with one `half` per slanted
edge, the pieces of a concave ring unioned under the area's id. Each half lies a quarter of a centre step off the
drawn line, so PGM, which tests a block at its centre, holds exactly the blocks the studio draws for the ring. A
test holds the two to the same set.

**The step draws rectangles.** It keeps an area stored as a slanted ring as it is and draws it as its outline, and
such a ring is stated through `PUT …/intent`.

**Breaking out there is a second rule, and it is not the same rule.** `block-break=block-break-void-filter`
allows what placing allows, and over the void additionally admits what the dressing stage leaves hanging
there — a tree's log and leaves, and every plant the flora overlay scatters. Without it a canopy reaching
past a coast is sealed for the whole match, since no column out there has a block at y=0. Terrain materials
are deliberately not in that list: a crag is a shape the author built, and a team may not mine it away.

The **Buildable** overlay on the canvas is the read-back of all of it — one colour per column saying what
makes it editable, and `EZ1` on `GET …/editability` naming any patch of standing ground nobody can touch.
**The void past the map reads sealed, because nothing stands in it.** The break exception lets a canopy over the
void be cut down, and an empty column has no canopy: a void column no segment of the scan stands in holds nothing
a break rule could let anyone take, so outside every build zone it is `sealed` rather than `filtered`.

**A goal's own block is asked, not the column's.** `EZ3` names a core or a monument whose material the block
rule refuses to break in one of its columns, and `EZ4` a core whose lava no column under or beside it lets in —
a floating goal over columns with nothing at y=0, under a void rule, is both. The fix is the columns marked at
y=0 or a build region over them. A goal that cannot be completed that way refuses the export. How PGM reaches the answer is `../pgm/filter-region-wiring.md`.

**A coast has to reach the build zone beside it.** On a drawn map the criterion *no void slit* says where one
does not, on a map read from a world the rule *gap between coast and zone* (`EZ2`). The
region of a wool's room counts there as a zone does, so land that stops short of the room is named too. A bridge is placed
against a block, so the first column out from a coast has to take one. A strip of void between a coast and a
zone that nobody may build across leaves the zone in sight and out of reach, and the zone grid shows nothing
wrong, since the ground and the zone both read editable. The typical case is a coast reshaped away from the
straight edge a zone still stands on. `ZoneGaps` reads the y=0 layer, of the built world on a drawn map and of the
scan on a map read from a world, along the four axes from every column with a block at y=0, up to ten columns out.
It gathers the void it crosses on the way to a buildable column into 4-connected patches.

**Two kinds of patch are not a gap, and a patch is raised only when it is neither.** A patch whose every column
holds a block above y=0 is standing ground with no floor under it, which `EZ1` names. A patch the island
encloses, whose void never reaches the edge of the zone grid without crossing ground or a zone, is a bay when it
reads as meant: a near-perfect rectangle (its hole fills 90 % of its box) at least 5 blocks on its short side,
or any hole at least 8.

**A patch open to the outer void at the zone's end is a gap too.** A zone standing past the flank of the land,
or a coast stepping back one block beside the zone's corner, leaves a notch a player walks into, and the smaller
the notch the less it reads as void. Each raised patch carries its box and its width, measured across each run
as the shorter of the run and the patch's thickness across it, so a one-row patch along a coast is one block
wide. The fix is a build zone over the gap, extended or added to overlap the island, or land that meets the
zone's edge.

This is the phase the *Checks* step sends an author back to, because an unbridged gap is what breaks the map.

**The mid build region has to close the front the two teams' coasts offer.** A straight coast facing another across the void reads as a place to build, so a player who finds no zone
there falls. `ZoneFront` reads the zone grid in rows running across the line between the teams, whose sides are
where their spawns, the wools they defend and the goals they own stand. Where the teams lie diagonally apart, the
grid is sampled on a lattice turned to their line, one block a step, so the rows still run across it and the axis
reads `slant`, its spans counted in blocks from the line's middle.

**The front is read row by row from the centre line.** Each row is walked out to the first coast on either side,
and a ground piece lying wholly inside the zone's reach is a stepping stone, which the walk passes. The front is
every run of rows facing each other at about the zone's own gap that meets the zone, and a recess ends it.

**On a drawn map the criterion *front is crossed* judges the front.** The ground and the zones that cross it have to
span at least 60 percent of it, from the first crossed row to the last. Two zones at the two ends of a front meet it
with open void between them.

**The criterion *straight front covered* judges each straight coast a middle zone meets.** The coast faces the
land ahead across a zone for its whole length, save 3 blocks in a row. Where the land steps back, the straight coast ends and
the zone may end with it, so two arms with a zone each leave the hole between them open. Only coast that
looks across the front, with land at most 40 blocks straight ahead, counts, and halves joined by ground
need no zone.

**On a map read from a world two complaints come off the front.** `EZ8` names 5 or more rows of the front whose coasts are at most 40 blocks
apart with more than half of the void between them covered by neither a build region nor a stepping stone.
`EZ9` names a mid build region whose two ends both stop more than 3 blocks, or 5 % of the front, short of the front's
ends, unless both ends lie within 3 blocks of a mid island's edges, which a player reads as the zone's limit.
Halves joined by ground over at least 10 rows and half the front need no zone, and nothing is raised there.

**The measures of the front are served as numbers, judged by no limit.** The pre-flight's
`buildZone` names the axis the front runs along, the front and the zone as half-open spans of blocks, the share of
the front's rows the zone covers, and how the zone's ends stand inside the front's and the mid island's edges,
positive inset and negative overhang. It also names each team's half of the front, the rows where its own coast stands within 3 blocks of where it
stands under the zone, and how far the high half lies shifted from the low one at each end; a pair of halves
built one block apart reads 1 at both ends. Each offset is one `Geom.Alignment`, and the log carries the same
reading as one line.

**The void rule is the buildable region's own edge, and there is exactly one of it.** The generator wires
`block-place="block-place-void-filter"` with `block-break="block-break-void-filter"` over `not-build-area`,
the negative of `areas` minus `holes` — `docs/pgm/template.xml`'s shape, down to the two filter ids. A board
that declares no `areas` writes no void rule, because the edge the rule is scoped to is the edge of the
buildable region.

**Nothing wider is written beside it.** PGM stops at the first apply rule that decides, so a rule scoped to
everywhere would decide inside the declared build area too — denying the very placements `areas` exists to
permit — and would precede the spawn and wool-room protections (`docs/pgm/new-map-authoring.md` §5b).

**A board played for control is not built on.** Where the intent carries no wool, destroyable or core — a KotH
or a King of the Flag board — the build mode defaults to `never`: one rule over `everywhere` refusing every
block placed or broken, and the `areas` build nothing. `only` is the same rule letting the named `materials`
through, and the spawn kit hands out a stack of each of them in place of wood and clay — a `never` board's kit
hands out no block and no digging tool at all. A stated `mode` overrides the default either way
(`docs/pgm/new-map-authoring.md` §5c). The wizard does not offer the word yet (`TC16`); it is stated on the intent.

### Wools — Objectives · Spawn · Wool monuments · Wool room

The CTW phase, and the one that does the most work on an imported map, because **it reads the world rather
than asking**.

**Objectives** scans on entry and proposes the map's wools. Two independent readings are combined: signed
monuments — a sign reading *place the X wool here* — name each objective's colour and, by the island the
monument sits on, the team that captures it, which makes the owner the complement; and the physical wool
clusters in the world give each objective its source location. A colour named by a monument is an objective; a
physical wool no monument names, or one sitting inside its own team's spawn protection, is decorative and
excluded by default with the reason shown. The author confirms, fixes an owner, recolours, or adds a wool by
hand. **This is the step that makes an imported map configurable at all** — everything after it refines what
the scan proposed. On a later visit it shows each wool as it was saved — its defender, its spawn, its monuments
and its rooms — and detection only proposes the colours nobody has saved; it never writes a detected owner or an
empty room list over a saved wool. **A wool is known across the four steps by its colour**, and a saved wool
stating none is its owner team's colour there, as it is in the export — so the two first wools a sketch places,
which state no colour, are the red wool and the blue wool, and the step writes each back under that colour.

**The defending team is the one decision; who captures follows from it.** A wool's `owner` defends it, and every
other team captures it at a monument of its own — one capturer on a two-team map, three on a four-team one. The
step lists each capturing team with its monument beside the defender, and changing the defender re-teams the
monuments: one takes the team of the island it stands on, on a two-team map one standing where no island has a
team takes the one team left, and anything else is left without a team for the Wool monuments step to settle.

**Objectives follow the islands.** Reassigning islands after the objectives were confirmed leaves them with their
old teams, which is how a wool comes to be exported for the wrong team. The Teams step's *Island owners* and the
Objectives step both say what no longer agrees — a wool defended by another team than the island it spawns on, a
monument where another team than its own places the wool, a core or monument on another team's island — and
*Reassign the objectives* brings them along (`ObjectiveTeams`). Every intent save asks the monuments of each wool
(`WoolTeams.Monuments`): `OB34` for a wool without exactly one monument for each team but its defender. Of the
Export checks, *Wool monuments* asks `OB34` of the composed map.

**Spawn** confirms where each wool dispenses: the `<wool location>` and the spawner's point, seeded from the
detected source centroid and seated on the floor the pile rests on, with the side-view setting Y. Moving one
by coordinate re-seats it the same way the point tool does, anchored at the wool's own level — a wool
normally sits in a covered room, whose roof would otherwise be the column's topmost surface. Editing the
anchor team's wool re-derives its symmetric partners; editing an orbit copy nudges that one alone.

A world the studio scanned can already hold the wool in a chest, which is how about a third of the corpus's wool
maps supply it: 76 of CommunityMaps' 226 write no `<spawner>`. PGM takes any container holding objective wool when
it is first opened as a wool chest and puts one wool back per slot every 30 seconds (`WoolMatchModule`), so the
chest is the whole supply. Where a chest holding the wool's colour stands in its room — or, before the room is
drawn, within 16 blocks of its spawn point — the step offers **Supply**: *Spawner* or *Chest*. A wool no step has
stated a supply for takes the chest by itself. A chest-supplied wool's `location` is the chest's block, its point
cannot be moved, and the generator writes no spawn point and no `<spawner>` for it; the room keeps its wiring,
including the rule that keeps the defenders out of the chest. The step reads the chest off the scan
(`POST /map/{slug}/wool-sources`), slot by slot summed to one chest, and says where it is and how much it holds.

**Wool monuments** confirms one wool monument per capturing team. The scan usually pre-fills them from signed wool monuments;
a gap is filled by drawing a box around a cluster, which routes each hit to its colour's wool with the
capturing team read off the island. A team that already has a monument on that wool keeps it, so boxing a
monument that is already placed adds nothing rather than a second for the same team. An empty box drops one
manual monument at the centre of the box, seated on that column's floor, for a team that has none. A wool stating a second monument for one team is refused when the intent is
stored (`OB32`), since its monument is one block region per team; an intent already carrying one loads with the
first kept, which is the one the step shows, so saving the step states the wool as shown. **This step is dropped entirely on a sketch-origin map**, where a monument stands
inside its capturing team's spawn and is derived from the stamp that built it
(`docs/design-decisions.md`) — so everything below is about a map the studio did not build.

Each monument's block is editable, three coordinates and a side-view over the section it sits in, the same
control the spawn steps carry. Under it the step says whether a wool can actually be won there, because a
monument is the block a player puts the wool **into** and so needs two things at once: the block itself
clear, and a block to place against. A block is placed against **any face** of a neighbour, so all six are
asked — a monument hung from a ceiling or set into a wall plays exactly like one on a pedestal, and the
corpus builds all three. `GET /map/{slug}/block-seat` answers off the vertical segments, over the block's own
column and its four neighbours, and its answers are the sentences the step shows: clear and standing on a block, clear
and held by the block against it, a block already standing there, nothing on any of the six faces, or a
column the scan never reached. It reports rather than snapping: the author states the block and the step says
what it costs. Saving is where it stops being advice: a monument whose block is solid, or that nothing touches,
is refused when the intent is stored (`OB33`, **422**), off the same read, so a map read from a world never
exports a monument no wool can be put into. A column the scan never reached is left to the author.

**Wool room** draws the rectangles the wool lives in — again a union, again orbited onto the partner wools as
read-only copies. A wool with no room still generates its objective and its monuments; what it loses is the
room region, the spawner and the room wiring.

### Monuments — Objectives

One step, because a destroyable states less than a core does: what shape it is, what it is built of, and how
far it floats over the ground solved under its anchor. There is no casing to describe and, like a core, no
per-attacking-team mapping — one team defends it and the rest break it.

**It is a confirm list, and the precision is why.** The ingest scan proposes destroyables from what surrounds
them rather than from what they are, because a DTM goal has no local signature at all
(`docs/world-scan/objective-suggestion.md` §4). About two proposals in three are real, against a core's
near-certainty, so the step never applies a proposal: it lists them, and each row states the two readings it
was proposed on in words a person can check against the world — how many blocks of that material are within
ten, and how far the mass stands over the ground around it. A goal is placed once and stands over its
terrain; decoration repeats and sits level with what it decorates. The proposals that survive that test and
are still wrong are the ones the readings cannot see: an observer platform built to the same symmetry as the
map, a bell hung in a church.

Confirming a proposal adopts the mass the detector measured as the goal's own region, which is what keeps the
blocks and the region scoping them the same box (OB8). Boxing an area on the canvas confirms every proposal
inside it, and a box holding none places a destroyable on that footprint — which is how a goal the detector
missed, or one on a map with no scan at all, is authored. A hand-placed goal floats over the column under it
by the world-export stamper's own rule, so one described here and one built from a plan stand at the same
height over the same terrain.

A destroyable is named on the way in, because PGM rejects a nameless one and a refusal three phases later is
a worse way to learn it.

**A monument players break into to reach a wool is a seal.** The intent states `seal: true` on
that destroyable, and the walk the reachability check takes passes its blocks; any other monument is a wall to
it (`docs/pgm/destroyables-and-cores.md` §5). The step has no control for it, so it is stated in the intent
document.

**A monument's form is a preset of its size and its bedrock core.** The form picker offers the five presets
and `block`, and the step has no control for `size`, `core` or `grounded`, so they are stated in the intent
document; a stated `size` or `core` overrides the preset's. A monument longer than 4 on a side is refused unless
it is a seal (`OB48`), and a `grounded` monument stands at its anchor's `y` with no float
(`docs/pgm/destroyables-and-cores.md` §5).

### Cores — Objectives · Casing

**Objectives** is confirmation rather than detection: a lava volume sealed in obsidian is a signature nothing
but a core produces, so the ingest scan already found this map's cores and stored them. The author accepts a
proposal and fixes the team defending it, and the casing the detector measured becomes the core's own region —
which is what keeps the goal's blocks and the region scoping them the same box. The detector finds about three
in four, so a core can also be placed by drawing its casing footprint over obsidian the author can see; the
volume is then derived the way the world-export stamper derives one, so a core described here and one built
from a plan sit at the same height over the same terrain.

**A scanned casing is read back as the nearest offered one.** A map the studio did not build carries whatever
its own author made — a 7×7 shell two blocks thick is a real corpus core — while an authored core is chosen
from four lava footprints and four heights (`docs/pgm/destroyables-and-cores.md` DC1). The detection is
therefore mapped onto the preset it fits rather than kept as a size nothing can now state, and the measured
volume it came from stays the core's region.

**Casing** reads out the obsidian and the lava inside it — footprint, height, capped or flush, and float —
and edits exactly one field: **`leak`**. The reasoning is the tool's own boundary. The others describe blocks — on an imported
map they are measurements of obsidian that exists, and changing them would recompute a region that no longer
scopes it; on a plan-built map they are what the export is about to place, which is the plan's statement.
Leak is not a block: it is an attribute on the `<core>` element and nowhere else, so it belongs to the tool
that authors the element. Paired with the measured float it states the dig — a leak greater than the float
means breaching the casing is not enough and players must cut the ground out from under it.

### Flags — Posts

**Posts** authors King of the Flag and Capture the Flag (`docs/pgm/flags.md` §7–§8) and is mostly confirmation: the ingest scan read
every banner the world holds, and PGM loads a flag only where a banner stands at its starting post, so a
banner is where a flag starts. Clicking a scanned banner makes it a post of the selected flag, standing in the
banner's own block and facing the way the banner faces; the first post a flag takes from a banner gives the flag
the banner's colour, which is the colour PGM copies into the flag players carry. A post the scan has no banner
for is placed with the point tool, in the first air over the ground of the clicked column, where a banner would
stand.

**The first post is where the flag starts, and it has to be a banner.** The list marks it, and reads *Start ·
no banner* where no scanned banner stands in its block; any later post can be made the start. The export
refuses such a flag (`OB36`, below). Every post is a goal the walk has to reach, so the *Reachability* check names a
post no spawn can walk to and the export refuses it (`EX1`).

**The inspector states the rest of the flag**: its name, its *Defending team*, its *Pickup kit* — *Lower health*
or *Health boost* to the *Carrier hearts* stated, *Absorption*, or *None* — and, on a team's flag, *Capture*: *Any
time* or *Own flag home*. A flag with no defending team is King of the Flag's and states its
*Colour* and its *Points per second*; a team's flag takes its team's colour, pays only when captured, and is
captured in a net round each other team's own flag. The flag phase shares the objective gate, so a map whose
only objective is a flag reaches Export.

### Score

**Score** is the objective phase for a map played for points rather than for a goal it carries off, and is one
step. *Points per kill* states `killPoints`: a map whose kills score is a team deathmatch, and that alone
satisfies the objective gate, so a deathmatch reaches Export with no wool, monument, core or flag. Score boxes
are drawn with the rectangle tool: a box stands on the floor under its middle nearest the spawns' height — the
map's playing level rather than a roof over it — three blocks tall from the first air, and the inspector sets
its *Team*, its *Floor height*, its *Points* and whether it will *Teleport to spawn*. Under the map's symmetry
every other team gains its image of each box, listed with a *Copy* badge and drawn in that team's colour; a
copy's inspector shows what it carries and is read-only, and only the drawn boxes are stored. Every box is a goal the
*Reachability* check has to reach (`EX1`).

### Match

**Match** states how the match ends, how players respawn and the combat rules (`docs/pgm/match.md` §7), and is
one form. *Match end* is the *Score limit*, the *Time limit* as PGM writes a duration, and the *Winner at time
limit*: *Objectives then score* (the team furthest along its objectives, then the higher score), *Most objectives*, *Highest
score* or *Tie*. *Respawn* is the *Respawn time*, *Auto respawn*, *Spectate while dead* and the *Lives* a blitz
gives. *Combat* is *Rage* and the *Kill height* a player falls into the void below. A blank field is the map's
own default — the score limit the generator derives from the objectives, no time limit, two seconds, no lives,
no rage and the world's own void — so the phase never holds the rail back, and a blank field is removed from the
intent rather than written.

### Export — Checks · All regions · map.xml

**Checks** asks of the map file and of the walk what the export asks (`docs/refusals.md`), over the document the export
composes, beside three checks of the scan, and reports whether the map can be exported. A rule that
refuses blocks the export, as it blocks the export itself; every other finding advises:

| Check | Asks | Blocks export |
|---|---|---|
| Gamemode | is every declared gamemode one PGM has — `OB20` | yes |
| Flags | on a map read from a world, does every flag start where the scan stands a banner — `OB36` | yes |
| A map | a spawn, a team where there is an objective, every stated piece carried, every shop reference defined — `EX2`–`EX4`, `SH1`; a destroy map's mode ladder and a capture point's `required` and score — `OB26`–`OB28` | `EX2`–`EX4`, `SH1` |
| Wool monuments | does every wool have a monument, and one for each team but its defender, against the intent the document was composed from — `OB34` | no |
| Build areas in the file | does the map file hold the build areas the phases set — `EX8`; a map nobody builds on leaves them out and is complained of | no |
| A spawn per team | does every team the map declares have a spawn naming it — `EX9` | no |
| Reachability | can every spawn and objective — wool, monument, core, capture point, flag post, score box — be reached on foot, across terrain and, where players build, build geometry — `EX1` | yes |
| Kit reach | does each team's kit pay for the way to every wool it captures, and on a board the studio built to every goal — `OB39` | no |
| Dead ground | on a map players build on, is there ground a player stands on that nobody may edit — `EZ1` | no |
| Goals are found | on a board the studio built, is every wool room within a 20 block walk of open sky, a wool room whose roof an enclosure laid excepted (`OB40`), seen from at least 15 percent of the ground within a 48 block walk (`OB41`), seen by each attacking team, looking where it walks, within the first 60 percent of its walk from its spawn (`OB42`), and not raised 8 or more blocks over the ground round it with fewer than 40 columns within 4 blocks level with where a player stands at it (`OB50`); every walk these checks take is the one placing the fewest blocks; each finding names the build step whose blocks roof or hide the room. Monuments and cores are asked the same under *Criteria* | no |
| Criteria | on a board the studio built, does every criterion of the catalogue hold (`GET /api/map/{slug}/criteria` lists them, with what each reads and its limits); a failing criterion cites the rule it stands for (`OB40`–`OB42`, `OB50`, `OB51` for monuments and cores, `WL14`, `WL21`, `WL23`, `PL13`, `PL17`) where one does, and names the blocks it fails at. *Reachability*, *Kit reach* and *Dead ground* are criteria here | `PL13`, `EX1` |
| Solid ground | on a map built on over the void, does every spawn, wool source and monument sit over solid ground — `EZ5` | no |
| Build areas | asked of a map read from a world; a drawn map answers under *Criteria* (*no void slit*, *front is crossed*, *straight front covered*). Does every coast reach the build zone beside it — `EZ2` per gap, with its box and width, read off the scan; does the mid build region close the front between the teams — `EZ8` per offered crossing, `EZ9` for a zone short of the front at both ends; *skip* on a map nobody builds over the void on, or one without a Y=0 layer | no |

**Every written map file is read back** (`MapFileReadBack`). A file that changes when it is read, or lacks a spawn
protection, a wool room or the build areas the phases set, is the studio's fault. The export answers 500 and names it.

They are drawn as check rows over a single static top-down picture of the map — real island geometry, the
orbit-filled build bridges, and the spawn and objective nodes in their team and dye colours — which is the
playability question in one image. Every objective gates: a destroyable or core whose approach ground the
spawns cannot reach fails the same check an unreachable wool does. A failed reachability links back to Build, because a bridge is the fix.

**The checks' `exportReady` is not the whole export gate on a sketch-origin map.** The six checks above run
against the stored document and the scanned/cached surface; they do not build a world and so cannot see the
four refusals below, which only fire from `GET /map/{slug}/xml` and `/export` themselves (`OB20` needs no
world and could in principle run here too, but lives with the other three so a caller checks one place for
everything the checks cannot see). A sketch-origin map can therefore pass every check and still 409 at
Export — the honest answer is in *What
it refuses*, not in this table.

**All regions** is the read-only inspect view of everything the generator produced. On an intent map the
shaping steps deliberately do not show a tree — structure is a generated artifact, not a thing to maintain —
so this is where it can be looked at.

**map.xml** shows the generated `map.xml`, segmented into sections picked on the left, and the editor bar's Next
becomes **Export**. It is enabled only when the export gate is open; while it is shut, the step says why in the
first finding's words and points back to *Checks*. Both reads behind the step build the
same world and cost the same half-second, so both say they are working: the document fetch fills the panes
with *Generating XML…*, and the download reads *Exporting…* with the control disabled, which is also what
stops a second click starting a second build.

**Override and export downloads the map though its checks refuse it.** While the gate is shut the step offers it
beside the reason, and the Sketch tool's problem list offers it beside the refusals of a download that was
refused. Both ask `GET /export?override=true`, which builds and writes the world and its `map.xml` as far as
anything can be written. Every refusal rides on the answer as a complaint under its own rule, and `EX10`
leads them, naming the rules that would have stopped it.

**What leaves nothing to write is still refused.** A board too large to build (`SK2`) and a dressing document
that does not parse are refused, because no world comes out of either. An export that cannot be written past
what a refusal found answers the refusals it overrode.

**The XML carries rules no step authors** (`MapStandards`), written at export and never stored: `itemkeep` is
the spawn kit's loadout, `toolrepair` its tools, hunger is off, and `itemremove` is the kit's armour plus the
**clutter the world breaks into**. The world scan records every block id the world holds
(`world_blocks_json`), and the export reads each through `Blocks.NonBuildingDrops`: a block that does not fill its cube — a
flower, a button, a torch, a fence, a stair — drops itself and is removed, and so is every item that is not a
block (seeds from tall grass, saplings and apples from leaves, flint from gravel, string from a cobweb). A full
block dropping itself is building material and stays, and nothing the kit hands out is removed. A world scanned
before the census was recorded has none, and its `itemremove` is the armour alone until the world is replaced.

## Driving it without the UI

An agent authors the intent document and PUTs it. Nothing else in the tool has to be touched.

**From a world built outside the studio:**

```
GET  /api/maps/import-candidates                      → [{folder, slug, region_files}]
POST /api/map/import-folder    {"folder": "voidwatch"} → {slug, islands, monument_candidates, …}
GET  /api/map/voidwatch/islands                        → the island polygons, to tag teams against
GET  /api/map/voidwatch/symmetry                       → the detected mode and centre
POST /api/map/voidwatch/wool-sources  {"bounds": {…}}  → the wool colours actually in the world
GET  /api/map/voidwatch/monument-suggestions?box=…     → the monument candidates, with colours
PUT  /api/map/voidwatch/intent  <the intent document>  → {}
GET  /api/map/voidwatch/preflight                      → {exportReady, findings[], unasked[], log[]}
GET  /api/map/voidwatch/xml                            → the map.xml, or 409
GET  /api/map/voidwatch/xml?override=true               → the map.xml, its refusals as complaints (EX10)
```

**From a map that came through Plan and Sketch**, the intent is already stored: `GET …/intent`, patch the
slices, `PUT` it back. Only patch — a PUT replaces the stored intent wholesale, so a document that omits
`spawns[].piece` or `wools[].entries` deletes the plan's room sizing, and the loss shows up nowhere until the
world is exported.

Two habits make this reliable. **Read the world before writing the intent**: `wool-sources` and
`monument-suggestions` say what colours and capture points actually exist, which is the difference between
authoring a map and guessing at one. And **read pre-flight before the XML**: it asks every gate the export asks, so
`exportReady` says whether `GET /xml` answers the document or 409, and it lists the complaints of a map that exports.

**An export after a pre-flight is not judged again.** What the checks of the stored documents and of the walk answered is
kept with the built world (`KeptAnswers`) and goes when the world goes. A changed layout, intent or places document, and
an export asked past its refusals where one ended the build, is another world. A changed map document is asked anew;
only its authors are left out, since no rule of the walk reads them.

**Ask the playability reads before paying for a build.** `GET /export` is the most expensive call in the
studio — it synthesises the whole voxel world before it answers — so hearing `EX1` from it is hearing, after
the build, something `GET …/traversability` would have said without writing a file. Expensive is relative
rather than long: a 100×140 board carrying some 9,000 ground columns answers in **0.3–0.7 s**, and the cost
tracks the board's area up to `SketchRules.MaxBoardColumns`. The connectivity reads of a board the studio
builds walk that same world, built once and shared with the export and every render (`BuiltWorlds`), so the
first read of a board pays for the build and the reads after it do not — and they wait their turn in the
build queue as a render does (`docs/access.md`):

```
GET  /api/map/voidwatch/traversability   → {connected, isolated[], findings[]}   the walk EX1 refuses on
GET  /api/map/voidwatch/kit-reach        → per wool, reachable with the blocks the kit grants
GET  /api/map/voidwatch/wool-availability → per wool, obtainable at all, and repeatable or once; findings[] for the rest
GET  /api/map/voidwatch/editability      → the per-column grid of what makes each column editable
```

The first three carry `haveLayers` and `editability` carries `hasY0`. **False means the map has no scanned
world**, and every one of these answers over ground: without it traversability reads each spawn and wool as
isolated and the *Solid ground* check is in `unasked`, which says the map has not been scanned rather than
that its design is wrong.

The map that goes with this document is any sketch-origin map in the corpus of built maps. On
`no-blocks-placed-verify` — 2 teams, 4 wools — pre-flight reports 26 regions, 20 filters and 11 apply-rules,
every check passing, and the gate open.

## Where the rest is

The intent document's fields, every route, its body and the codes it fails with are in the schema at
`/api/openapi/v1.json` under the `Configure` tag, and every refusal is in `GET /api/rules`.

## Worked requests

Each request below is posted by a test and served as its route's example in the schema.

```json PUT /api/map/{slug}/intent
{
  "meta": {
    "name": "Voidwatch",
    "created": "2026-08-25",
    "authors": [ { "name": "rockymine", "contribution": "Layout" } ],
    "contributors": []
  },
  "symmetry": { "mode": "rot_180", "centerX": 0, "centerZ": 0 },
  "teams": [
    { "id": "red",  "name": "Red",  "color": "red" },
    { "id": "blue", "name": "Blue", "color": "blue" }
  ],
  "maxPlayers": 12,
  "islandTeams": { "1": "red", "2": "blue" },
  "spawns": [
    { "team": "red",  "point": { "x": 0.5, "y": 10, "z": -60.5 }, "yaw": 0,
      "protection": [ { "points": [[-8, -68], [8, -68], [8, -52], [-8, -52]] } ] },
    { "team": "blue", "point": { "x": -0.5, "y": 10, "z": 60.5 }, "yaw": 180,
      "protection": [ { "points": [[-8, 52], [8, 52], [8, 68], [-8, 68]] } ] }
  ],
  "observer": { "point": { "x": 0.5, "y": 30, "z": 0.5 }, "yaw": 0 },
  "build": {
    "maxHeight": 30,
    "areas": [ { "id": "build-1", "points": [[-30, -70], [30, -70], [30, 70], [-30, 70]] } ],
    "holes": []
  },
  "wools": [
    { "owner": "red", "color": "red",
      "protection": [ { "points": [[-25, -45], [-10, -45], [-10, -30], [-25, -30]] } ],
      "spawn": { "x": -17.5, "y": 10, "z": -37.5 },
      "monuments": [ { "team": "blue", "location": { "x": 12.5, "y": 11, "z": -37.5 } } ] },
    { "owner": "blue", "color": "blue",
      "protection": [ { "points": [[10, 30], [25, 30], [25, 45], [10, 45]] } ],
      "spawn": { "x": 17.5, "y": 10, "z": 37.5 },
      "monuments": [ { "team": "red", "location": { "x": -12.5, "y": 11, "z": 37.5 } } ] }
  ]
}
```

```json POST /api/map/{slug}/wool-sources
{"bounds": {"min_x": 0, "min_z": 0, "max_x": 16, "max_z": 16}}
```

## Limits

**Kits cannot be edited.** Every generated team gets the fixed Standard preset, its blocks and tools following
the build mode, and the intent carries no kit field at all. The one kit statement in the studio is a spawn's `kit` field on the entity routes
(`flow.md`), naming which kit it grants, and nothing anywhere authors what a kit *contains* — that is the author's decision rather than
a gap, so a map wanting different starting gear is finished outside the studio.

**Water lanes cannot be authored here, and are invisible even when present.** The Buildable-layer step draws
`build.areas` and `build.holes` and nothing else, so a lane compiled in from a plan does not render. It does
survive, though, and that is worth knowing: measured on the example intent above, adding a `waterLanes` rect
reads back verbatim after a save and generates a `water-lanes` region beside the other named ones — the tree
goes from eight to nine — while nothing anywhere in the tool shows it. No tool authors a lane: one arrives only in a compiled plan's intent.

**The buildings are not choosable.** Spawn points, wool sources, their protections and their rooms are all
placed here, and on a plan-built map each of them gets a stamped shell at export — a spawn building, a wool
cage. Which shell that is comes from the room styles bound in the **Sketch** tool's Palette phase, and Configure
offers no control for it.

**Opening a corpus map does not make it configurable.** Any map in the database can be opened, but a corpus
map has no intent: the phases show empty slices, nothing is pre-filled, and there is no path that derives one
from an existing `map.xml`. Configure authors an intent; it does not read one back out of a finished map. A
corpus map's XML is read through `GET /map/{slug}/xml` and its document changed through the entity routes
(`flow.md`); no tool surfaces either. That gap is exactly what the intent model
closed for new maps.

**Nothing here judges how a map plays.** The checks ask whether the document is well-formed, whether placements stand on ground, and whether the objectives are reachable. Whether the map is
any good to play is a human's.
