using PgmStudio.Import;
using FastEndpoints;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;

namespace PgmStudio.Api.Endpoints;

/// <summary>Every check of an export, asked of a map with an intent; one without is reported as such.</summary>
[Queued]
[Operation(Area.Configure, "Run the export checks over the map")]
public sealed class PreflightEndpoint(MapRepository repo, MapReader reader, FeatureData feature, MapArtifactStore artifacts)
    : EndpointWithoutRequest<PreflightDto>
{

    public override void Configure() { Get("/map/{slug}/preflight"); Description(b => b.Refuses(400, 404).Reads(FindingQuery.Words)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        if (await FindingQuery.ReadAsync(HttpContext, () => artifacts.LoadJsonOrEmptyAsync<PgmStudio.Intent.MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct), () => feature.ReadableAsync(map.Id, ct),
                async () => await artifacts.LoadLayoutAsync(map.Id, ct) is { } layout ? System.Text.Encoding.UTF8.GetString(layout) : null, ct) is not { } filter) return;
        await Send.OkAsync(await Preflights.OfAsync(map, reader, feature, artifacts, ct, filter), ct);
    }
}
