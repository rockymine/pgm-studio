using PgmStudio.Api.Endpoints;
using PgmStudio.Analysis.Playability;
using PgmStudio.Build.Render;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Geom.Render;
using PgmStudio.Render.Debug;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Api.Services;

/// <summary>A debug board and its framing as one request's query words ask for them, over one built world.</summary>
internal static class DebugAsks
{
    private static readonly string[] Tones = ["blocks", "top", .. DebugTones.ByOwner, .. DebugTones.ByGround, .. DebugTones.ByWalk];

    /// <summary>The query words the debug board reads, as the schema publishes them.</summary>
    public static readonly QueryWord[] Words =
    [
        new("box", "The blocks to draw, as `x0,z0,x1,z1` with both corners included; in a `cut`, `a0,y0,a1,y1` along the cut and up. Absent draws the whole board."),
        new("cell", "Pixels a block takes, 2 to 64. Absent picks one from the width of the crop, large enough for every height to be read.", Min: 2, Max: 64),
        new("from", "With `to`, draws the walk between the two as a route labelled with its length in blocks, `x,z`."),
        new("to", "Where the walk ends, `x,z`."),
        new("numbers", "`0` leaves the heights off. Absent prints them."),
        new("legend", "`0` leaves the legend off. Absent draws it."),
        new("labels", "`0` leaves the labels of regions and marks off. Absent prints them."),
        new("grid", "`1` draws the block grid. Absent leaves it off."),
        new("steps", "Draws the way every spawn walks to every goal, each step coloured by one measurement: "
            + "`sight` green where an eye facing ahead sees the goal and red where it does not, `roof` where the "
            + "way runs under a roof, `grade` by how steep it is, `breadth` by how much ground is across it, "
            + "`crowded` by how much of the space beside it is blocked. Goals are outlined.",
            DebugBoards.Measures),
        new("highlight", "Tints block rectangles, `x0,z0,x1,z1` each with both corners included, several joined by `;`."),
        new("outline", "Outlines block rectangles inside their blocks, `x0,z0,x1,z1` each with both corners included, several joined by `;`."),
        new("distance", "Measures between two blocks in a straight line, `x0,z0,x1,z1`, several joined by `;`: an arrow each, labelled with its length."),
        new("artefacts", "Colours the small faults of the ground, `lip;ridge`: " + string.Join(", ", ArtefactKinds.All) + ". `GET .../artefacts` says what each is."),
        new("path", "Draws a route through the blocks `x,z;x,z;…`, as the player would move."),
        new("shapes", "`1` outlines every shape the sketch is drawn from, each symmetry copy apart, "
            + "labelled with its id; a shape that takes ground away is dashed. Absent leaves them off."),
        new("regions", "Outlines the regions of the board reading, each with its number and team: the named ones joined by `;`, "
            + $"or every one for `1`. The words are {string.Join(", ", BoardRegions.All)}. Absent leaves them off."),
        new("rulers", "`0` leaves the coordinates round the picture off. Absent prints them."),
        new("tone", "What the colour of a column says, lit as the heights are. `blocks` is its top ground block, `top` the "
            + "highest block over it, trees and roofs included. `family`, `piece` and `stage` read the build record: the "
            + "family of the piece on top, that piece alone, or the stage that laid it. `paint` is "
            + "the paint family of the ground, `angle` how steep it is in steps of ten degrees, `reach` which ground joins up on foot and which void players may bridge, `mirror` "
            + "whether a column matches its images. `placed`, `distance` and `drops` "
            + "are the walk from `from`: the blocks a player places, the blocks they walk, and the blocks they fall. In a `cut`, "
            + "`blocks` draws every block in its own colour. Absent draws height and light alone.", Tones),
        new("mode", "With `tone=mirror`, the symmetry to compare against. Absent takes the one the board was laid to.", SymmetryModes.All),
        new("roofs", "`0` leaves the hatch over roofed blocks off, `1` draws it. Absent draws it unless `tone` colours the "
            + "columns by what stands on them or by a walk, where it would hide the colours."),
        new("only", "With a `tone` that has names, keeps the colour of the named ones and greys the rest: "
            + "`only=tree;house`. The names are the ones `format=text` lists."),
        new("contour", "Draws a line every so many blocks of height. Absent draws none.", Min: 1, Max: 64),
        WorldRenderEndpoint.Stage,
        WorldRenderEndpoint.LayerWord,
        new("cut", "Draws an upright cut instead of the plan: `z:N` runs along x at z N, `x:N` along z at x N, heights rising up the page. Every block is coloured by who owns it in the build record."),
        new("depth", "In a `cut`, how many blocks behind it are drawn where the cut itself is empty, dimmed. Absent draws the cut alone.", Min: 0, Max: DebugBoards.MostDepth),
        new("thing", "In a `cut`, `x,y,z` names a block; the thing that owns it is drawn as the thing, and frames the cut where `box` is absent."),
        new("team", "Whose walk it is; ground an `enter` rule bars that team from is not walked."),
        new("aim", "Which walk to draw: `reach` (absent) places the fewest blocks, `travel` is the shortest, `careful` charges drops and sprint jumps, "
            + "`comfort` keeps off edges. Several joined by `;` are drawn together, each in its own colour."),
    ];

