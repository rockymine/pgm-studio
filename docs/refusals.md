# How the studio says no

Every check in the studio answers in one shape, the **finding**. A plan refused for its structure, a house paint
refused for its blocks and a map refused at export for its gamemode all answer findings, so a client reads a
refusal the same way whichever check raised it. This document says what a finding, a refusal, a complaint and a
rule are. The rules themselves are served by the studio: `GET /api/rules` lists every one, and this document
lists none.

## A finding

A finding is a **name**, a **sentence**, and **what it is about**.

The name says in words which rule or criterion raised it, such as `piece back from road`, and is on every finding. The older
**rule id**, `rule`, stands beside it and is stable forever, so an agent or a canvas can key on it. A criterion no older
rule stands for answers its name alone and no `rule`.

The sentence carries the measured numbers, so it says *this one is 2 × 8* and the author can act on it. What it is
about is a **field** where a document field is nameable and **subjects** where the fault names pieces, pieces, zones or wings the editor can highlight. A
finding carries either, both or neither.

**A finding has one of three severities, in order of what it took, or none.**

| Severity | Means | Where it travels |
|---|---|---|
| refusal | the work stopped, and nothing was built, stored or exported | the refusal envelope, on a 4xx or 500 |
| decline | the work happened, and one thing the author wrote is missing from it, such as a tree the decoration pass could not seat | `warnings` on the success |
| complaint | the work happened with everything in it, and something looks wrong or a size is off | `warnings` on the success |
| none | a report: the finding states what was measured and judges nothing | `warnings` on the success, with no `severity` key |

The decline is the one a caller most needs. A 2xx with a decline under `warnings` is the only answer to *did
everything I posted survive*.

**A finding says where it belongs and which blocks it means:**

| Key | Holds |
|---|---|
| `group` | what it is about: `ground`, `zones`, `goals`, `pieces`, `layout`, `blocks`, `reading` or `request` |
| `stage` | the stage of the build that found it: `ground`, `game pieces`, `paint`, `caves`, `fluids` or `populate`. Absent for a fault of a document or of the finished map |
| `blocks` | how many blocks (`count`), the box around them (`min` and `max`, both blocks of the box) and the first ten (`listed`), each x, y, z. Absent where it names none |
| `blocks.places` | the three places holding most of the blocks, the largest first: `count`, the box, and `at`, the x and z where the place is widest. `placeCount` counts all of them |
| `against` | what the subject was measured to, such as `house:spawn:spawn-red#0`. Absent where it is measured alone |
| `causes` | up to three pieces that caused it, the largest share first (next section). Absent where the build log names none |
| `measured` | the `value` read and the range it is held to, with the `measure` and the `unit` where a criterion states them |

**A finding is written on one line in one way.** `Finding.Line` is the verdict, the name with the id after it, the
sentence and the field: `decline piece back from road (DR-ROAD): fails tree:t1: 2 blocks from path:p … (dressing.pieces)`. The report, the
criteria read, the claims read and the log of pre-flight all print it.

**The sentence of a criterion is written from these fields, always in this order:** what fails and what was measured, the
places, the cause, the suggestion. `Sentence` in `PgmStudio.Criteria` writes it and no measure does. Where the build
log names no piece it says `No cause found.`, and where no change is known `No suggestion.` An id prints without `#0`.

**The judge asks the build log for the cause** (`Causes`). What it asks stands beside each measure and each relation of
`MeasureCatalogue`, as a `LogQuestion`:

| `did` | Asked of | Means |
|---|---|---|
| `stands` | walks and distances | the position is the cause. Both ends are named, each with `at` |
| `sized` | lengths and widths of a drawn zone, hole or lane | the size is the cause |
| `inTheWay` | views and ways to open sky | the piece laid the blocks that hide the subject |
| `ground` | climbs and raised goals | the piece laid the ground there |
| `dugBeside` | what is seen, loose or uneven | the piece took away what stood beside, over or under the blocks |
| `painted` | soil, colours and paint | the theme or paint rule that gave the blocks their material |
| `took` | any block | the piece took the block away or stands in its place |
| `laid` | any block | the piece laid it. Asked last |

