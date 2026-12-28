using System.Text.Json.Nodes;

namespace PgmStudio.Migrations;

/// <summary>Reads a theme of four parts as the paint rules it stands for.</summary>
internal static class ThemeRules
{
    private const double WithCorners = 1.5;
    private const int FarthestDown = 16;

    /// <summary>The theme as a list of paint rules.</summary>
    /// <param name="theme">A theme of four parts.</param>
    /// <param name="ground">The map's theme when it keeps the edges, else null.</param>
    internal static JsonObject Of(JsonObject theme, JsonObject? ground = null)
    {
        var edged = ground ?? theme;
        var rim = On(edged["rim"]) ? edged["rim"] as JsonObject ?? [] : null;
        var edge = Beside(EdgesOf(edged) == "void" ? "void" : null, WithCorners);
        var rules = new JsonArray { Rule("fill", theme["fill"], []) };
        if (Flag(edged["wallEnabled"], true)) rules.Add(Rule("wall", edged["wall"], [Beside(Flag(edged["wallOnTerrainFaces"], true) ? null : "void", 1)]));
        if (On(theme["surface"])) Surface(rules, theme["surface"] as JsonObject ?? [], rim is null ? null : Not(edge));
        if (rim is not null) rules.Add(Rule("rim", rim["material"], [Span("depth", null, Depth(rim)), edge]));
        if (Bedrock(edged["bedrock"] as JsonObject) is { } bedrock) rules.Add(bedrock);
        return new JsonObject { ["paint"] = rules };
    }

    private static void Surface(JsonArray rules, JsonObject surface, JsonObject? inside)
    {
        List<JsonObject> Masks(params JsonObject[] masks) => inside is null ? [.. masks] : [.. masks, (JsonObject)inside.DeepClone()];
        if (surface["soil"] is not JsonArray { Count: > 0 } soil)
        {
            rules.Add(Rule("surface", surface["material"], Masks(Span("depth", null, Depth(surface)))));
            return;
        }
        int? from = null;
        var laid = 0;
        foreach (var step in soil.OfType<JsonObject>())
        {
            var below = Whole(step["below"], 0);
            if (Whole(step["depth"], 0) is > 0 and var depth)
                rules.Add(Rule(++laid == 1 ? "surface" : $"surface-{laid}", surface["material"], Masks(Span("depth", null, depth), Span("slope", from, below - 1))));
            from = below;
        }
    }

    private static JsonObject? Bedrock(JsonObject? stated)
    {
        var (relative, value) = (Flag(stated?["relative"], false), Whole(stated?["value"], stated is null ? 1 : 0));
        if (!relative && value <= 1) return null;
        return Rule("bedrock", new JsonObject { ["kind"] = "solid", ["id"] = 7, ["data"] = 0 }, [relative ? Span("depth", value + 1, null) : Span("height", null, value - 1), NoAirBelow()]);
    }

    private static JsonObject Rule(string id, JsonNode? material, IReadOnlyList<JsonObject> masks)
    {
        var rule = new JsonObject { ["id"] = id, ["material"] = material?.DeepClone() ?? new JsonObject { ["kind"] = "solid", ["id"] = 1, ["data"] = 0 } };
        if (masks.Count > 0) rule["masks"] = new JsonArray([.. masks]);
        return rule;
    }

    private static JsonObject Beside(string? of, double within)
    {
        var mask = new JsonObject { ["kind"] = "blocks" };
        if (of is null) mask["blocks"] = new JsonArray("air");
        else mask["of"] = of;
        mask["side"] = "beside";
        if (within > 1) mask["within"] = within;
        return mask;
    }

    private static JsonObject NoAirBelow() =>
        new() { ["kind"] = "blocks", ["blocks"] = new JsonArray("air"), ["side"] = "below", ["within"] = FarthestDown, ["not"] = true };

    private static JsonObject Not(JsonObject mask)
    {
        var left = (JsonObject)mask.DeepClone();
        left["not"] = true;
        return left;
    }

    private static JsonObject Span(string kind, int? from, int? to)
    {
        var mask = new JsonObject { ["kind"] = kind };
        if (from is not null) mask["from"] = from;
        if (to is not null) mask["to"] = to;
        return mask;
    }

    private static string EdgesOf(JsonObject theme) =>
        theme["rimEdges"] is JsonValue stated && stated.TryGetValue<string>(out var word) ? word.ToLowerInvariant() : "drop";

    private static int Depth(JsonObject part) => Math.Max(1, Whole(part["depth"], 1));

    private static bool On(JsonNode? part) => part is not JsonObject stated || Flag(stated["enabled"], true);

    private static bool Flag(JsonNode? node, bool absent) => node is JsonValue value && value.TryGetValue<bool>(out var flag) ? flag : absent;

    private static int Whole(JsonNode? node, int absent) => node is JsonValue value && value.TryGetValue<int>(out var number) ? number : absent;
}