    /// <summary>The board the words ask for, or the refusal naming the word that cannot be read.</summary>
    public static Refusal? Ask(BuiltRead read, string layoutJson, Func<string, string?> word,
        out DebugBoard board, out DebugView view)
    {
        board = new DebugBoard();
        view = DebugView.Full;
        var tone = word("tone") is { Length: > 0 } stated ? stated : null;
        if (tone is not null && !Tones.Contains(tone)) return Unreadable($"`tone` is one of {string.Join(", ", Tones)}", "tone");
        if (!Whole(word("contour"), out var contour) || contour is < 1) return Unreadable("`contour` is a whole number of blocks, 1 or more", "contour");
        if (!Whole(word("depth"), out var depth) || depth is < 0) return Unreadable("`depth` is a whole number of blocks", "depth");

        var aims = Parts(word("aim"));
        if (aims.Except(WalkReads.Aims).ToList() is { Count: > 0 } strange)
            return Unreadable($"`aim` names {string.Join(", ", strange)}, which is not one of {string.Join(", ", WalkReads.Aims)}", "aim");

        ColumnRect? crop = null;
        if (word("box") is { Length: > 0 } asked && (crop = Rect(asked)) is null)
            return Unreadable("`box` is four whole numbers, `x0,z0,x1,z1`", "box");

        if (word("cut") is { Length: > 0 } cutWord)
        {
            if (Cut(cutWord) is not { } cut) return Unreadable("`cut` is `z:N` or `x:N`", "cut");
            (int X, int Y, int Z)? thing = null;
            if (word("thing") is { Length: > 0 } thingWord)
            {
                if (Point3(thingWord) is not { } point) return Unreadable("`thing` is three whole numbers, `x,y,z`", "thing");
                thing = point;
            }
            if (tone is not (null or "blocks")) return Unreadable("in a `cut`, `tone` is `blocks`", "tone");
            board = DebugBoards.Cut(read, cut.Plane, cut.At, thing, tone is not null, depth ?? 0, ref crop);
        }
        else
        {
            var roofs = word("roofs") is { Length: > 0 } hatch ? hatch is not ("0" or "false") : tone is null or "blocks";
            board = DebugBoards.Of(read, tone, roofs);
            if (contour is { } every) board.Contours(every);
            if (Colored(read, word, tone) is { } tones)
            {
                var only = word("only")?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet();
                if (only is { Count: > 0 } && only.Except(tones.Select(named => named.Label)).ToList() is { Count: > 0 } unknown)
                    return Unreadable($"`only` names {string.Join(", ", unknown)}, which is not one of {string.Join(", ", tones.Select(named => named.Label))}", "only");
                DebugTones.Paint(board, tones, only is { Count: > 0 } ? only : null);
            }
            else if (DebugTones.ByWalk.Contains(tone)) return Unreadable($"`tone={tone}` measures from `from`, an `x,z` near ground", "from");
            if (tone == DebugTones.Reach) DebugBoards.AddCutOff(board, DebugBoards.Reached(read));
            if (tone == DebugTones.Mirror) DebugBoards.AddCentre(board, DebugBoards.Compared(read, word("mode")));
            DebugBoards.AddWalk(board, read, word("from"), word("to"), word("team"), aims);
            if (word("shapes") is "1" or "true") DebugBoards.AddShapes(board, layoutJson);
            if (word("regions") is { Length: > 0 } named and not ("0" or "false"))
            {
                var words = named is "1" or "true" ? BoardRegions.All : Parts(named);
                if (words.Except(BoardRegions.All).Any()) return Unreadable($"`regions` names {string.Join(", ", BoardRegions.All)}, joined by `;`", "regions");
                DebugBoards.AddRegions(board, layoutJson, read.Built.Intent, words);
            }
            if (word("steps") is { Length: > 0 } measure)
            {
                if (!DebugBoards.Measures.Contains(measure))
                    return Unreadable($"`steps` is one of {string.Join(", ", DebugBoards.Measures)}", "steps");
                DebugBoards.AddSteps(board, read, measure);
            }
        }

        if (word("highlight") is { Length: > 0 } tinted)
            foreach (var rect in Rects(tinted))
                board.Columns(rect.Cells().Select(cell => ((int X, int Z))cell), "highlight", Highlight, 0.5);
        if (word("outline") is { Length: > 0 } outlined)
            foreach (var rect in Rects(outlined))
                board.Region(rect, "", OutlineColor, filled: false, kind: "outline");
        if (word("artefacts") is { Length: > 0 } faults)
        {
            var kinds = Parts(faults);
            if (kinds.Except(ArtefactKinds.All).ToList() is { Count: > 0 } unheard)
                return Unreadable($"`artefacts` names {string.Join(", ", unheard)}, which is not one of {string.Join(", ", ArtefactKinds.All)}", "artefacts");
            DebugBoards.AddArtefacts(board, read, kinds);
        }
        if (word("distance") is { Length: > 0 } measured)
            foreach (var ends in measured.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                if (Whole(ends, 4) is not { } at) return Unreadable("`distance` is four whole numbers, `x0,z0,x1,z1`, several joined by `;`", "distance");
                board.Straight((at[0], at[1]), (at[2], at[3]));
            }
        if (word("path") is { Length: > 0 } route)
            board.Path([.. Points(route)], "path", DebugColors.Attack);

        bool On(string name) => word(name) is not ("0" or "false");
        var cell = int.TryParse(word("cell"), out var pixels) ? Math.Clamp(pixels, 2, 64) : 0;
        view = new DebugView(crop, cell, On("numbers"), On("legend"), On("labels"), word("grid") is "1" or "true", On("rulers"));
        return null;
    }

