using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored map with plants or water states the <c>bare verge</c> line in <c>dressing.placement</c>; there is no way back.</summary>
[Migration(151, "Maps state their bare verge")]
public sealed class M0151_MapsStateTheirBareVerge : Migration
{
    private const string Name = "bare verge";
    private static readonly string[] Around = ["spawn ground", "wool ground", "wall", "chest", "ironCube", "redstoneLine"];
    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.RewriteWhole(conn, tx, "\"props\"", Converted));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>What the document says once it states the line; null means leave it.</summary>
    /// <param name="document">A layout or a refinement.</param>
    internal static byte[]? Converted(byte[] document)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        if ((root as JsonObject)?["dressing"] is not JsonObject dressing || dressing["props"] is not JsonArray props) return null;
        if (!props.OfType<JsonObject>().Any(Covers)) return null;
        if (dressing["placement"] is not null and not JsonArray) return null;
        var lines = dressing["placement"] as JsonArray;
        if (lines is null) dressing["placement"] = lines = [];
        if (lines.OfType<JsonObject>().Any(line => Text(line, "id") == Name)) return null;
        lines.Add((JsonNode)new JsonObject
        {
            ["id"] = Name, ["for"] = new JsonArray("flora", "fluid"),
            ["masks"] = new JsonArray([.. Around.Select(of => (JsonNode)new JsonObject
                { ["kind"] = "blocks", ["of"] = of, ["side"] = "across", ["within"] = 2, ["not"] = true })]),
        });
        return Encoding.UTF8.GetBytes(root!.ToJsonString(Plain));
    }

    private static bool Covers(JsonObject prop) => Text(prop, "kind") is "flora" or "fluid";

    private static string? Text(JsonObject held, string name) => held[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text.ToLowerInvariant() : null;
}
