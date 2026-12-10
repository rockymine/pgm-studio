# How the studio says no

Every gate in the studio answers in one shape. A plan refused for its structure, a house style refused for its
blocks, a building refused for how its wings meet, a map refused at export for its gamemode: all of them
produce **findings**, and a client rendering a refusal never has to know which gate produced it before it can
read one.

## A finding

A finding is a **rule id**, a **sentence**, and **what it is about**.

The id is the machine-legible half and is stable forever — an agent or a canvas reads it back and acts on it,
so it outlives the task that added it and never doubles as a task-tracking id. The sentence is the human half
and carries the measured numbers, because "invalid" tells an author nothing they can fix; a refusal says *this
one is 2 × 8*, not *this one is too small*. What it is about is a **field** where a document field is
nameable and **subjects** where the fault indicts pieces, props, zones or wings the editor can highlight on
click — and a finding may carry either, both or neither, because different gates know different things about
what they are refusing.

Two fields exist for cases the first three do not cover. **Severity** is one of three, in descending order of
what it took. A **refusal** stops the work. A **decline** says the work happened and one piece of what the
author wrote is not in it — the tree, boulder or building the dressing pass could not seat is not in the
world, and no amount of ignoring it puts it back. A **complaint** rides along with work that lost nothing,
which is how a compile that produced a playable-but-goalless map says so without blocking. The distinction
that matters is the middle one: a caller reading a 2xx has no other way to answer *did what I posted survive*.
And **cites** is what to look up next where the rule id is
not it — the layout rule the fault falls under, or the open task that would resolve it. That last one is why
`cites` is a field of its own rather than a second id: a rule is stable forever and a task id is a debt with a
due date, and one field holding either would make the two indistinguishable to a reader.

**A finding states its edit where the fix is mechanical.** A room on
falling ground wants a bench held flat under it; a prop inside a road's standoff wants moving a stated number
of blocks the other way. Where the gate can say that in the document's own vocabulary it does, as an
**edit** beside the sentence: which document (`refinement`, `places`, `layout` or `intent`, or `request` where the
change is a parameter to send the request again with), the path the change lands on,
spelled the way an unread field is (`modifiers`; an array element by its `id` in brackets where it
carries one, by its index otherwise — `dressing.props[erratic-broken]`), one of four operations — `add`
appends the value to the array at the path, `set` replaces the value there, `move` sets the `x` and `z` the
value carries on the object there, `remove` takes away what the path names — the value as the document would
carry it, and the change in words — written as a message is, opening with the edit's own verb and stating its
value, with no reason. A reader applies it rather than re-deriving it from the rule's prose, which is the half
of a finding a model acts on where the sentence alone is inspected and left. `WX11` states the bench, `DR-ROAD` the move, `SR6` the library entry nearest the name that matched none, `ST9` a room's
footprint cut to 20 by 20 blocks around its marker, `ST10` a room piece's rect cut to 20 by 30 blocks, a house
style's part stated as null the part's own *none*, and the refused slug of `PUT /map/{slug}/source` the slug its
name would take; a finding whose fix is a decision rather than a change carries none — `SP9`'s four fixes and
`G2`'s widening among them.

