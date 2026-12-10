using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FastEndpoints;
using PgmStudio.Api.Services;
using PgmStudio.Data.Features;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;

namespace PgmStudio.Api.Endpoints;

using Dict = Dictionary<string, object?>;
using PgmStudio.Contracts;

/// <summary>
/// The per-map scan configuration document (the <c>map_config_json</c> artifact): the island exclusions
/// and the studio-chosen <c>scan_read</c> marker written at world-load, plus the surface bounding box the
/// scan measured. Detection runs on the fixed cleaned-base layer (no user scan-layer or block-exclusion
/// choice, and no world re-scan): excluding an island only recomputes symmetry from the already-detected
/// <c>islands_json</c>. A map with no stored document reads as the default below rather than as absent —
/// every field has an answer before the first save. A route reads it through
/// <see cref="FeatureData.ScanConfigAsync"/>, which brings a finished sketch's scan up to its layout first.
/// </summary>
internal static class ScanConfig
{
    public static async Task<JsonObject> LoadAsync(MapArtifactStore artifacts, long mapId, CancellationToken ct)
    {
        var data = await artifacts.LoadAsync(mapId, ArtifactKind.MapConfigJson, ct);
        if (data is not null && JsonNode.Parse(Encoding.UTF8.GetString(data)) is JsonObject stored) return stored;
        return new JsonObject
        {
            ["scan_read"] = "surface",
            ["exclude_blocks"] = new JsonArray(),
            ["exclude_islands"] = new JsonArray(),
            ["scan_read_confirmed"] = false,
        };
    }

    public static Task SaveAsync(MapArtifactStore artifacts, long mapId, JsonObject cfg, CancellationToken ct)
        => artifacts.SaveAsync(mapId, ArtifactKind.MapConfigJson, Encoding.UTF8.GetBytes(cfg.ToJsonString()), ct);
}

/// <summary>GET /api/configure/{slug}/state — the current scan configuration.</summary>
[Operation(Area.Configure, "Read the scan configuration")]
public sealed class ConfigureStateEndpoint(MapRepository repo, PgmDb db, FeatureData feature)
    : EndpointWithoutRequest<ConfigureStateDto>
{
    public override void Configure() { Get("/configure/{slug}/state"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var cfg = await feature.ScanConfigAsync(map.Id, ct);

        // Step 3 = symmetry: configure is complete once the user confirms/rejects the detection.
        var symRow = await SymmetryStore.LoadAsync(db, map.Id, ct);
        var symmetryStatus = symRow?.Status ?? "unconfirmed";

        await Send.OkAsync(new ConfigureStateDto(
            cfg["scan_read"]?.GetValue<string>() ?? "surface",
            [.. cfg["exclude_blocks"]?.AsArray().Select(n => n!.GetValue<int>()) ?? []],
            [.. cfg["exclude_islands"]?.AsArray().Select(n => n!.GetValue<int>()) ?? []],
            symmetryStatus,
            symmetryStatus != "unconfirmed"), ct);
    }
}

/// <summary>PATCH /api/configure/{slug}/exclude-island — toggle one island's exclusion.</summary>
[Operation(Area.Configure, "Exclude an island from the scan, or include it again")]
public sealed class ConfigureExcludeIslandEndpoint(MapRepository repo, PgmDb db, MapArtifactStore artifacts, FeatureData feature)
    : EndpointWithoutRequest<AppliedDto>
{
    public override void Configure()
    {
        Patch("/configure/{slug}/exclude-island");
        Description(b => b.Accepts<ExcludeIslandRequest>("application/json").Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;
        var body = JsonDocument.Parse(await RawBody.ReadAsync(HttpContext, ct)).RootElement;
        var islandId = body.GetProperty("island_id").GetInt32();
        var excluded = body.GetProperty("excluded").GetBoolean();

        var cfg = await feature.ScanConfigAsync(map.Id, ct);
        var list = cfg["exclude_islands"]?.AsArray() ?? new JsonArray();
        var ids = list.Select(n => n!.GetValue<int>()).Where(i => i != islandId).ToList();
        if (excluded) ids.Add(islandId);
        cfg["exclude_islands"] = new JsonArray(ids.OrderBy(i => i).Select(i => (JsonNode)i).ToArray());

        await ScanConfig.SaveAsync(artifacts, map.Id, cfg, ct);
        // Excluded islands feed symmetry detection — drop the cached result so step 3 recomputes.
        await SymmetryStore.DeleteAsync(db, map.Id, ct);
        await Send.OkAsync(new AppliedDto(), ct);
    }
}
