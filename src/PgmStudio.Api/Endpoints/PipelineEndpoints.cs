using PgmStudio.Minecraft.Anvil;
using FastEndpoints;
using PgmStudio.Contracts;
using PgmStudio.Api.Services;
using PgmStudio.Data.Features;
using PgmStudio.Data.Map;
using PgmStudio.Export;
using PgmStudio.Pgm;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

using Dict = Dictionary<string, object?>;

/// <summary>
/// POST /api/map/{slug}/scan-world — scan the map's Minecraft world (<c>&lt;root&gt;/&lt;slug&gt;/region</c>)
/// and (re)write its relational feature rows (wools/resources/chests/spawners/segments).
/// The world-import half of the pipeline; the xml half is the importer / map editors.
/// </summary>
[Operation(Area.Configure, "Scan the map's world into its feature rows")]
public sealed class ScanWorldEndpoint(MapRepository repo, WorldFeatureWriter writer, MapsRoots roots)
    : EndpointWithoutRequest<WorldScanDto>
{
    public override void Configure() { Post("/map/{slug}/scan-world"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var slug = Route<string>("slug")!;
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var regionDir = roots.RegionDir(slug);
        if (regionDir is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world for this map",
                [new Finding(RequestRules.NoSuchSubject,
                    $"map '{slug}' has no world folder under the configured maps roots")], ct);
            return;
        }

        // A corpus map states what it deletes before play; island detection subtracts exactly that instead of
        // guessing at a build floor by material. A map with no XML (every zip/folder import) erases nothing.
        var erased = ErasedBlocks.None;
        if (roots.MapXmlPath(slug) is { } mapXml)
        {
            try { erased = PhantomErasure.From(MapParser.Parse(mapXml)); }
            catch (UnsupportedMapException) { /* unreadable XML states nothing; read the world as it sits */ }
        }

        var c = await writer.WriteAsync(map.Id, regionDir, erased, ct);
        await Send.OkAsync(WorldScans.Of(slug, c) with { RegionDir = regionDir }, ct);
    }
}
