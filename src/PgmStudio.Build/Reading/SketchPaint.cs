using System.Text.Json;
using System.Text.Json.Serialization;

namespace PgmStudio.Build.Reading;

/// <summary>A material laid over the top courses of the ground wherever every condition holds, except on a shape stating its own.</summary>
public sealed class SketchPaintRuleJson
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

    /// <summary>How many top courses it lays; absent, one.</summary>
    [JsonPropertyName("depth"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Depth { get; set; }

    /// <summary>The fewest connected columns it lays on: a smaller patch of it stays unpainted; absent, it keeps every patch.</summary>
    [JsonPropertyName("patchFloor"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PatchFloor { get; set; }

    /// <summary>The ground's steepness, as <c>[above, upTo]</c> degrees: steeper than the first and at most the
    /// second. Either may be null.</summary>
    [JsonPropertyName("slope"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int?[]? Slope { get; set; }

    /// <summary>The top course's y, as <c>[from, to]</c>, both included. Either may be null.</summary>
    [JsonPropertyName("y"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int?[]? Y { get; set; }

    /// <summary>Patches by noise: it lays only where the noise reads above a share.</summary>
    [JsonPropertyName("noise"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PaintNoiseJson? Noise { get; set; }

    /// <summary>Only near one modifier or one place: the ground within a width of its shape.</summary>
    [JsonPropertyName("near"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PaintNearJson? Near { get; set; }
}

/// <summary>Where a paint rule lays by noise.</summary>
public sealed class PaintNoiseJson
{
    /// <summary>The width of a patch, in blocks.</summary>
    [JsonPropertyName("cell")] public double Cell { get; set; } = 8;

    /// <summary>The share the noise must read above, 0 to 1: 0.5 lays about half the ground.</summary>
    [JsonPropertyName("above")] public double Above { get; set; } = 0.5;

    /// <summary>The noise row it reads.</summary>
    [JsonPropertyName("seed")] public int Seed { get; set; } = 1;
}

/// <summary>The ground near one modifier, place or fluid prop, on every image.</summary>
public sealed class PaintNearJson
{
    /// <summary>The id of the modifier the rule lays beside: within the width of its mask, a line's band or an
    /// outline's rim.</summary>
    [JsonPropertyName("modifier"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Modifier { get; set; }

    /// <summary>The id of the place the rule lays beside: inside a ring or a box and within the width past its
    /// edge, or within the width of a line or a point.</summary>
    [JsonPropertyName("place"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Place { get; set; }

    /// <summary>The id of a fluid prop: its wet columns are near.</summary>
    [JsonPropertyName("fluid"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Fluid { get; set; }

    /// <summary>How far past the holder's edge the rule reaches, in blocks; the inside is near too.</summary>
    [JsonPropertyName("width")] public double Width { get; set; } = 3;
}
