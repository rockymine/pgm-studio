# Score boxes — a region that pays the team of whoever enters it

A score box is a region inside the `<score>` module: a player who walks into it, and passes its filter, pays
its points to their team. Maps built around one are played to carry yourself into the enemy's box, and the
box usually sends its scorer home through a portal on the same region, so a score is a run and not a camp.
This document is the contract, read from `tc.oc.pgm.score` in `PGMDev/PGM`, and what the corpus builds.

## 1. The box

`ScoreModule` reads every `<box>` of every `<score>` element. A box names its region by a `region` attribute
or a `<region>` child, and pays `points` — also spelled `value` — which is **0** where unstated on every proto
the studio reads, since `DEFAULT_SCORES_TO_ZERO`; a box paying only for items it redeems states none. A
`filter` decides who may score in it, and allows everyone where unstated; `silent` keeps the score out of
chat. A box may instead pay for items a player carries in, listed under `<redeemables>`; the studio does not
read those, so a box that states them refuses the map (`supported-maps.md`).

PGM tags a map with a box `scorebox`, but as an auxiliary tag carrying no gamemode: what PGM derives from the
module is `tdm`, and a score box map states `<gamemode>scorebox</gamemode>` itself where it wants to be listed
as one. Of the 78 corpus maps with a box, 26 state it.

## 2. The way home

A box is almost always paired with a portal on its own region. 82 of the 209 corpus boxes have one, and 69 of
those land the scorer in a `destination` region — their team's spawn — while 54 filter the portal to the same
team as the box. The pair is what makes a score a round trip: entering pays, and the same step sends the
scorer back to start again. The portal is the `<portals>` module's (`portals.md`).

## 3. What the studio reads and writes

`MapParser.ParseScore` reads each box into `ScoreConfig.Boxes` (`Pgm/Read/MapModel.cs`, `ScoreBox`): its region,
named or registered inline under a synthetic id, its points under either spelling, its filter and whether it
is silent. The writer emits `points`, and a region or filter the map wrote inline goes back inline.

In the map document a box is `score.boxes[]` (`Serializer.EncodeScoreBox`), and in the database one row of
that JSON in `score_box` (migration `M0072`), read back in document order.

Swept over both corpora, the 52 parseable maps carrying a box — 167 boxes — write every box back unchanged
through the XML and the JSON codec. The 23 that redeem items are refused.

| what a box states | boxes |
|---|---|
| `points="1"` | 122 of 209 |
| no points | 24 |
| a filter | 161 |
| `silent` | 85 |
| redeemables | 38 |

## 4. Authoring a box

`MapIntent.ScoreBoxes` states a board's boxes: each a `team`, the inclusive `box` of blocks it covers, the `points` it
pays — 1 where unstated, as 122 of 209 corpus boxes pay — whether it sends its scorer `home`, true where unstated, and
the side its `door` opens to, the side toward its team's spawn where unstated.

`ScoreGenerator` writes each into the `<score>` it already owns as a cuboid region filtered to its team, a team id
being itself the filter matching its members, and a box sending its scorer home gains a portal on the same region,
filtered the same way, landing on the team's spawn point at the spawn's yaw. That is the corpus pair of §2: the
destination is the spawn region, so the scorer lands where the team spawns.

A box belongs to the team it scores for, so under a symmetry it fans by team the way a core does: each other
team gains its image of the box, with its own way home, and a team already holding a box keeps its own. The
board states `<gamemode>scorebox</gamemode>`, which PGM would not derive, and its goal reads "Reach your
score box!". A map scored by its boxes alone ends after 7 entries where the author states no `ScoreLimit`, and one
whose kills pay too ends on the clock (`match.md` §7). A box board plays for control, so nothing is built
on it unless the author says otherwise (`new-map-authoring.md` §5c).

The world build sets each box in as a cutout in a wall (`ScoreBoxRecipe`), one piece `scoreBox` of four
parts:

| part | blocks |
|---|---|
| `floor` | clay in the team's colour, one course under the box, the cobweb and the passage |
| `door` | cobweb, the lowest course of the row directly before the box |
| `air` | the box, the room over the cobweb, and the passage out to the face of the wall |
| `wall` | bedrock at the sides, the back and the roof, only where no block stands |

A box inside a wall keeps the blocks of that wall and lays none of its own. A box on open ground gets a shell one
block thick, the bedrock box a wool room and a spawn start from; `bedrock where allowed` and `bedrock hidden` complain
until something else stands there. A box set back behind the face of its wall is opened by a passage of up to four
blocks, the cobweb's row included; behind more than that it stays shut, and the walk reports it out of reach.

The stated box is the zone that scores and sends home, so the cobweb stands outside it: a player pushes through the web
and scores on the first step behind it. `score zone behind web` complains where the web is missing from the row before the
zone or stands inside the zone. `score box level` complains where the clay floor does not meet the ground before it at the
same course, by one block already.

The boxes are copied to every side before they are built, and
a copy's door is its box's door turned with it. Paint and pieces come later and leave the box as it is.

A box is a goal the reads walk to: `NavPoints` seats each box on its region as kind `scorebox`, owned by nobody,
and the export's `EX1` refuses a board where a team's only place to score is a box no spawn can walk into
(`world-scan/read-backs.md`). Where the team can score elsewhere, on a kill, at another goal or in another box, the
box out of reach is a complaint (`OB56`).

`ScoringCheck` refuses a box scoring for a team the map does not have (`OB53`), which PGM will not load, and a box that
holds no block (`OB54`). It complains of a box paying less than 0 (`OB59`), and a criterion complains of a box on a control
point (`OB57`). On a map read from a world, the Configure tool's Score phase draws the boxes (`tools/configure.md`).
