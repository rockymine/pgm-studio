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

## The intent document

`MapIntent` (`src/PgmStudio.Pgm/Authoring/MapIntent.cs`) is the typed model; the wire form is camelCase JSON.
Every slice is optional, and **null means "leave it alone"** rather than "empty" — a map with no cores has a
null `cores` and nothing about cores is generated or cleared.

**Every play piece carries an `id`,** each spawn, wool, destroyable, core, build area, water lane, iron cube,
approach wall and defence chest, unique among them, and it is what addresses one piece wherever one is meant (`PlayIds`). An
intent stored with a piece that states none is given one from what names the piece: `spawn-{team}`,
`wool-{owner}-{color}` (or `wool-{owner}` with no colour), `destroyable-{owner}`, `core-{owner}`, the same words
the sketch names a room's shape by, and `build-{n}`, `water-lane-{n}`, `iron-{n}`, `wall-{n}`, `chest-{n}` by the piece's
place in its list, numbered `-2`, `-3`… where two would share one. An id stated is kept as stated, and two pieces stating one id are refused **409**
`RQ5` with nothing stored.

| Slice | Holds |
|---|---|
| `meta` | name, `created` (`yyyy-mm-dd`), authors, contributors — an account (a `uuid`) or a pseudonym (a bare name) |
| `symmetry` | the confirmed mode and centre; drives orbit-fill |
| `teams` · `maxPlayers` | the teams to generate and the shared per-team cap |
| `islandTeams` | island id → team; an authoring aid, read by the spawn step, not by the generator |
| `spawns` | per team: an `id`, the point, the yaw, and the protection zone as a union of rects |
| `observer` | the `<default>` spawn — where spectators and pre-match players stand |
| `flags` | The flags (`docs/pgm/flags.md` §7–§8): a name, the `team` defending it or none, a `color`, the `posts` it stands at (`at`, `name`, `yaw`), a `pointsRate`, the `carrier` — `lowered` to `carrierHearts` (6), `absorption`, `boost` to `carrierHearts`, or `none` — a `recoverTime` and, on a team's flag, the `net` box its team captures in and when it may `capture` (`anytime`, or `home` — only while its own flag stands at its post). A flag nobody owns is King of the Flag's, pays 1 a second and lowers its carrier, and its posts fan by position; a team's flag is Capture the Flag's, takes its team's colour, pays on capture, and fans by team |
| `scoreBoxes` | The score boxes (`docs/pgm/score-boxes.md` §4): per box the `team` it scores for, the inclusive `box` it covers, the `points` it pays (1) and whether it sends its scorer `home` (true). Owned by a team, so they fan by team; the Score phase states them |
| `zones` | Zones the author states (`docs/pgm/zones.md` §3): per zone an `id`, the `area` rects, an optional `team`, who may `enter` (`anyone`, `team`, `nobody`), whether a block may be `place`d or broken (`break`), whether a player inside may come to `harm`, and a `kit` given inside. A team's zone fans by team, one with no team by position; no Configure phase states them yet |
| `build` | `maxHeight`, the buildable `areas` and the no-build `holes` cut out of them, and the `mode` a player builds under: `void` builds anywhere but over the void outside what is left, `never` places and breaks nothing, `only` places and breaks the named `materials` and nothing else. Absent, a board with a wool, destroyable or core is `void` and any other is `never` |
| `wools` | per wool: an `id`, owner, colour, room rects, the source point, its `supply` (`spawner`, or `chest` for a chest of the wool the world already holds there; absent reads as a spawner), and one monument per capturing team |
| `cores` | per core: an `id`, owner, anchor, the casing's measurements, and `leak` |
| `destroyables` | per destroyable: an `id`, owner, name, anchor, its shape, what it is built of and its float |
| `shops` | per shop: an id, a name, its categories, and per icon the stack, every payment it costs and the action buying it triggers. The keeper says what it is called and what mob it is; where it stands is derived, one per shop at every team's spawn, unless it names a block or a region of its own (`docs/pgm/shops.md` §9). **The tool has no step for these** (`TC9`): they are stated through the API, carried here, and projected like any other slice |
| `spawners` | per generator: an id, the block it drops into, how near a player must be standing, how much ground around it is kept from being built in or dug out, how long between drops, how many may lie uncollected and what it drops. What mints the currency a shop is priced in, since a spawn kit and the kill reward derived from it are the only other item sources a generated board has; the three regions and the one `never`-build rule over them are minted from the id (`docs/pgm/shops.md` §10) |
| `controlPoints` · `scoreLimit` | per capture point: name, anchor, pad size, what holding it pays, how long it takes and whether it is held or touched (`captureMode`) — and the score the match ends at, which the Match phase states. Owned by nobody, so unlike every other objective they carry no team. **Configure has no step for the points** (`TC7`): the Sketch's Layout step places, moves and tunes them, and a map that comes in by import states them through the API (`docs/pgm/control-points.md` §9); they are carried here and projected like any other slice |
| `killPoints` | what a kill pays the killer's team (`docs/pgm/match.md` §7). A board whose kills pay is a team deathmatch, an objective in its own right, and ends after ten minutes where it states neither limit; the Score phase states it |
| `timeLimit` · `respawn` · `lives` · `rage` · `killHeight` | how the match ends and how the dead come back (`docs/pgm/match.md` §7): a time limit's `duration` and the `result` that decides it then, the respawn `delay` and whether it is `auto` or lets the dead `spectate`, the lives a blitz gives, whether every hit kills, and the height a player falls into the void below. Map-wide, so nothing fans. The Match phase states them |
| `waterLanes` | the late-opening gaps — carried, never authored here (below) |
| `structures` · `spawns[].piece` · `wools[].piece`/`doors` | written only by the plan compiler; consumed by the world export |

**Map identity is half derived and half stated.** `MetaGenerator` writes the version (`1.0` — a map's first
version; it moves only once a server has loaded the map) and the phase
(`development` — every map the studio authors is one; a map is promoted by the server that serves it, not by
the tool that drew it), and derives the `<gamemode>` elements and the objective line from the objective slices
the intent actually carries. What it cannot derive is the map's name, its people and its **creation date**: an
intent stating no `meta.created` produces a map with no `<created>` element, because a date nobody stated is
not a fact about the map.

