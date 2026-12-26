using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>A ridge, a profile and a chamber state <c>rough</c> on their areas, and lumps on themselves; there is no way back.</summary>
[Migration(145, "Ridges, profiles, chambers and lumps state a rough edge")]
public sealed class M0145_LandformsStateRough : Migration
{
    private const double Most = 0.5, Wander = 2, ProfileJag = 1.5, ChamberJag = 0.15, LumpsJag = 0.25;

    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.RewriteWhole(conn, tx, "\"modifiers\"", Converted));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>The document after <see cref="Convert"/>, or null for one it leaves alone.</summary>
    internal static byte[]? Converted(byte[] document)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        return root is JsonObject held && Convert(held) ? Encoding.UTF8.GetBytes(held.ToJsonString(Plain)) : null;
    }

    /// <summary>Rewrites the modifiers in place; false where none of the four is among them.</summary>
    internal static bool Convert(JsonObject document) =>
        (document["modifiers"] as JsonArray ?? []).OfType<JsonObject>().ToList().Count(Changed) > 0;

    private static bool Changed(JsonObject modifier)
    {
        var seed = Whole(modifier["seed"]) ?? 1;
        switch (Text(modifier["op"]))
        {
            case "ridge":
                var wander = Math.Max(0, Number(modifier["wander"]) ?? Wander);
                foreach (var area in Areas(modifier)) DrawnIn(area, wander, seed);
                return modifier.Remove("wander") | modifier.Remove("seed") | Areas(modifier).Any();
            case "profile":
                var jag = Number(modifier["jag"]) ?? ProfileJag;
                foreach (var line in Areas(modifier).Where(area => Text(area["type"]) == "polyline"))
                    State(line, 6, jag / MiddleOf(modifier, Number(line["radius"]) ?? 0), seed);
                return modifier.Remove("jag") | modifier.Remove("seed") | Areas(modifier).Any();
            case "chamber":
                foreach (var area in Areas(modifier).Where(area => Text(area["type"]) is "rectangle" or "polygon" or "ellipse"))
                    State(area, 5, Number(modifier["jag"]) ?? ChamberJag, seed);
                return modifier.Remove("jag") | Areas(modifier).Any();
            case "lumps":
                State(modifier, 4, Number(modifier["jag"]) ?? LumpsJag, seed);
                modifier.Remove("jag");
                return true;
            default:
                return false;
        }
    }

    // A wandering foot was only drawn in, by up to the wander: the line it wandered about lies half of that inside the outline.
    private static void DrawnIn(JsonObject area, double wander, int seed)
    {
        var half = Text(area["type"]) switch
        {
            "polyline" => Number(area["radius"]),
            "ellipse" => Math.Max(Number(area["radius"]) ?? 0, Number(area["radius_z"]) ?? 0),
            "rectangle" => Math.Min(Number(area["max_x"]) - Number(area["min_x"]) ?? 0, Number(area["max_z"]) - Number(area["min_z"]) ?? 0) / 2,
            _ => null,
        };
        if (half is not > 0 || wander == 0) return;
        var share = wander / half.Value;
        foreach (var radius in new[] { "radius", "radius_z" })
            if (Number(area[radius]) is { } blocks) area[radius] = Math.Round(blocks / (1 + share / 2), 2);
        State(area, 10, share / (2 + share), seed);
    }

    private static double MiddleOf(JsonObject profile, double half)
    {
        var edges = (profile["steps"] as JsonArray ?? []).OfType<JsonObject>()
            .SelectMany(step => new[] { Number(step["start"]), Number(step["end"]) }).OfType<double>().ToList();
        return Math.Max(1, edges.Count == 0 ? half / 2 : edges.Average());
    }

    private static void State(JsonObject held, double cell, double share, int seed)
    {
        if (Math.Round(Math.Clamp(share, 0, Most), 3) is > 0 and var kept)
            held["rough"] = new JsonObject { ["cell"] = cell, ["share"] = kept, ["seed"] = unchecked((uint)seed) };
    }

    private static IEnumerable<JsonObject> Areas(JsonObject modifier) =>
        ((modifier["mask"] as JsonObject)?["areas"] as JsonArray ?? []).OfType<JsonObject>();

    private static double? Number(JsonNode? node) => node is JsonValue value && value.TryGetValue<double>(out var number) ? number : null;

    private static int? Whole(JsonNode? node) => node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;

    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
