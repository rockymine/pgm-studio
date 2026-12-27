using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Masks;

/// <summary>One thing a paint rule asks of a block before it lays there.</summary>
public sealed class MaskJson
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

    /// <summary>An id whose blocks alone count, dug ones included: a shape, modifier, fluid or placed piece.</summary>
    [JsonPropertyName("of"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Of { get; set; }

    /// <summary>Parts of what <c>of</c> names, a placed piece, a hall or the <c>ground</c>; a modifier reads <c>floor</c>.</summary>
    [JsonPropertyName("parts"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Parts { get; set; }

    /// <summary>Where the block stands, a word of <see cref="MaskSides"/>; absent, at the place itself.</summary>
    [WordSet(typeof(MaskSides)), JsonPropertyName("side"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Side { get; set; }

    /// <summary>How many blocks away it may stand, middle to middle; absent, 1.</summary>
    [JsonPropertyName("within"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Within { get; set; }

    /// <summary>Whether the places without such a block pass instead.</summary>
    [JsonPropertyName("not"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Not { get; set; }

    /// <summary>What a field is drawn from; absent, a number made of the rule's id and the mask's place.</summary>
    [JsonPropertyName("seed"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public uint? Seed { get; set; }

    /// <summary>The width of a cell in blocks; absent, a <c>cell</c> is one block.</summary>
    [JsonPropertyName("cellSize"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? CellSize { get; set; }

    /// <summary>How far a <c>cell</c> leaves its square, 0 to 100; absent, 100, and 0 without a <c>cellSize</c>.</summary>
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