Here is a complete hand-authored intent — enough to generate a two-team CTW map, and the shape an agent
writes:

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
      "protection": [ { "minX": -8, "minZ": -68, "maxX": 8, "maxZ": -52 } ] },
    { "team": "blue", "point": { "x": -0.5, "y": 10, "z": 60.5 }, "yaw": 180,
      "protection": [ { "minX": -8, "minZ": 52, "maxX": 8, "maxZ": 68 } ] }
  ],
  "observer": { "point": { "x": 0.5, "y": 30, "z": 0.5 }, "yaw": 0 },
  "build": {
    "maxHeight": 30,
    "areas": [ { "id": "build-1", "minX": -30, "minZ": -70, "maxX": 30, "maxZ": 70 } ],
    "holes": []
  },
  "wools": [
    { "owner": "red", "color": "red",
      "protection": [ { "minX": -25, "minZ": -45, "maxX": -10, "maxZ": -30 } ],
      "spawn": { "x": -17.5, "y": 10, "z": -37.5 },
      "monuments": [ { "team": "blue", "location": { "x": 12.5, "y": 11, "z": -37.5 } } ] },
    { "owner": "blue", "color": "blue",
      "protection": [ { "minX": 10, "minZ": 30, "maxX": 25, "maxZ": 45 } ],
      "spawn": { "x": 17.5, "y": 10, "z": 37.5 },
      "monuments": [ { "team": "red", "location": { "x": -12.5, "y": 11, "z": 37.5 } } ] }
  ]
}
```

Read against the model, three things in it are worth naming. **A protection zone and a wool room are both
unions of rectangles**, not single boxes, because a real footprint is often L-shaped; a one-rect list is the
common case and the format tolerates a legacy single object on read. **`owner` is the defending team** on a
wool, a destroyable and a core alike — the team that must stop it being taken — while a wool's `monuments`
name the teams that capture it, one each, which on a two-team map is the other one. And **a wool's `color` is
optional**: left empty it takes the owner team's colour.

**A step overwrites only what it owns.** The plan compiler writes keys no Configure step models — a spawn's
`piece` and `iron`, which size the stamped spawn room and place its renewable ore; a wool's `piece` and
`doors`, which size the cage and cut its doors — and rebuilding an entry from the fields a step knows about
would delete them silently, showing up only in the exported world. So each step starts from the entry it is
replacing and carries the rest through (`IntentSlice`). The same mechanism is why a slice the tool has no UI
for survives a save untouched.

### Symmetry and the orbit

When `symmetry` is set, the generator **orbit-fills by default**: the author defines one team's unit and
`SymmetryExpander` rotates or reflects it onto the others before projection, mapping orbit positions to
`teams` in list order. That is why the steps below talk about placing team 0's spawn and getting the rest —
the mirrored copies are generated, listed read-only with a *Copy* badge, and not separately editable. With
no symmetry the intent passes through as authored and every team's units must be stated explicitly.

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
and is the subject of *What it refuses* below.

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
leaves out floor markers and `BlockRoles.WalkedThrough`: plants, torches, redstone, signs, plates, rails,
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

A plan-built map arrives with **no** symmetry in its intent — the plan compiler leaves it empty — so this step
is where a generated map's symmetry is confirmed, not merely reviewed. **Storing the map's source again
replaces it**, along with the island tags from the next phase: `PUT /map/{slug}/source` stores the intent the
source states, and an intent compiled afresh from a plan carries no symmetry and only the island tags the
compile assigned. Since the World phase's gate is exactly the presence of a confirmed symmetry, a map stored
that way re-locks the rail behind it until the step is walked once more.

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

### Build — Build ceiling · Build regions

**Build ceiling** is the world y above which nothing may be placed, set on a side-view of the terrain or typed,
and left empty there is none. **Build regions** draws the over-void bridges as `areas` and the no-build cutouts as `holes` with the
rectangle tool. The islands' own terrain needs no rectangle — it is buildable through the void filter — so
what is drawn here is the crossing: the places a player may bridge a gap. The generator unions the areas,
subtracts the holes as a complement, and wires the void enforcement over the result (`not-build-area`,
`block-place=block-place-void-filter`, which is `not(void)`). Under the map's symmetry every rectangle has its
images, which the list shows beneath the drawn ones with a *Copy* badge and the canvas draws as ghosts; only
the drawn ones are stored, and the generator orbits them as the step shows.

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
y=0 or a build region over them; how PGM reaches the answer is `../pgm/filter-region-wiring.md`.

**A coast has to reach the build zone beside it, and `EZ2` says where one does not.** A bridge is placed
against a block, so the first column out from a coast has to take one. A strip of void between a coast and a
zone that nobody may build across leaves the zone in sight and out of reach, and the zone grid shows nothing
wrong, since the ground and the zone both read editable. The typical case is a coast reshaped away from the
straight edge a zone still stands on. `BuildZoneGap` reads the zone grid's own y=0 layer — on a drawn map the
scan rasterized from the layout as it stands now, on a map read from a world its scan — along the four axes
from every column with a block at y=0, up to ten columns out, and gathers the void it crosses on the way to a
buildable column into 4-connected patches.

**Three kinds of patch are not a gap, and a patch is raised only when it is none of them.** A patch whose every
column holds a block above y=0 is standing ground with no floor under it, which `EZ1` names. A patch the
island encloses — its void never reaches the edge of the zone grid without crossing ground or a zone — is a
bay when it reads as meant: a near-perfect rectangle (its hole fills 90 % of its box) at least 5 blocks on its
short side, or any hole at least 8. An open patch is the zone's corner when the zone stands at most 4 blocks
past the flank of the land at the grid's rim, measured across the zone along its edge; or when it has at most 9
columns and touches the zone only on a side that faces no land across it, or lies against a zone that lies on
land. A slit one block wide closed by ground at both ends is enclosed, so it is never a corner, and it stays a
gap. Each raised patch carries its box and its width, measured across each run as the shorter of the run and
the patch's thickness across it, so a one-row patch along a coast is one block wide. The fix is a build zone
over the gap, extended or added to overlap the island, and never undoing the coast edit, which is the author's
shape.

This is the phase the *Checks* step sends an author back to, because an unbridged gap is what breaks the map.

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
*Reassign the objectives* brings them along (`ObjectiveTeams`). Every intent save carries the same reading as
complaints (`WoolTeams.Check`): `OB34` for a wool without exactly one monument for each team but its defender, and
`OB35` for a wool or monument on another team's island. Of the Export checks, *Wool monuments* asks `OB34` of the
composed map and *Wool islands* asks `OB35`.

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

**Checks** asks the Xml and Walk stations the export asks (`docs/refusals.md`), over the document the export
composes, beside three checks of the scan, and reports whether the map can be exported. A station gate that
refuses blocks the export, as it blocks the export itself; every other finding advises:

| Check | Asks | Blocks export |
|---|---|---|
| Gamemode | is every declared gamemode one PGM has — `OB20` | yes |
| Flags | on a map read from a world, does every flag start where the scan stands a banner — `OB36` | yes |
| A map | a spawn, a team where there is an objective, every stated piece carried, every shop reference defined — `EX2`–`EX4`, `SH1`; a destroy map's mode ladder and a capture point's `required` and score — `OB26`–`OB28` | `EX2`–`EX4`, `SH1` |
| Wool monuments | does every wool have a monument, and one for each team but its defender, against the intent the document was composed from — `OB34` | no |
| Map file | codec parity — does the document survive XML ↔ dict with nothing lost — `EX7` | yes |
| Regions | does the written map read back with the regions the phases set — spawn protection, wool rooms, build areas — `EX8` | no |
| A spawn per team | does every team the map declares have a spawn naming it — `EX9` | no |
| Reachability | can every spawn and objective — wool, monument, core, capture point, flag post, score box — be reached on foot, across terrain and, where players build, build geometry — `EX1` | yes |
| Kit reach | does each team's kit pay for the bridge to every wool it captures — `OB39` | no |
| Dead ground | is there ground a player stands on that nobody may edit — `EZ1` | no |
| Solid ground | on a map built on over the void, does every spawn, wool source and monument sit over solid ground — `EZ5` | no |
| Build areas | does every coast reach the build zone beside it — `EZ2` per gap, with its box and width, read off the scan (on a drawn map, the layout as it stands now); *skip* on a map nobody builds over the void on, or one without a Y=0 layer | no |
| Wool islands | do the wool and each monument stand on the islands of their teams — `OB35` (*Objectives follow the islands*, above) | no |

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

**The XML carries rules no step authors** (`MapStandards`), written at export and never stored: `itemkeep` is
the spawn kit's loadout, `toolrepair` its tools, hunger is off, and `itemremove` is the kit's armour plus the
**clutter the world breaks into**. The world scan records every block id the world holds
(`world_blocks_json`), and the export reads each through `BlockDrops`: a block that does not fill its cube — a
flower, a button, a torch, a fence, a stair — drops itself and is removed, and so is every item that is not a
block (seeds from tall grass, saplings and apples from leaves, flint from gravel, string from a cobweb). A full
block dropping itself is building material and stays, and nothing the kit hands out is removed. A world scanned
before the census was recorded has none, and its `itemremove` is the armour alone until the world is replaced.

## What it refuses

**Each phase gates the next**, and the gate is the presence of its slice rather than a form validation:
Identity needs a name and one author, World a confirmed symmetry, Teams a non-empty team list, Build
a build slice. The objective phases share **one** gate — the map needs *an* objective, of any kind — so a DTC
map is never held up by an empty wool slice and a CTW map is never asked for a core.

**A person stated under something that is not a name refuses the write.** `PUT /map/{slug}/intent` answers
**400** `RQ1` for an author or contributor whose name is empty, past thirty-two characters, carries two
spaces in a row, or holds a character outside letters, digits, spaces and `.,-_'`, with `field` naming the
person — `meta.authors[0].name` — and no part of the write happening. A name Mojang cannot answer for is not
this: that is a pseudonym and it stores. The refusal exists because the alternative is a 200 that quietly
credits fewer people than the author listed, which nothing downstream can notice.

