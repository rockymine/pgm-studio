using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored bank, shore and bed of water or lava becomes paint rules before the stated ones; there is no way back.</summary>
[Migration(137, "Banks, shores and beds become rules")]
public sealed class M0137_BanksBecomeRules : Migration
{
    private const double Shore = 2, Farthest = 8, Bridge = 16;
    private const uint ShoreSeed = 91;

    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) =>
    {
        var maps = StoredSymmetry.DrawnMaps(conn, tx);
        foreach (var word in new[] { "\"fluid\"", "\"bed_material\"" })
            StoredJson.RewriteMapsWhole(conn, tx, word, slug => document => Converted(document, maps.GetValueOrDefault(slug)));
    });

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>The document with its banks as rules, or null where no water states one.</summary>
    /// <param name="document">What the map or a change of it stores.</param>
    /// <param name="map">The stored map, for its layers.</param>
    internal static byte[]? Converted(byte[] document, JsonObject? map)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        if (root is not JsonObject layout) return null;
        var modifiers = (layout["modifiers"] as JsonArray ?? []).OfType<JsonObject>().Where(modifier => modifier.ContainsKey("bed_material")).ToList();
        var props = ((layout["dressing"] as JsonObject)?["props"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        var fluids = props.Where(prop => Word(prop, "kind") == "fluid" && (prop.ContainsKey("bank") || prop.ContainsKey("shore") || prop.ContainsKey("shoreWander"))).ToList();
        if (modifiers.Count + fluids.Count == 0) return null;

        var stated = layout["paint"] as JsonArray ?? [];
        var taken = stated.Concat(props).Concat(layout["modifiers"] as JsonArray ?? []).Select(held => Word(held, "id")).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var layers = ((layout["layers"] ?? map?["layers"]) as JsonArray ?? []).Where(layer => Word(layer, "thing") is null).Select(layer => Word(layer, "id")).ToList();
        var rules = new JsonArray();
        foreach (var modifier in modifiers)
            if (Word(modifier, "op") is "river" or "coast" && Word(modifier, "id") is { } water && modifier["bed_material"] is JsonObject bed)
                rules.Add(Rule(Untaken(taken, $"{water}-shore"), bed, "water", water, Shore, covered: false));
        foreach (var fluid in fluids)
        {
            if (fluid["bank"] is not JsonObject bank) continue;
            if (Word(fluid, "id") is not { } water) fluid["id"] = water = Untaken(taken, "water");
            var (block, shore) = (Word(fluid, "fluid")?.ToLowerInvariant() == "lava" ? "lava" : "water", Math.Clamp((double?)fluid["shore"] ?? Shore, 0, Farthest));
            var wanders = shore >= 1 && (bool?)fluid["shoreWander"] != false;
            var covered = Word(fluid, "layer") is { } layer && layers.IndexOf(layer) is >= 0 and var at && at < layers.Count - 1;
            var even = wanders ? Math.Floor(shore / 2) : shore;
            rules.Add(Rule(Untaken(taken, even < 1 ? $"{water}-bed" : $"{water}-shore"), bank, block, water, even, covered));
            if (!wanders) continue;
            var patches = Rule(Untaken(taken, $"{water}-shore-patches"), bank, block, water, shore, covered);
            patches["masks"]!.AsArray().Add(new JsonObject { ["kind"] = "noise", ["seed"] = unchecked((uint)((double?)fluid["seed"] ?? 0) + ShoreSeed), ["scale"] = 6, ["octaves"] = 1, ["from"] = 0.5 });
            rules.Add(patches);
        }

        foreach (var modifier in modifiers) modifier.Remove("bed_material");
        foreach (var fluid in fluids)
            foreach (var word in new[] { "bank", "shore", "shoreWander" }) fluid.Remove(word);
        if (rules.Count > 0) layout["paint"] = new JsonArray([.. rules.Concat(stated).Select(rule => rule?.DeepClone())]);
        return Encoding.UTF8.GetBytes(layout.ToJsonString(Plain));
    }

    private static JsonObject Rule(string id, JsonObject material, string block, string water, double within, bool covered)
    {
        var near = new JsonObject { ["kind"] = "blocks", ["blocks"] = new JsonArray(block), ["of"] = water, ["side"] = within < 1 ? "above" : "around" };
        if (within > 1) near["within"] = within;
        var masks = new JsonArray(new JsonObject { ["kind"] = "depth", ["to"] = 1 }, near);
        if (covered) masks.Add(new JsonObject { ["kind"] = "blocks", ["blocks"] = new JsonArray(block), ["of"] = water, ["side"] = "below", ["within"] = Bridge, ["not"] = true });
        return new JsonObject { ["id"] = id, ["material"] = material.DeepClone(), ["masks"] = masks };
    }

    private static string? Word(JsonNode? holder, string name) =>
        holder is JsonObject held && held[name] is JsonValue value && value.TryGetValue<string>(out var text) && text.Length > 0 ? text : null;

    private static string Untaken(HashSet<string> taken, string stated)
    {
        var name = stated;
        for (var number = 2; !taken.Add(name); number++) name = $"{stated}-{number}";
        return name;
    }
}