    private static IReadOnlyList<DebugTone>? Colored(BuiltRead read, Func<string, string?> word, string? tone)
    {
        if (DebugTones.ByOwner.Contains(tone)) return DebugTones.Of(read.Built, tone!);
        if (tone == DebugTones.Ground) return DebugTones.Painted(read.Built);
        if (tone == DebugTones.Angle) return DebugTones.Angled(read.Built.Surface);
        if (tone == DebugTones.Reach) return DebugBoards.Reached(read) is { } reached ? DebugTones.Joined(reached) : [];
        if (tone == DebugTones.Mirror)
            return MirrorReport.Read(AnvilRegion.FromWorld(read.Built.World), DebugBoards.Compared(read, word("mode"))) is { } matched
                ? DebugTones.Matched(matched) : [];
        if (!DebugTones.ByWalk.Contains(tone)) return null;
        var shared = WalkReads.Ground(read);
        if (WalkReads.Seat(word("from"), shared) is not { } start) return null;
        var ground = WorldWalk.For(shared, read.Doc, WalkReads.Team(word("team"), read));
        return DebugTones.Walked(ground, Walk.Field(start, ground, WalkReads.Fieldable(WalkReads.Aim(Parts(word("aim")).FirstOrDefault() ?? "reach"))), tone!);
    }

    private static string[] Parts(string? word) =>
        word?.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];

    private static bool Whole(string? word, out int? number)
    {
        number = int.TryParse(word, out var stated) ? stated : null;
        return number is not null || string.IsNullOrEmpty(word);
    }

    private const string Highlight = "#ff8c00", OutlineColor = "#ff00ff";

    private static Refusal Unreadable(string message, string field) =>
        new(400, $"unreadable {field}", [new Finding(RequestRules.Unreadable, message, Field: field)]);

    private static (DebugPlane Plane, int At)? Cut(string text)
    {
        var parts = text.Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[1], out var at)) return null;
        return parts[0] switch
        {
            "z" => (DebugPlane.CutAlongX, at),
            "x" => (DebugPlane.CutAlongZ, at),
            _ => null,
        };
    }

    private static int[]? Whole(string text, int count)
    {
        var parts = text.Split(',');
        return parts.Length == count && parts.All(part => int.TryParse(part, out _)) ? [.. parts.Select(int.Parse)] : null;
    }

    private static (int X, int Y, int Z)? Point3(string text) =>
        Whole(text, 3) is { } at ? (at[0], at[1], at[2]) : null;

    private static IEnumerable<ColumnRect> Rects(string text) =>
        text.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(Rect).OfType<ColumnRect>();

    private static IEnumerable<(int X, int Z)> Points(string text) =>
        text.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(point => point.Split(','))
            .Where(parts => parts.Length == 2 && int.TryParse(parts[0], out _) && int.TryParse(parts[1], out _))
            .Select(parts => (int.Parse(parts[0]), int.Parse(parts[1])));

    private static ColumnRect? Rect(string text)
    {
        if (Whole(text, 4) is not { } numbers) return null;
        return new ColumnRect(Math.Min(numbers[0], numbers[2]), Math.Min(numbers[1], numbers[3]),
            Math.Max(numbers[0], numbers[2]) + 1, Math.Max(numbers[1], numbers[3]) + 1);
    }
}