**An edit is for the reader of the answer, and no screen offers it.** The studio's panels show a finding's
message, its rule and its category and highlight its subjects; applying a change is left to whoever reads the
JSON (the author's ruling).

**An edit that landed is the same record, carrying what it replaced.** `GET /map/{slug}/diff` answers what
changed between two of a map's changes as a list of these edits (`docs/tools/flow.md`), each with `before`
beside its `value`: what the path held, absent where it held nothing. `PUT /map/{slug}/source` answers what it
changed in the documents the map held the same way, a dry run included, and hands over a change it has not seen as
`SR1` findings whose edits are the source's own (`docs/tools/flow.md`). A gate proposing an edit states no
`before`, which is how the two read apart — one record for a change proposed and a change made, so a reader
that can apply the first can apply the second.

```json
{
  "rule": "WX11",
  "message": "woolRoom red-blue 0 stands 8 blocks above the ground beside it at (6, 2), more than 1 block",
  "severity": "complaint",
  "subjects": ["woolRoom:red-blue:0"],
  "edit": {
    "document": "layout",
    "path": "modifiers",
    "op": "add",
    "value": {"id": "bench-red-blue-0", "op": "level", "top": 30,
              "mask": {"areas": [{"kind": "polygon", "points": [[-2, -2], [7, -2], [7, 7], [-2, 7]]}], "mirror": false}},
    "says": "add a Level modifier at 30 over x between -2 and 7, z between -2 and 7 to `modifiers`"
  }
}
```

**What a finding does not carry is the rule's own classification.** A category and a concerns list are fixed
by the id, not by the raising site, so they live on the rule and a caller joins them from `/api/rules` — which
is the same lookup an id was already worth keying on for. Putting them on the finding would put one fact at 96
sites.

`Finding` is in `PgmStudio.Vocabulary`, a leaf that references nothing and that all three parties reach: the
gates below `Api` that raise one — `Minecraft`, `Pgm`, `Analysis`, `Export` — the HTTP surface that answers it,
and the WASM client that renders it. That is what makes the JSON above the record itself rather than a copy of
it: the three optional fields are written only when they have a value and the two computed properties are not
written at all, wherever the serialization happens. Nothing that is not a finding is forced into the shape: a
`TermScore` is a distance that *carries* a finding, and a distance is not a fault.

```json
{
  "rule": "HJ2",
  "message": "they touch over 3 blocks of edge but not over all of the shorter one, so part of the wing's end meets its neighbour and the rest hangs over open ground — neither joint can happen",
  "severity": "refusal",
  "field": "wings",
  "subjects": ["0", "1"]
}
```

## A refusal

A refusal is the gate's short label, one line for a caller that wants a sentence, and the findings themselves
for one that wants to act:

```json
{
  "error": "invalid house style",
  "message": "`doorway.head.block` is block 5, which is not a stair",
  "findings": [ { "rule": "HS1", "message": "…", "severity": "refusal", "field": "doorway.head.block" } ]
}
```

`error` names the **gate** — `objective placement`, `unknown gamemode`, `plan not compilable` — and never the
fault itself, which is what the findings are for; it exists so a client can show something useful before it has
looked at a single finding. `message` is the findings' sentences joined with `; `.

The status code stays the gate's own: **400** for a document that is wrong as posted, **404** for a subject
the route names and the studio does not have, **409** for one that is well-formed but conflicts with the map's
state, **422** for one that cannot be processed, **500** for a fault that is the studio's own. That is a fact
about the request rather than about the fault, so each endpoint names its own.

**And each endpoint declares which**, so the codes reach a caller from the schema rather than only from a
document. The 400 and 500 are published once, by the configurator every route passes through; the other three
are this route's own and are stated at it, through `Answers.Refuses` — **95 of the 149 operations** carry at
least one. Declared per route rather than derived from the path: a path holding `{slug}` nearly always answers
404, and a schema that guesses is the one thing a caller cannot act on. The `Fails with` column of every
endpoint table in `docs/tools/` names exactly the same set, and `DocumentedFailureTests` fails if a row and its
route stop agreeing.

**The edge answers it too, not only the gates.** No route under `/api` answers a failure in a shape of its
own, and none answers one with no body at all: `Refusals` writes every one of them, so a caller writes one
parser for a refusal — which is the only reason to have one envelope. **The binder is part of the edge**:
a bound request that will not read is refused before any handler runs, and
`Refusals.UseRefusalEnvelope` turns the framework's own `{statusCode, message, errors}` into `RQ1` per field
under `error: "request will not read"`. `RequiredFields` answers the other half — a field that is missing
rather than unreadable — as `RQ1` under `error: "incomplete request"`. Both name the field **as the wire
spells it**, which is the only name a caller can look for: a property stating its own JSON name reports
`region_id`, not the `regionId` its record declares. The document editors' write routes
answer it through one path: `EditException` carries the finding, and `WriteSupport.RunEditAsync` writes
`Refusals.Of` with it.

Complaints travel the same way but on a **success** response, under `warnings`, since nothing was refused —
and the response carries them whether or not the endpoint thought to, which is *What a success carries* below.

## The rule ids

Ids are grouped by what they are about, never by which gate happens to ask. The same objective rule is asked at
the composer's gate against a board's pieces and at the export gate against the ground the rasterizer produced,
and a rule that changed its name between the two would be two rules.

<!-- families: generated from the rule catalogue by RefusalsFamiliesTableTests; PGM_WRITE_DOCS=1 rewrites it -->
| Family | Rules | Declared in |
|---|---|---|
| `BX` | BX1, BX2, BX3, BX4, BX5, BX6, BX7, BX8, BX9, BX10 | `BoxRules` — The producibility read's own rule ids: whether the generator could have built a box the author drew, and the arrangement of the unit the boxes make. |
| `BZ` | BZ5, BZ6, BZ9, BZ11, BZ12 | `LayoutRules` — The layout rules: claims about how a map plays, raised by the board checks, the evaluator terms and the producibility read. |
| `CT` | CT1, CT4, CT5, CT8, CT9, CT12, CT13, CT14 | `LayoutRules` — The layout rules: claims about how a map plays, raised by the board checks, the evaluator terms and the producibility read. |
| `DC` | DC1, DC2, DC3 | `ObjectiveRules` — The rule ids an objective, a gamemode or a prop beside a goal is refused by, catalogued in docs/pgm/destroyables-and-cores.md. |
| `DR` | DR-BANK, DR-CLAIM, DR-COPY, DR-CROSS, DR-CUT, DR-DIG, DR-DOC, DR-DRY, DR-END, DR-FACE, DR-HELD, DR-INSIDE, DR-KEEP, DR-LAYER, DR-PASS, DR-ROAD, DR-ROOT, DR-SITE, DR-SIZE, DR-SLOPE, DR-SPAN, DR-STEEP, DR-TONE, DR-TOUCH, DR-WAY | `DressingRules` — The dressing pass's own rules — where a prop may stand, what it may take from the ground and what it may be made of — served by GET /api/rules from the docstrings here the way every gate family's are. |
| `ED` | ED1, ED2, ED3, ED4, ED5 | `EditRules` — The faults the document editors own, which the rest of the studio has no id for. |
| `EL` | EL1 | `LayoutRules` — The layout rules: claims about how a map plays, raised by the board checks, the evaluator terms and the producibility read. |
| `EX` | EX1, EX2, EX3, EX4, EX5, EX6, EX7, EX8, EX9 | `ExportRules` — The rule ids the export gate owns itself. |
| `EZ` | EZ1, EZ2, EZ3, EZ4, EZ5, EZ6, EZ7 | `EditZoneRules` — The edit-zone rule ids the read-back cites. |
| `FR` | FR4, FR6, FR8, FR9 | `LayoutRules` — The layout rules: claims about how a map plays, raised by the board checks, the evaluator terms and the producibility read. |
| `G` | G2, G5, G8 | `LayoutRules` — The layout rules: claims about how a map plays, raised by the board checks, the evaluator terms and the producibility read. |
| `GO` | GO1, GO2, GO3, GO4 | `LayoutRules` — The layout rules: claims about how a map plays, raised by the board checks, the evaluator terms and the producibility read. |
| `GS` | GS1, GS2, GS3 | `GroundRules` — The rules of a sketch ground's making, asked of every stage of its history at the Ground station. |
| `HJ` | HJ1, HJ2, HJ3, HJ4, HJ5 | `WingJointRules` — The wing-joint rule ids a refusal cites, catalogued in docs/world-export/structures.md. |
| `HP` | HP1, HP2, HP3 | `HousePropRules` — The rule ids a placed building is refused by for its own shape, before the joint model (WingJointRules) is asked anything. |
| `HS` | HS1, HS2, HS3, HS4, HS5, HS6, HS7, HS8, HS9, HS10, HS11, HS12, HS13, HS14, HS15, HS16, HS17, HS18, HS19, HS20, HS21, HS22, HS23, HS24 | `HouseStyleRules` — The house-style rule ids HouseStyleValidation cites — stable names for what a finding is about, the way WX* names a stamping rule and PC-* names a board lint. |
| `IM` | IM1, IM2, IM3, IM4, IM5, IM6, IM7 | `ImportRules` — What the import refuses that is neither the request's shape nor the studio's own fault: the world it was pointed at is one the studio will not or cannot take. |
| `LB` | LB1, LB2, LB3, LB4, LB5, LB6, LB7 | `LibraryRules` — The library's own refusals: what a pattern is, what a slot binds, what a row is called and whose it is. |
| `LN` | LN1, LN2, LN5, LN6, LN7 | `LayoutRules` — The layout rules: claims about how a map plays, raised by the board checks, the evaluator terms and the producibility read. |
| `MD` | MD7, MD8 | `LayoutRules` — The layout rules: claims about how a map plays, raised by the board checks, the evaluator terms and the producibility read. |
| `OB` | OB14, OB17, OB19, OB20, OB22, OB23, OB24, OB25, OB26, OB27, OB28, OB29, OB30, OB31, OB32, OB33, OB34, OB35, OB36, OB37, OB38, OB39 | `ObjectiveRules` — The rule ids an objective, a gamemode or a prop beside a goal is refused by, catalogued in docs/pgm/destroyables-and-cores.md. |
| `PC` | PC-C | `BoardRules` — The board rule ids a finding cites — the structural ones the board validator owns itself. |
| `PL` | PL3, PL4, PL5, PL6, PL7, PL9, PL10, PL11, PL12, PL13, PL14, PL15, PL17 | `ObjectiveRules` — The rule ids an objective, a gamemode or a prop beside a goal is refused by, catalogued in docs/pgm/destroyables-and-cores.md.<br>`BoardRules` — The board rule ids a finding cites — the structural ones the board validator owns itself. |
| `PT` | PT1, PT2, PT3, PT4, PT5, PT6, PT7 | `TerrainThemeRules` — The terrain-paint rule ids TerrainThemeValidation cites — stable names for what a finding about a theme is about, the way HS* names a house-style fault. |
| `RQ` | RQ1, RQ2, RQ3, RQ4, RQ5, RQ6, RQ7, RQ8, RQ9, RQ10, RQ11, RQ12, RQ13, RQ14, RQ15, RQ16, RQ17, RQ18, RQ19, RQ20, RQ21 | `RequestRules` — The rules a request itself fires, as opposed to a gate reading a document it understood. |
| `SH` | SH1 | `ShopRules` — What a shop cannot be, beyond what its own elements say. |
| `SK` | SK2, SK3, SK4, SK5, SK6, SK7, SK8, SK9, SK10, SK11, SK12, SK13, SK15, SK16, SK17, SK18, SK19, SK20, SK21, SK22, SK23, SK24, SK25, SK26, SK27, SK28, SK31, SK33 | `SketchRules` — The sketch document's own rule ids — what a layout is refused for, and what it is told about a layout that builds but does not build what it says. |
| `SP` | SP1, SP2, SP3, SP8, SP9, SP10, SP11 | `LayoutRules` — The layout rules: claims about how a map plays, raised by the board checks, the evaluator terms and the producibility read. |
| `SR` | SR1, SR2, SR3, SR4, SR5, SR6, SR7, SR8 | `SourceRules` — The rules a map's source fires as it is applied. |
| `ST` | ST1, ST2, ST4, ST6, ST8, ST9, ST10, ST11, ST12, ST13, ST14 | `LayoutRules` — The layout rules: claims about how a map plays, raised by the board checks, the evaluator terms and the producibility read. |
| `WL` | WL2, WL7, WL9, WL10, WL11, WL12, WL13, WL14, WL15, WL16, WL17, WL18, WL19, WL20, WL21 | `LayoutRules` — The layout rules: claims about how a map plays, raised by the board checks, the evaluator terms and the producibility read. |
| `WX` | WX1, WX2, WX3, WX4, WX5, WX6, WX7, WX8, WX9, WX10, WX11, WX12, WX13, WX14, WX15, WX16, WX17 | `RoomFrameRules` — The room-frame rule ids a refusal cites, from the WX checklist in docs/world-export/structures.md. |
<!-- /families -->

## One question, asked at every grain

The families read as a flat list and they are not one. **The same question is asked at each level a map is
described at, and each level's answer can be undone by the level above it.** That is the whole reason the
studio has four documents rather than one, and it is what lets a refusal be precise about *which* thing is
wrong rather than saying a map is bad.

Reachability is the worked example. Five rules ask it, over five grains, and nothing but this paragraph says
they are one family:

| Rule | Asks | Over |
|---|---|---|
| `WX6` | can a door be cut into this room at all — is anything abutting it? | one piece of the plan |
| `PL9` | can a capturing team's spawn reach this wool at all? | the whole plan |
| `EX1` | is the ground the rasterizer built connected? | the built world, as places a walk runs over |
| `DR-PASS` | does this building, or the group it stands in, leave eight blocks to get past it on every side that is not an edge? | one prop on that ground |
| `DR-SPAN` | does this building, or the group it stands in, stand against the coast on two facing sides? | one prop on that ground |
| `DR-SLOPE` | is this building's own footprint level enough to stand on? | one prop on that ground |
| *coverage* | is the ground that **can** be reached ground any journey actually uses? | the built world, as a measurement rather than a gate |

Read down the column and the escalation is the point. `WX6` is local and structural; `PL9` is the same
question at board scale; `EX1` asks it of ground rather than of rectangles, because a plan that passed can
rasterize into something that does not; `DR-PASS` re-opens it after a house lands on ground that was already
walkable; and coverage asks the question the four gates never do — not *can* a player get there, but *does
any route go*. A board can pass every gate above it and read a third dead.

**Where a gate is asked decides who meets it.** The export's whole chain for a sketch map — `SK2`, the `World`
station, the `Xml` station, the `Walk` station, then the `Document` station — is inside
`MapExportComposer.BuildAndCompose`, the method the headless driver links directly, so a gate cannot fire on one
front door and not the other. `Compose` keeps only the leg a map that ships its own world takes, and asks the
`Walk` station there over the scanned segments; the sketch leg asks it over the ground that build just
rasterized, because that is the world about to be written.

**A finer grain exists only because a coarser one does.** `DR-PASS`'s eight blocks are meaningful because the
plan already said this ground is walked; `PL9`'s answer is meaningful because the intent already said which
team captures which wool. Collapsing the four documents into one would not simplify the rules — it would
remove the vocabulary each rule uses to say precisely what is wrong.

The structural plan rules, in full:

| Rule | Refused |
|---|---|
| `PL3` | no objective of any kind (**complaint** — which goal a map carries is the author's) |
| `PL4` | two pieces claim the same ground at incompatible heights |
| `PL5` | a placement names a piece the plan does not have |
| `PL6` | a placement stands on a buffer, which produces no terrain |
| `PL7` | a placement falls outside the piece it names |
| `PL9` | a wool cannot be reached from a capturing team's spawn |
| `PL10` | a destroyable style names something that is not a style |
| `PL11` | a wall is drawn on a pair sharing no land interface |
| `PL12` | a connected landmass mixes fanned and non-fanned pieces, so it has no coherent orbit image |
| `PL13` | a bedrock wall is drawn on the wool room's own interface — the wall and the room stamp through each other; place it ~15 blocks out, on the approach piece's outer interface |
| `PL14` | a wool colour names something that is not a dye |
| `PL15` | the document states a shape version this build does not read — every coordinate under it would be measured in the wrong unit, so it is refused rather than guessed at, and it is reported alone |
| `PL17` | land runs past a bedrock wall's end — one of the two walled pieces reaching past the interval they share, or a third piece the wall stands against at a T — so a player rounds it with one step off the corner (**complaint** — the board still builds, and where the line should sit instead is the author's). A wall sits between two pieces of the same width with nothing beyond its ends: put one the lane's own width between the two and wall that seam |

And the building rules, which the dressing document and the room library are both held to:

| Rule | Refused |
|---|---|
| `HP1` | no rectangles at all |
| `HP2` | a wing is not two corners, or is thinner than a room |
| `HP3` | the wings cover more ground than a placed building may take |
| `HJ1` | two rectangles share blocks — wings touch and never overlap |
| `HJ2` | they touch over part of an edge only |
| `HJ3` | both ridges run along the shared edge — two ranges side by side |
| `HJ4` | both run into it — one longer range |
| `HJ5` | the wing stands taller than the hall it meets |
| `HS1` | a block named for a geometric role is not that kind of block |
| `HS2` | a doorway does not clear the least height a door may |
| `HS3` | a roof's materials are wrong for its pitch or its family |
| `HS4` | a part built of two blocks is built of two materials |
| `HS5` | an ore is used as a building material |
| `HS6` | a door is cut through a wall that is not there |
| `HS7` | a footing rings the plate, of any block and any depth — a complaint |
| `HS8` | a porch's canopy climbs past the wall it is attached to — a complaint |
| `HS9` | beam ends come out of a course that is not a laid log — a complaint |
| `HS10` | a house on stilts standing on a floor — a complaint |
| `HS11` | beam ends come out beside corners that are not log posts — a complaint |
| `HS12` | the gable is laid in the verge's own block — a complaint |
| `HS13` | a laid log is the building's bottom course — a complaint |
| `HS14` | a shed roof — on the house, a wing or a porch canopy — a complaint |
| `HS15` | a wall checkered in the log its own posts are cut from — a complaint |
| `HS16` | a wall or a gable laid in grass, podzol, mycelium or farmland — a complaint |
| `HS17` | snow or ice in a wall, a gable or a roof — a complaint |
| `HS18` | a storey above the ground stands on air — a complaint |
| `HS19` | a library house style's name is not describing words then a kind of building — a complaint |

## How a gate is called

**Every gate is `Check`, and answers `Findings`.** One verb, because seven — `Faults`, `Check`, `Refusals`,
`Validate`, `Findings`, `Errors`, `Completeness` — is six too many for a caller to remember, and one return
type, because the interesting question is not how many findings there are.

| Gate | Call |
|---|---|
| a board's structure | `BoardValidator.Check(plan)` |
| a goal's ground | `ObjectivePlacement.Check(goals, isLand, keepOuts)` |
| a house style | `HouseStyleValidation.Check(style)` |
| a placed building | `house.Check()` |
| how two wings meet | `WingJoints.Check(plan)` |
| a sketch's bound room styles | `SketchRoomStyleGate.Check(layoutJson)` |
| a bound shell against the build ceiling | `RoomStyleScope.Check(style, field)` |
| a roof's own materials | `HouseStyleValidation.CheckRoof(roof)` |

A gate takes whatever it needs to answer — a board alone, or goals plus the ground they stand on — so there is
no interface, and forcing one would only make the context-carrying gates lie about what they read. What is
uniform is the answer.

**`Findings.Refuses` is the question, and `Count` is not.** A gate reporting only refusals answers an empty
list for a clean document, so `Count > 0` reads as "refused" and happens to be right; a gate reporting
complaints as well answers a non-empty list for a document that is perfectly good, and the same expression
blocks it. Both kinds were being read the same way. Beside it, `Refusals` and `Complaints` split the list,
`Summary` is every sentence, `And` joins two gates' answers, and `Under(root)` prefixes a field so a style
bound twice onto one sketch reports `roomStyles.wool.doorway.head.block` rather than a `doorway.head.block` an author
cannot place.

`AsComplaints` is for the case that is not a gate at all. A **derivation** — the producibility read is the one —
answers a question no compile depends on, and its findings are the reasons the answer is no. Inside it those
are refusals, because that is the severity `Refuses` must see for the derivation to ask its own question by
name; they are downgraded where they cross to a caller, who gets them on a 200 beside an answer rather than
instead of one. Writing them as complaints at their source is what left `PlanProducibility` counting a list for
a release, which is the shape this whole section exists to remove.

An endpoint gates in one line — `if (await Refusals.StopAsync(http, 400, "invalid house style", findings, ct))
return;` — which writes only the refusals, so a complaint never arrives dressed as one.

**A check that reads a station's input is asked by the runner, not wired by hand.** A static method marked
`[Check(station)]` (`Vocabulary.CheckAttribute`) — one parameter, the station's input or a type it is, answering
findings — is found by `Export.Checks` the way the rule catalogue finds rule ids, and `Checks.Run(station, input)`
asks every check of that station whose parameter the input is. `Checks.At(station)` lists them. The stations are
named by what has to exist before a check can be asked: `Document` (the layout and the intent), `Ground` (the
ground after a step of its making), `World` (the `BuiltWorld` — the blocks, the build record, the claims and the
resolved intent), `Xml` (the composed `map.xml`) and `Walk` (the walk over the built world). A check raises a
complaint first; whether its rule ever stops the work is the rule's policy (*Which rules stop the work*), not the
check's.

**A check names the gate it is, and the first gate that refuses names the refusal.** `[Check]` carries a `Gate`,
the short label an export's `error` reads (`"objective placement"`), and an `Order` among its station's checks;
`Checks.Each(station, input)` answers each gate with what it raised, in that order. So moving a hand-wired gate onto
the runner leaves the refusal a caller reads exactly as it was.

**The export asks the `World` station right after the build, the `Xml` and `Walk` stations once the document is
composed, and the `Document` station last.** The World, Xml and Walk checks refuse like any gate, the first that
refuses naming the refusal (`Checks.FirstRefusing`), and what they complain of rides on the export in
`Pgm-Warnings`. Of the Document checks the export refuses only on the board's play rules, as it always has; the
rest ride on it as complaints, so a fault `GET /findings` shows is heard at the export too and no map that
exported before is refused for it.

**The build asks the `Ground` station once for every stage of the ground's history.** `BuildGround.OfSketch`
replays the history column by column (`GroundStage.Replayed`) and hands each stage to the station with what it
cut and the land the drawn shapes laid, and the last stage with the record the history leaves and the columns
the ground was built as. A span whose highest course already stands is a cut, and any other is a raise. What
the checks raise rides on `BuildGround.Raised` into `BuiltWorld.Declined`, so it is read on the export beside
every other complaint of the build. All three rules are complaints, since the ground is built whatever a stage
did.

**A stage cuts only ground of a stage it reads (`GS1`).** A mesh raises and cuts nothing. A standing shape cuts
whatever its own outline is stated over, and its lofted sides cut the drawn shapes' ground and never another
standing shape's. A modifier cuts every ground but a held shape's, so a `crater` over a mesh is a pit and one
over a road is a finding. The play rooms stating a height stand whatever is under them. `GroundStage.Reads` is
the whole table.

**The record and the columns agree (`GS2`), and no stage leaves the land (`GS3`).** `GS2` is asked of the last
stage: every column's top course is where the history leaves it, and neither holds a column the other lacks.
`GS3` is asked of every stage: each column it raised or cut is one the first stage, `shapes`, laid. A column
holding more than one run, or a run of a made or seated layer, is not replayed, since the history keeps one
span a column and a seat moves a made thing after the stages.

**The Xml station reads the composed document (`ComposedMap`).** That is the map document the `map.xml` is
written from, the intent it was composed from where one is in hand, whether the studio authored it, and the
banners a scanned world holds. The sketch leg asks it after the resolved intent is projected and the driver's
identity written, so the gamemode a driver states is the one judged. A map that ships its own world is asked only
its gamemode, which PGM refuses at load whatever the map's origin.

**The Walk station reads the walk over the map's world (`MapWalk`).** That is the document, the ground the walk
runs over (`BuiltWalk` on a board the studio builds, the scan on any other), the edit pass over the same world,
and goals the document cannot carry yet. Kit reach raises only `OB39`: a wool a team cannot walk to at all is
traversability's to say.

**The pre-flight asks the Xml and Walk stations the export asks.** `GET /map/{slug}/preflight` projects a drawn
board's resolved intent onto its document as the export does, reads the walk through `FeatureData.WalkAsync`, and
answers `exportReady` false exactly where a station gate refuses.

**`GET /map/{slug}/findings` asks the `Document` station and nothing else, since it builds nothing.** Every gate
registered at another station is named in its `unasked`, read off the runner (`Checks.Gates`), so a gate added to
a station is listed there with nothing to wire.

| Station | Check | Rule |
|---|---|---|
| `Document` | `DocumentChecks.Pieces` — the play pieces of a map with no board, off its intent | `IntentCheck`'s |
| `Document` | `DocumentChecks.BoardPlay` — the board's play rules; the export refuses on them | `SketchPlayCheck`'s |
| `Document` | `DocumentChecks.Rooms` — the rooms in their shells, wool doors settled | `RoomCheck`'s |
| `Document` | `DocumentChecks.Measures` — the board's measures against its settled intent | `SketchMeasures`' |
| `Document` | `DocumentChecks.Materials` — the materials every style is made of | `SketchMaterialGate`'s |
| `Document` | `DocumentChecks.Finish` — the drawing judged as a finished board | `SketchLayoutCheck`'s |
| `Ground` | `GroundChecks.CutsOnlyWhatItReads` — a stage cuts only ground of a stage it reads; gate `a stage cuts only ground it reads` | `GS1` |
| `Ground` | `GroundChecks.RecordAgreesWithColumns` — the last stage's record and the built columns hold the same top courses; gate `the record and the columns agree` | `GS2` |
| `Ground` | `GroundChecks.StaysOnTheLand` — every column a stage moves is one the drawn shapes laid; gate `no run lies off the land` | `GS3` |
| `World` | `WorldChecks.ObjectivesStandOnGround` — every objective on the ground the build laid; gate `objective placement` | `OB17`, `OB24`, `OB30`, `OB31` |
| `World` | `WorldChecks.ObjectivesFloat` — every monument and core floats over the world as built; gate `objectives do not float` | `OB37`, `OB38` |
| `World` | `WorldChecks.MonumentsHavePlatforms` — every monument has the bedrock plate the stamper lays under it, read off the world; gate `a monument has its platform` | `ST6` |
| `World` | `WorldChecks.TreesStandApart` — no two standing trees share a block or touch by a face; gate `trees stand apart` | `DR-TOUCH` |
| `World` | `WorldChecks.StrokesStayOutOfBuildings` — no course a path paved lies inside a building; gate `a stroke stays out of a building` | `DR-INSIDE` |
| `World` | `WorldChecks.SnowLiesOnGround` — no snow rests on a tree, and no column of snow stands over two blocks; gate `snow lies on the ground` | `PT6` |
| `World` | `WorldChecks.BedrockLiesUnderGround` — no bedrock at y 0 with nothing over it; gate `bedrock lies under ground` | `EZ6` |
| `World` | `WorldChecks.GroundOverTheVoidIsMarked` — ground over the void has a block at y 0; gate `ground over the void is marked` | `EZ7` |
| `World` | `WorldChecks.ApproachWallsStandInTheOpen` — no ground or made thing roofs an approach wall; gate `an approach wall stands in the open` | `ST12` |
| `World` | `WorldChecks.PropsStandWhole` — every block a building's or a boulder's stamp sets is in the finished world; gate `a building or a boulder stands whole` | `DR-CUT` |
| `World` | `WorldChecks.RoadsEndAtPlaces` — each end of a road's line lies on an objective, a spawn, a wool room, a building, a cave mouth or another road; gate `a road ends at a place` | `DR-END` |
| `World` | `WorldChecks.EnclosuresStandInBedrock` — every block of an enclosure's bedrock ring and roof slab is bedrock and no block of its fill is air; gate `an underground section is enclosed in bedrock` | `ST13` |
| `World` | `WorldChecks.EnclosuresAreLinedAndCovered` — an enclosure's bedrock stands behind 1 or 2 blocks of other material, and its roof slab under one; gate `the bedrock of an underground section is lined and covered` | `ST14` |
| `World` | `WorldChecks.EnclosedLanesHaveVoidBeside` — an enclosure has void beside its floor, open from the bottom to the roof, or to the lip where one hangs over it; gate `a lane under the ground has void beside it` | `LN7` |
| `Xml` | `XmlChecks.Gamemodes` — every declared gamemode is one PGM has; gate `unknown gamemode` | `OB20` |
| `Xml` | `XmlChecks.Flags` — every flag starts where the scanned world stands a banner; gate `flag without a banner` | `OB36` |
| `Xml` | `XmlChecks.IsAMap` — a spawn, a team, every stated piece carried, the objectives and shops as PGM reads them; gate `not a playable map` | `EX2`, `EX3`, `EX4`, `OB26`, `OB27`, `OB28`, `SH1` |
| `Xml` | `XmlChecks.WoolMonuments` — every wool has a monument, and one for each team that captures it, against the intent the document was composed from; gate `wool monuments` | `OB34` |
| `Xml` | `XmlChecks.ReadsBack` — the map file reads back as the document it was written from; gate `the map file does not read back` | `EX7` |
| `Xml` | `XmlChecks.RegionsReadBack` — every region the intent classifies reads back as that part; gate `regions read back` | `EX8` |
| `Xml` | `XmlChecks.SpawnPerTeam` — every team the document declares has a spawn naming it; gate `a spawn per team` | `EX9` |
| `Xml` | `XmlChecks.UnresolvedIncludes` — every include the map names has a body the studio holds; gate `unresolved include` | `ED5` |
| `Walk` | `WalkChecks.Traversable` — every spawn and objective reaches every other on foot; gate `not traversable` | `EX1` |
| `Walk` | `WalkChecks.KitPaysForTheBridge` — each team's kit pays for the bridge to every wool it captures; gate `kit reach` | `OB39` |
| `Walk` | `WalkChecks.NoDeadGround` — ground a player stands on that nobody may edit; gate `dead ground` | `EZ1` |

## Which rules stop the work

**A rule's level says what a finding citing it does on this studio: `refuse` stops the work wherever a gate asks,
`hint` lets the work go ahead with the finding beside it, and `measure` lets it go ahead with the finding read as
the number it measured against its range.** A rule with no level does what its code says. The level comes from
the first of four places that states one: an admin's setting on the rules page, the studio's configuration, the
tier the rule's family is measured in, and the studio's mode. `RulePolicy` (`PgmStudio.Vocabulary`) holds all three, and `Finding` asks it when one
is made, so a refusal under a hinted rule is written with `severity: complaint` from the start and a complaint under
a refused one with `severity: refusal`. Every gate's `Refuses` reads the result without knowing a setting exists. A
decline is never changed: it says something is not in the world.

**Walks, distances, gap widths and front lines are measured rather than enforced.** Every rule of the families
`GO`, `WL`, `CT`, `LN`, `FR` and `MD` is a `measure` with `levelSource: tier` unless a setting says otherwise
(`MeasuredRules`, `PgmStudio.Api`) — except `WL14`, a wool room touching its own spawn, which is a fault in the
pieces and keeps its code's refusal. A measure answers a refusal as a complaint, as a hint does, and its finding
carries `measured`: the `value` it took and the `low` and `high` it is held to, an edge absent where the rule
states only the other. The check lists draw that reading — the number, the range, and a bar where both edges are
known — rather than the sentence. What stays hard is what makes a map that works: valid XML and pieces, nothing
built inside a house, a sensible goal, float and reach; what is a hint is spacing, ground under a house, sketch
overlaps and style. Those two are the code's own levels, so no setting states them.

```json
{"rule": "WL2", "message": "the walking distance from a spawn to its nearest wool is 10 blocks, less than 20 blocks",
 "severity": "complaint", "subjects": ["spawn", "wool"], "measured": {"value": 10, "low": 20}}
```

**The configuration states levels per rule, and the mode relaxes many at once.** `Rules:Levels:<rule>` takes
`refuse`, `hint` or `measure` (in `appsettings.json`, or as `Rules__Levels__GO1=refuse` in the environment; an id with a hyphen
is set through `env "Rules__Levels__DR-CROSS=hint"`, since a shell cannot name such a variable itself). `Rules:Mode`
takes `full`, the default, or `minimal`. A level naming a rule the studio does not declare, a word that is not a
level, or a mode that is not one of the two stops the studio starting, because a setting that silently does
nothing is the fault a setting must not have.

**The minimal mode keeps only the rules that keep a map loadable and its things apart** (`MinimalRules`,
`PgmStudio.Api`): every rule in the categories `malformed`, `unknown`, `unfinished`, `forbidden`, `unavailable` and
`internal`; the families `RQ`, `SR`, `IM` and `LB` whole; and a list kept from the rest, which is a map PGM loads
with working objectives (`EX2`, `OB*` that make an objective sound, `DC3`), geometry that can be built at
all (`SK2`, `SK4`, `SK5`, `SK7`, `SK31`), one thing never inside another (`SK18`, `HJ1`, `DR-CLAIM`, `DR-CUT`, `DR-TOUCH`), a
house that can be stamped (`HP*`, `HJ2`–`HJ5`, `HS2`, `HS8`, `DR-SIZE`, `DR-SITE`) and pads that fit their rooms
(`WX2`–`WX4`). Every other rule is a hint in that mode unless a level says otherwise. A building's clearance ring
is not held in it either, so two buildings may stand wall to wall.

**An admin's level is stored, and wins over the configuration and the mode.** It is a row of `rule_level`, read at
start and again after every change, and set on the rules page or by the API. The rules page shows each rule's level
and where it came from to everyone.

**A dressing site that would turn a prop away seats it instead when its rule is a hint**, and keeps the finding as
a complaint: `OB19` beside an objective, `DR-KEEP` in kept-clear ground or a door's approach, `DR-ROAD` near a road,
`DR-CLAIM` over paving only, `DR-SLOPE` on a slope, `DR-CROSS` across a road and `DR-WAY` closing a route. Every
other decline still drops what it names.

| Endpoint | Does | Fails with |
|---|---|---|
| `GET /rules` | every rule, each carrying `level` and `levelSource` where a setting states one | 400 `RQ1` a word not in a filter's set |
| `PUT /rules/{rule}/level` | stores an admin's level, `{"level": "refuse"}`, `{"level": "hint"}` or `{"level": "measure"}`, and answers the rule as it now stands. Admin only | 400 `RQ1` not a level · 404 `RQ4` no such rule |
| `DELETE /rules/{rule}/level` | takes the admin's level off, so the configuration or the code decides, and answers the rule. Admin only | 404 `RQ4` no such rule |

## What a success carries

**Running the gate is the whole of an endpoint's duty.** `StopAsync` writes the refusals and answers false,
which is half the sentence: an endpoint that ran a gate is left holding the complaints too. That half is not
left to the endpoint, because a dropped complaint fails nothing — the status is the same, the body is still
valid, and the board reads as cleaner than it is, so nothing catches one. The complaints are handed to
`Complaints` (`Api/Endpoints`) and one middleware puts them on whatever success the endpoint goes on to
answer, which is how an endpoint gets the guarantee without knowing the channel exists. A finding produced
away from a gate — the props a dressing pass declined, the fields a reader had nowhere to keep — is handed
over the same way, by `Complaints.Add`/`Complaints.Unread`, and travels the same road from there.

**Two severities ride the key, and telling them apart is the point.** A complaint is a remark; a decline says
a piece of what was posted is not in what was built. Both sit on a success, so both go under `warnings`, and a
caller reads `severity` on each finding — `warnings.some(w => w.severity === "decline")` is *something I sent
was dropped*, which no status code and no other field says.

**One key, and one rule for when it appears.** A 2xx JSON object answers `warnings` when something was
complained about or declined, and carries no such key when nothing was. The header keeps the same rule: it is
there when something was, and absent otherwise. The single rule is what makes an absent `warnings`
readable: without it the key's absence covers four states a caller cannot tell apart — an endpoint with no
gate, one whose gate found nothing, one that dropped what its gate found, and one answering a shape with
nowhere to put it. A caller reads `warnings ?? []` and is done.

**A success that is not JSON answers the header instead.** `Pgm-Warnings` carries the count and then each
rule id once — `1 DR-SITE`, `3 DR-CLAIM DR-KEEP` — and is set when the findings are handed over, which is
before the body is written and therefore before a header is too late. It is what `GET /map/{slug}/export` and
`GET /map/{slug}/xml` answer: both build a world through the dressing pass, both drop props, and a zip and an
XML document have nowhere to put a key. The zip still carries `region/dressing-report.json` with the rule,
the cell and the prop for each; the header is what tells a caller that never unzips there is something in
there to read, and on the XML route it is the only answer there is.

**A rule that was never asked rides on its own key.** A partial write to the sketch — a shape, a vertex, a
layer, a group, a prop, a theme — takes the sketch gate's *document* reading: seven of the `SK` rules (`SK9`,
`SK10`, `SK11`, `SK13`, `SK15`, `SK16`, `SK23`) and `DR-TONE` are read off the rasterized spans, and
answering them walks every column of the board, so a write names them on `Pgm-Unwalked` instead and
`GET /map/{slug}/findings` answers them on demand.
It is a second header rather than a fold into `Pgm-Warnings` for the reason that key works at all: `warnings`
means *these were found* and its absence means *nothing was*, so a rule nobody asked cannot appear there
without making both readings of an absence ambiguous again.

