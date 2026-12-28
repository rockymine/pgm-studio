using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Tests;

/// <summary>What a sample theme lays on the top courses of the ground.</summary>
/// <param name="Material">What it lays.</param>
/// <param name="Depth">How many courses.</param>
public sealed record Cap(TerrainMaterial Material, int Depth = 1);

/// <summary>A theme of the four usual rules, <c>fill</c>, <c>wall</c>, <c>surface</c> and <c>rim</c>, for tests.</summary>
public sealed record SampleTheme
{
    private static readonly TerrainMaterial Bare = new SolidMaterial(Blocks.Stone);

    /// <summary>All four rules, each of stone.</summary>
    public static SampleTheme Stone { get; } = new();

    /// <summary>What lies wherever no other rule holds.</summary>
    public TerrainMaterial Fill { get; init; } = Bare;

    /// <summary>What faces the air beside, or null for no such rule.</summary>
    public TerrainMaterial? Wall { get; init; } = Bare;

    /// <summary>The top away from the edge, or null for no such rule.</summary>
    public Cap? Surface { get; init; } = new(Bare);

    /// <summary>The top along the edge, or null for no such rule.</summary>
    public Cap? Rim { get; init; } = new(Bare);

    /// <summary>Whether only the void makes an edge of the top.</summary>
    public bool RimAtVoid { get; init; }

    /// <summary>Whether only the void makes a wall.</summary>
    public bool WallAtVoid { get; init; }

    /// <summary>Rules laid over the four, as JSON.</summary>
    public string[] More { get; init; } = [];

    /// <summary>A rule that lays bedrock where a mask holds and no air is under the ground.</summary>
    /// <param name="where">The mask, as JSON.</param>
    public static string BedrockAt(string where) => $$"""
        {"id": "bedrock", "material": {"kind": "solid", "id": 7},
         "masks": [{{where}}, {"kind": "blocks", "blocks": ["air"], "side": "below", "within": 16, "not": true}]}
        """;

    /// <summary>The theme as a map states it.</summary>
    public TerrainTheme Stated => TerrainThemeJson.Deserialize(Json);

    /// <summary>What it lays over plain stone.</summary>
    public ThemePaint Paint => Painted.GetValue(this, theme => PaintRuleReader.PaintOf(theme.Stated, ThemePaint.Plain));

    private static readonly ConditionalWeakTable<SampleTheme, ThemePaint> Painted = [];

    /// <summary>The theme as an element of a layout.</summary>
    public JsonElement Element => JsonSerializer.Deserialize<JsonElement>(Json);

    /// <summary>The theme as JSON.</summary>
    public string Json
    {
        get
        {
            var rules = new JsonArray { Rule("fill", Fill) };
            if (Wall is not null) rules.Add(Rule("wall", Wall, Beside(WallAtVoid, 1)));
            if (Surface is not null)
                rules.Add(Rim is null ? Rule("surface", Surface.Material, Top(Surface.Depth)) : Rule("surface", Surface.Material, Top(Surface.Depth), Beside(RimAtVoid, 1.5, not: true)));
            if (Rim is not null) rules.Add(Rule("rim", Rim.Material, Top(Rim.Depth), Beside(RimAtVoid, 1.5)));
            foreach (var more in More) rules.Add(JsonNode.Parse(more));
            return new JsonObject { ["paint"] = rules }.ToJsonString();
        }
    }

    private static JsonObject Rule(string id, TerrainMaterial material, params JsonObject[] masks)
    {
        var rule = new JsonObject { ["id"] = id, ["material"] = JsonNode.Parse(TerrainThemeJson.Serialize(material)) };
        if (masks.Length > 0) rule["masks"] = new JsonArray([.. masks]);
        return rule;
    }

    private static JsonObject Top(int depth) => new() { ["kind"] = "depth", ["to"] = depth };

    private static JsonObject Beside(bool atVoid, double within, bool not = false)
    {
        var mask = new JsonObject { ["kind"] = "blocks", ["side"] = "beside", ["within"] = within, ["not"] = not };
        if (atVoid) mask["of"] = "void";
        else mask["blocks"] = new JsonArray("air");
        return mask;
    }
}
