using PgmStudio.Api.Endpoints;
using PgmStudio.Domain;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Geom.Render;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Api.Services;

/// <summary>A debug board and its framing as one request's query words ask for them, over one built world.</summary>
internal static class DebugAsks
{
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
        new("path", "Draws a route through the blocks `x,z;x,z;…`, as the player would move."),
        new("shapes", "`1` outlines every shape the sketch is drawn from, each symmetry copy apart, "
            + "labelled with its id; a shape that takes ground away is dashed. Absent leaves them off."),
        new("tone", "`blocks` draws each column in the colour of its top ground block, lit as the heights are, for a rule judged on blocks; in a `cut`, every block in its own colour. Absent draws height and light alone.", ["blocks"]),
        new("cut", "Draws an upright cut instead of the plan: `z:N` runs along x at z N, `x:N` along z at x N, heights rising up the page. Every block is coloured by who owns it in the build record."),
        new("thing", "In a `cut`, `x,y,z` names a block; the thing that owns it is drawn as the thing, and frames the cut where `box` is absent."),
        new("team", "Whose walk it is; ground an `enter` rule bars that team from is not walked."),
        new("aim", "Which walk to draw: `reach` (absent) places the fewest blocks, `travel` is the shortest, `careful` charges drops and sprint jumps."),
    ];

    /// <summary>The board the words ask for, or the refusal naming the word that cannot be read.</summary>
    public static Refusal? Ask(BuiltRead read, WorldDocuments documents, Func<string, string?> word,
        out DebugBoard board, out DebugView view)
    {
        board = new DebugBoard();
        view = DebugView.Full;
        var blocks = word("tone") is { Length: > 0 } tone ? tone == "blocks" ? true : (bool?)null : false;
        if (blocks is null) return Unreadable("`tone` is `blocks`", "tone");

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
            board = DebugBoards.Cut(read, cut.Plane, cut.At, thing, blocks.Value, ref crop);
        }
        else
        {
            board = DebugBoards.Of(read, blocks.Value);
            DebugBoards.AddWalk(board, read, word("from"), word("to"), word("team"), word("aim"));
            if (word("shapes") is "1" or "true") DebugBoards.AddShapes(board, documents.LayoutJson);
            if (word("steps") is { Length: > 0 } measure)
            {
                if (!DebugBoards.Measures.Contains(measure))
                    return Unreadable($"`steps` is one of {string.Join(", ", DebugBoards.Measures)}", "steps");
                DebugBoards.AddSteps(board, read, measure);
            }
        }

        if (word("highlight") is { Length: > 0 } tinted)
            foreach (var rect in Rects(tinted))
                board.Columns(Cells(rect), "highlight", Highlight, 0.5);
        if (word("outline") is { Length: > 0 } outlined)
            foreach (var rect in Rects(outlined))
                board.Region(rect, "", OutlineColor, filled: false, kind: "outline");
        if (word("path") is { Length: > 0 } route)
            board.Path([.. Points(route)], "path", DebugColors.Attack);

        bool On(string name) => word(name) is not ("0" or "false");
        var cell = int.TryParse(word("cell"), out var pixels) ? Math.Clamp(pixels, 2, 64) : 0;
        view = new DebugView(crop, cell, On("numbers"), On("legend"), On("labels"), word("grid") is "1" or "true");
        return null;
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

    private static (int X, int Y, int Z)? Point3(string text)
    {
        var parts = text.Split(',');
        if (parts.Length != 3 || parts.Any(part => !int.TryParse(part, out _))) return null;
        return (int.Parse(parts[0]), int.Parse(parts[1]), int.Parse(parts[2]));
    }

    private static IEnumerable<ColumnRect> Rects(string text) =>
        text.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(Rect).OfType<ColumnRect>();

    private static IEnumerable<(int X, int Z)> Points(string text) =>
        text.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(point => point.Split(','))
            .Where(parts => parts.Length == 2 && int.TryParse(parts[0], out _) && int.TryParse(parts[1], out _))
            .Select(parts => (int.Parse(parts[0]), int.Parse(parts[1])));

    private static IEnumerable<(int X, int Z)> Cells(ColumnRect rect)
    {
        for (var x = rect.MinX; x < rect.MaxX; x++)
            for (var z = rect.MinZ; z < rect.MaxZ; z++)
                yield return (x, z);
    }

    private static ColumnRect? Rect(string text)
    {
        var parts = text.Split(',');
        if (parts.Length != 4 || parts.Any(part => !int.TryParse(part, out _))) return null;
        var numbers = parts.Select(int.Parse).ToArray();
        return new ColumnRect(Math.Min(numbers[0], numbers[2]), Math.Min(numbers[1], numbers[3]),
            Math.Max(numbers[0], numbers[2]) + 1, Math.Max(numbers[1], numbers[3]) + 1);
    }
}
