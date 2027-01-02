using PgmStudio.Build.Masks;
using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>A material laid on the ground, or a biome given to it, wherever every condition holds.</summary>
public sealed class PaintRuleJson
{
    /// <summary>What the list names the rule by, unique in the document.</summary>
    [JsonPropertyName("id")] public string Id { get; set; } = "";

    /// <summary>What the author calls it, or absent.</summary>
    [JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }

    /// <summary>Whether it is switched off, so it lays nothing and keeps its conditions.</summary>
    [JsonPropertyName("off"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Off { get; set; }

    /// <summary>What it lays: a terrain material, in the form a shape's <c>material</c> takes.</summary>
    [JsonPropertyName("material")] public JsonElement? Material { get; set; }

    /// <summary>The biome its columns take, in the form of the biome of the map; absent, they keep the map's.</summary>
    [JsonPropertyName("biome"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Biome { get; set; }

    /// <summary>The ground it lays on; absent, all ground whose shape states no material.</summary>
    [JsonPropertyName("outline"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PaintOutlineJson? Outline { get; set; }

    /// <summary>Which blocks of that ground it lays; without a depth or a side, the top one.</summary>
    [JsonPropertyName("masks"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<MaskJson>? Masks { get; set; }

    /// <summary>What the painted ground is used as, a word of <see cref="PaintLabels"/>; absent, it is a finish nothing asks about.</summary>
    [WordSet(typeof(PaintLabels)), JsonPropertyName("label"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Label { get; set; }

    /// <summary>The fewest connected columns it lays on: a smaller patch of it stays unpainted; absent, it keeps every patch.</summary>
    [JsonPropertyName("patchFloor"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PatchFloor { get; set; }

    /// <summary>Where its patterns and rings count from, a word of <c>CountsFrom</c>; absent, the map.</summary>
    [WordSet(typeof(CountsFrom)), JsonPropertyName("countsFrom"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CountsFrom { get; set; }

    /// <summary>Blocks it lays into walls in place of a <c>material</c>, as a piece's recipe states them.</summary>
    [JsonPropertyName("recipe"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Recipe { get; set; }

    /// <summary>How far apart the places of its <c>recipe</c> start along a wall; absent, side by side.</summary>
    [JsonPropertyName("every"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Every { get; set; }

    /// <summary>Whether its <c>recipe</c> is cut where a wall ends; else each place is whole or empty.</summary>
    [JsonPropertyName("cut"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Cut { get; set; }
}

/// <summary>The ground a paint rule lays on, on every image.</summary>
public sealed class PaintOutlineJson : StatedOutline
{
    /// <summary>The id of the modifier or the place whose ground it takes, in place of a drawn outline.</summary>
    [JsonPropertyName("of"), JsonPropertyOrder(-2), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Of { get; set; }
}
