using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every dressed cave gets the dressing as paint rules, and the field <c>dress</c> goes; there is no way back.</summary>
[Migration(157, "Cave dressing becomes rules")]
public sealed class M0157_CaveDressingBecomesRules : Migration
{
    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly string[] Carves = ["tunnel", "chamber", "shaft"];

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.RewriteWhole(conn, tx, "\"modifiers\"", Converted));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>The document with the rules of its dressed caves, or null without a carve.</summary>
    /// <param name="document">A layout.</param>
    internal static byte[]? Converted(byte[] document)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        if (root is not JsonObject layout || layout["modifiers"] is not JsonArray modifiers) return null;
        var caves = modifiers.OfType<JsonObject>().Where(modifier => Carves.Contains(Word(modifier, "op"))).ToList();
        if (caves.Count == 0) return null;

        var dressed = caves.Where(cave => cave["dress"] is not JsonValue held || !held.TryGetValue<bool>(out var dress) || dress).ToList();
        var stated = layout["paint"] as JsonArray ?? [];
        var props = (layout["dressing"] as JsonObject)?["props"] as JsonArray ?? [];
        var taken = stated.Concat(props).Concat(modifiers).Select(owner => Word(owner, "id"))
            .OfType<string>().ToHashSet(StringComparer.Ordinal);
        var named = dressed.Count == caves.Count ? ["carve"] : dressed.Select(cave => Name(cave, taken)).ToList();
        var rules = named.SelectMany(of => Rules(of, of == "carve" ? "cave" : of, taken)).ToList();

        foreach (var cave in caves) cave.Remove("dress");
        if (rules.Count > 0) layout["paint"] = new JsonArray([.. rules, .. stated.Select(rule => rule?.DeepClone())]);
        return Encoding.UTF8.GetBytes(layout.ToJsonString(Plain));
    }

    private static string Name(JsonObject cave, HashSet<string> taken)
    {
        if (Word(cave, "id") is { } id) return id;
        var written = Untaken("cave-1", taken);
        cave["id"] = written;
        return written;
    }

    private static IEnumerable<JsonObject> Rules(string of, string prefix, HashSet<string> taken)
    {
        var (ore, floor, mushrooms) = (Untaken($"{prefix}-ore", taken), Untaken($"{prefix}-floor", taken), Untaken($"{prefix}-mushrooms", taken));
        var (stones, tips, shortTips) = (Untaken($"{prefix}-stones", taken), Untaken($"{prefix}-tips", taken), Untaken($"{prefix}-short-tips", taken));

        yield return Rule(ore, Mixed(3, [(16, 0), (16, 0), (16, 0), (15, 0), (15, 0)]),
            Of(of, side: "around"), Blocks("stone"), Drawn(4, 0.02));
        yield return Rule(floor, Mixed(5, [(13, 0), (13, 0), (1, 5), (82, 0), (4, 0)]),
            Of(of, side: "above", blocks: "air"));
        yield return Rule(mushrooms, Mixed(6, [(39, 0), (39, 0), (39, 0), (40, 0), (40, 0)]),
            Air(), Of(of), Of("ground", side: "below"), Of("ground", side: "above", within: 16), Drawn(7, 0.015));
        yield return Rule(stones, Solid(1),
            Air(), Of(of), Of("ground", side: "above"), Of("ground", side: "below", within: 4, not: true), Drawn(8, 0.04));
        yield return Rule(tips, Solid(139), Air(), Of(of), Of(stones, side: "above"));
        yield return Rule(shortTips, Solid(139),
            Air(), Of(of), Of("ground", side: "above"), Of("ground", side: "below", within: 3, not: true), Drawn(9, 0.02));
    }

    private static JsonObject Rule(string id, JsonObject material, params JsonObject[] masks) =>
        new() { ["id"] = id, ["material"] = material, ["masks"] = new JsonArray([.. masks]) };

    private static JsonObject Solid(int id, int data = 0) => new() { ["kind"] = "solid", ["id"] = id, ["data"] = data };

    private static JsonObject Mixed(int seed, (int Id, int Data)[] blocks) => new()
    {
        ["kind"] = "cell", ["seed"] = seed, ["cellSize"] = 1, ["jitter"] = 0, ["warp"] = 0, ["rise"] = 1,
        ["palette"] = new JsonArray([.. blocks.Select(block => Solid(block.Id, block.Data))]),
    };

    private static JsonObject Drawn(int seed, double to) =>
        new() { ["kind"] = "cell", ["seed"] = seed, ["cellSize"] = 1, ["jitter"] = 0, ["rise"] = 1, ["to"] = to };

    private static JsonObject Air() => Blocks("air");

    private static JsonObject Blocks(string block) => new() { ["kind"] = "blocks", ["blocks"] = new JsonArray(block) };

    private static JsonObject Of(string of, string? side = null, int? within = null, bool not = false, string? blocks = null)
    {
        var mask = new JsonObject { ["kind"] = "blocks" };
        if (blocks is not null) mask["blocks"] = new JsonArray(blocks);
        mask["of"] = of;
        if (side is not null) mask["side"] = side;
        if (within is not null) mask["within"] = within;
        if (not) mask["not"] = true;
        return mask;
    }

    private static string Untaken(string stated, HashSet<string> taken)
    {
        var name = stated;
        for (var number = 2; !taken.Add(name); number++) name = $"{stated}-{number}";
        return name;
    }

    private static string? Word(JsonNode? holder, string name) =>
        holder is JsonObject held && held[name] is JsonValue value && value.TryGetValue<string>(out var text) && text.Length > 0 ? text : null;
}