The header rides on a JSON success too, beside the key rather than instead of it. `POST …/sketch/columns`
answers megabytes of column runs, and a caller deciding whether to look at the warnings should not have to
parse the payload to find out there are none.

One case sits outside both, and it is honest: a **refusal** carries refusals only, in the envelope's
`findings`, because the work did not happen and nothing rode along with it. Where a non-JSON success loses a
finding anyway — nothing handed it over before the response started, so neither carrier was available — the
studio logs it as an error against the route rather than dropping it in silence. A success whose JSON body
is an **array** is in that position by construction: twenty-one routes answer a list at the root and a list
has nowhere to hold a key, so those name the header alone. Every one of them is a plain read with no posted
document to complain about, and one that grew a gate would be reporting into a log rather than onto the
wire.

**The document says all of this, and no record does.** The key is written by middleware over whatever the
route answered, so declaring it on a response DTO would mean a field on a hundred records that no handler
ever fills — one fact restated a hundred times, and wrong the moment one of them is missed. It is published
once instead, by an operation processor: every 2xx JSON object's schema becomes `allOf` the answer the route
names plus the optional `warnings`, and every 2xx names `Pgm-Warnings` as a response header. `allOf` rather
than a member added to the referenced schema, because that schema is also a request body and a nested field
elsewhere, and a complaint rides on neither. `ComplaintChannelTests` holds the claim to a real answer — a
write posted with a field the reader cannot keep — and to the whole surface in the schema.