**The export gate is the pre-flight's two stations.** `GET /api/map/{slug}/xml` asks the Xml and Walk stations
the pre-flight asks (`docs/refusals.md`), and answers **409** under the first gate that refuses: the map file not
reading back (`EX7`), a place nobody reaches on foot (`EX1`) with the isolated points named, and the gates below.
Both the preview and the download are blocked by it. A map with no stored intent — a corpus map — is asked only
its gamemode, because there is nothing else to pre-flight.

**And the export gate asks whether the document is a map at all, and whether anyone is playing it.** Every other check it runs quantifies over a
collection — a goal standing in void, a prop crowding one, spawn and wool points reaching each other — so a
board with nothing on it satisfies all of them, and two authoring-trial boards exported a ten-line `map.xml`
with no team, no spawn and no objective while every stage answered 200. **EX2** refuses a document declaring no
spawn of any kind, team or observer: nobody can enter it. **EX3** compares what the resolved intent states
against what the document carries and refuses when a kind went in and did not come out — the harder failure of
the two, because those boards' plan carried two spawns and two destroyables that were lost somewhere between
the plan and the export, which no gate reading one side alone can see. **EX4** refuses a map that states an objective and no team:
the three gamemodes the studio authors — CTW, DTM, DTC — are played by teams, so something to win with nobody
to contest it is not a map, and that one is the author's ruling rather than arithmetic. It is asked of the
objectives rather than of the `<gamemode>` element, which is derived from exactly those three lists and which
PGM does not read to decide what runs (`OB7`); a board with no objective at all is not asked, because that is
unfinished rather than wrong and `PL3` already says it as a complaint.

