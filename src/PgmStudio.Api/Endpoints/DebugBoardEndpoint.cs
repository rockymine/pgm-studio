using FastEndpoints;
using PgmStudio.Api.Services;
using PgmStudio.Data.Map;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Geom.Render;
using PgmStudio.Minecraft.Render;

namespace PgmStudio.Api.Endpoints;

/// <summary>GET /api/map/{slug}/render/debug — the one picture rules and findings are judged on: the lit
/// height of the ground in large numbers, every roofed block hatched, the spawns, goals and the map's regions,
/// and optionally a walk drawn with its distance, as an SVG that scales. <c>box</c> frames a crop.</summary>
[Queued]
[Operation(Area.World, "Draw the debug board: heights, roofs, goals, regions and a walk")]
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
            new QueryWord("team", "Whose walk it is; ground an `enter` rule bars that team from is not walked.")));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        if (await WorldReads.LoadAsync(map, reader, artifacts, ct) is not { } read)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to draw",
                [new Vocabulary.Finding(PgmStudio.Pgm.Sketch.SketchRules.NothingStored,
                    "the map has no stored sketch layout")], ct);
            return;
        }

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
        var cell = Query<int?>("cell", isRequired: false) is { } pixels ? Math.Clamp(pixels, 2, 64) : 0;
        await Send.StringAsync(DebugBoardSvg.Render(board, new DebugView(crop, cell)),
            contentType: "image/svg+xml; charset=utf-8", cancellation: ct);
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