**The client reads it in one place too.** `ServerWarnings` is the mirror of `ServerRefusal`, on the other
side of the status line: `Carried` reads the rule ids off the header without touching the body, and
`AnsweredAsync<T>` takes the body once and hands back the declared shape and the findings beside it — once,
because a response's content is a stream and the answer and the key cannot be read in two passes.

**A report whose subject is findings is not this.** `GET /map/{slug}/findings` answers a list, and there the
findings are the answer being asked for rather than a remark alongside one, so they stay a named field of the
document they belong to.

## The six the request asks

None of these is a gate's. A gate reads a document it understood and says what is wrong with the map; these
six are about the **request**, and they exist because the shape above held everywhere except at the door.

They are stated in `Domain` rather than at the door that raises most of them, because the door is not the only
place that knows one. The document editors behind the entity write routes refuse an id naming nothing, an id already
taken and a value outside a closed set from inside `Pgm.Editing`, and copying the ids down to reach them would
be the second `const` aliasing one that exists — the failure *Adding one* names below.

**`RQ1` — the document could not be read.** Absent, empty, malformed, or naming a kind that does not exist. It
is 400, and it carries the field where the reader knew one: a part stated as `null` where the record cannot
hold one reports `roof.gableWindows`, and a part written as a material rather than as its courses reports
`wall`, not a sentence an author has to search their document for.

