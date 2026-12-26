using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;
using PgmStudio.Geom;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored fluid states its <c>rough</c> edge in place of <c>form</c>, <c>edge</c> and <c>seed</c>; there is no way back.</summary>
[Migration(142, "Waters state their rough edge")]
public sealed class M0142_WatersStateTheirRough : Migration
{
    private const double OldEdge = 0.8, OldDepth = 2, MostShare = 0.5, MostSwing = 0.3, Cell = 5;
    private const double StreamCell = 8, StreamShare = 0.4, StreamWidth = 0.8, StreamDepth = 0.6;

    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.RewriteWhole(conn, tx, "\"fluid\"", Converted));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>What the document says once its fluids are roughened by the outline; null means leave it.</summary>
    /// <param name="document">A layout or a refinement.</param>
    internal static byte[]? Converted(byte[] document)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        var props = ((root as JsonObject)?["dressing"] as JsonObject)?["props"] as JsonArray ?? [];
        return props.OfType<JsonObject>().Where(prop => Word(prop, "kind") == "fluid").ToList().Count(Changed) > 0
            ? Encoding.UTF8.GetBytes(root!.ToJsonString(Plain)) : null;
    }

    private static bool Changed(JsonObject fluid)
    {
        var lies = Word(fluid, "shape") is "pool" or "basin";
        if (fluid["outline"] is not JsonObject outline || !lies && !new[] { "form", "edge", "seed" }.Any(fluid.ContainsKey)) return false;
        var (form, edge, seed) = (Word(fluid, "form"), Number(fluid, "edge") ?? OldEdge, (uint)Math.Max(0, Number(fluid, "seed") ?? 0));
        foreach (var word in new[] { "form", "edge", "seed" }) fluid.Remove(word);

        var half = lies ? Deepest(outline) : Number(outline, "radius") ?? 0;
        if (lies) State(outline, Cell, edge / 2, half, seed);
        else if (form == "natural") State(outline, Cell, edge, half, seed);
        else if (form == "stream")
        {
            var narrow = half * StreamWidth;
            outline["radius"] = Math.Round(narrow, 2);
            fluid["depth"] = Math.Round(1 + ((Number(fluid, "depth") ?? OldDepth) - 1) * StreamDepth, 2);
            State(outline, StreamCell, StreamShare * narrow, narrow, seed);
        }
        return true;
    }

    private static void State(JsonObject outline, double cell, double blocks, double half, uint seed)
    {
        if (half <= 0) return;
        var share = Math.Floor(1000 * Math.Min(MostShare, Math.Min(blocks, MostSwing * cell) / half)) / 1000;
        if (share > 0) outline["rough"] = new JsonObject { ["cell"] = cell, ["share"] = share, ["seed"] = seed };
    }

    private static double Deepest(JsonObject outline)
    {
        double At(string name) => Number(outline, name) ?? 0;
        var area = Word(outline, "type") switch
        {
            "ellipse" => Shape.Ellipse(At("center_x"), At("center_z"), At("radius"), Number(outline, "radius_z") ?? At("radius"), At("turn")),
            "rectangle" => Shape.Rectangle(At("min_x"), At("min_z"), At("max_x"), At("max_z")),
            _ => Shape.Area([.. (outline["vertices"] as JsonArray ?? []).OfType<JsonArray>().Where(corner => corner.Count >= 2)
                .Select(corner => new[] { corner[0]!.GetValue<double>(), corner[1]!.GetValue<double>() })]),
        };
        if (area.Outline is not { Count: >= 3 } ring) return 0;
        IReadOnlyList<double[]> rim = [.. ring, ring[0]];
        return area.Cells().Select(cell => Polyline.Nearest(rim, cell.Centre[0], cell.Centre[1]).Distance).Append(1).Max();
    }

    private static double? Number(JsonObject held, string name) => held[name] is JsonValue value && value.TryGetValue<double>(out var number) ? number : null;

    private static string? Word(JsonObject held, string name) => held[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text.ToLowerInvariant() : null;
}
