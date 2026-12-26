using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>The unevenness of a layer's underside is <c>undulation</c> and no longer <c>rough</c>; there is no way back.</summary>
[Migration(143, "Undersides undulate")]
public sealed class M0143_UndersidesUndulate : Migration
{
    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.RewriteWhole(conn, tx, "\"underside\"", Converted));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>The renamed document; null keeps the stored one.</summary>
    /// <param name="document">A layout or a refinement.</param>
    internal static byte[]? Converted(byte[] document)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        if (root is not JsonObject held) return null;

        var layers = new[] { "layers", "addLayers" }.SelectMany(name => held[name] as JsonArray ?? []).OfType<JsonObject>();
        return layers.ToList().Count(Renamed) > 0 ? Encoding.UTF8.GetBytes(held.ToJsonString(Plain)) : null;
    }

    private static bool Renamed(JsonObject layer)
    {
        if (layer["underside"] is not JsonObject underside || !underside.ContainsKey("rough")) return false;
        var at = underside.IndexOf("rough");
        var blocks = underside["rough"]?.DeepClone();
        underside.RemoveAt(at);
        underside.Insert(at, "undulation", blocks);
        return true;
    }
}