**A reader's fault is a predicate about a field, and `JsonFaults.Said` makes it a finding.** A reader stops at
the first thing that makes a value impossible, so it throws rather than collecting findings: a
`DocumentFault` naming the field and saying what is wrong there (`is stated as null`, `holds 3 numbers, not
2`), or a `JsonException` from a converter saying the same of the field System.Text.Json was reading (`is not a
number`, `is not a list of four numbers`). `Said` puts the field in front — `` `pieces[2].id` is not stated ``
— under the body member the document was posted as (`themeJson.surface`), or the document's own name where the
fault names no field (`the request's body is empty`). System.Text.Json's own faults carry its sentence and a
position rather than a predicate, so they are read for what they are and said that way: a value of the wrong
type names what the field takes (`` `radius` is not a number ``), an unknown polymorphic kind is
`` `kind` is 'tren', which is not one of tree, stroke, … `` where the reader knows the set, a missing one is
`` `kind` is not stated ``, and a body that is not JSON at all is `the request's body is not JSON at line 1,
position 3`. A dressing document's `DressingParseException` says the same predicates with the prop or recipe
they are inside (`` `items[0].count` of prop 'c' is 70, not between 1 and 64 ``).

**Where the reader knows the change that makes a field read, the fault carries it as an edit.** A house
style's beams, window, door head and lists are always present, and each says *none* in its own words; one
stated as `null` is refused with the edit setting it to those words (`{"block": -1}`, `{"form": "none"}`,
`[]`), which `Said` re-roots under the body member the document was posted as.

