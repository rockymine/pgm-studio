using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>The areas of a butte and a spire state <c>rough</c> in place of the modifier's <c>jag</c>, and a <c>seed</c>
/// stays only on an operation that reads one; there is no way back.</summary>
[Migration(144, "Buttes and spires state a rough edge")]
public sealed class M0144_ButtesAndSpiresStateRough : Migration
{
    private const double Most = 0.5;

    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly Dictionary<string, (double Cell, double Share)> Edges = new() { ["butte"] = (8, 0.12), ["spire"] = (4, 0.15) };

    private static readonly string[] Unseeded = ["butte", "spire", "mound", "crater", "level", "scarp", "canyon", "river", "road", "coast"];

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.RewriteWhole(conn, tx, "\"modifiers\"", Converted));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>The document with its modifiers in the current words; null keeps the stored one.</summary>
    /// <param name="document">A layout or a refinement.</param>
    internal static byte[]? Converted(byte[] document)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        return root is JsonObject held && Convert(held) ? Encoding.UTF8.GetBytes(held.ToJsonString(Plain)) : null;
    }

    /// <summary>Brings the modifiers of a layout or a refinement into the current words, and says whether any changed.</summary>
    internal static bool Convert(JsonObject document) =>
        (document["modifiers"] as JsonArray ?? []).OfType<JsonObject>().ToList().Count(Changed) > 0;

    private static bool Changed(JsonObject modifier)
    {
        if (modifier["op"] is not JsonValue word || !word.TryGetValue<string>(out var op) || !Unseeded.Contains(op)) return false;
        var seed = modifier["seed"] is JsonValue row && row.TryGetValue<int>(out var stated) ? stated : 1;
        var changed = modifier.Remove("seed");
        if (!Edges.TryGetValue(op, out var edge)) return changed;

        var share = modifier["jag"] is JsonValue jag && jag.TryGetValue<double>(out var ragged) ? Math.Clamp(ragged, 0, Most) : edge.Share;
        changed |= modifier.Remove("jag");
        if (share == 0) return changed;
        foreach (var area in ((modifier["mask"] as JsonObject)?["areas"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (area["type"] is not JsonValue kind || !kind.TryGetValue<string>(out var type) || type is not ("rectangle" or "polygon" or "ellipse")) continue;
            area["rough"] = new JsonObject { ["cell"] = edge.Cell, ["share"] = share, ["seed"] = unchecked((uint)seed) };
            changed = true;
        }
        return changed;
    }
}
