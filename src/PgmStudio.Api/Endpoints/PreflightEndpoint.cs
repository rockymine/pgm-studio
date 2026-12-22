using PgmStudio.Import;
using FastEndpoints;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;

namespace PgmStudio.Api.Endpoints;

/// <summary>Every check of an export, asked of a map with an intent; one without is reported as such.</summary>
[Queued]
[Operation(Area.Configure, "Run the export checks over the map")]
public sealed class PreflightEndpoint(MapRepository repo, MapReader reader, FeatureData feature, MapArtifactStore artifacts)
    : EndpointWithoutRequest<PreflightDto>
{

    public override void Configure() { Get("/map/{slug}/preflight"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        await Send.OkAsync(await Preflights.OfAsync(map, reader, feature, artifacts, ct), ct);
    }
}