A **field the binder cannot read** is the same rule over a document held as raw JSON. A binder that stops at
one property yields nothing for the whole document, and a caller that read that as "no document" would store
a default instance — an intent with no teams, spawns or objectives, which every reader downstream agrees is a
valid empty one. So every intent write (`PUT …/intent`) and `PUT …/source`, for each
of the documents it states, bind before storing through `DocumentBinding` and refuse `RQ1` at 400 naming the
path the binder stopped at (`modes[0]`, `intent.modes[0]`), with nothing written.

A **missing field** is the same rule asked earlier: `RequiredFields` refuses anything a request DTO declares
non-nullable and the body did not supply, naming every one rather than the first, before any handler runs. Null
alone counts — an empty list is a value and a blank name is a fault about the name, which is a gate's to judge.

**A route's own parameters are the same rule again**, and they arrive through `Refusals.UnreadableAsync` with
a sentence rather than an exception: a query parameter a route cannot work without (`box`, `bounds`, the `x`
and `z` of a column), a value outside a closed set (`symmetry=rot_90` where the composer builds two, a shape
family that is not one), a body that is not the document the route takes. All of them are one fault — *the
request could not be acted on* — so all of them are `RQ1`, at 400, with `field` naming the parameter where it
has a name. A caller writing one parser for the studio is the whole point of there being one envelope, and a
route phrasing its own parameter fault costs exactly that.

**A person stated under something that is not a name** is the same rule over a field inside the document.
`PUT /map/{slug}/intent` refuses an author or contributor whose name is empty, past `AuthorNames.MaxLength`,
carries two spaces in a row, or holds a character outside letters, digits, spaces and `.,-_'`, with `field`
naming the person — `meta.authors[0].name` — and nothing written. A name **Mojang cannot answer for is not
this**: PGM takes a person as an account or as a pseudonym and either alone is a whole author, so an
unresolvable name stores as the second kind. What is refused is a string nobody could be called, and it is
refused rather than skipped because the alternative is a 200 crediting fewer people than the author listed.

**`RQ3` — a field went unread.** The document carried a property the reader had nowhere to keep. It is a
**complaint**, so it rides on the success response under `warnings` and the work still happens: the readers
upgrade stored documents in place and carry retired names forward, so a stored document legitimately holds
properties the current record does not, and refusing an unknown one would refuse every snapshot written before
the last shape change. What is left *after* the upgrade has run — a name no record has and no upgrade claimed
— is the honest remainder, and that is what is reported, by path (`roof.pich`, `wings[1].ptch`).

The walk goes down the **value** rather than the declared type, so a polymorphic member is checked against
what it actually became, and it matches a field by the name the **document** uses rather than the property's
own — a sketch shape states `min_x` and the property is `MinX`. Four things are deliberately exempt, and every
one of them is a false positive that would have made the warning worthless: a dictionary's keys, which are the
author's words rather than the record's — a theme names its own buckets; the **type discriminator**, which the
serializer reads to choose the very type being walked and which no concrete record carries a property for;
everything under a member held as **raw JSON**, which keeps whatever was written into it — a sketch's dressing
and each entry of its theme registry are held that way; and a property the serializer **ignores** outright,
which is not a landing place at all, so a document naming one is naming something nothing reads.

**It is asked on every write that takes one of the documents an author writes.** The two library readers take
it inside themselves, after their upgrade has run, because only they know when the retired names have been
carried forward. The plan, the sketch layout and the intent have no upgrade step, so the reading is taken at
the edge — `PUT …/sketch`, `PUT …/intent` and `PUT …/source` — over the body **as
posted**, before any of them stores what it was sent, because the posted
document is the only one the caller can correct.

`PUT …/source` carries four documents at once, so each path is prefixed with the member it was stated under —
`layout.setupp`, `intent.teamz`, `refinement.themeByHeigth` — since a bare `meta.athors` cannot say which of the
four said it. A member the source itself does not have is named bare (`refinment`).

**`RQ4` — the route names a subject the studio does not have.** A slug no map is stored under, an id no
library row carries, an artifact a stage has not produced yet. It is **404 with a body**, because an empty one
cannot say whether the identifier was wrong or the route was — `PUT /map/typo/sketch` and
`PUT /map/voidwatch/skecth` are otherwise the same answer, and the second is the one a caller cannot guess at.
The finding names what was looked for and the identifier it was looked for under.

**Three refusals say the request conflicts with what is stored, each under its own id.** `RQ5` is a slug, a
name or an id already held; `RQ14` is a library entry something still uses; `RQ13` is a write against a
document somebody else has already replaced. Each is **409**, and the finding's subjects name what is in the
way — the map already holding the slug, the styles still using a roof — so a caller can act rather than guess.
They are the refusals where nothing is wrong with the request at all.

**The stale write, `RQ13`, is the one a caller opts into.** Every write in the studio
replaces: an edit reads the whole map document, patches it and writes the whole document back, and an artifact
is one row a save replaces. Two callers doing that at once keep only the second, with the same status and the
same body either way — so the loss is invisible from the response, which is why it needs a mechanism rather
than care. Each document carries a **revision**; a read answers it as an `ETag`, and a write may state it back
as an `If-Match`. A write whose `If-Match` names a revision the document is no longer at is refused, naming
both numbers and saying to read it again and re-apply — the studio cannot merge two whole-document writes, and
guessing at one would lose whichever half it guessed against.

A request with **no** `If-Match` states no precondition and writes, exactly as it did before there was a
revision to state. Protection is opted into by having read first, which is the only way it can mean anything;
requiring the header would make every caller read before every write. An `If-Match` that is not a revision at
all is refused rather than read as an absent one — a caller that meant to guard its write is not quietly left
unguarded.

**It is 409 and not 412.** `412 Precondition Failed` is the header's own status, and `RQ13` answers 409
because the studio has one refusal envelope and 409 already means *the request conflicts with what is stored*,
which is exactly what a stale write is. A caller writing one parser for the studio is the whole point
of there being one shape, and a second status carrying a different body for the same class of fault costs
precisely that.

**The map document and each artifact are versioned apart**, because they are separate documents with separate
writers: a caller holding the sketch layout's revision has said nothing about the map's, and one counter would
refuse a metadata patch because somebody saved a drawing.

**A revision never names two boards.** A plan's, a sketch layout's and an intent's revision is the number of
the change that last wrote it, numbered per slug by the map's change log, and the slug's last number outlives
a reload, which replaces the map's row, and a deletion. A drive makes the same writes on every run, so a count
restarted by the reload would stand the rebuilt board at the revision a browser tab read before it, and that
tab's save would pass its guard and write the old board back. A tab holding a revision from before a reload is
refused `RQ13` like any other stale write.

**`RQ6` — a document the studio stored will not read back.** A plan row, an artifact, a snapshot written under
a shape no reader claims. **422** rather than 500, because it is data rather than a defect and writing the
document again clears it; and deliberately not `RQ1`, which would blame the request that merely asked to read
it — an agent told its own posted document is unreadable looks in the wrong place.

**`RQ7` and `RQ8` — the write is not the caller's to make.** A read is open to anyone and a write needs someone
on the studio's whitelist, so a write from a signed-out request is **401** under `RQ7`, and one from a
signed-in person it is not theirs to make — not on the whitelist, not the map's owner or credited author, or an
admin's route — is **403** under `RQ8`. Both are written by the access layer rather than by any endpoint, so no
route's own table repeats them; `docs/access.md` says which route needs what.

**`RQ9` and `RQ10` — nothing is wrong with the request, and the deployment lacks what the route needs.** A
sign-in on a studio with no Discord application is `RQ9` (`docs/access.md`), and a read drawn with Minecraft's
own block textures on a studio that has none is `RQ10` (`docs/world-scan/read-backs.md`). Both are **503**,
because no change to the request helps, and each rule's fix names the settings that would. An export is the
one route `RQ10` does not refuse: its world goes without the `map.png` the textures would have drawn, and the
finding rides beside it in `Pgm-Warnings` as a complaint. Handing the author's notes to an agent on a studio
that names none is `RQ12`, and one whose Routine refused the hand-off is `RQ19`, both **503** for the same
reason (`docs/tools/sketch.md`, *Handing the notes to an agent*); `RQ19`'s message names the status the
Routine answered. A hand-off with no note open, or none written since the last one, is `RQ16` at **409**.

