using PgmStudio.Import;
using FastEndpoints;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;

namespace PgmStudio.Api.Endpoints;

/// <summary>
/// GET /api/map/{slug}/preflight — the Configure Export phase's checks over an intent-authored map: the Xml and
/// Walk stations the export asks (<see cref="PgmStudio.Export.XmlChecks"/>, <see cref="PgmStudio.Export.WalkChecks"/>),
/// over the document the export composes and the walk it takes, beside the scan's checks of placements over the void,
/// build areas short of their ground and the wools' teams. <c>ExportReady</c> is false where a station gate refuses,
/// as the export would. A corpus map (no intent) has nothing to pre-flight and reports <c>IntentMap=false</c>.
/// </summary>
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
