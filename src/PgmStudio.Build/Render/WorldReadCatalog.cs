namespace PgmStudio.Build.Render;

/// <summary>One way of reading a built world back: what it draws, what it is the read for, and where it is
/// known to mislead.</summary>
/// <param name="Route">The HTTP route, relative to a map.</param>
/// <param name="Flag">The <c>PgmStudio.RoundTrip</c> flag that takes the same reading off a region directory,
/// or null for a read that answers only over HTTP because it needs the map's own documents rather than a
/// world on disk.</param>
/// <param name="Answers">What it draws and what question it is the answer to.</param>
/// <param name="Misleads">Where it is known to be read wrongly, or null where it has no such trap. Naming it
/// beside the read is the point: a caveat a reader meets after drawing a conclusion has already cost them
/// the conclusion.</param>
public sealed record WorldRead(string Route, string? Flag, string Answers, string? Misleads = null);

/// <summary>
/// What each world read answers, written once.
///
/// <para>The sentences live here rather than at the routes because two surfaces serve them — the HTTP
/// endpoints publish them as their summaries, and <c>PgmStudio.RoundTrip --help</c> prints them beside the
/// flags — and a description of what a read shows is exactly the kind of text that is written twice and then
/// disagrees. It sits beside the renderers because that is what it describes.</para>
/// </summary>
public static class WorldReadCatalog
{
    public static readonly IReadOnlyList<WorldRead> All =
    [
        new("render/topdown", "--topdown --subject …",
            "The board from above, one question per image: `subject` draws the terrain alone (`ground`), what "
            + "the build recorded itself placing (`structure`), the planting (`foliage`), the goals and "
            + "spawns (`objectives`), or all of it (`combined`); `layer` draws one storey of a stacked board; "
            + "`material` colours by the real palette instead of by category. The read for what was built and "
            + "where.",
            "It keeps no Y at all, so a riser, a ramp's step heights, a stamped room's floor and a goal's "
            + "clearance are none of them in it — `section` and `column` are the two reads that keep Y."),

        new("render/section", "--section",
            "A vertical cut with a Y scale: `axis` which way it runs, `from`/`to` its extent, `at` the other "
            + "coordinate, `depth` how far behind it to project. One of only two reads that keep Y, and the "
            + "one that shows a layer stack, a roof idiom and a riser's courses. `?format=text` answers the "
            + "same cut as characters — one per block, ground and storey and every claim named — for a "
            + "caller that subtracts a height rather than estimating one from a shade.",
            "Without `depth` it samples ONE plane, so a cut through a house that misses its walls reads as "
            + "floor, air, roof — a correct reading of that plane rather than a broken building. With it, "
            + "each column takes the nearest block up to that many behind the cut, in its own material "
            + "dimmed by how far back it stands."),

        new("render/heightmap", "--heightmap",
            "Elevation as tone, with contour lines every `contour` blocks. The read for whether the ground "
            + "came out in the shape it was drawn as, and the one that shows a flat pad butted against a hill "
            + "as the ruled edge it is. `?format=text` answers the same reading as a height-banded grid, "
            + "`every` blocks a character, with the spawns, goals, houses and fluids overprinted."),

        new("slopes", null,
            "The worst step to a neighbour per sampled cell, classed `.` walked, `:` scrambled with a block, "
            + "`#` a barrier — the same tiers a walk is priced in. A cliff reads as a line, a ramp as a band "
            + "crossing it, and overdone ground as a page. `faces` names the barrier runs worth checking, "
            + "largest first, each with the box to find it in.",
            "The grid samples one block per cell, so a one-block lip inside a cell of four can hide; "
            + "`every=1` reads every block."),

        new("incline", null,
            "How steeply the ground is inclined, cell by cell, as characters — the angle a slope band is "
            + "picked by. A cell's glyph is the TENS of its angle, so `0` is ground under ten degrees "
            + "from level, `4` is forty to fifty and `8` is a face: the number needs no key, and a mask cut "
            + "at 20 and 45 has its two boundaries visible on the page as the step from `1` to `2` and from "
            + "`4` to `5`. Below the grid, how much ground stands in each ten degrees — which is the reading "
            + "a cut is actually chosen on. `window` reads the gradient wider than the 2 cells the painter "
            + "reads at.",
            "It is the same formula the painter resolves against, so the two cannot disagree — but a wider "
            + "`window` answers a different question from the one the paint was chosen by, and `every` above "
            + "1 samples one block a cell like every other grid read."),

        new("artefacts", null,
            "The small-scale artefacts of the built ground, each with the build step that laid it: a hole a player is "
            + "stuck in, a lone block, a spur's tip, an indent, a ridge or trench one block wide, an arm one or two "
            + "blocks wide raised (`finger`) or sunk (`gully`), and the two that read as made rather than grown, a "
            + "terrace edge that keeps one line for eight blocks or more and a staircase of three or more equal "
            + "treads. Counts by kind and by step, then one line per artefact with its middle cell, box and size. "
            + "`kind` and `box` narrow it; `limit` caps the lines.",
            "It names shapes, not faults: a straight edge on a level place or an enclosure is what was asked for, "
            + "and the step column is how to tell. A symmetric board lists every artefact once per image."),

        new("reach", null,
            "Which standing ground no player can get to, and why — the patches, their sizes, their lowest "
            + "course and the box to stand in. It is the traversability picture's own partition read as "
            + "numbers: the navigable components, minus the one the board is played on, minus every component "
            + "a spawn or an objective sits on, minus every component the map opens to bridging. What is left "
            + "is ground outside all three, plus ground above the map's `maxbuildheight`, which cannot be "
            + "built up to.",
            "It names nothing as wrong. Scenery, a side observer island and a shelf over the ceiling all read "
            + "exactly like a shape stranded by accident, and only the author can tell them apart — a spawn "
            + "or a goal actually cut off from the board is the connectivity rule's to report, not this."),

        new("render/surface", "--surface",
            "The paint, read as the tone families `TerrainPalette.Families` names — so a board can be checked "
            + "against the palette it was authored from, and a whole family taken where two members were "
            + "meant reads as the noise it is.",
            "Magenta is not a material: it is the honest answer for a block no family claims, and the legend "
            + "says how many there were."),

        new("render/traversability", "--traversability-map",
            "The navigable components, with the spawns and goals drawn on them. The read for whether a board "
            + "hangs together as one place a player can walk.",
            "Headroom is what a player's body passes through, not air: a flower, a torch, a carpet and a "
            + "cobweb leave a column navigable, while a fence, a wall and a chest stop "
            + "it. A door and a ladder read as blocking, since a block id does not say whether one is open."),

        new("render/structures", "--structures",
            "The building census by block material, for a world the studio did NOT build — a scanned map, or "
            + "a corpus one.",
            "It finds roofs by material and cannot see a town this studio built (`B149`): a cottage roofed in "
            + "stained clay reads as ground. On a studio-built world take `render/topdown?subject=structure`, "
            + "which draws what the build recorded itself placing."),

        new("render/mirror", "--mirror",
            "The board against its own symmetry: the columns that agree with their image, and the ones that "
            + "do not. The read for whether a board somebody believes is symmetric actually is."),

        new("render/isometric", null,
            "The board from above at 2:1, every block a cube in the colour the 3-D preview gives it, the faces "
            + "falling away from the top. `corner` stands the camera at any of the four, and `box` frames the "
            + "picture to one place. The read for whether a thing has the bulk it should — a ship with its masts "
            + "up, a hill that rises — which every plan-shaped read answers as a patch.",
            "Whatever is roofed is out of sight: a room under a meadow draws as the meadow. `render/xray` is the "
            + "read that opens it."),

        new("render/xray", null,
            "The board's underground: only what lines a void the ground roofs — a tunnel, a crypt, a cave, not a "
            + "house's rooms or the shade under a crown — its floor, its walls and whatever stands in it, with the "
            + "ceiling lifted off so it is seen into from above. A roofed void is air "
            + "with solid over it in its own column, six blocks or more, no run of it taller than twenty-four — "
            + "a chamber, a tunnel, a house's rooms, the shade under a crown. `corner` and `box` frame it as they "
            + "do the isometric. `?format=text` answers the void scan the picture is drawn from: every roofed "
            + "void, largest first, its size, its bounds and whether any air reaching the sky reaches it — a "
            + "SEALED void is a space nothing can walk into.",
            "The voids are found over the whole board before a box frames the drawing, so a void the box cuts "
            + "is still the void it is. The text scan names every roofed void, a building's included; a board "
            + "with no underground has no x-ray picture."),

        new("record", null,
            "The build record as text: every step of the build in order, with its stage, what it does to the blocks, "
            + "its piece, how many blocks it laid, painted and removed, the lowest and highest course it touched, and "
            + "the x and z it reached. The read for WHERE a build changed what: a piece that laid nothing has no "
            + "step, and one that laid blocks where it should not have shows here before any picture is drawn. The "
            + "renders draw the world after any stage (`?stage=`), and a world to walk is `GET …/stages`.",
            "The courses are the lowest and the highest over every column the step touched, and a paint step counts "
            + "a block it left stone."),

        new("column", "--column",
            "One or more columns bedrock-to-sky, every block named, as text. THE WORKHORSE: every picture "
            + "beside it is a projection, and this is what is actually at a coordinate — which is why it is "
            + "the read to reach for when a picture and a document disagree.",
            "A column through the middle of a house reads floor, air, roof. The walls are at the perimeter; "
            + "that is a correct building, not a broken one."),

        new("render/walk", null,
            "What crossing this board charges, drawn: every passable cell shaded by what reaching it from "
            + "`from` costs, with the route to `to` over the top. `field` picks which of the walk's answers "
            + "is shaded — `blocks` a player must place, `distance` walked, or `drops` taken — and `aim` "
            + "picks the route: the shortest way, the cheapest one, or the one keeping off an edge. The read "
            + "for why a route goes where it goes, which traversability cannot say because it answers only "
            + "whether one exists.",
            "It is one field from one start, so a cell shaded cheap is cheap FROM THERE. Two teams do not "
            + "share a picture, and a board that is fair reads differently from each spawn."),

        new("walk", null,
            "The same journey as numbers rather than as a picture: whether the place can be reached, how far "
            + "it is in blocks, how many blocks a player must place to get there — the climb at a rise of "
            + "delta costing delta minus one, and one a cell for void bridged — and how many falls over the "
            + "free height it takes. Four answers in four units, none weighed against the others, so a "
            + "caller reads the field its own rule is stated in. `aim` picks which route is measured: the "
            + "shortest (`travel`), the one placing fewest blocks (`reach`), or the least edge-hugging of "
            + "the routes within ten blocks of the shortest (`comfort`). It also says which storey it stood "
            + "on at every place, which steps it scrambled, dropped or climbed as a barrier, and — with "
            + "`?beside=N` — every distinct thing recorded within N cells of the route.",
            "`from` and `to` are snapped to the nearest ground within 24 blocks, because a marker's stated "
            + "coordinates are a block in a room rather than a cell of terrain. A journey between two "
            + "markers deep inside walls is measured between the cells outside them."),

        new("goals", null,
            "How each monument, core and wool room of a built board is found, as numbers: the location the way to it ends "
            + "at, how many blocks of walking distance lie between it and open sky and what roofs it, the share "
            + "of the locations within 48 blocks whose eye sees it, the ways into the ground within 4 blocks of its "
            + "box with their widths, and every spawn's way to it with the share "
            + "of the way behind a player when the goal is first seen looking ahead and turning round, the "
            + "roofed share and the sky switches. Each roof and each hiding is named by the build step that "
            + "laid its blocks. A wool room adds how much of each of its four faces meets the void within 3 "
            + "blocks. These are the numbers the goal checks judge, read whether or not they cross a "
            + "limit.",
            "A goal is seen when one line from the eye to the middle of its box is clear, so a goal whose "
            + "middle sits behind a pillar reads hidden from there even where its edges show."),

        new("transect", null,
            "A polyline walked block by block, answered as numbers: `points` is the line as `x,z;x,z[;x,z…]`, "
            + "`every` thins the stations, `beside` lists every distinct claim within that many cells of the "
            + "line. Each station carries the ground, the storey stood on, the fluid line and the highest block in "
            + "its column, and the step from the station before it, classed walked / scrambled / a barrier / "
            + "a drop. The read for a claim about a SHAPE — a bank, a wall, a stair, a basin — which a single "
            + "column cannot answer because a shape is a profile and never a point. `?format=text` answers "
            + "the same walk as a table, one row a station.",
            "A transect answers exactly the line asked for and nothing either side of it — a barrier two "
            + "cells off the stated points is invisible to it, which is what `beside` is for."),

        new("stroke", null,
            "A drawn stroke walked end to end, down its own centreline rather than between its points: per "
            + "block the ground, whether the paving reaches it, what it is made of and the step from the "
            + "block before, then the worst step, the material runs and every stretch the paving does not "
            + "reach. The read for a road a player has to cross, which `walk` cannot answer because that "
            + "walks the way a player would choose.",
            "It walks one image of the symmetry orbit. The mirrored road stands on mirrored ground, so its "
            + "steps are its own — read each image that matters."),

        new("themes/census", null,
            "Every ground cell counted by the theme that paints it: cells per theme and their share, the "
            + "distinct surface materials each carries, which theme borders which and over how many cells, "
            + "and the board's whole palette count. The number for a board that mashes its themes, which "
            + "`render/surface`'s tone-family legend has no count for."),

        new("render/eye", null,
            "The board seen from a player's eye, drawn with the game's own block sprites: `look=x,z` names a "
            + "thing and the eye finds a place on ground that sees it whole, `from=x,z` stands the eye there, "
            + "and both together face the one from the other; `eye=x,y,z` with `yaw` and `pitch` stands it "
            + "exactly, which is how a picture is drawn again. The read for how a finish looks where a player "
            + "stands — whether two blocks merge into one ground or into static — which every other read "
            + "answers in one colour a block. `flat=1` draws the same frame in those colours. `?format=text` "
            + "answers where the eye ended up and what fills the frame, by share.",
            "Stairs, slabs and fences are drawn as the whole cube they stand in, there is no lighting beyond "
            + "a shade per face, and ground past sixty blocks fades into the sky — it is a picture of the "
            + "materials, not a screenshot."),

        new("render/picture", null,
            "The picture a PGM server shows the map by, drawn with the game's own block sprites: the view the "
            + "map keeps as its picture, else the whole board seen from above the middle of its long side. "
            + "`width` and `height` size it (default 960x540). The picture a card or a list is headed with, and "
            + "the one `map.png` in an export is drawn from.",
            "It answers 422 where the board has no ground to frame, and 503 (`RQ10`) on a studio with no "
            + "block textures."),

        new("render/debug", null,
            "The one picture a rule or a finding is judged on, as an SVG that scales: the lit height of the ground "
            + "with every block's height printed large on a grid, every block with a roof over a player's head "
            + "hatched, the spawns, goals, wool rooms and the map's regions outlined with their labels, and with "
            + "`from` and `to` the walk between two places drawn as a route with its length in blocks, thicker "
            + "where it runs under a roof. `steps` colours the way from each spawn to each goal station by station by one measurement (sight, roof, grade, breadth, crowded). `box` crops to the blocks of interest and `cell` sets the pixels a block takes. "
            + "`outline` marks block rectangles inside their blocks, `tone=blocks` draws each column's top ground block in its "
            + "own colour for a rule judged on blocks. The other tones colour a column by the family of the piece on top of it, by "
            + "that piece, by the stage that laid it or by what walking there costs, and `only` keeps some of them. `contour` "
            + "adds height lines. `format=png` answers an image, and `format=text` says what each colour is and where. `cut` draws an upright cut with every block coloured by who owns it "
            + "in the build record. `POST /render/debug/mosaic` sets many such pictures, from many maps, in one numbered sheet.",
            "Unasked, block colours are not drawn: tone is height and light, colour belongs to the overlays. Over a wide "
            + "crop the heights thin to absolute multiples of a step."),

        new("report", null,
            "Everything a drive reads back about a stored map, off one build: the three numbers a board is wrong "
            + "or right by — how much of its ground steps further than a player walks, how many of its props "
            + "were declined, and the worst step on any route from a spawn to a goal — then every reading in the "
            + "order a reader meets them, each beside the route that answers it alone: the findings, the plan's "
            + "grid and flow, what the build declined, pre-flight, coverage, the heightmap, the "
            + "slopes, reach, two sections, a transect each way through every spawn, goal, house, fluid, boulder "
            + "and thing, a walk from every spawn to every goal, the theme census, the dressing's claims, "
            + "the seats and the void scan. The pictures are named by the routes that draw them; "
            + "`?pictures=true` draws them too. `?format=text` answers the whole report as one document.",
            "It reads the map's latest change and the stored documents, not a layout being drawn: a posted read "
            + "it names (`POST sketch/dressing`) answers the same only when posted the stored layout."),

        new("diff", null,
            "What changed between two of a map's changes (`from`, `to`; unasked, what the latest change did): "
            + "every edit to its plan, layout and intent, named by the path it lands on and carrying the value "
            + "it replaced. `world=true` builds the board at both and adds the columns they disagree on — "
            + "`ground` where the ground rose, fell, came or went, `surface` where it held its height and its "
            + "top block is another, `structure` where both held and something else in the column changed — "
            + "each as a count and its largest runs with the box to find each in. `?format=png` draws those "
            + "columns over both boards' ground; `?format=text` answers the edits one a line with the runs "
            + "beneath.",
            "A column is counted once, under the first of the three that changed in it, so ground that rose "
            + "under a house reads as `ground` however much of the house changed with it."),
    ];

