using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored channel is drawn by a polyline <c>outline</c>, and a pool's <c>radius</c> is its <c>shallows</c>; there is no way back.</summary>
[Migration(141, "Channels are outlines")]
public sealed class M0141_ChannelsAreOutlines : Migration
{
    private const double OldRadius = 3;

    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.RewriteWhole(conn, tx, "\"fluid\"", Converted));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>The document with each channel drawn by an outline, or null where no fluid changes.</summary>
    /// <param name="document">A layout or a refinement.</param>
    internal static byte[]? Converted(byte[] document)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        var props = ((root as JsonObject)?["dressing"] as JsonObject)?["props"] as JsonArray;
        var fluids = (props ?? []).OfType<JsonObject>().Where(prop => Word(prop, "kind") == "fluid").ToList();
        var dry = fluids.Where(DrawsNothing).ToList();
        foreach (var fluid in dry) props!.Remove(fluid);
        return fluids.Except(dry).Count(Changed) + dry.Count > 0 ? Encoding.UTF8.GetBytes(root!.ToJsonString(Plain)) : null;
    }

    private static bool Lies(JsonObject fluid) => Word(fluid, "shape") is "pool" or "basin";

    private static bool DrawsNothing(JsonObject fluid) =>
        !Lies(fluid) && !fluid.ContainsKey("outline") && (Points(fluid).Count < 2 || Number(fluid, "radius") is <= 0);

    private static bool Changed(JsonObject fluid)
    {
        var radius = Number(fluid, "radius");
        var ends = Word(fluid, "ends");
        if (Lies(fluid))
        {
            foreach (var word in new[] { "radius", "ends", "points" }) fluid.Remove(word);
            if (radius is { } far && Word(fluid, "shape") == "pool") fluid["shallows"] = Math.Max(0, far);
            return radius is not null || ends is not null;
        }
        if (!fluid.ContainsKey("points")) return false;
        var outline = new JsonObject { ["type"] = "polyline", ["vertices"] = new JsonArray([.. Points(fluid)]), ["radius"] = radius ?? OldRadius };
        if (ends == "round") outline["ends"] = "round";
        foreach (var word in new[] { "radius", "ends", "points" }) fluid.Remove(word);
        fluid["outline"] = outline;
        return true;
    }

    private static List<JsonNode> Points(JsonObject fluid) =>
        [.. (fluid["points"] as JsonArray ?? []).OfType<JsonArray>().Where(point => point.Count >= 2).Select(point => new JsonArray(point[0]?.DeepClone(), point[1]?.DeepClone()))];

    private static double? Number(JsonObject held, string name) => held[name] is JsonValue value && value.TryGetValue<double>(out var number) ? number : null;

    private static string? Word(JsonObject held, string name) => held[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text.ToLowerInvariant() : null;
}