Where only the piece itself would be named, the sentence has no cause. Copies of a piece count as one cause. A clean-up pass (`fix`) is never one: the piece that owned the block before it is.

**A finding states up to three `suggestions`, the smallest first.** Each names the document (`refinement`,
`places`, `layout`, `intent`, or `request` for a parameter to send again), the path, one of four operations
(`add`, `set`, `move`, `remove`), the value, and the change in words. A reader applies one of them as it stands. None
of them is the only change that would do. `GET /map/{slug}/diff` answers changes in the same record, each with
`before` beside its `value`.

**A criterion suggests only what it was asked again about.** It moves the tree, boulder, chest, cloud or object it
judges, or the one that causes the fault, up to 16 blocks to one of four sides, together with its copies. The criterion
holds there, and the piece fails no rule of placing that it does not fail already. Where nothing holds, the sentence ends
in "No suggestion." and the member is absent. Houses are not moved.

**A finding about one field states its `fault`.** The `fault` names the document, the value and what the field takes,
under one of five kinds:

| `kind` | Means |
|---|---|
| `required` | the field has to be stated and is not |
| `unknown` | the word, text or block is outside what the field takes |
| `outOfRange` | the number is outside its limits, or a list has too few or too many entries |
| `duplicate` | the id is stated more than once |
| `unresolved` | the field names an id that nothing in the document states |

Such a rule is a `FieldRow`: the document, the field, what it takes, whether it has to be stated, the rule and its
verdict. `FieldCheck` walks the rows of a document. The rows of a document stand in one `*Fields` class, such as
`LayoutFields`, `IntentFields`, `HouseStyleFields` or `XmlFields`, and `FieldTableTests` reads them all.

**A map PGM would not load is refused at the export.** `LoadCheck` reads the finished `map.xml`, whatever the origin of
the map. The rows of `LoadTable` state what PGM asks of each field, and the message carries what PGM answers. An id is not
looked for in a map that names an include, since the include may define it. Material names are not checked.

**`cites` names what to read next** where the rule id is not enough: the layout rule the fault falls under, or
the open task that would resolve it.

```json
{
  "name": "tree on soil",
  "group": "pieces",
  "message": "tree on soil fails tree:olive-2: 4 of 12 blocks are rooting soil, with 8 Red Sand, at least 0.5. 8 blocks in 3 places: 5 at (53, -48), 2 at (55, -46), 1 at (56, -49). Cause: paint:badland painted all 8. Suggested: move `dressing.pieces[olive-2]` 1 block east to (55, -48), or move `dressing.pieces[olive-2]` 3 blocks south to (54, -45), or move `dressing.pieces[olive-2]` 4 blocks north to (54, -52).",
  "severity": "complaint",
  "subjects": ["tree:olive-2#0"],
  "causes": [{"piece": "paint:badland", "did": "painted", "blocks": 8, "of": 8}],
  "suggestions": [
    {"document": "layout", "path": "dressing.pieces[olive-2]", "op": "move", "value": {"x": 55, "z": -48},
     "says": "move `dressing.pieces[olive-2]` 1 block east to (55, -48)"},
    {"document": "layout", "path": "dressing.pieces[olive-2]", "op": "move", "value": {"x": 54, "z": -45},
     "says": "move `dressing.pieces[olive-2]` 3 blocks south to (54, -45)"},
    {"document": "layout", "path": "dressing.pieces[olive-2]", "op": "move", "value": {"x": 54, "z": -52},
     "says": "move `dressing.pieces[olive-2]` 4 blocks north to (54, -52)"}
  ]
}
```

`Finding` lives in `PgmStudio.Vocabulary`, the leaf every check, the HTTP surface and the client reach, so the JSON
above is the record itself. A rule's category and concerns belong to the rule, and a caller joins them from
`GET /api/rules`.

