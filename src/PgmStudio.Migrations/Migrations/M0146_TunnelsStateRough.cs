using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>A tunnel states <c>rough</c> on its lines where it had <c>wander</c>; there is no way back.</summary>
[Migration(146, "Tunnels state a rough edge")]
public sealed class M0146_TunnelsStateRough : Migration
{
    private const double Most = 0.5, Wander = 0.2, Cell = 9;

    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.RewriteWhole(conn, tx, "\"tunnel\"", Converted));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>A stored document with its tunnels rewritten, null where it has none.</summary>
    internal static byte[]? Converted(byte[] document)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        return root is JsonObject held && Convert(held) ? Encoding.UTF8.GetBytes(held.ToJsonString(Plain)) : null;
    }

    /// <summary>Rewrites the tunnels in place; false where there is none.</summary>
    internal static bool Convert(JsonObject document) =>
        (document["modifiers"] as JsonArray ?? []).OfType<JsonObject>().Where(modifier => Text(modifier["op"]) == "tunnel").ToList().Count(Changed) > 0;

    private static bool Changed(JsonObject tunnel)
    {
        var wander = Math.Abs(Number(tunnel["wander"]) ?? Wander);
        var share = Math.Round(Math.Min(wander / (1 + wander), Most), 3);
        var seed = tunnel["seed"] is JsonValue value && value.TryGetValue<int>(out var stated) ? stated : 1;
        var lines = ((tunnel["mask"] as JsonObject)?["areas"] as JsonArray ?? []).OfType<JsonObject>().Where(area => Text(area["type"]) == "polyline").ToList();
        if (share > 0)
            foreach (var line in lines)
                line["rough"] = new JsonObject { ["cell"] = Cell, ["share"] = share, ["seed"] = unchecked((uint)seed) };
        return tunnel.Remove("wander") | (share > 0 && lines.Count > 0);
    }

    private static double? Number(JsonNode? node) => node is JsonValue value && value.TryGetValue<double>(out var number) ? number : null;

    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