EX2 applies to every intent-authored map, EX3 and EX4 wherever the objectives have been written; a corpus map
is exempt from all three, because 281 of the 1,616 maps in the two corpora declare no team and an FFA map with
none is not a broken map.

**A flag must start on a banner the scan found.** On a map read from a world, `GET /api/map/{slug}/xml` answers
**409** `OB36` for a flag whose starting post — the composite's `fallback`, or its first post — stands where the
world scan found no banner, naming the flag and the block, since PGM refuses to load a flag with none
(`docs/pgm/flags.md` §2). A world scanned before banners were read has none on record and is scanned again. A
plan-built board stands its own banners, so it is not asked.

**A sketch-originated map's export also gates on its dressing document.** `DressingJson` reads every placed
prop rather than reading what it can and dropping the rest — a document that fails to parse anywhere (an
unrecognized `kind`, a field of the wrong shape) refuses the whole export rather than shipping the map with
fewer props than it was asked for, since a bare board built from a document that quietly lost its dressing is
worse than a refusal naming what broke. `GET /api/map/{slug}/xml` and `GET /api/map/{slug}/export` both answer
**422** `{error, rule: "DR-DOC", message, subject, field}` — `subject` names the prop (by id, or by its position
when it never got far enough to have one), `field` names the property inside it, and `message` reads as one
sentence naming both, e.g. *"prop 'field-road' (#1): field 'kind' names kind 'boulderr', which is not one of
stroke, fluid, tree, boulder, flora, house, chest, cloud, schematic."* A prop's own enum fields (`style`, `form`) are read
case-insensitively, so this never fires on a case difference — only on a `kind` the reader does not know, a
`kind` missing outright, or a field of the wrong JSON shape (`docs/tools/sketch.md`'s Decoration section).

**Which gate runs does not depend on which door the caller came through.** A sketch map's whole chain —
`OB20`, `SK2`, `OB17`, `EX1`, `EX2`/`EX3`/`EX4` — is inside `MapExportComposer.BuildAndCompose`, so the
headless driver, which links that method and speaks no HTTP, is judged by exactly what `GET /export` is
judged by. The traversability judgement is asked there over the world **this build** writes rather than
over the segments the last `sketch/finish` stored, which is the same reason `OB17` is: a subtract cut, a
modifier or an edit after the finish each move where ground is without re-entering that stage. It is the
world and not the terrain the build stood on — a house is walked round and over, not through, a tree's trunk
is solid, and a pool of lava is crossed a block a column where the document lets a block be placed over
ground at y=0, and is a wall where it forbids one.

**The gate cannot open on a map with no scanned world.** Without a world there are no surface or `y=0`
columns, so *Solid ground* reports *skip* and *Reachability* has no walkable ground to connect anything
across — every spawn and wool reads as isolated whatever the build areas say. Measured on a hand-authored
intent with no world: *Map file* and *Regions* pass, *Solid ground* skips, *Reachability* fails on both spawns, and
`GET /xml` answers 409. Configure writes the XML for a world that exists; it cannot author one in a vacuum.

**Every export checks its declared `<gamemode>` first, regardless of origin.** `MapExportComposer` reads the
document's own `gamemode` list before anything else on either leg — no world, no resolved intent, nothing
sketch-specific — and answers **409** with an `OB20` finding the moment one of the author's own
ids falls outside PGM's closed enum (`destroyables-and-cores.md` §1, `OB7`, which states it in full: PGM
parses `<gamemode>` as a repeated element and fails the whole map to load on the first id `Gamemode.byId`
cannot resolve). The studio's own generator never writes an id outside that set; the check exists for a
hand-edited label or a corpus-derived one the export would otherwise ship straight into a load failure.

**A sketch-origin map's export answers two more 409s, from `MapExportComposer` itself rather than from
pre-flight.** They exist because `BuildAndCompose` already builds that map's world and holds its resolved
intent, so it can ask them against the ground the rasterizer actually produced instead of the plan's
rectangles — the case a subtract cut, a modifier, or a post-compile sketch edit opens, none of which
re-enters the compile gate, and the case a map begun in Sketch never reaches at all.

- **`OB17`, `OB30` and `OB31` — objective placement**, asked again here the same way the compile gate asks it
  (`ObjectivePlacement.Check`, `destroyables-and-cores.md`): a destroyable or a core may not overhang the
  void (`OB17`), or reach into a spawn's or a wool room's frame (`OB30`), and a wool monument may not stand
  over the void (`OB31`). `POST …/sketch/columns` asks the same read
  (`MapExportComposer.CheckGoalPlacement`) of the same build and answers it as a **complaint**, so an author
  hears it while drawing rather than at the door.

- **`OB24` — two goals built into the same blocks**, asked over the resolved boxes and therefore only here:
  a plan reads two placements at two coordinates and the volume around each is the stamper's to settle. The
  cause is nearly always the symmetry rather than the author's hand — a goal occupies its own position *and
  every image of it*, so a second goal drawn where the orbit maps the first lands inside it, and nothing
  earlier looks wrong. A destroyable stamped inside a core is one structure serving two objectives: breaking
  either is breaking the other. The finding names both goals and the two boxes that overlap.

**`OB19` is not among them any more.** A tree, a boulder or a building inside a goal's clearance is
**declined** by the dressing pass — the prop is not in the world, the finding names it and carries the
prop's id, and the map exports. The author's ruling is the reason: `OB17` indicts the objective itself and
there is nothing to drop, while `OB19` indicts a prop, and a prop is removable. It reaches a caller the way
every other decline does — `warnings` from `POST …/sketch/columns`, `Pgm-Warnings` from `/xml` and
`/export`, and `region/dressing-report.json` inside the zip. Ground cover is still exempt: only a placed prop
is turned away.

`OB18` briefly refused a kit/material mismatch as an unwinnable goal (an obsidian destroyable
against an iron pickaxe); the premise was false — an iron pickaxe breaks obsidian, it just does not drop it,
so the mismatch made a raid slow, not impossible — and the refusal was removed (`destroyables-and-cores.md`
§8). `TeamsGenerator` still pairs the generated kit's pickaxe to the goal's material, which is why the case
is rare in practice, but a hand-edited kit that leaves the pairing off no longer blocks export.