**`RQ11` and `RQ18` — the studio is building as much as it builds at once.** A route that builds a world waits
its turn in the build queue: one that waits past its limit is `RQ11`, and one that finds the queue full, for
the studio or for its caller, is `RQ18`. Both are **429** with a `Retry-After`, refused before the handler
runs — or, on a render, once it has found no kept picture to answer with. Nothing is wrong with the request and asking again later answers it; the queue and its bounds are in
`docs/access.md`, and no route's own table repeats the code.

**`RQ20` and `RQ21` — joining the studio.** A person waiting for approval who already owns as many maps as
`Access:UnapprovedMapLimit` allows is refused another `RQ20` at **403**, raised where every map is originated
(`MapOrigin`). Joining as, or moving someone to, a Minecraft account already someone's on the studio is `RQ21`
at **409**. `docs/access.md`, *Signing yourself up*.

**`RQ15` and `RQ17` — the request is well formed, and what it asks for is not there to give.** Deleting a
map's straight-down view, which every map keeps, is `RQ15` at **409**. A read or a picture that finds no
ground, block or place to stand where it asks — a world with no ground column, a point off the world, a camera
with nowhere to stand — is `RQ17` at **422**, and its message names the place.

**`RQ2` — the fault is the studio's own.** Something escaped an endpoint that no gate refused. It stays a
**500**, because dressing a defect as a bad request sends an author hunting a mistake they did not make; what
it buys is that the caller gets this envelope instead of a .NET stack trace, and the trace goes to the log. It
should never be seen, and one appearing is a bug report rather than an authoring problem.

**A caller that hangs up is not `RQ2`, and is not answered at all.** A request the client abandons cancels
`RequestAborted`, every endpoint takes that token, and whatever it was awaiting throws — so a disconnect
reaches the middleware wearing the same clothes as a defect. It is neither logged nor answered: there is
nothing to report and nobody to answer, and the envelope would be written to a socket that has gone. What
separates the two is the token rather than the exception, because a server-side timeout throws the same type
while the caller is still waiting and *is* worth reporting; `Api/Http/ClientDisconnect` takes both halves, so
a defect that merely coincides with a disconnect stays a defect. The sketch tool produces these deliberately —
its autosave cancels the previous in-flight write on every edit — and the abandoned write is inside a
transaction that never commits, so the document is untouched and the next save carries the newer state.

**A `catch` around a build or a solve names the faults a document can cause, and nothing else.** Catching
everything and answering 400 dresses a defect as the author's mistake: a null dereference in the rasterizer
reaches them as a fault in their board, and the exception's own sentence goes nowhere. So each of the five
preview and render endpoints filters by type — `JsonException`, `ArgumentException`,
`InvalidOperationException`, `FormatException`, `OverflowException`, `KeyNotFoundException` — and answers
`RQ1` **carrying the reader's fault**, said through `JsonFaults.Said`; anything else reaches the middleware, which logs the trace and
answers `RQ2`. The export's composer lets the exception propagate for the same reason: it has no logger of its
own, so swallowing one loses the only copy.

**A gate never returns null and never throws.** The one exception is a document that will not parse, which
cannot carry on to collect a second fault; it throws, and the exception carries its finding so the gate above
it answers in this shape anyway. A **resolve** is a different thing again and keeps its own shape:
`RoomFrames.ResolveRoom` answers a room *or* a refusal, because it is producing a value and stops at the first
thing that makes producing it impossible, where a gate reads a document and collects everything wrong with it.

## Looking one up

`GET /api/rules` answers **every rule the studio can cite**, with what it means and what to do about it — the
question a reader has on meeting an id in a refusal and the one nothing else answers. `?family=PL` narrows to
one family, `?rule=WL2` to one rule; a name nothing matches is an empty list rather than a 404, so a caller
asking "is there a rule called that" does not have to tell an absent rule from a mistyped route by the status
code. Each row is `{rule, family, owner, means, fix, category, concerns}`, with `level` and `levelSource` where a
setting states one (*Which rules stop the work*), and `owner` is the file
to read next.

```json
{
  "rule": "PL9", "family": "PL", "owner": "PgmStudio.Pgm.Boards.BoardRules.WoolUnreachable",
  "means": "A wool has no route from a capturing team's spawn.",
  "fix": "Either add a shape to `shapes` or a piece to `pieces` with a shared edge with the ground on each side, or add a build region to `build.areas` or `zones` that touches both.",
  "category": "unplayable", "concerns": ["plan", "objective", "spawn"]
}
```

**Nothing in that answer is written twice.** A gate rule's `means` is the `<summary>` beside its own `const`
and its `fix` is the `<remarks>` of the same docstring, read out of the XML documentation file the compiler
emits — so the sentence a caller is shown is the sentence in the source, and there is no catalogue to fall out
of step with it. Every rule is read this way, the layout rules included.

**A layout rule is a constant in `LayoutRules`, and the sites that raise it name it.** A plan-validator lint,
an evaluator term's `RuleId` and a producibility finding each reach one as `LayoutRules.<Name>`, so
a typo is a compile error and a rule nothing raises is a constant nothing names, which `RulesEndpointTests`
fails on. The code is the one source of a rule: what it refuses is its `<summary>`, what to do is its
`<remarks>`, and `GET /api/rules` answers both. The argument the layout rules were first derived from is history
(`docs/generator/rules-history.md`), frozen and not served.

**A layout rule states one limit, with its numbers.** Its `means` takes one of the shapes below. A limit
learned from the seed maps is stated as its numbers like any other, and `RuleBandDriftTests` fails when a
re-learned band and the text that states it part. Where a ruling came from is not served: every rule comes
down to the author's rulings and the maps they traced, and an agent acts on the limit, not its history.

**The category is what a caller branches on, and the concerns are what a prefix could never carry.** An id is
specific, stable and for a reader; `category` is the closed set an agent reads instead of learning every id —
`malformed` (fix the shape), `unknown` (fix a name), `conflict` (choose which wins), `unsatisfiable` (change
the design), `unplayable` (change the map), `unfinished` (finish what was left at a default nobody chose: the
map plays and looks unfinished, as a room left in the bedrock box does), `forbidden` (ask for something
else), `unavailable` (try again, or
look upstream), `internal` (report it). Each word is defined by the action it implies rather than by how the
fault sounds, which is what lets a caller act before reading a sentence. `?category=unplayable` answers every
rule they would treat the same way, whichever gate asks it.

`concerns` is what the rule is about, one word or several, from a closed thirteen: `request`, `board`, `intent`,
`objective`, `spawn`, `terrain`, `structure`, `feature`, `material`, `style`, `theme`, `world`, `studio`. A
rule concerns a **combination** — `WX6` is a board, a structure and an objective at once, `WX17` a structure, a
spawn and an objective — and a family prefix is one token, so it names the loudest and the rest goes unsaid. The list is
uncapped. `?concerns=objective` answers every rule that touches one; repeating it **narrows**, so
`?concerns=objective&concerns=board` is the board half of *One question, asked at every grain* above — `WX6` and
`PL9`, without the two that ask reachability of built ground. A word outside either set is refused as `RQ1` at
400 rather than answered with an empty list, which a caller would read as "no rules do that".

Both come off a **`[Rule]` attribute beside the constant**, so they are declared once per rule rather than
restated at each site that raises one: a rule raised from several sites would otherwise have each of them
restating what another already fixed, with nothing checking they agree.

**Four rules carry no category** — `WX1`, `WX5`, `WX7` and `WX9` — which state how a room frame is derived
and refuse nothing: no finding cites one, so there is no caller to branch and nothing to do. They are
constants because a rule may not live only in a markdown file, and what they answer is a reader who met the
id in `structures.md`.

