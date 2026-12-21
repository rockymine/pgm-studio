# CLAUDE.md — pgm-studio

## What this is
An **ASP.NET Core** studio for authoring PGM maps — planning a layout, drawing its ground, stating what the
map is played for, and writing the `map.xml` and world a server can load. All map data lives in **MariaDB**.

**Three outside repositories settle arguments, and none is optional.** **PGM** (`PGMDev/PGM`) is the
reference for the contract: what an element means is what that server does with it, so a claim about the
format is settled by reading it. The two **map corpora** — `OvercastCommunity/CommunityMaps` and
`OvercastCommunity/PublicMaps`, about 350 maps between them — are the reference for practice: what authors
actually build, which is the only answer to "is this normal". Neither kind says what is *correct* for a map as
it is **played**; that is the human oracle's, below. All three are public and expected as clones — where they
sit on this machine is under *Running it*.

Start at `docs/tools/flow.md`: the four levels a map is described at, which tool works at which, and how a map
moves between them. One document per tool sits beside it.

## Stack (decided, do not relitigate)
ASP.NET Core · FastEndpoints (`/api`) · Blazor WebAssembly hosted by the backend ·
MariaDB · FluentMigrator · linq2db (MySqlConnector) · TUnit · Parquet.Net.
Target framework **net10.0** (SDK 10.0.115; pinned in `global.json`).

**No backward compatibility.** One deployment, no published API, no third party reading anything this
writes: when a shape changes, **change the callers**. Never keep a legacy path, a compatibility shim or a
second accepted format "just in case" — there is no case, and the second path is what rots. The exception is
the `map.xml` contract itself, which PGM reads and which is therefore not ours to change.

**Stored data is never the thing that gives way.** The rule above is about code and wire shapes; it is not
licence to drop what is in the database. A deployed studio holds maps other people wrote, so a change to
how something is stored ships with a **FluentMigrator migration that carries every existing row into the new
shape** — never a reset, a "re-import it", or a column dropped with its contents. A migration that cannot
carry a row forward is a question for the author before it is written, not a `DELETE` inside it. The code
still keeps one shape: the migration converts the data once, and nothing reads the old form afterwards.

## Where code goes
The rule: **a unit of code lives in the lowest (most-depended-upon) project that (a) already has the
dependencies it needs and (b) every consumer can already reach** — push it down for reuse, never up. Then a
separation by *kind*: **`Intent`** is what a map is played for (teams, objectives, rooms, regions);
**`Contracts`** is how things cross the API; **`Pgm`** holds the `map.xml` model and its codec;
**`Analysis`** the NTS-backed derivations; **`Minecraft`** what the game fixes (the Anvil format, the blocks, their textures), **`Measures`** the atomic measures over geometry and the build record; **`Build`** the world the studio builds over it and reads back; **`Criteria`** what that world is judged by; **`Data`** persistence; **`Import`** the map document read from and
written to rows, and the ingest; **`Client`** the Blazor UI; **`Api`** the composition root. The full map, with sizes and what has
outgrown its shape, is `docs/project-structure.md`.

**Two boundaries are load-bearing, and everything else follows from them.** `Client` is WASM and references
only `Contracts` + `Geom`, so the wire DTOs must live where the rest cannot be dragged in. And `Analysis`
must not see `Contracts` — DTOs depending on analysis depending on DTOs is a cycle of intent — so anything
`Analysis` *and* the client both need is forced into a true leaf. There are **two leaves**, split by what they
hold, and both reference **nothing**.