Each answers the one refusal envelope — `{error, message, findings[]}`, `docs/refusals.md` — the gate named in `error` and the fault in the findings
(every declared id PGM's enum did not recognize) and `findings` for OB17, one per goal, each carrying its own
`rule`/`message`/`subjects`. Neither applies to a map with no stored sketch layout: they read the sketch's own
rasterized ground, which only a sketch-origin map carries.

**Import refuses a folder with a `map.xml`** (422), a non-allowlisted host (403), an archive with no
`region/*.mca` (422), and a slug already taken (409).

## The API

Every endpoint is rooted at `/api`; a read is open to anyone and a write needs someone who may edit the map
([`docs/access.md`](../access.md)), which is what the 401 and 403 no row repeats are. A route that builds a world waits its turn in the build queue and answers 429 when it cannot, which no row repeats either. The striking thing about the list is how little of it
writes: apart from the import and one island toggle, **Configure has exactly one write** — the intent PUT.

**The one write**

| Endpoint | Body | Answers | Fails with |
|---|---|---|---|
| `GET /map/{slug}/intent` | — | the stored intent, or an empty one | 404 unknown map |
| `PUT /map/{slug}/intent` | the whole intent | `{}` — projects it onto the map's document and stores both; an intent the projection refuses is not stored, so a map never holds an intent its document did not take; `warnings` carries any field the intent reader has nowhere to keep (`RQ3`), which is a slice the author stated and the map will not carry. An `If-Match` names the **intent's** revision, which is what `GET …/intent` answered; the projection that follows rewrites the map and is not guarded by it | **400 `RQ1`** a field the binder cannot read (`modes[0]` posted as a word where `modes` takes objects), `field` naming its path and nothing stored · a person named something that is not a name, `field` naming them · a room stating a `footprint`, whose building is its `house`, or a `house` with no wing, a wing that is not two corners, or a style of its own that does not read, `field` naming it · **409 `RQ5`** a stale `If-Match`, or two play pieces stating one `id` · 404 · 422 the stored map will not carry the projection, **`OB32`** a wool stating two monuments for one team, or **`OB33`** on a map read from a world, a monument whose block is solid or touches no block, nothing stored |
| `GET /map/{slug}/intent/pieces` | — | `[{id, kind, color, minX, minZ, maxX, maxZ, carried}]` — every play piece where the Sketch tool draws it, the symmetry's images included, at the rectangle the move below reads it as standing on | 404 unknown map |
| `POST /map/{slug}/intent/pieces` | `{kind, minX, minZ, maxX, maxZ, team?}` | `{id}` — adds one play piece and every orbit image of it, as the Sketch tool's Layout step places it (`docs/tools/sketch.md`) | 400 `RQ1` · 404 · 409 · 422 |
| `PATCH /map/{slug}/intent/pieces/{id}/settings` | `{key, text?, number?, flag?, alone?}` | `{}` — sets one of a piece's settings: a goal's name and structure, a wool's colour, a spawn's facing, a control point's pad and capture, which of a piece's stamps run (`docs/tools/sketch.md`) | 400 `RQ1` · 404 `RQ4` · 409 · 422 |
| `PUT /map/{slug}/intent/pieces/{id}/house` | `{house: {wings, style?, chests?, monuments?}, alone?}` | `{}` — sets a spawn's or a wool room's house whole, the room's wing first, and carries it to every image of the room's unit through the symmetry step, a wing's ridge turning with a quarter turn and every stated cell taken to its image; `style` absent wears the map's room style and `null` stands no building; `chests` (a wool room) and `monuments` (a spawn room, in the order its captured wools take them) are `[dx, dz]` cells from the first wing's lowest corner, absent where the room derives them | 400 `RQ1` no wing, a wing that is not two corners, the room's point outside its wing, a cell that is not `[dx, dz]`, or chests on a spawn or seats on a wool · `WX2` a wing under 4 blocks across · `WX12` a wing outside the room's region · `WX15` a cell off the floor inside the walls or on the pad · `WX16` two cells on one · `WX17` fewer seats than the wools the team captures · 404 `RQ4` · 409 · 422 |
| `GET /map/{slug}/intent/pieces/{id}/interior` | — | `{corner, floor, pad, chests, monuments, seated, stated}` — the chests and monument seats a room is built with, each `[dx, dz]` from `corner`, the first wing's lowest corner `[x, z]`; `floor` and `pad` are `[minDx, minDz, maxDx, maxDz]` from it, max-exclusive; a wool room answers its `chests` and a spawn room its `monuments`, `seated` is how many wools the room seats, and `stated` false where its house states none, the cells then being the ones it derives | 404 `RQ4` |
| `GET /map/{slug}/intent/pieces/{id}/doors` | — | `{doors: [{edge, x?, z?}], stated}` — the doors a spawn's or a wool room's house is cut with, in order; `stated` false where the room states none, a spawn then opening on the wall its yaw leans into and a wool on the side of its region its ground gives it | 404 `RQ4` |
| `PUT /map/{slug}/intent/pieces/{id}/doors` | `{doors: [{edge, x?, z?}], alone?}` | `{}` — sets a room's doors whole, each the way its wall faces and the point on that wall it is centred on, or no point for a door centred on its wall, and carries them to every image of the room's unit through the symmetry step | 400 `RQ1` no door, an edge that is not `-z`, `+z`, `-x` or `+x`, half a point, or a point outside the room's region · 404 `RQ4` · 409 · 422 |
| `PUT /map/{slug}/intent/pieces/{id}/line` | `{points, alone?}` | `{}` — runs an approach wall through its corners, `[[x, z], …]` on block corners, and every image of its unit through them carried by the symmetry step (`docs/tools/sketch.md`) | 400 `RQ1` · 404 `RQ4` · 409 · 422 |
| `DELETE /map/{slug}/intent/pieces/{id}` | `?alone=true` | `{}` — takes one play piece and every orbit image of it out | 404 `RQ4` · 409 · 422 |
| `PATCH /map/{slug}/intent/pieces/{id}` | `{part?, minX, minZ, maxX, maxZ, alone?, wing?}` or `{part?, turn, alone?}` | `{}` — moves one play piece, and every orbit image of it, where the Sketch tool dragged it, or turns a room or an area in place, then stores and projects exactly as the whole-intent `PUT` does. `id` is the piece's id: a spawn, a wool, a destroyable, a core, a control point, a build area, a water lane, an iron cube, an approach wall, a defence chest, `observer`, or a room's id with `-marker` after it for the room's point — where its team arrives or its wool is dispensed — which moves alone, by whole blocks, inside the room's building or, where none is stated, its region. `part` is absent for the piece itself, the room's own region word (`spawn`, `woolRoom`) for the same, or `building` for the house on a room's region, whose wing `wing` names, counted from 0, the whole house moving with it — a wall's corners are set by `PUT …/intent/pieces/{id}/line`; moving a room's **region carries the room seated on it** — the marker, the building, the iron, the entry interfaces — and moving a goal moves its anchor, its rectangle being the structure centred there; an iron cube, a wall, a chest and the observer move by whole blocks. A placed span differing from the standing one **resizes** a room's region, a control point, a build area or a water lane: a room keeps what stands on it at the same fraction across it, a control point takes the longer side as its size centred where the rectangle is, every image takes the image of the new rectangle, and a building or a goal refuses a span other than its own. `turn` is quarter turns clockwise seen from above, negative the other way, about the middle of the region — which carries everything on it and turns the doors and the yaw — or of the building alone, or of a build area or water lane, and turns a defence chest the way it fronts; a region whose sides differ by an odd number of blocks is shifted the half block that keeps it on the grid. Every piece of the same kind sharing the piece's stamp is an image of one unit and moves by the displacement turned through the symmetry, turning the same way under a rotation and the other way under a reflection; `alone` moves or turns the named image without the others, and a piece with no stamp — one whose stamp the intent no longer states — always moves alone, except a build area or water lane, whose images are the areas standing where the symmetry carries it. The symmetry is the intent's, or where it states none the board's from the sketch's setup | **400 `RQ1`** a body stating both a rectangle and a turn or neither, a building or a goal placed at a span other than its own, a resize off the block grid or a resized room's marker outside its wing, a control point resized under 3 or over 15 blocks, a region stated as several rectangles, a piece with no such rectangle, a piece that moves by whole blocks moved off them, a piece that is not a room, an area or a chest turned — a goal and a control point state no facing — a `part` the piece does not have, a room's point carried outside its room on any image · **400 `WX12`** a building carried or turned off its region on any image · **400 `WX2`** a region resized under 4 blocks across, or a wing of it under 4 · **400 `ST10`** a region resized over 20×30 · **404 `RQ4`** the id names no piece · **409 `RQ5`** a stale `If-Match` · 422 the stored map will not carry the projection |

**Getting a world in**

| Endpoint | Body | Answers | Fails with |
|---|---|---|---|
| `GET /maps/import-candidates` | — | the importable folders: `{folder, slug, region_files}` | — |
| `POST /map/import-folder` | `{folder, slug?}` | the slug and one count per kind of feature row the scan wrote — creates the row and scans into MariaDB | 400 `RQ1` · 404 `RQ4` no such folder · 409 `RQ5` slug taken · 422 `IM6` it is a map already · 422 `IM5` no `.mca` |
| `POST /map/import-url` | `{url, slug?}` | the same, fetched server-side | 400 `RQ1` · 403 `IM1` host · 413 `IM3` too large · 415 `IM4` not a zip · 422 `IM5` no region · 502 `IM2` the host did not serve it |
| `POST /map/{slug}/import-url` | `{url}` | the same counts, for a world fetched the same way and read over the scan of a map that was imported: the map keeps its slug, its intent and its document, and a refused or failed import leaves it the world it had | 400 `RQ1` · 403 `IM1` host · 404 `RQ4` · 409 `IM7` a sketch map, or a map whose world sits in a corpus folder · 413 `IM3` · 415 `IM4` · 422 `IM5` · 502 `IM2` |
| `POST /map/{slug}/scan-world` | — | the same counts, over a world already on disk: re-reads `<root>/<slug>/region` and rewrites the map's feature rows. What `import-folder` runs at the end, reachable on its own for a world that changed | 404 unknown map, or no world folder for it under the configured roots |
| `GET /map/{slug}/scan-summary` · `/islands` · `/symmetry` | — | the detection brief, the island polygons, the detected symmetry | 404 |
| `PATCH /map/{slug}/symmetry` | `{status, confirmed_type?, centre?}` | confirms or rejects what was detected — `confirmed` or `none`, with an optional override of the mode and centre | 404 |
| `GET /configure/{slug}/state` · `PATCH /configure/{slug}/exclude-island` | `{island, excluded}` | the scan config; excluding re-runs symmetry without re-scanning | 404 |

**Reading the world while authoring.** These read the built world rather than a posted document, so all but
one are `GET`. The exception is `wool-sources`, whose body is the rectangle to look inside, **nested under a
`bounds` object**: `{"bounds": {"min_x": 0, "min_z": 0, "max_x": 16, "max_z": 16}}` — the `bounds_2d` every
other surface answers, spelled the same way. It is posted rather than queried because a box does not fit a
query string legibly. The refusal names the object as well as its corners, because a caller who sent the
four flat and a caller who sent none at all otherwise read the same sentence back; a `bounds` present and
short of a side says so as well.

```json POST /api/map/{slug}/wool-sources
{"bounds": {"min_x": 0, "min_z": 0, "max_x": 16, "max_z": 16}}
```

| Endpoint | Answers |
|---|---|
| `GET /map/{slug}/column-floor?x=&z=` | the floor a marker seats on — what makes a placed point land on terrain. `{y: null}` where the column has no segment data |
| `GET /map/{slug}/block-seat?x=&y=&z=` | whether one block can hold a thing placed into it: `clear` that nothing stands in it, `pedestal` that something stands directly under it, `scanned` that the column was read at all. What the Wool monuments step says its verdict from |
| `GET /map/{slug}/segments[?axis=&xmin=&xmax=&zmin=&zmax=]` | the vertical section through the world along one axis — what the side view draws. 404 when the map has no segments |
| `POST /map/{slug}/wool-sources` | wool colours and their source clusters inside a drawn rectangle |
| `POST /map/{slug}/resources` | the iron, gold and diamond blocks — optionally inside a drawn rectangle, the same `bounds` object — and how many of them a declared `<renewable>` already covers |
| `GET /map/{slug}/wool-suggestions` | the wool colours the **world** holds that the intent has not declared as objectives: the gap between what was built and what was stated |
| `GET /map/{slug}/monument-suggestions?box=&style=` | scored monument candidates in a box, each with its colour, confidence and evidence. `box` is required — the author marks the area |
| `GET /map/{slug}/core-suggestions[?box=]` | the detected casings, plus the generator's casing defaults. The box is optional and narrows the list; one that is stated and cannot be read is refused (`RQ1`, `field: box`) rather than skipped, because skipping it answers every casing the map has and reads as the volume holding them all |
| `GET /map/{slug}/destroyable-suggestions[?box=]` | the destroyables the scan proposed, each carrying the two readings it was proposed on — `sameNearby` and `elevation` — beside the generator's defaults and the style and material vocabularies. About two in three are real, which is why the step confirms rather than applies |
| `GET /map/{slug}/flag-suggestions` | every banner the scan found — position, wall or standing, the yaw a post there takes, base dye and patterns — beside the King of the Flag defaults (points rate, carrier, carrier hearts, score limit). A banner is where a flag may start, since PGM loads none without one (`docs/world-scan/objective-suggestion.md` §7) |
| `GET /map/{slug}/origin` | whether the map came from a sketch — which drops the Wool monuments step |

### Asking whether the map can be played

**These are the reads that answer a question a gate will later ask, and they answer it before the gate
does.** Every one is cheap — none builds a world — and each corresponds to something the export refuses or
the pre-flight reports, so an author or an agent can hear the answer while the map is still editable rather
than at `GET /export` with a world already synthesised behind it.

**They answer over the goals the author has stated, not only the ones the document carries.** A wool, a
destroyable and a core each state where they stand from the moment they are authored, but a destroyable's
region is the box the stamper built its blocks from, so one whose box is not cast yet is kept out of the
document rather than given a guessed region. Reading the document alone therefore answered over a destroy
map's spawns and nothing else — `elderwold-10`, a two-cairn DTM, reported **2** navigation points and a
coverage read that traced one journey and called **57%** of the board dead. The reads take the intent's goals
beside the document now: 4 points, 6 journeys, **30.4%** dead, and the dead patches fall in mirrored pairs the
way a `rot_180` board's should.

**Every one of them needs ground, and says whether it had any** rather than guessing. Three answer
`haveLayers` — `traversability`, `kit-reach` and `wool-availability` — false on a map
with no scanned world; `editability` answers `hasY0` for the same question, and `coverage` answers
`haveRoutes`, which is the narrower one of whether there were journeys to trace. Read the flag first: without
columns there is nothing to connect anything across, so traversability reads every spawn and wool as isolated
and buildability reports *skip*, and that is a fact about the map's state rather than a verdict on its
design.

| Endpoint | Answers | Fails with |
|---|---|---|
| `GET /map/{slug}/traversability` | whether every spawn reaches every objective **over the ground a walk runs on** — the same places `/walk` measures a distance across, so a verdict and a distance cannot disagree about whether there is a way. On a board the studio builds from its layout that ground is the **built world**, the one the export writes (`BuiltWalk`): its houses, trees and lava stand where they stand, and a block may be laid wherever the map document grants building (`Editability`); a map that ships its own world walks its scan. Kit reach, coverage, dead ground and the pre-flight take the same ground. A column offers a place for each surface with two clear blocks over it, so a building is not a shortcut through itself and a deck over a gallery is one component with it only where something joins them. Answers `connected`, the component count, each navigation point — one for every region a spawn states — with the component it landed in, and every point that is cut off — with `for` naming the team an entry denial shut out, where that is the cause — and `findings`, the `EX1` finding naming them, empty when nothing is cut off. A team that must **take** a goal has to stand on it; a team that **defends** one only has to reach the border of the barred ground it stands in, since its own wool room's `enter` rule keeps it out by design. This is `EX1` asked early: the export refuses on the same walk | 404 |
| `GET /map/{slug}/editability` | which columns a player may edit and **what makes each one editable**, as digit rows over a bounding box with a zone legend and the counts. The four zones are `build_zone` (a rectangle the author drew), `ground` (nothing forbids it — on a void-enforced map exactly the columns with a block at y=0), `filtered` (a spawn's ore, a wool room's team-and-material whitelist) and `sealed`. Place and break are read as the separate scopes PGM makes them, so a canopy over the void that is breakable and not placeable-on reads as a permission rather than a refusal, and an empty void column, holding nothing to break, reads sealed. `findings` carries `EZ1` — a patch of standing ground nobody can edit, with its box — `EZ3`, a core's or a monument's block the rules refuse to break where it stands, and `EZ4`, a core no column under or beside it lets lava into, each with its first column | 404 |
| `GET /map/{slug}/kit-reach` | the harder version of traversability: can a fresh spawn reach each wool with **only the placeable blocks its kit grants**? A map can be connected on paper and unreachable with the blocks players actually hold. `blocksNeeded` counts both halves of what a player builds — one a cell for void bridged, and Δ−1 for a rise of Δ — and beside it `blocks` says how far round the cheapest crossing goes and `drops` what it falls down on the way. Each team walks **its own** ground, with whatever an `enter` rule bars it from subtracted, so a wool behind an oversized protection reads unreachable here and not merely expensive. A spawn and a wool are each walked from the **storey their region states** — the floor of the spawn box, the wool's own `y` — so a spawn on a deck is priced along the deck rather than along whatever lies under it; a spawn stating several regions is walked from each, and a wool priced from the one that reaches it cheapest. Every wool is reported with the `owner` that defends it, and a team's **own** wool is never held against it — this budget is what a capture costs and a defender makes none, which is a narrower reading than the traversability verdict's, where a defender still has to reach its own room's border. Each wool carries its `reading` in a sentence, and `findings` says what is wrong: `EX1` for a wool a team cannot walk to at all, `OB39`, a complaint, for one its kit's blocks do not pay for | 404 |
| `GET /map/{slug}/wool-availability` | per declared wool, whether it can be obtained at all, and whether the source is repeatable or one-time — a wool nobody can pick up is a match nobody can finish | 404 |
| `GET /map/{slug}/coverage` | where the ground is lived on: every ground cell classed reached/decorated/dead (digit rows + legend), the shares, and each dead patch with its area, centroid and walk to the nearest used ground — the corridors between every waypoint pair, widened `GroundCoverage.CorridorMargin`, plus each waypoint's `PoiRadius` ring and each prop's `PropRadius` fringe. The journeys are walked storey by storey on the same ground the traversability verdict is taken over; the picture is one pixel a cell, so a stacked column is drawn once however many storeys it carries. `?format=png` answers the same grid as a picture. A measurement, not a gate — nothing refuses on it yet | 404 |

**Finishing**

| Endpoint | Answers | Fails with |
|---|---|---|
| `GET /map/{slug}/preflight` | `{intentMap, exportReady, findings[], log[], traversability}`: every finding of the Xml and Walk stations the export asks, over the document the export composes (a drawn board's resolved intent projected onto it) and the walk it takes — `OB20` the gamemode, `OB36` a flag with no banner, `EX2`–`EX4` and `OB26`–`OB28` the document as a map, `OB34` a wool short of a monument, `EX7` the map file does not read back, `EX8` a region does not read back as set, `EX9` a team with no spawn, `EX1` a place nobody reaches, `OB39` a wool beyond a kit, `EZ1` dead ground — a wool short of a monument — beside `EZ5` a placement over the void, `EZ2` a build area short of its ground and `OB35` a wool off its team's island, and none for a map every check passes. `exportReady` is false where a station gate refuses, which is where the export refuses; the rest are complaints. The log lists the gates that found nothing and says what could not be checked | 404 |
| `GET /map/{slug}/regions/tree` | the generated region tree, grouped | 404 |
| `GET /map/{slug}/xml` | the `map.xml`, with `Pgm-Warnings` carrying the count and rule ids of everything the build complained about — a prop the dressing pass dropped (`OB19`), a goal it could not raise as authored, a capture point whose display regions show no colour (`OB29`), a team tint over land two teams share (`PT5`), and what the playability gate remarks on without refusing: a destroy map with no way to end (`OB26`), a capture point that ends the match the moment it is held (`OB27`), one that pays into no score (`OB28`) | every refusal is `{error, message, findings[]}` (`docs/refusals.md`), the gate in `error`: **409** `unknown gamemode` OB20 (every map, checked first) · **409** `not traversable` EX1 · **409** `objective placement` OB17 · **409** `not a playable map` EX2/EX3/EX4/SH1 · **409** `the board is not playable as drawn`, a sketch map's play rules (`docs/tools/sketch.md`) · **422** `dressing document invalid` DR-DOC · 404 |
| `GET /map/{slug}/export` | the world ZIP, with `Pgm-Warnings` as above and `region/dressing-report.json` inside it carrying the rule, the cell and the prop for each; `map.png` beside `map.xml` is the picture a server lists the map by, and a studio without the block sprites leaves it out with an `RQ10` complaint | 401 signed out · 403 not on the whitelist (`docs/access.md`) · 404 unknown map · the same 409 and 422 as `/xml` (OB17/DR-DOC/EX3/EX4 sketch-origin maps only; EX1/EX2/SH1 every intent-authored map; OB20 regardless of origin), plus non-2xx with a message on a zip/IO failure |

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
GET  /api/map/voidwatch/preflight                      → {exportReady, findings[], log[]}
GET  /api/map/voidwatch/xml                            → the map.xml, or 409
```

**From a map that came through Plan and Sketch**, the intent is already stored: `GET …/intent`, patch the
slices, `PUT` it back. Only patch — a PUT replaces the stored intent wholesale, so a document that omits
`spawns[].piece` or `wools[].entries` deletes the plan's room sizing, and the loss shows up nowhere until the
world is exported.

Two habits make this reliable. **Read the world before writing the intent**: `wool-sources` and
`monument-suggestions` say what colours and capture points actually exist, which is the difference between
authoring a map and guessing at one. And **treat pre-flight as the answer for its checks, not the XML**:
it names the rule each fault breaks and why, where `GET /xml` only says 409 — but on a sketch-origin map, a
pre-flight-clean document can still 409 on `OB17` (*What it refuses*, above), since the `World` station is
asked only by the export — and `POST …/sketch/columns` is where to
hear it first, as a complaint on a build that was going to happen anyway.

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
GET  /api/map/voidwatch/wool-availability → per wool, obtainable at all, and repeatable or once
GET  /api/map/voidwatch/editability      → the per-column grid of what makes each column editable
```

The first three carry `haveLayers` and `editability` carries `hasY0`. **False means the map has no scanned
world**, and every one of these answers over ground: without it traversability reads each spawn and wool as
isolated and the *Solid ground* check skips, which says the map has not been scanned rather than
that its design is wrong.

The map that goes with this document is any sketch-origin map in the corpus of built maps. On
`no-blocks-placed-verify` — 2 teams, 4 wools — pre-flight reports 26 regions, 20 filters and 11 apply-rules,
every check passing, and the gate open.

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

**Nothing here judges how a map plays.** The checks ask whether the document is well-formed, whether the
regions read back as they were set, whether placements stand on ground, and whether the objectives are reachable. Whether the map is
any good to play is a human's.