**The numbers have their own endpoint.** `GET /api/rules/terms` answers every evaluator term with the band it
is scoring against right now — `{term, rule, kind, band, bandSource, learnsFromTraced}` — read through the
same resolution the scorer uses, so the number served is the number enforced. `bandSource` says where a band
came from: `authored` (a ruling stated on the term itself, e.g. `goal-spawn-ratio`'s `[3.0, 4.0]`),
`envelope` (learned from the teaching seeds by `envelope-stats`), or `none` (a dormant soft term, or a hard
term, which refuses rather than scores). The one authored number that is not a term — the road standoff — is
`DR-ROAD`'s, whose catalogue sentence carries the per-kind values from `PlacedProp.RouteStandoff` and is
drift-pinned to them by `DressingRulesTests`, as `GO1`'s prose is pinned to its term's band by
`RuleBandDriftTests`.

**A person reads the same two answers at `/rules`.** The page lists every rule by family, in the order a map is
made — the request, the plan, its game settings, the sketch, the built world, its decoration — one line each:
the id, the first sentence of `means`, and the category as the action it asks for. Its rail filters by text, by
kind (a gate's check or a layout rule), by that action and by `concerns`; the nine categories read *Fix the
format*, *Fix a name*, *Choose which wins*, *Change the design*, *Make it playable*, *Finish it*, and after a rule — being
the three that are not the author's to fix — *Ask for something else*, *Try again later* and *Report it*.
Below 960px the rail folds above the list behind a *Filters* button that carries the count. Opening a rule
shows, all at once, `means` and `fix`; then its `concerns`, the bands its terms score against, the rule's place on
the reachability ladder above, the type that defines it and its address at `GET /api/rules?rule=ID`, beside which
an admin finds the API docs. `/rules?rule=PL9` opens on one rule, which is where every check list in the
studio links a rule id to. The rules' own words are the server's; what the client adds is the action names,
the family names, the term labels and the ladder's five questions (`RuleWords`).

### How a rule's two texts are written

**The same meaning is written the same way in every rule.** A reader comparing two fixes, or an agent turning
one into an edit, reads a different spelling as a different edit, so each thing a text says has exactly one
form. `RuleTextTests` holds every rule `GET /api/rules` serves to every form below; a form a new rule needs is
added there before the rule uses it. The word budget, the forbidden marks, the hedges and the retired names are
the rule-text surface in `PgmStudio.Vocabulary.Writing`, shared with the glossary, the screens and the documents.

**Each text is at most 35 words, in the glossary's words.** A rule never explains a term and never uses a name
the glossary lists as another name for one; "usual", "typical", "too", "enough" and their kin stand where a
number belongs and are refused. Neither text names code, a rule id, an endpoint or a file, and neither uses a
dash, an arrow, a comparison sign, parentheses or a semicolon. Only the fix marks a field, in backticks.

**The `means` opens with the thing the author made or the request sent, and takes one shape.** A minimum is
"*X* is less than *N* blocks", a maximum "more than *N*", a band "is not between *A* and *B*", a floor met
"is at least *N*", a count "has more than *N*", an absence "has no", a presence "has a", a contact "touches"
or "overlaps", a step "stands *N* or more blocks above or below *Y* where they share an edge". A name that
resolves to nothing "names a *thing* that does not exist", a value outside its set "is not one of", a material
"is built of", two values at once "both", a duplicate "the same", a right the caller lacks "may not", a
service that is silent "did not answer", a fault in the studio "failed to". Two statements that disagree are
one sentence, "*X* …, and *Y* …". A measured distance opens its sentence ("The walking distance from a spawn to
its team's nearest wool is …"), and a range is always "between *A* and *B*", never "*A* to *B*". A means says
what was made and never why it is refused: no ", which …", no ", but …".

**Every action in a `fix` opens with one of sixteen verbs**, and a synonym for one is refused:

| verb | for |
|---|---|
| Add · Delete | an entry: "Add *X* to `list`", "Delete *X* from `list`" |
| Move | a marker ("the spawn in `placements.spawns`") or a piece or zone by its `rect` |
| Widen · Shrink · Lengthen · Shorten | a size, always of "the `rect` of *X*" |
| Merge · Split | "Merge *X* into one entry in `list`"; a split names what it splits with |
| Set | a value: "Set the `field` of *X* to *V*", "to at least *N*", "to between *A* and *B*", "to `null`" |
| Change | a value chosen among existing ones, or one reached by degrees: "Change the pair in `walls` to one whose …", "Change the `footprint` of … until …" |
| Level | ground, with terraform |
| Send · Wait | a request: "Send the request again with `parameter` set to *V*", "Wait *N* seconds, then send the request again" |
| Ask · Report | a person: "Ask the person who runs the studio to …"; "Report the error with the `error` and `message` of the response" |

**A field is one dotted path, and the thing it belongs to follows "of".** "Set the `globals.observerY` of the
plan", "the `spec.ridge` of one wing", "the `teams` of the game settings"; a list holding the thing is "in
`list`". A value a field takes is in backticks (`null`, `true`, `rot_180`); a number is not. What a finding
points at is "the *field* the finding names".

**An alternative between actions is one sentence, "Either *X*, or *Y*."** Each side opens with its own verb,
and a plain "or" joins nouns only. A sequence is "*X*, then *Y*". Where the action depends on the case, each
case is its own sentence ("Set the `cellSize` of a `cell` pattern to at least 2 blocks. Set the `scale` of a
`noise` pattern to at least 2 blocks."). A target closes the sentence as "until … is between *A* and *B*" (or
"at least", "at most"), after Change, Move or a resize, never after Set; a direction is "closer to" or "farther
from". An action names its object with "the", never "this" or "those", and never hides a second verb behind
"by …ing".

### How a finding's message is written

**A rule says what is wrong in general and what to do; a finding's message says which thing and how far.**
The message is one sentence, starting in lower case with the thing's kind and id ("spawn 's-red'", "pieces
'a' and 'b'", "box 'hub'"), then where it is when the check knows a coordinate, then the number it measured
against the limit it broke: "wool 'w-far' has a walking distance of 61.5 blocks to the crossing, more than
50 blocks". A message carries no reason and no fix, since the rule it cites states both, and it uses no
dash or sign where a word belongs: "less than", "more than", "by" for a size.

**The helpers write the shape, so a check states only its thing and its numbers.** A soft term names its
unit (`SoftTerm.Unit`) and the thing it measured (`Reads`); `Measures` writes the value and the broken edge,
and the edge exactly as the rule text writes it, which `RuleBandDriftTests` reads through the same method.
`Wording.Count` writes a count with its noun ("1 block", "3 blocks") and `Wording.Ids` a list of ids ("'a',
'b' and 'c'"), and both sit in `PgmStudio.Vocabulary`, so every check that counts or lists reaches the same
pair. The plan checks name a band's broken edge with `Beyond`; the decorator's `Declined` opens every decline
with the prop's kind and id.

**A thing that is absent, taken or of the wrong kind is said one way everywhere.** Most messages measure;
the rest report one of a few states, and each state has one phrasing, so a caller matching a message and a
reader scanning a list meet the same words from every gate:

| State | Phrasing |
|---|---|
| the named thing is not stored | `house 'oak' does not exist` |
| the request leaves a parameter out | `` the request states no `slug` `` |
| the thing names something its owner lacks | `the apply rule names region 'mid', which the document does not have` |
| a word outside its closed set | `` `kind` 'tower' is not one of house, wall, tree `` |
| a thing naming a word outside the set | `layer 'roof' names material 'x', which is not one of stone, wood` |
| a name someone else holds | `region id 'mid' is already taken` |
| a value of the wrong type | `` `radius` is not a number ``, `` `y` is not a whole number `` |

**`FindingMessageTests` holds every message in `src/` to this.** It finds each call that carries a message — a
`Finding`, written out, qualified or target-typed, the plan checks' `Lint`, the decorator's `Declined`, the
request refusals, the editors' faults and the evaluator's term scores — reads the literal text of its message
argument, and refuses a capital, a full stop, a symbol, a reason or a fix in prose, a rule or task id, a name
from the code, words in parentheses, "this" where every message says "the", a retired glossary word, and the
phrasings the table replaces ("not found", "is required", "already in use", "invalid", "unknown"). The
document readers' faults are carriers too — a `JsonException`, a `DocumentFault`, a `DressingParseException`
and the map parser's `UnsupportedMapException` — read as the predicate a refusal says after the field. A
message built elsewhere and passed through is read only where its builder is itself a carrier.

## Adding one

A new gate writes findings; it does not write a shape. A check that reads one station's input is a method marked
`[Check(station)]` and needs no caller (*How a gate is called*); a gate that stops one route is named `Check`
and returns `Findings`. Either way, put the rule id in
the `*Rules` class beside the rule that fires it — never as a literal at the throw site, which is how `OB20`
spent a release as a bare string and `OB19` with no id at all, and **never as a second `const` aliasing one
that exists**, which is what `ObjectivePlacement.Rule` and `DressingScope.Rule` were until the catalogue listed
their ids twice. Give it a **`<summary>` saying what it refuses and a `<remarks>` saying what to do about it**, in the
glossary's words (`GET /api/glossary`): a rule never explains a term, and a word it needs that is not there
joins the glossary first —
those two are what `/api/rules` answers with, so a rule written with only the first is listed with no fix and
`RulesEndpointTests` fails. Give it a **`[Rule]` attribute** beside the constant with its category and the one
to several things it is about; a rule added without one is listed with neither and fails there too. A rule that
refuses nothing takes the concerns-only form, and `RulesEndpointTests` names the four that may. Add its row above, and answer through `Refusals.StopAsync` (an endpoint) or
`Refusals.Of` (a typed body). A gate below `Api` hands its findings up and the HTTP layer renders the
envelope, so there is nothing to build by hand. A rule about a map *as it is played* is the
author's to state before any of that: see the human-oracle rule in `CLAUDE.md`. Once stated, it goes in
`LayoutRules`, one limit per constant, its argument in its `<remarks>`.