**`PgmStudio.Geom`** is pure algorithms (geometry, shapes, relief, generative layout) **and the shapes they are
measured in** — `ColumnRect`, `Rectangle`, `BlockCuboid`, `Vec3`, because a shape both halves of the
studio need has to sit where the client can reach it. Do not put an algorithm
in `Contracts` — `Analysis` cannot reach it, which is what forced the old duplicated reflect/rotate, and the
same boundary grew a second `BlockBox` and seven copies of `Rect` before `B210`. (It is `Geom`, not `Geometry`,
because `Analysis` uses NetTopologySuite's `Geometry` everywhere and a sibling namespace would shadow it.)

**`PgmStudio.Vocabulary`** is the finding shape — `Finding`, `Findings`, `Severity` — with the rule ids it cites, and the **closed sets of
words** three parties have to spell identically: a `map.progress`, a `style.kind`, a theme bucket, a room part, a
roof form. A gate below `Api` raises a finding, the HTTP surface answers it and the client renders it, so the
record goes in the one leaf all three reach and is *serialized* rather than mirrored; the same reasoning puts
the words there, since `Build` writes a `style.kind` and cannot see `Contracts`. `Contracts` references it
and keeps the DTOs, and a DTO field marks the set it takes with `[WordSet(typeof(…))]` so the published
schema names the words instead of calling the field a `string`. A word set with only one consumer is not
vocabulary — it is that consumer's constant.

**Every geometric answer is asked of `PgmStudio.Geom`.** Turning, mirroring, trigonometry, distance, inside tests,
where two areas meet, rastering, growing and grouping cells: a project outside Geom calls Geom for each, and where Geom
cannot answer yet, the answer is added to Geom as an extension of what is there, never as a copy beside the caller.
`PgmStudio.Vocabulary.GeometryLayer` holds the rules and the exempt paths, `dotnet run --project tools/PgmStudio.CodeCheck -- check geometry`
reports every hand-written answer, and CI fails any hit beyond its rule's debt list under `tools/debts/`, a list that
only shrinks and ends empty.

**Geom is a kernel of atoms and the operations composed of them, and it is checked too.** Every public member of Geom
has a line in `tools/geom-api.tsv` naming its home (an atom `A1`–`A9`, an operation `O1`–`O12`, or `out` for what leaves
Geom) and its purpose; the atoms and operations are the architecture doc's tab *Geometry kernel*. A new member earns its
line by showing it cannot be composed from what is there. `dotnet run --project tools/PgmStudio.CodeCheck -- gate kernel` fails a member
without a line, a stale line, two members of one name that take the same values, a copied body, an atom naming an
operation, and a string taken by an atom or an operation; the line's debt column names what a member may still break,
and it only shrinks.

**Client folders, by role rather than by page.** `Pages/` holds standalone **routable** pages only;
`Features/<Tool>/` is one bundle per tool — its routable `*Tool` host plus that tool's private phases, steps
and inspectors, in a folder-matched namespace so host and bodies resolve each other with no `@using`; and
`Components/` is the shared, tool-agnostic library, deliberately a **flat** namespace regardless of subfolder.
A body used by one tool lives with it; a body used by two moves to `Components/`. Name at the right altitude:
`*Phase` for a whole phase, `*Step` for one step of a multi-step phase.

## One concept, one shape — and the tell is prose
**A concept gets one type, one verb and one wire shape across the whole repo, not one per feature.** The
failure is never a decision to duplicate; it is a second feature quietly growing its own copy because reaching
for the first one was one grep further away. Seven finding records, six refusal envelopes and seven names for
the verb that produces one — `Faults`, `Check`, `Refusals`, `Validate`, `Findings`, `Errors`, `Completeness` —
all arrived that way, over three return types, and nothing failed while they did.

**The tell is a docstring comparing two types.** `Violation`'s said it carried "the same subject-id shape a
`PlanFinding` carries, so the editor highlights them identically" — the duplication written down, in the
codebase, and left there. When prose has to explain that this type is like that other type, that sentence *is*
the finding. Grep for it before adding a type whose name ends in a noun another type already ends in
(`*Finding`, `*Result`, `*Dto`, `*Rules`, `*Scope`), and read what is already there.

**Share the smallest thing that is genuinely common — usually a value or an answer, rarely a base class, almost
never an interface.** The gates take different inputs (`Check(plan)` against `Check(goals, isLand, keepOuts)`),
so an interface over them would have forced the context-carrying ones to lie about what they read. What was
actually common was what they *returned*, so that is what became a type. Ask what every case genuinely shares
before asking what shape would let them share it; inheritance imposed on cases that differ is a second
duplication wearing a hierarchy.

**One type, one responsibility — and a shared field is not a shared responsibility.** Three of a wing's six
statements (`Form`, `Pitch`, `RoofSlab`) are the same three a `HouseStyle` names, which reads at a glance like
a wing being a small house. It is not: a wing has no walls, windows, doors, porch or beams, two of its six are
things only a wing can say, and a third is a *count into* the style's storey list while the style's field of
that name is the list itself. So the answer was not inheritance — a wing is not a kind of house — but
composition of the smallest common thing, and one **resolve** where three had been asked separately. Look for
the responsibility each type actually has before reaching for a hierarchy over the fields they share; sharing
a field name is the weakest evidence there is, and where two things share a name and not a meaning
(`Storeys` over both a count and a list of styles), the fix is the name.

**Two things travel together and both must be shared.** A shared type with seven call verbs is half a fix, and
the half left undone is where the bug lives: while `Finding` was shared but the verb was not, every caller
re-derived "was anything refused" from a `Count`, which is right for a gate reporting only refusals and
silently wrong for one reporting complaints too. **A shape is not consolidated until the callers ask it the
same question by the same name.**

Then the rules already stated apply: the shared unit goes in the **lowest project every consumer can reach**,
and **every caller changes in the same commit** — there is no compatibility path, and a second accepted shape
is what rots.

## Where docs go
**Every folder under `docs/` is named for a subject, never for a form.** A new document joins the folder whose
subject it is about; there is no bucket for "contracts" or "designs", because that names the shape of a
document rather than what a reader is looking for.

| Folder | Holds |
|---|---|
| `tools/` | one document per studio tool, end to end — `flow.md` first, then `sketch`, `configure`, `generator`, `shapes`, `library`. Written from the code and usable as agent input; each names the schema tag its routes are filed under. Beside them: `mapgen-review.md`, the `MG` fault pool behind it. **What the system can be *asked* for is not a document**: the schema at `/api/openapi/v1.json` names every route, `GET /api/rules` every refusal, `GET /api/glossary` every word the rules and screens use, `GET /api/map/{slug}/state` the moves one map has open. |
| `generator/` | the layout-generation track — seven files, no others (below). |
| `world-export/` | what the export **writes** into a world: `sketch-world-export`, `ideas`. The finishing passes (paint, rooms, dressing) are the Sketch tool's phases and their rules are served by `GET /api/rules`. |
| `world-scan/` | what the studio **reads** out of a world — `read-backs.md` is every read of a built world, the pictures, their text twins and the numbers, over HTTP and at the CLI; beside it, `objective-suggestion.md`, what it proposes from a world it did *not* build. |
| `pgm/` | the map contract — destroyables/cores, control points, flags, portals, damage, zones, shops and shopkeepers, water lanes, regions and filters, include resolution, what the studio refuses to read, the intent model, `template.xml`. |
| `client/` | the browser half: the canvas JS layer, the component vocabulary, routing and how the client is served. |
| `gameplay/` | what a map is played for — `approaches.md` (what the ground around an objective does, and the one document whose claims are the author's), the match-flow account, the traffic ground truth. |
| root | whole-repo notes: `project-structure` (the package map — where a piece of code belongs), `architecture` (the boundary — how a request becomes work, and what the studio can say about itself), `design-decisions`, `refusals` (how every gate says no, and the rule-id catalogue), `access` (who may write, and how a request is signed in), `deployment` (pgmstudio.de: the machine, how a commit reaches it, how people get in), `cloud-setup`, `pgmvox-port` (the one-system programme: every rule, game piece and ground step in this repository's C#, the build's ground seam, how a step moves from pgmvox and what is ported, the migration's seven steps, and the author's decisions). |

A document is deleted when a subject folder's document owns its subject; corpus **measurements** are kept even
when the design around them has landed, because nothing else can re-derive them.

`docs/generator/` is the one folder whose files each carry their own discipline, so they are worth naming:

| File | Is | Discipline |
|---|---|---|
| `model.md` | the canonical model — glossary, pipeline, how a layout is constructed | governs on any disagreement |
| `vocabulary.md` | the living type catalog, one row per generation type | a type added, renamed or retired changes its row **in the same commit** |
| `rules-history.md` | the argument the layout rules were derived from, as it stood — history; the rules themselves are the constants, served by `GET /api/rules` | frozen: never amended; a rule changes in its constant |
| `evaluator.md` | the deriver measurables; the terms are served by `GET /api/rules/terms` | — |
| `audit.md` | where the code and `model.md` measurably disagree | an entry leaves when its fix lands |
| `seed-stats.md` | measured corpus data | kept even when the design around it has landed |
| `ideas.md` | the G-track idea pool | ids preserved; pull one onto the board when it becomes the focus |

**`model.md` has no live twin, and does not want one.** A script rendering the model to a checked-in HTML page
was a reasonable answer while the studio could not draw one; the studio draws them now — `GET /shapes/catalog`
returns every card with its SVG, `/shapes/probe` renders a single emission, and the compose page shows as many
boards as anyone cares to ask for. A second renderer beside them is a copy free to disagree with the app, and
the app is the thing being described. Check a figure against the running studio.

**Do not describe unbuilt machinery in the present tense.** A doc that says a type exists when it does not is
worse than a gap; the whole `WoolApproachShape`/`FamilyDock`/`ComposeTargets` class of drift came from exactly
that. Mark unbuilt things with their task id, or leave them out.

## How a document is written
**The writing rules are code, and the checker's `check writing` is how a document is checked.**
`PgmStudio.Vocabulary.Writing` holds every rule and `TextSurfaces` every budget: a rule text, a glossary definition,
each kind of screen text, a route summary and a document paragraph. The tests hold the rule texts, the glossary
and the screens to it; the checker reports a markdown file's faults, and its `rules` verb prints the rules and budgets. A doc
uses no dashes or arrows, says what a thing is and leaves out what it is not, and names no existing map or built
board, because the studio describes code and the maps belong to `pgm-studio-mapgen`.

`model.md` is a paper, not a reference card — and the rest follow it. **Prose carries the claim; a table
supports one already made.** A table gives structure but never says how things connect, so it may not be the
first statement of an idea. Take one topic, explain it to its end, then take the next — in **pipeline order**,
not in the order the decisions happened to be made. State mechanism as fact: no second person, no "we", no
changelog ("this used to be…"). Where something is genuinely a catalog — a code map, a rule-id table — a table
is right and prose would be padding.

**A document that describes a surface describes it end to end, in one shape.** The seven in `docs/tools/` are
the worked examples, and a new one follows them: **what it is** (what the tool does and what it is for) ·
**what it writes** (the artifact, named) · **what it compiles to** ·
**the phases and their steps**, in the order the work is done · **driving it without the UI** · **limits**.
What the API already serves is not restated: a document's fields, its routes, their bodies and failure codes
are in `/api/openapi/v1.json`, and its refusals in `GET /api/rules`. Each route states its own summary and area
tag in an `[Operation]` attribute, and `OperationSummaryTests` holds every summary to the route-summary surface.

Three properties make such a document usable rather than merely accurate. It is **written from the code**, not
from an older document: read what the thing does now, and if prose and code disagree, the code is what
happened. It is **written for an agent as much as a person**, which is why it names the area tag its routes are
filed under. And **every JSON shape gets a worked example
that runs**: extracted from the document and posted to the live API, because an example that does not run is
the fastest thing in any document to go quietly wrong.

## Documents rot silently — the rule that stops it
**A change to a feature is not finished until the document that describes it says so.** Code that moves and
prose that does not is worse than no prose: nothing fails, nothing is flagged, and the next reader — a person
or an agent — acts on a description of a system that no longer exists. This has already cost this repo two
rewrites, and both times the document *sounded* current.

So the rule has teeth, in three parts.

**Touch a feature, touch its document, in the same commit.** Not "later", not "a follow-up doc task": the
commit that changes what a tool does also changes what its document says a tool does. If that feels like too
much for one commit, the commit is too big, not the rule.

**Retiring is the dangerous half.** Adding is usually noticed, because someone wants the new thing written
down. Deleting a field, an endpoint, a phase or a whole tool leaves prose behind that reads perfectly and
describes nothing — the `--parity` harness, the `/maps/new-sketch` page and the plan tool's Theme rail each
outlived their code in the docs by months. When something is removed, **grep the docs for its name before the
commit lands**, and delete or reword every hit.

**A task id in a document is a promise to come back.** The `Limits` section of a tool document names open
tasks — "the canvas half is not built (`B107`)", "composing several rectangles into one footprint is `G172`'s
open half" — and those sentences become false the moment the task ships, in the most misleading direction:
the document keeps claiming a limitation the tool no longer has. So **when a task moves to `FEATURES.md`,
grep its id across `docs/` and fix every hit in the same commit.** Citing an id for *provenance* ("this
shipped as B90") is stable and fine; citing one as a *gap* is a debt with a due date.

The corresponding rule for the generator track is stricter still and already stated above: a type added,
renamed or retired changes its `vocabulary.md` row in the same commit.

## Running it
- **In a cloud container (Claude Code on the web), read `docs/cloud-setup.md` first** — sandboxed foreground
  shells, the SDK by apt only, MariaDB without systemd. The rest of this section is the local VM.
- **The outside repositories** sit beside the solution: `/media/sf_repos/PGM` (the server),
  `/media/sf_repos/CommunityMaps` and `/media/sf_repos/PublicMaps` (the corpora, each nesting `ctw/`, `dtcm/`
  and `mixed/` — a sweep that does not recurse silently reads a third of the maps). Scanned world output for
  the corpus is `/media/sf_repos/pgm-studio-output`.
- **.NET 10** via apt; **MariaDB 10.11** under systemd. DB `pgm_studio`, user `pgm`/`pgm_dev_pw` on localhost.
- **`./tools/dev.sh restart`** (`:7894`) — builds once and runs the binary, because `dotnet run` cold-start on
  the VirtualBox shared folder is slow and the first WASM load takes seconds. After a host reboot MariaDB
  comes back but the dotnet process does not, and the claude-in-chrome MCP needs reconnecting.
- **`/api-docs`** is the whole API surface in the browser — every route, its parameters and its response
  schema, expandable and sendable without a client — over the document at `/api/openapi/v1.json`, which is
  generated from the routes and the DTOs. A route that declares no request type appears there with no body
  schema, which is the honest reading of `RP12`.
- **A warning fails the build.** `Directory.Build.props` sets `TreatWarningsAsErrors` for every project, tests
  and tool scripts included, so a build that passes has none. A warning that states something true of deliberate
  code is suppressed at the line with its reason beside it, never across a project.
- **`dotnet test` is not the path** on the .NET 10 SDK (the VSTest bridge is gone) — run a project directly:
  `dotnet run --project tests/<Project>`.
- **`./tools/e2e.sh all`** is the browser gate (icons · paint · structural · smoke), on its own port and
  database so it cannot touch dev data. It needs Playwright **globally** (`npm i -g playwright && npx
  playwright install chromium`). **Stop `dev.sh` first** — two servers on one VM starve each other and the
  failures land as 30s route timeouts that look like page faults.
- **`.github/workflows/ci.yml`** runs the same gates on every pull request and push to `main`: the build, all
  eleven test projects (the three database ones serially, on MariaDB installed the way `docs/cloud-setup.md`
  does), the JS suite, the census, the tool scripts and `./tools/e2e.sh all` with
  `Textures__AcceptMojangEula=true`, so In game draws real pictures. A red check there is the same failure a
  local run made the same way would show, not an environment quirk.
- **`tools/PgmStudio.RoundTrip --goldens [featureRoot] [--update]`** is the corpus regression net: the four
  map-level derivations over every corpus map, compared against `corpus-goldens.json`, so a change that moves
  a verdict says which maps and what moved. Re-record when the change is deliberate — it buys the look, not a
  veto. Feature root here: `/media/sf_repos/pgm-studio-output`.
- **`dotnet run tools/deriver/figure-check.cs`** gates `model.md`'s ASCII figures by pushing each one, parsed
  out of the doc itself, through the classifier that names that kind of thing. Run it after editing a figure
  or a classifier — a shape that reads as the wrong family cannot be spotted by eye.
- **`./tools/census.sh`** writes `docs/project-structure.md`'s size table from the tree, and `--check` fails
  when it is stale. Run it after anything that moves files between projects or folders: a hand-written census
  is wrong between every pair of commits, which is how every row of the last one came to have drifted.
- **`./tools/build-scripts.sh`** builds the file-based tool scripts, which are **not** in `PgmStudio.slnx` and
  which `dotnet build` therefore never touches. Run it after renaming or moving anything in `src/` that a
  script names: without it a rename leaves a script uncompilable while the solution stays green, which is how
  35 of the then-51 came to be broken at once (`B227`).
- **`tools/PgmStudio.CodeCheck`** is the one checker of the code's structure, in the solution and tested by
  `tests/PgmStudio.CodeCheck.Tests` and run as `dotnet run --project tools/PgmStudio.CodeCheck -- <verb> …`. It reads the repository once
  into one index with three verbs over it: `trace` answers a question as a table, `check <family>` reports a family's
  hits, and `gate <family>` fails on any hit beyond the rule's debt list, `tools/debts/<rule>.tsv`. `gate` alone runs
  `geometry`, `kernel`, `homes`, `writers`, `twins` and `words`, `debts <family>` rewrites a family's lists, which may only
  fall, and `rules` prints every rule.
- **`check writing [--gate] [--only rule,…] [--code] [--changed <ref>] [path …]`** holds markdown, and with `--code`
  the comments of C#, JavaScript and Razor, to the writing rules in `PgmStudio.Vocabulary.Writing`, and reports every
  fault by line; `gate writing` exits non-zero on any, and `pgm-studio-mapgen` runs it as its prose gate. `preserved
  <before> <after>` names any word a restructuring pass lost.
- **`check geometry`** reports geometry written outside Geom, and **`check kernel`** holds Geom to `tools/geom-api.tsv`;
  `debts kernel` adds a line with home `?` for each new member, which the gate refuses until a home is written.
- **`check homes`** holds every project under `src/` to the architecture contract's table of homes, which is
  `Homes.Table` in the checker: a project references and uses only the homes the table allows, and a file sits in a
  folder its project's layout names, and declares its own project's namespace. **`check writers`** holds who sets a
  block, who builds a stamp, who names the sketch document, who asks the fold for a team image and who reads the scan,
  the claims and the blocks. **`check words`** holds every answer to the one finding record, every block to the
  Minecraft catalogue and every set of three or more words to one place, and **`check twins`** finds two members
  anywhere in `src/` and `tools/` with one body.
- **`gate moves --changed <ref>`** fails a change that adds a body still standing in another project, and one that
  moves a body between projects without a line in `tools/moves.tsv` naming the member, its file or its folder (a path
  ending in `/`, for the files directly in it), the two projects and why. It also fails a change that raises any debt
  list's total, raises one project pair's `homes-reference` debt outside the files a new moves line names, or adds a
  list for a rule that stood before with none.
- **A trace is a query in the checker, never a script of its own.** `trace` lists them (`references`, `calls`,
  `names`, `literals`, `members`); where the index cannot answer, the index is extended. A trace asked twice becomes a
  rule with a fixture that breaks it, and a count is reported with the rows behind it.
- **`dotnet run tools/board-check.cs`** reads the task board: entries per file, their lengths against the
  board-entry budget, and any id open in two places or a `[x]` left on a board (`--gate` fails on those).
  `--has <id>` says where an id stands, `--next <prefix>` gives the next unused number, and `--dangling` lists the
  ids `docs/` cites that resolve to nothing. It reads the branch checked out.

## Investigation stays local — only the result is committed
**A script written to answer a question is not an artifact; the answer is.** Measuring a corpus, probing a
world, rendering a board to see what it looks like, sweeping seeds to find where something breaks — all of
that is work, and none of it is product. The finding goes in `docs/` beside the figure it produced, or it goes
**straight into the code** as a rule, a constant or a test. The script that took the reading goes in the
scratchpad and is not committed.

This rule was learned expensively. `tools/` had accumulated **51** one-off scripts, of which 44 had each been
run once, years of investigation frozen at whatever `src/` looked like that afternoon: 35 of them no longer
compiled and nobody knew, because nothing built them (`B227`, `B228`). Restoring them cost a day and bought
nothing, since every finding they held was already written down.

So a script earns a place in `tools/` only by being **re-run**, which is one of three things:

- a **gate** that fails — `figure-check`, the fingerprints;
- a **generator of a committed artifact** — `fingerprints` writes `composer-fingerprints.json`, `census.sh`
  writes `project-structure.md`'s size table, `seed-trees` the library seed folder's `trees.json`;
- an **operational tool** the product needs — `seed-library` seeds a database from the library's seed folder.

Nothing else. **"It might be useful again" is not one of them** — it is the sentence that produced all 44, and
a fresh throwaway against today's `src/` beats a restored one against 2026's every time. Data is judged the
other way round: a hand-built world, a hand-labelled fixture, a traced plan is a *result* and is committed,
because nothing can re-derive it.

## Tests
TUnit, one test class per source unit, mirroring `src/`. Synthetic fixtures only; corpus and round-trip
harnesses live under `tools/`, not `tests/` — and only where they meet the bar above.

- **Test the invariant, not the contents** — assert what must hold (fullness, a constant fall, an ordering),
  and prove the test fails on the old behaviour before trusting it.
- **Never build during a test sweep.** The DB suites share one schema and the DLLs swap mid-run, so a
  contended sweep reports failures that are not real.

## Naming
- **No single-letter identifiers outside a lambda.** `laneWidthCells`, not `w`; `demand`, not `d`; `seat`, not
  `s`. Longer is fine even when it costs a line wrap. Inside a lambda a short binder is expected
  (`.Where(b => b.Kind == …)`), and the axis conventions stay: `x`/`z` for plan coordinates, `u`/`v` for the
  symmetry frame, `i`/`j`/`k` for loop indices. Those are notation, not laziness.
- **No abbreviations of a type's own name.** `abutment`, not `iface`. C# has no keyword clash to dodge.
- **A name must not promise the wrong category.** `BoxJoint.Interface` read like it held a C# interface; it
  holds a shared edge interval, so it is `BoxAbutment`/`.Abutment` — the word the docstrings already used
  whenever they had to explain it. Same reason `BoxJoint.Grant` is not `Offer`: a host publishes a capacity, a
  joint records a selection, and one name for both hid that they are different quantities.

## Code comments
**A comment states what a caller needs and nothing else: what the code answers, what it refuses, and which
outside rule it obeys.** It never says why. A reason worth keeping becomes code (a name, a type, a constant, a
test, a rule with an id); a reason that justifies a second copy or a workaround becomes a task on the board;
every other reason is deleted, and it does not move to `docs/` either. The urge to explain a design in a
comment is the signal: it usually means a duplication is being built and argued for.

**The rules are code, and the checker holds them.** `PgmStudio.Vocabulary.Writing` holds them beside
the writing rules, the checker's `check writing --code [--changed <ref>] <path>` reports them over C#,
JavaScript (a JSDoc block is a docstring) and Razor, and CI gates every comment a pull request touches. A `*Rules` constant's docstring is exempt: its `<summary>` and
`<remarks>` **are** the `/api/rules` payload, and `RuleTextTests` holds them.

- a member summary is one sentence of 20 words, a type summary 25, a `param` or `returns` 12;
- no `para` and no `remarks`, and no docstring on a private member;
- a member's docstring has no more lines than its code;
- a line comment names its outside source: PGM, Minecraft, a library, the compiler;
- no reason words (because, would, otherwise), no comparison with another type, no ten words another file's
  comment holds, and no history, contrast, dashes or task ids.

**Shortening a project is its own pull request.** The gate holds what changes; a sweep takes one whole project
to zero and adds that folder to a CI step that gates it whole. A sweep deletes far more than it rewrites, and a
comment that compared two types leaves a task naming the duplication.

## Reporting findings
**A world finding needs coordinates.** Report what a scan or an analysis found as a per-item table with the
positions in it, so it can be checked in-game — a prose summary of a geometric claim cannot be verified by the
person who has to trust it. Prefer a local geometric predicate to a proxy measure.

## Git
Commit **only when the user explicitly asks**. **Don't push** unless asked. End commit messages with a
`Co-Authored-By:` trailer naming **the model that actually wrote the commit** — the model fills in its own
name rather than reading a hardcoded one from here, so the trailer stays true as the model changes.

**Branch: depends where the session runs.** On a local machine, **commit directly to `main`** — no feature
branch, keep history linear; if a branch already exists, fast-forward `main` to it. In a **cloud container**
(Claude Code on the web) the session is handed a designated branch and pushing anywhere else is refused, so
there the rule is: develop and push on that branch, and never fast-forward `main` onto it from inside the
container.

**A pull request describes the change, not its history.** `.github/pull_request_template.md` is the shape. The
title says what the change does ("Kits keep every element they state"), never where the work came from — no
"answers", no review or batch names, no "as asked". A fix states the fault it removes and what holds now; task ids
may appear in the body to trace a change, and never stand in for saying what it is.

## Status & task board
Three files, three Kanban columns — keep them current, **never duplicate a task across them**:
- **`BACKLOG.md`** — the **long tail**: open work not in the current focus (`[ ]` to-do, `[~]`
  started-but-parked). The *Later* column.
- **`TODO.md`** — the **current focus only** (`[ ]` to-do, `[~]` in progress). The *Now & Next* board — kept
  small.
- **`FEATURES.md`** — the catalog of **shipped** capabilities, by area, with the task id(s) that delivered
  each (for git traceability). The *Done* column.

Tasks flow left → right: **`BACKLOG.md` → `TODO.md` → `FEATURES.md`**.

**The board is emptied concept by concept, not task by task.** A group's entries are gathered because they
spend the same foundation, so the work begins by reading that foundation for duplication — two types that are
one concept, one verb under seven names, a fact derived a second time beside where it is stored — and fixing
*that* is what makes the entries small enough to do. `Distance, and the walk every measure is taken with` is
the worked example: the walk, the sets it runs over and the rules stated in it were one cause, and naming the
cause is what turned an unreadable pile into a group whose entries each fit in a paragraph. A group is
emptied when its ground is settled, not when its entries have each been done in turn.

**Task-board rules** (the board kept exploding; these keep it honest):
1. **A task lives in exactly ONE file.** Never duplicate it across `BACKLOG`/`TODO`/`FEATURES` (two stale
   copies is the failure mode). Neither `BACKLOG.md` nor `TODO.md` ever holds `[x]`. Tasks that are retired
   for the moment can live inside `docs/<project>/ideas.md`.
2. **Done = a line in `FEATURES.md`, and no doc still calling it open.** When a task ships a commit lands
   (its message references the id), the task **leaves `TODO.md`**, one line is added to `FEATURES.md` if it's
   a shipped capability, and **every document naming that id as a gap is fixed in the same commit** — grep it
   across `docs/` and the board before calling the task done (see *Documents rot silently*). A task withdrawn
   because the work is not wanted owes the same sweep, and its commit message names the id, because that
   message is the only record the id was issued: `board-check --next` reads it so the id is never issued again.
3. **`TODO.md` is the current focus, kept small.** Only the active group's now/next tasks (soft cap ~6–12).
   Pull the next **group** up from `BACKLOG.md` when it drains — a whole concept, not a task at a time; if
   `TODO.md` bloats, push items back down. New tasks land in `BACKLOG.md` (or `TODO.md` if they ARE the
   focus). **The cap is over the board's readability, not its length**, so a single programme whose order is
   the point may exceed it on the author's call — the board then says so at the top, states the trade, and
   takes nothing new until a phase drains. Anything found while working still lands in `BACKLOG.md`.
4. **Ids are a prefix + number, GLOBALLY unique + stable across all three files.** Moving a task between
   files **never** changes its id; never renumber or reuse — commits and memory cite ids, so
   `dotnet run tools/board-check.cs --has <id>` must find it open exactly once. The check reads every idea pool under
   `docs/`, because a pool the check does not read is a pool that can mint a duplicate, and an
   id addressing two tasks is a handle that addresses neither. The prefix names the
   **document the task is obliged to leave correct** (catalogued below). It is not a section name and does not
   move when the board is regrouped, which is the whole reason it can be stable.

   **A rule id has the same shape, so the boards are not the whole namespace.** `GET /api/rules` answers
   letters-plus-number too, and an id that is a task on the board and a rule on the wire makes every grep for
   either ambiguous. So the uniqueness check is `grep` **plus** `GET /api/rules?rule=<id>`, which has to answer
   empty. A new prefix is two letters or more and is not a rule family; **`G` is the one that is both**, and
   what keeps it apart is the number — the family is `G1`–`G8` and the board numbers above it.
5. **Both boards group by concept, and a heading names one** — "The house: what it stamps, where it stands",
   "Painting: the theme a document states is not what lands". A group gathers whatever entries share a
   foundation, whatever their prefixes, and orders them the way a reader meets them rather than the way the
   ids run. **Never head a group with a letter**: the prefix lives in the id and nowhere else. Keep groups
   few, and let one that has drained to a single entry fold into its neighbour.
6. **No trailing "Next:/Remaining:/Deferred:" notes inside a task.** Future work is its **own** `[ ]` task in
   the right group (in `BACKLOG.md` if not immediate), not a footnote on a (near-)done one.
7. **`[~]` describes only what REMAINS.** When a task is partly landed, reword it down to the open slice; the
   landed part moves to `FEATURES.md`.
8. **File a task in the group whose foundation its REMAINING work touches.** Backend done and only the UI
   left ⇒ it moves to the group that owns the surface. Its id does not change with it.
9. **Deferred *decisions* are parked** in `BACKLOG.md`, clearly marked with the blocking question — not
   interleaved with actionable tasks.
10. **A task is a task, and it is short.** Aim for **≈150 words**; over **250** the entry is not a task yet
    and wants investigating until it is. What earns its place: **what to build**, **where it lands** (the
    type, the file, the line), **the number** where the author has stated one, and **one evidence line**
    carrying the coordinates a reader confirms at. What does not: which half already shipped, what an earlier
    trace got wrong, when a premise was corrected, what a re-check found on which date. An implementer does
    not need an entry's history to do the entry, and a reader scanning for work should not skip three
    paragraphs to learn whether there is any. **File it concrete or do not file it** — a finding written from
    a symptom, unmeasured, is what grows into five paragraphs nobody can act on.

**The prefix catalogue.** A prefix is the subject under `docs/` whose document the task must leave correct —
the taxonomy the documentation already has, so the id itself says what rots if the commit skips it. A task
that ships without touching its prefix's document is the failure *Documents rot silently* describes, and the
id is where that obligation is written down.

| prefix | the document it obliges |
|---|---|
| `TS` | `docs/tools/sketch.md` |
| `TC` | `docs/tools/configure.md` |
| `TE` | `docs/tools/edit.md` |
| `TG` | `docs/tools/generator.md` |
| `TH` | `docs/tools/shapes.md` |
| `TL` | `docs/tools/library.md` |
| `G` | `docs/generator/` — the layout-generation track, under its own stricter rules |
| `C` | `docs/client/` — the canvas JS layer, the component vocabulary, routing |
| `WE` | `docs/world-export/` — what the export writes into a world |
| `WS` | `docs/world-scan/` — what the studio reads out of a world it did not build |
| `PG` | `docs/pgm/` — the `map.xml` contract |
| `GP` | `docs/gameplay/` — what a map is played for; the author's oracle governs it |
| `RP` | the root documents, and work no subject document owns |

**A tool's UX belongs to the tool, not to the client.** `docs/client/` is the shared browser half — the
canvas layer, the component vocabulary, how the client is routed and served — so `C` is what every tool draws
*through*. A phase, a step or a refusal belongs to the tool that has it, and that tool's document has a
section for exactly those, so it takes the tool's prefix. Where a task genuinely rewrites both, it takes the
prefix of the document it rewrites more, and the same-commit rule still fixes the other.

**No longer issued, and never renamed on the entries that carry them**: `B` — backend/pipeline/internals, 70
of the 114 open entries when this was written, which is the reason a prefix now names a document rather than
a layer — and `N` (→ `TC`), `S` (→ `TS`), `CV` (→ `C`), `TN` (the plan tool, retired with the plan → `TG`), `P`, `A`, `M`. An id is a handle: renaming one breaks
every commit that cites it, so old entries keep theirs and only new ids follow the table.

## Gameplay decisions have a human oracle — ask before filing one
A rule about the map *as it is played* is not derivable from this repository. The corpus shows what authors
did, the code shows what the tool does, and neither says what is correct — so a question about how a map plays
is answered by **asking the author**, before a task is filed, a doc is written or a fix is made. What counts:
what an objective needs around it, where a goal may sit, what a rule is for, whether a measured difference is
a defect or a convention.

The failure this prevents has already happened. A destroyable and a core **float a few blocks above the
terrain by design** — a core on the ground cannot leak, and a destroyable on the ground is trivially covered —
and that has been PGM's behaviour from the start. Measuring the gap and reasoning from first principles
produced a confident, filed, committed claim that every generated destroy map was unwinnable. The measurement
was right and the conclusion was invented. Neither the corpus nor the code would have corrected it; one
question would have.

## JS dependencies — vendor, never fetch
**No npm dependencies in the repo**: no `node_modules`, no lockfile, nothing whose install step runs code.
Node itself is load-bearing — `package.json` marks the hand-written `.js` as ESM and `npm test` runs Node's
built-in runner (`tools/js-test.sh`), zero dependencies, which is what lets the suite run from the shared
folder at all.

**Browser libraries are vendored**: one reviewed, pinned, self-contained file under
`wwwroot/js/studio/vendor/`, with its regenerate command in the header comment. **Build and test tools are
never installed into the repo** — fetch with `npm pack` (download only, no lifecycle scripts, which is where
npm's supply-chain risk lives) or expect them globally, as the e2e harness does with Playwright. **Never a
runtime CDN tag**: unpinned, fetched by every user's browser, unreviewable, no integrity check, and dead the
moment egress is restricted — `lucide@latest` was all five, and no icon rendered in the cloud container. If a
vendored subset can miss a name (icons are named dynamically from C#), the shim must **fail loudly** with a
console error, which the smoke sweep turns into a failed page; a silent blank is the bug being avoided.

## Traps (each one has cost hours)
- **`dotnet run <script>.cs` caches the built app and will NOT pick up `src/` changes.** The file-based tools
  (`tools/compose/*.cs`, the `#:project` scripts) build into
  `~/.local/share/dotnet/runfile/<script>-<hash>/`, keyed on the **script**, so an unchanged script re-runs its
  old binary against the old project output and reports pre-change numbers with no error. Before measuring a
  `src/` change: **`rm -rf ~/.local/share/dotnet/runfile/<script>-*`**. A brand-new script always builds fresh,
  which is why a scratch copy can disagree with the committed tool.
- **Symmetry / orbit math is ONE canonical C# leaf plus the JS preview twin — do not add a third copy.** The
  canonical is **`PgmStudio.Geom.Symmetry`**; every C# site routes through it (`Pgm/SymmetryAuthoring`,
  `SymmetryExpander`, `SketchRasterizer`, `Analysis/SymmetryDetector`, the relief fold, client `OrbitAssignment`),
  and a caller holding one axis rather than a mode takes `Apply`, `ApplyCell` and `ApplyRect`. A turn inside a
  box — the composer laying a shape onto the edge it docks — is `PgmStudio.Geom.Turn`, not a symmetry. Live canvas
  previews are JS (`js/studio/geometry/symmetry.js`), the documented twin. A Configure phase lists every
  symmetry copy beside what was drawn, so it computes them in C# through the leaf and draws them as `ghost`
  author regions in each copy's own colour (Spawn, Protection and Wool rooms store them; Build and Score do
  not — `docs/pgm/new-map-authoring.md` §4).
- **Do not use `app.MapStaticAssets()`** in this hosted-WASM setup: it breaks the framework boot. What serves
  the client instead — and the three Blazor interop details that each cost an afternoon — are in
  `docs/client/routing-and-ia.md` and `docs/client/canvas-interaction.md` §6.
- **Nothing is checked against an outside oracle any more, and nothing should be re-added.** The contract
  check went first (the studio's `map.xml` deliberately exceeds the old reference's, so it reported a red it
  could never clear); the four analysis comparisons followed, because they pinned live derivations to a frozen
  copy and made safe refactors look risky. **PGM is the reference for the contract**, `tests/` gate it, and
  `--goldens` catches a derivation moving.
- **Don't make the format fit.** A malformed or out-of-range map is rejected rather than accommodated by
  weakening the schema — four gates in `MapParser.EnsureSupported`, written out in
  `docs/pgm/supported-maps.md`.
- **Coordinate flooring is per-field, not global.** The wool `<location>` is floored and the monument
  `<block>` is not, because PGM floors one itself and never the other. The rule and the PGM sources are in
  `docs/pgm/new-map-authoring.md` §4.
- **A region's `max` is one past its last block, and its blocks come from `PgmStudio.Geom.RegionSpan`.** A hand
  floor or ceiling that keeps `max` draws a zone one block too wide and nothing fails. The rule is
  `docs/pgm/new-map-authoring.md` §4; a script or picture outside the studio reads `GET …/editability`.
