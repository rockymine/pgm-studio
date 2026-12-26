using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every drawn line of the ground states its <c>ends</c>, and a rough one its <c>rough</c>; there is no way back.</summary>
[Migration(139, "Lines of the ground state their ends")]
public sealed class M0139_LinesStateTheirEnds : Migration
{
    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.RewriteWhole(conn, tx, "\"stroke_", Converted));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>The document with its lines in the current words, or null where it has none in the old ones.</summary>
    /// <param name="document">A layout or a refinement.</param>
    internal static byte[]? Converted(byte[] document)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        return root is JsonObject held && Convert(held) ? Encoding.UTF8.GetBytes(held.ToJsonString(Plain)) : null;
    }

    /// <summary>Brings the lines of a layout or a refinement into the current words, and says whether any changed.</summary>
    internal static bool Convert(JsonObject document)
    {
        var laid = Listed(document, "layers").SelectMany(layer => Listed(layer["layout"], "shapes"));
        var added = Listed(document, "addLayers").SelectMany(layer => Listed(layer, "shapes")).Concat(Listed(document, "addShapes"));
        var merged = new[] { "shapePropsById", "shapePropsByHeight" }
            .SelectMany(name => (document[name] as JsonObject)?.Select(entry => entry.Value) ?? []).OfType<JsonObject>();
        return laid.Concat(added).Concat(merged).ToList().Count(Changed) > 0;
    }

    private static bool Changed(JsonObject shape)
    {
        if (!shape.Any(field => field.Key.StartsWith("stroke_", StringComparison.Ordinal))) return false;
        var (edge, round) = (Word(shape, "stroke_edge"), Word(shape, "stroke_ends") == "round");
        var seed = shape["stroke_seed"]?.DeepClone();
        foreach (var word in new[] { "stroke_edge", "stroke_seed", "stroke_ends" }) shape.Remove(word);

        if (Word(shape, "type") is null or "polyline")
        {
            if (edge == "tapered" || round) shape["ends"] = edge == "tapered" ? "tapered" : "round";
            if (edge == "rough" && shape["sides"] is not JsonObject && Word(shape, "role") is null && Word(shape, "operation") != "enclose")
                shape["rough"] = new JsonObject { ["cell"] = 8, ["share"] = 0.45, ["seed"] = seed?.DeepClone() ?? 0 };
        }
        if (seed is not null && shape["sides"] is JsonObject) shape["seed"] = seed;
        return true;
    }

    private static IEnumerable<JsonObject> Listed(JsonNode? holder, string name) => ((holder as JsonObject)?[name] as JsonArray ?? []).OfType<JsonObject>();

    private static string? Word(JsonObject held, string name) => held[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text.ToLowerInvariant() : null;
}
