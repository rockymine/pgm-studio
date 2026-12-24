using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Api.Endpoints;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Geom;

namespace PgmStudio.Api.Services;

using Dict = Dictionary<string, object?>;

/// <summary>The columns of a map's scanned surface, or those of its islands where none is stored, or null.</summary>
internal static class MapBounds
{
    public static async Task<(ColumnRect Columns, Dict dict)?> ResolveAsync(
        MapArtifactStore artifacts, long mapId, CancellationToken ct)
    {
        var cfg = await ScanConfig.LoadAsync(artifacts, mapId, ct);
        if (cfg["bounding_box"] is JsonObject b
            && b["min_x"] is { } mnx && b["min_z"] is { } mnz && b["max_x"] is { } mxx && b["max_z"] is { } mxz)
        {
            double minX = mnx.GetValue<double>(), minZ = mnz.GetValue<double>(),
                   maxX = mxx.GetValue<double>(), maxZ = mxz.GetValue<double>();
            return (ColumnRect.FromLast((int)minX, (int)minZ, (int)maxX, (int)maxZ),
                new Dict { ["min_x"] = minX, ["min_z"] = minZ, ["max_x"] = maxX, ["max_z"] = maxZ });
        }
        // No stored surface bbox → the detected-islands AABB.
        return await IslandsBboxAsync(artifacts, mapId, ct);
    }

    private static async Task<(ColumnRect Columns, Dict dict)?> IslandsBboxAsync(
        MapArtifactStore artifacts, long mapId, CancellationToken ct)
    {
        var data = await artifacts.LoadAsync(mapId, ArtifactKind.IslandsJson, ct);
        if (data is null) return null;
        using var jd = JsonDocument.Parse(data);
        var arr = jd.RootElement;
        if (arr.ValueKind != JsonValueKind.Array || arr.GetArrayLength() == 0) return null;

        var (minX, minZ, maxX, maxZ) = Rectangle.Around(arr.EnumerateArray()
            .Select(island => island.GetProperty("bounds"))
            .Select(b => new Rectangle(b[0].GetDouble(), b[1].GetDouble(), b[2].GetDouble(), b[3].GetDouble())));
        var dict = new Dict { ["min_x"] = minX, ["min_z"] = minZ, ["max_x"] = maxX, ["max_z"] = maxZ };
        return (new ColumnRect((int)minX, (int)minZ, (int)maxX, (int)maxZ), dict);
    }
}
