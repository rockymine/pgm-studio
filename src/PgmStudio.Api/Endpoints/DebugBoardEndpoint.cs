using FastEndpoints;
using PgmStudio.Api.Services;
using PgmStudio.Data.Map;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Geom.Render;
using PgmStudio.Build.Render;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Api.Endpoints;

/// <summary>GET /api/map/{slug}/render/debug — the one picture rules and findings are judged on: the lit
/// height of the ground in large numbers, every roofed block hatched, the spawns, goals and the map's regions,
/// and optionally a walk drawn with its distance, as an SVG that scales. <c>box</c> frames a crop.</summary>
[Queued]
[Operation(Area.World, "Draw the debug board: heights, roofs, goals, regions, shapes and a walk")]
internal sealed class DebugBoardEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Get("/map/{slug}/render/debug");
        Summary(s => s.Summary = WorldReadCatalog.Sentence("render/debug"));
        Description(b => b.Svg().Refuses(404, 422).Reads(
            new QueryWord("box", "The blocks to draw, as `x0,z0,x1,z1` with both corners included. Absent draws the whole board."),
            new QueryWord("cell", "Pixels a block takes, 2 to 64. Absent picks one from the width of the crop, large enough for every height to be read.", Min: 2, Max: 64),
            new QueryWord("from", "With `to`, draws the walk between the two as a route labelled with its length in blocks, `x,z`."),
            new QueryWord("to", "Where the walk ends, `x,z`."),
            new QueryWord("numbers", "`0` leaves the heights off. Absent prints them."),
            new QueryWord("legend", "`0` leaves the legend off. Absent draws it."),
            new QueryWord("labels", "`0` leaves the labels of regions and marks off. Absent prints them."),
            new QueryWord("grid", "`1` draws the block grid. Absent leaves it off."),
            new QueryWord("steps", "Draws the way every spawn walks to every goal, each step coloured by one measurement: "
                + "`sight` green where an eye facing ahead sees the goal and red where it does not, `roof` where the "
                + "way runs under a roof, `grade` by how steep it is, `breadth` by how much ground is across it, "
                + "`crowded` by how much of the space beside it is blocked. Goals are outlined.",
                ["sight", "roof", "grade", "breadth", "crowded"]),
            new QueryWord("highlight", "Tints block rectangles, `x0,z0,x1,z1` each with both corners included, several joined by `;`."),
            new QueryWord("path", "Draws a route through the blocks `x,z;x,z;…`, as the player would move."),
            new QueryWord("shapes", "`1` outlines every shape the sketch is drawn from, each symmetry copy apart, "
                + "labelled with its id; a shape that takes ground away is dashed. Absent leaves them off."),
            new QueryWord("team", "Whose walk it is; ground an `enter` rule bars that team from is not walked.")));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        if (await WorldReads.DocumentsAsync(map, reader, artifacts, ct) is not { } documents)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to draw",
                [new Vocabulary.Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

        var read = WorldReads.Build(map, documents);
        if (read.Built.Surface.Count == 0)
        {
            await Refusals.WriteAsync(HttpContext, 422, "nothing to draw",
                [new Vocabulary.Finding(RequestRules.NothingToRead, "the world has no ground column")], ct);
            return;
        }

        ColumnRect? crop = null;
        if (Query<string?>("box", isRequired: false) is { Length: > 0 } asked)
        {
            crop = Crop(asked);
            if (crop is null)
            {
                await Refusals.WriteAsync(HttpContext, 400, "unreadable box",
                    [new Vocabulary.Finding(RequestRules.Unreadable, "`box` is four whole numbers, `x0,z0,x1,z1`", Field: "box")], ct);
                return;
            }
        }

        var board = DebugBoards.Of(read);
        DebugBoards.AddWalk(board, read, Query<string?>("from", isRequired: false),
            Query<string?>("to", isRequired: false), Query<string?>("team", isRequired: false));
        if (Query<string?>("highlight", isRequired: false) is { Length: > 0 } boxes)
            foreach (var box in boxes.Split(';', StringSplitOptions.RemoveEmptyEntries))
                if (Crop(box) is { } rect)
                    board.Columns(CellsOf(rect), "highlight", "#ff8c00", 0.5);
        if (Query<string?>("path", isRequired: false) is { Length: > 0 } route)
        {
            var blocks = route.Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(point => point.Split(','))
                .Where(parts => parts.Length == 2 && int.TryParse(parts[0], out _) && int.TryParse(parts[1], out _))
                .Select(parts => (X: int.Parse(parts[0]), Z: int.Parse(parts[1]))).ToList();
            board.Path(blocks, "path", DebugColors.Attack);
        }

        if (Query<string?>("shapes", isRequired: false) is "1" or "true")
            DebugBoards.AddShapes(board, documents.LayoutJson);
        if (Query<string?>("steps", isRequired: false) is { Length: > 0 } measure)
        {
            if (!DebugBoards.Measures.Contains(measure))
            {
                await Refusals.WriteAsync(HttpContext, 400, "unknown measure",
                    [new Vocabulary.Finding(RequestRules.Unreadable,
                        $"`steps` is one of {string.Join(", ", DebugBoards.Measures)}", Field: "steps")], ct);
                return;
            }
            DebugBoards.AddSteps(board, read, measure);
        }

        bool On(string word) => Query<string?>(word, isRequired: false) is not ("0" or "false");
        var cell = Query<int?>("cell", isRequired: false) is { } pixels ? Math.Clamp(pixels, 2, 64) : 0;
        await Send.StringAsync(DebugBoardSvg.Render(board, new DebugView(crop, cell, On("numbers"), On("legend"), On("labels"), Query<string?>("grid", isRequired: false) is "1" or "true")),
            contentType: "image/svg+xml; charset=utf-8", cancellation: ct);
    }

    private static IEnumerable<(int X, int Z)> CellsOf(ColumnRect rect)
    {
        for (var x = rect.MinX; x < rect.MaxX; x++)
            for (var z = rect.MinZ; z < rect.MaxZ; z++)
                yield return (x, z);
    }

    /// <summary>Two corners, both included, as the block rectangle they span.</summary>
    private static ColumnRect? Crop(string text)
    {
        var parts = text.Split(',');
        if (parts.Length != 4 || parts.Any(part => !int.TryParse(part, out _))) return null;
        var numbers = parts.Select(int.Parse).ToArray();
        return new ColumnRect(Math.Min(numbers[0], numbers[2]), Math.Min(numbers[1], numbers[3]),
            Math.Max(numbers[0], numbers[2]) + 1, Math.Max(numbers[1], numbers[3]) + 1);
    }
}