## A refusal

**A rule may refuse on three grounds only**, and its `stops` in `GET /api/rules` says which:

| `stops` | A refusal keeps this from happening |
|---|---|
| `load` | PGM does not load the map |
| `finish` | the match cannot be finished, such as a goal nobody can reach or break |
| `read` | a request or a document cannot be read or stored, or a piece cannot be built at all |

A rule without `stops` never refuses. A wrong look or a wrong size is a complaint, and an author keeps the number of
complaints small. The code check `words-refusal` fails a finding that refuses under a rule naming no ground.

A refusal is a label, one sentence, and the findings:

```json
{
  "error": "invalid house",
  "message": "`paint` is not a list of paint rules",
  "findings": [ { "rule": "RQ1", "message": "…", "severity": "refusal", "field": "paint" } ]
}
```

`error` is a short label, so a client can show something before it reads a finding. `message` is the
findings' sentences joined with `; `.

**An export names every rule that refuses it.** The stored documents, the map file and the built map are all asked before
one stops the export, so `error` is `refused by` and the names of the rules, joined with `; ` for a person to read. A
reader takes the rules from `findings` and never splits `error`.

**The pre-flight asks the same.** `GET /map/{slug}/preflight` and the export call `MapExport.Ask`, so a refusal of one is
a refusal of the other. Both also list what the build said while it ran and
every criterion the map fails, which is a report where the criterion has no verdict. A report stops nothing. So
`/criteria` and the preview name nothing the pre-flight leaves out.

**The built map answers in place of the drawn board.** The drawn board is flat, so its walks are measured shorter or
longer. What both fail is listed once, with the number of the built map. A complaint of the drawn board that the built map
meets is gone. A refusal of the drawn board stays, and so does what the built map could not judge.

**A thing that hangs in the air is no ground.** The board's islands and holes leave out a thing over the void that no
block face ties to the bottom of the world, as `piece held` asks, unless a player walks onto it.

**`GET /map/{slug}/findings` builds nothing**, so it lists every complaint of the drawn board. Hills, stairs and
modifiers still change the walks behind them. The pre-flight says which remain.

**Every list of findings comes in one order**: refusals, declines, complaints, reports, and by piece inside each
(`Findings.InOrder`). The findings under a refusal keep the order of the document they fault.

**A list can be asked for in part.** `GET /map/{slug}/findings`, `/preflight` and `/criteria` take these words, which
narrow together, through the one `FindingFilter`. `piece`, `stage`, `from`, `to`, `box` and `masks` are the words of the
record read and are read by the same reader (`StepWords`). `/findings` reads the drawn board, whose findings have no step,
so it refuses `stage`, `from`, `to` and `masks`:

| Word | Keeps the findings |
|---|---|
| `piece` | about one of the pieces: a column read's id (`house:kiosk#0`), the author's own (`kiosk`), a whole kind (`fix`) or a house use (`spawn`) |
| `stage` | brought in by a step of one of the stages |
| `from`, `to` | brought in by a step after `from` and up to `to`, named as `?stage=` names them or numbered as the record numbers them |
| `box`, `masks` | that name a block in the volume and that every mask holds for, at the finished world |
| `at=x,z` | that name a block in that column, or are about a piece or a zone covering it. Ground counts only by the blocks named |
| `verdict` | of one verdict |

**A finding names the step that brought it in.** `stage` and `step` are the last record step to lay or take a block the
finding names, else the last step of its pieces, else the last step on a block over or under one. A finding about the whole
map has neither, and neither has one of a drawn board. `from`, `to` and `stage` leave those out.

`exportReady` and `refuses` speak of the whole map whatever is listed.

**A refusal says which checks did not answer.** A build that ended early has no finished map to ask, and a check can
break on what an earlier one refused. One report, `EX13`, then names what was not asked.

