using FastEndpoints;
using PgmStudio.Contracts;
using PgmStudio.Data.Features;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.Geom;

namespace PgmStudio.Api.Endpoints;

/// <summary>GET /api/map/{slug}/destroyable-suggestions[?box=x0,y0,z0,x1,y1,z1]: the scan's proposed monuments to confirm, with defaults.</summary>
[Operation(Area.Configure, "List the monuments the scan proposed")]
public sealed class DestroyableSuggestionsEndpoint(MapRepository repo, PgmDb db)
    : EndpointWithoutRequest<DestroyableSuggestionsDto>
{
    public override void Configure()
    {
        Get("/map/{slug}/destroyable-suggestions");
        Description(b => b.Refuses(404).Reads(new QueryWord("box", "Only the masses meeting this volume, as "
            + "`x0,y0,z0,x1,y1,z1`, the far corner one past the last block. Absent answers them all, and one that will not read is refused.")));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        // Stated and unreadable is a refusal; absent is no filter. Skipping an unreadable filter would answer
        // every mass the map has under a 200, which reads as "this volume holds them all".
        var stated = HttpContext.Request.Query["box"].ToString();
        if (stated.Length > 0 && !BlockCuboid.TryParse(stated, out _))
        {
            await Refusals.UnreadableAsync(HttpContext, "box unreadable",
                "the request's `box` is not six whole numbers x0,y0,z0,x1,y1,z1",
                ct, field: "box");
            return;
        }

        var destroyables = await DestroyableCandidateStore.ReadAsync(db, map.Id, ct);
        if (BlockCuboid.TryParse(stated, out var box))
            destroyables = [.. destroyables.Where(d => d.Structure.Intersects(box))];

        await Send.OkAsync(new DestroyableSuggestionsDto(
            new DestroyableDefaultsDto(
                ObjectiveDefaults.Recipe,
                ObjectiveDefaults.Materials,
                new GoalHeightDto(ObjectiveDefaults.DestroyableOver),
                [.. GoalLibrary.All.Select(entry => entry.Name).Where(name => !name.StartsWith("core-"))],
                DestroyableMaterials.All),
            [.. destroyables.Select(d => new DestroyableSuggestionDto(
                new SuggestedBoxDto(d.Structure.MinX, d.Structure.MinY, d.Structure.MinZ,
                    d.Structure.MaxX, d.Structure.MaxY, d.Structure.MaxZ),
                d.Materials, d.Blocks, d.SameNearby, d.Elevation))]), ct);
    }
}
