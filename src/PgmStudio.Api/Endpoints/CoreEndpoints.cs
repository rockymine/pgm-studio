using FastEndpoints;
using PgmStudio.Contracts;
using PgmStudio.Data.Features;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Intent;

namespace PgmStudio.Api.Endpoints;

using Dict = Dictionary<string, object?>;
using PgmStudio.Geom;

/// <summary>The cores the ingest scan proposed for a map, with the casing defaults a hand-placed core takes.</summary>
[Operation(Area.Configure, "List the cores the scan proposed")]
public sealed class CoreSuggestionsEndpoint(MapRepository repo, PgmDb db)
    : EndpointWithoutRequest<CoreSuggestionsDto>
{
    public override void Configure()
    {
        Get("/map/{slug}/core-suggestions");
        Description(b => b.Refuses(404).Reads(new QueryWord("box", "Only the casings meeting this volume, as "
            + "`x0,y0,z0,x1,y1,z1`, the far corner one past the last block. Absent answers them all, and one that will not read is refused.")));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        // The filter is optional and an unreadable one is not the same as an absent one: skipping the filter
        // on a box that cannot be read answers every casing the map has under a 200, which reads as "this
        // volume holds them all". Stated and unreadable is a refusal; absent is no filter.
        var stated = HttpContext.Request.Query["box"].ToString();
        if (stated.Length > 0 && !BlockCuboid.TryParse(stated, out _))
        {
            await Refusals.UnreadableAsync(HttpContext, "box unreadable",
                "the request's `box` is not six whole numbers x0,y0,z0,x1,y1,z1",
                ct, field: "box");
            return;
        }

        var cores = await CoreCandidateStore.ReadAsync(db, map.Id, ct);
        if (BlockCuboid.TryParse(stated, out var box))
            cores = [.. cores.Where(core => core.Casing.Intersects(box))];

        await Send.OkAsync(new CoreSuggestionsDto(
            new CoreDefaultsDto(ObjectiveDefaults.CoreRecipe, new GoalHeightDto(ObjectiveDefaults.CoreOver), ObjectiveDefaults.CoreLeak,
                [.. GoalLibrary.All.Select(entry => entry.Name).Where(name => name.StartsWith("core-"))]),
            [.. cores.Select(core => new CoreSuggestionDto(
                new SuggestedBoxDto(core.Casing.MinX, core.Casing.MinY, core.Casing.MinZ,
                    core.Casing.MaxX, core.Casing.MaxY, core.Casing.MaxZ),
                // The casing as the author edits it: width/depth and height come off the box, so a confirmed
                // suggestion states the structure that is actually there rather than the generator's default.
                Math.Max(core.Casing.Width, core.Casing.Depth), core.Casing.Height,
                core.Shell, new GoalHeightDto(core.Float), core.OpenTop, core.LavaBlocks))]), ct);
    }

}