    /// <summary>What one read answers, and where it misleads — the sentence a route publishes as its own
    /// summary, so the schema and the CLI serve the same text.</summary>
    public static string Sentence(string route)
    {
        var read = All.First(entry => entry.Route == route);
        return read.Misleads is null ? read.Answers : $"{read.Answers}  MISLEADS: {read.Misleads}";
    }

    /// <summary>The catalogue as the CLI prints it — one flag, what it answers, and its caveat under it.</summary>
    public static string Help()
    {
        var written = new System.Text.StringBuilder();
        written.AppendLine("Reading a built world back. Every one of these also answers over HTTP, at");
        written.AppendLine("GET /api/map/{slug}/<route>, where the schema publishes the same sentences.");
        written.AppendLine();
        foreach (var read in All)
        {
            written.AppendLine($"  {read.Flag ?? "(HTTP only — it needs what only the server holds: the map's documents, or the block textures)"}");
            written.AppendLine($"      route: {read.Route}");
            foreach (var line in Wrapped(read.Answers)) written.AppendLine($"      {line}");
            if (read.Misleads is { } trap)
            {
                written.AppendLine("      MISLEADS:");
                foreach (var line in Wrapped(trap)) written.AppendLine($"        {line}");
            }
            written.AppendLine();
        }
        return written.ToString();
    }

    /// <summary>A sentence broken to a terminal's width, so a caveat is read rather than scrolled past.</summary>
    private static IEnumerable<string> Wrapped(string text, int width = 84)
    {
        var line = new System.Text.StringBuilder();
        foreach (var word in text.Split(' '))
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > width)
            {
                yield return line.ToString();
                line.Clear();
            }
            if (line.Length > 0) line.Append(' ');
            line.Append(word);
        }
        if (line.Length > 0) yield return line.ToString();
    }
}
