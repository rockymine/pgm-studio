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
    public List<PaintMaskJson>? Masks { get; set; }

    /// <summary>What the painted ground is used as, a word of <see cref="PaintLabels"/>; absent, it is a finish nothing asks about.</summary>
    [WordSet(typeof(PaintLabels)), JsonPropertyName("label"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Label { get; set; }

    /// <summary>Whether no prop is placed on the ground the outline covers.</summary>
    [JsonPropertyName("keepClear"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool KeepClear { get; set; }

    /// <summary>The fewest connected columns it lays on: a smaller patch of it stays unpainted; absent, it keeps every patch.</summary>
    [JsonPropertyName("patchFloor"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PatchFloor { get; set; }
}

/// <summary>The ground a paint rule lays on, on every image.</summary>
public sealed class PaintOutlineJson : StatedOutline
{
    /// <summary>The id of the modifier or the place whose ground it takes, in place of a drawn outline.</summary>
    [JsonPropertyName("of"), JsonPropertyOrder(-2), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Of { get; set; }
}

/// <summary>One thing a paint rule asks of a block before it lays there.</summary>
public sealed class PaintMaskJson
{
    /// <summary>What it asks, a word of <see cref="MaskKinds"/>.</summary>
    [WordSet(typeof(MaskKinds)), JsonPropertyName("kind")] public string Kind { get; set; } = "";

    /// <summary>The lowest number that passes, itself included; absent, any.</summary>
    [JsonPropertyName("from"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? From { get; set; }

    /// <summary>The highest number that passes, itself included; absent, any.</summary>
    [JsonPropertyName("to"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? To { get; set; }

    /// <summary>The names of the blocks that are looked for; <c>water</c> and <c>lava</c> stand for still and flowing.</summary>
    [JsonPropertyName("blocks"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Blocks { get; set; }

    /// <summary>The block groups that are looked for.</summary>
    [JsonPropertyName("groups"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Groups { get; set; }

    /// <summary>The id of a shape, modifier or fluid: its blocks alone count, those it dug included.</summary>
    [JsonPropertyName("of"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Of { get; set; }

    /// <summary>Parts of the house or hall in <c>of</c>, words of <see cref="StampParts"/>; a modifier reads <c>floor</c> alone.</summary>
    [WordSet(typeof(StampParts), nameof(StampParts.OfHouse)), JsonPropertyName("parts"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Parts { get; set; }

    /// <summary>Where the block stands, a word of <see cref="MaskSides"/>; absent, at the place itself.</summary>
    [WordSet(typeof(MaskSides)), JsonPropertyName("side"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Side { get; set; }

    /// <summary>How many blocks away it may stand, middle to middle; absent, 1.</summary>
    [JsonPropertyName("within"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Within { get; set; }

    /// <summary>Whether the places without such a block pass instead.</summary>
    [JsonPropertyName("not"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Not { get; set; }

    /// <summary>What a field is drawn from; absent, 1.</summary>
    [JsonPropertyName("seed"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public uint? Seed { get; set; }

    /// <summary>The width of a cell in blocks.</summary>
    [JsonPropertyName("cellSize"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? CellSize { get; set; }

    /// <summary>How far a <c>cell</c> leaves its square, 0 to 100; absent, 100.</summary>
    [JsonPropertyName("jitter"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Jitter { get; set; }

    /// <summary>How many blocks the edge of a <c>cell</c> wanders; absent, 0.</summary>
    [JsonPropertyName("warp"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Warp { get; set; }

    /// <summary>How far the stripes of a <c>stripes</c> mask are turned in degrees; absent, 0.</summary>
    [JsonPropertyName("angle"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Angle { get; set; }

    /// <summary>The width of a noise in blocks.</summary>
    [JsonPropertyName("scale"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Scale { get; set; }

    /// <summary>How many layers of finer detail a noise has; absent, 2.</summary>
    [JsonPropertyName("octaves"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Octaves { get; set; }

    /// <summary>The height of a cell or a noise in blocks; absent, it is the same at every height.</summary>
    [JsonPropertyName("rise"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Rise { get; set; }
}