**A request with `format=text` is refused in text**: the label on the first line, then each finding on a line of
its own, as `Finding.Line` writes it.

**The status code says what kind of request failed.** 400 is a document wrong as posted, 404 a subject the
studio does not have, 409 a well-formed request that conflicts with the map's state, 422 one that cannot be
processed, and 500 a fault of the studio's own. Each route declares its codes through `Answers.Refuses`, so the
schema at `/api/openapi/v1.json` carries them.

**Every failure under `/api` answers this envelope.** `Refusals` writes all of them, the binder's included: a
request that will not read answers `RQ1` per field, named as the wire spells it. A caller writes one parser.

**A JSON body is read against the form its route publishes, before any reader meets it.** An empty entry, a value
of the wrong kind, a word that is not on the list, a kind of a form that does not exist and a field the form does not
declare each answer 400 `RQ1`, with the place in `field` and what the field takes in the message. `BodyForm` reads the
forms from the API document. A `PATCH` may take a field away with `null`, and an empty text in a field of words counts
as not stated.

**A name matches exactly, case included.** A `PUT` also takes the names its path's `GET` answers, so that a read can
be sent back.

**A stored document with an empty entry answers 422 `RQ6`.** The store checks layouts, intents and library rows as it
hands them out.

**A request no route takes answers it too.** `UnroutedRequest` answers 404 for a path the studio does not have, 405 with
the verbs the path takes in `Allow`, and 415 for a content type the route does not read.

## What a success carries

**Complaints and declines ride a success under `warnings`.** A 2xx JSON object carries the key when something was
complained about or declined, and no key when nothing was, so a caller reads `warnings ?? []`. Middleware writes
it over whatever the route answered, so a route that ran a check never drops a complaint or a decline.

**A success that is not JSON carries the header `Pgm-Warnings`**, the count and then each rule id once:
`3 DR-CLAIM DR-KEEP`. A finding without an id is named there by its name joined by hyphens. The export zip and the XML route answer it, and the zip also holds
`region/dressing-report.json`.

**An export asked to override its refusals turns them into complaints.** `GET /map/{slug}/export` and
`…/xml` take `override=true`, and then no refusal of a check stops them: each rides on the success as a complaint
under its own rule, behind one `EX10` naming the rules that refused. A refusal that leaves nothing to write,
such as `SK2`, still stops the export, and an export that cannot be written past what a refusal found answers
the refusals raised up to there.

**A check that was not asked is a finding under `unasked`.** It is a report of rule `EX13`, *checks not asked*: its
`subjects` name the checks and its `message` says why, and which request asks them. `warnings` holds what was found, so
the two never share a key. A write of one part of a sketch, `findings`, `preflight` and `sketch/placement` carry it.

**A report whose subject is findings answers them as its body.** `findings`, `preflight` and `wool-availability` hold them
under `findings`. A cell mask answers the declines of its cells under `refused`, one per rule with the cells in
`measured`. A card of the Generator answers the criteria its board fails under `complaints`.

**A reading that cannot be made answers why as a finding.** In `GET /map/{slug}/report` it stands in `missing`, beside the
route it belongs to.

## A rule

**A rule has one name in words**, stated as `Name` in its `[Rule]` attribute, or by the criteria that cite it.
`RuleNamesTests` holds the names to plain words and to one rule each.

**A rule id is grouped by what it is about**, and the same rule is asked wherever its question comes up. An
goal rule asked at the composer and again at export keeps one id, so a reader meets one name for one
question.

**Each rule carries a category and its concerns.** The category is the one word a caller branches on:
`malformed`, `unknown`, `conflict`, `unsatisfiable`, `unplayable`, `unfinished`, `forbidden`, `unavailable` or
`internal`. The concerns are the things the rule is about, such as `plan`, `objective` and `spawn`, and
`GET /api/rules?concerns=` filters by them.

## One question, asked at every grain

**A question is asked at each level a map is described at, and a finer level can undo what a coarser one
passed.** Reachability is asked of one plan piece, of the whole plan, of the built ground and of one piece on that
ground, each under its own rule. A plan that passed can rasterize into ground that does not connect, and a house
can land on ground that was walkable. Asking the question at every grain is what lets a refusal name the exact
thing that is wrong. In `GET /api/rules` those rules carry the same `question`, and each says in `asks` what it looks at.

## Which rules stop the work

**A rule's level says what a finding citing it does on this studio.** `refuse` stops the work, `hint` lets the
work go ahead with the finding beside it, and `measure` lets it go ahead with the finding read as a value
against a range (`measured: {value, low, high}`). A decline keeps its severity whatever the level.

**The level comes from the first place that states one**: an admin's setting, stored and set on the rules page or
with `PUT /api/rules/{rule}/level`; the configuration, `Rules:Levels:<rule>`; `Measured`, stated in
the rule's own `[Rule]` attribute; and the mode, `Rules:Mode`, `full` or `minimal`. The minimal mode turns every rule
into a hint except those with `keptInMinimal`. A rule no place states does what its code says. `RulePolicy` holds the order, and every row of `GET /api/rules` carries `level` and
`levelSource` where a setting states one.

**A setting that names no rule, no level or no mode stops the studio starting.** A setting that silently does
nothing is the fault a setting must avoid.

## Looking one up

| Ask | Answers |
|---|---|
| `GET /api/rules` | every rule and every criterion, one row for each name: what it asks, its verdict, when it may refuse, what it means and how to fix it, and a criterion with its limits |
| `GET /api/rules?for=boulder&format=text` | the criteria that judge one kind of piece; a fix is one or more examples and is absent where no correction is clear |
| `GET /api/rules?rule=everything reached`, `?rule=WL13`, `?group=goals`, `?concerns=objective` | the same rows, narrowed; a name nothing matches is an empty list |
| `GET /api/rules?measure=distance&format=text` | the one list of every kept distance |
| `GET /api/glossary` | every word a rule and a screen uses |
| `/rules` | the same rules for a person, by group, with each level and where it came from |

**The name is the key of a row.** Criteria split from one rule share its old id, so `?rule=WL12` can answer several
rows, and a criterion without an id has no `rule` or `means`: its `asks` and its limits say what it wants.

**A rule that may refuse says when**, in `refusesAt`:

| `refusesAt` | The rule is asked |
|---|---|
| `request` | of what a request carries or names |
| `list` | of the pieces read from a map's documents, before a block is laid |
| `stage` | when a stage of the build closes |
| `map` | of the finished map |
| `file` | when the `map.xml` is written |

A rule's `means` is the `<summary>` on its constant and its `fix` the `<remarks>`, read from the compiler's XML
documentation, so the answer and the code are one text.

## Adding one

1. Put the id as a `const` in the `*Rules` class beside the rule that fires it, once.
2. Give it a `<summary>` saying what it refuses and a `<remarks>` saying what to do, in the glossary's words.
   `RuleTextTests` holds both texts to the rule-text surface in `PgmStudio.Vocabulary.Writing` and to the fix
   grammar it states.
3. Give it a `[Rule]` attribute with its category, its concerns, its `Name` in words and its `Group`. Add `Stops` and
   `RefusesAt` where it refuses on one of the three grounds, and `Verdict` where it raises declines or reports.
   `RulesEndpointTests` and `RuleListTests` hold the columns.
4. Where the rule asks one field of a document, add a `FieldRow` to the `*Fields` class of that document.
5. Otherwise raise it where the thing is read, as `Findings` whose `Refuses` the caller asks: `DocumentCheck` for the
   stored documents, `MapFileCheck` for the map file. What a built map holds is a criterion, asked by the judge. Answer through `Refusals.StopAsync` from an endpoint or `Refusals.Of` from a typed body.

A rule about a map as it is played is the author's to state first, as `CLAUDE.md` says,
and it goes in `LayoutRules`, one limit per constant.
