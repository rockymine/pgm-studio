using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Paint;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>A part of a style and the path to it.</summary>
/// <param name="Field">The path of the part.</param>
/// <param name="Part">What the style states there.</param>
public sealed record PartAt<TPart>(string Field, TPart Part);

/// <summary>The checked fields of a house style and of the parts a library keeps by themselves.</summary>
public static class HouseStyleFields
{
    private const string Document = "house style";

    /// <summary>What no paint lays on a house.</summary>
    internal static readonly BlockOf NoOre = BlockOf.Tagged("an ore", BlockTag.Ore, outside: true);

    /// <summary>What no wall of a house takes.</summary>
    internal static readonly BlockOf NoSurfacing = new("a surfacing block", block => Blocks.Is(block.Id, block.Data, BlockTag.Surfacing), Outside: true);

    /// <summary>What no wall or roof of a house takes.</summary>
    internal static readonly BlockOf NoFrozen = BlockOf.Tagged("a block of snow or ice", BlockTag.Frozen, outside: true);

    /// <summary>What no part of a house takes.</summary>
    internal static readonly BlockOf NoBareLight = new("a bare light", block => block.Id == Blocks.Glowstone, Outside: true);

    /// <summary>What no paint lays on a roof.</summary>
    internal static readonly BlockOf NoRoofing = new("a ground material, a slab or a log that is not laid",
        block => Blocks.Is(block.Id, block.Data, BlockTag.Soil | BlockTag.Slab | BlockTag.Log), Outside: true);

    /// <summary>The form of a roof, a porch or a wing.</summary>
    public static IReadOnlyList<FieldRow<PartAt<RoofForm>>> Form { get; } =
    [
        new FieldRow<PartAt<RoofForm>, string?>(Document, "roof.form, porch.roof, wings[].spec.form", "roof form", HouseStyleRules.ShedRoof, Severity.Complaint,
            new WordOf(RoofForms.Offered), form => [new(form.Field, form.Part.ToString().ToLowerInvariant(), $"`{form.Field}`")]),
    ];

    /// <summary>The numbers of a form.</summary>
    public static IReadOnlyList<FieldRow<HouseStyle>> Sizes { get; } =
    [
        Size("storeys", "storeys", "storeys", 1, 8, style => [("storeys", style.Storeys.Count)]),
        Size("storeys[].clear", "clear height", "blocks", Storey.LeastHeadroom, 16, OnEach(storey => storey.Clear, "clear")),
        Size("storeys[].bays", "distance between bays", "blocks", 0, 16, OnEach(storey => storey.Bays, "bays")),
        Size("storeys[].border", "border", "blocks", 0, 4, OnEach(storey => storey.Border, "border")),
        Size("storeys[].inlay", "inlay", "blocks", 0, 8, OnEach(storey => storey.Inlay, "inlay")),
        Size("windows.sill", "window sill", "courses", 1, 16, OnWindows(windows => windows.Sill, "sill")),
        Size("windows.width", "window width", "blocks", 1, 8, OnWindows(windows => windows.Width, "width")),
        Size("windows.height", "window height", "blocks", 1, 8, OnWindows(windows => windows.Height, "height")),
        Size("windows.spacing", "distance between windows", "blocks", 0, 16, OnWindows(windows => windows.Spacing, "spacing")),
        Size("roof.pitch", "pitch", "courses", 0, 4, style => [("roof.pitch", style.Roof.Pitch)]),
        Size("roof.overhang", "overhang", "blocks", 0, 4, style => [("roof.overhang", style.Roof.Overhang)]),
        Size("foundation.depth", "depth", "courses", 0, 16, style => [("foundation.depth", style.Foundation.Depth)]),
        Size("porch.depth", "porch depth", "blocks", 0, 8, style => style.Porch is { } porch ? [("porch.depth", porch.Depth)] : []),
        Size("porch.inset", "porch inset", "blocks", 0, 8, style => style.Porch is { } porch ? [("porch.inset", porch.Inset)] : []),
        Size("beams", "beam length", "blocks", 0, 4, style => [("beams", style.Beams)]),
        Size("doorway.width", "door width", "blocks", 1, 16, style => [("doorway.width", style.Doorway.Width)]),
        Size("doorway.height", "door height", "blocks", 1, 16, style => [("doorway.height", style.Doorway.Height)]),
    ];

    private static FieldRow<HouseStyle> Size(string field, string noun, string unit, int least, int most, Func<HouseStyle, IEnumerable<(string Field, int? Number)>> places) =>
        new FieldRow<HouseStyle, double?>(Document, field, noun, RequestRules.Unreadable, Severity.Refusal, new NumberIn(unit, least, most),
            style => places(style).Select(place => new FieldPlace<double?>(place.Field, place.Number, "the house")));

    private static Func<HouseStyle, IEnumerable<(string, int?)>> OnEach(Func<Storey, int> read, string field) =>
        style => style.Storeys.Select((storey, level) => ($"storeys[{level}].{field}", (int?)read(storey)));

    private static Func<HouseStyle, IEnumerable<(string, int?)>> OnWindows(Func<WindowStyle, int> read, string field) =>
        style => [.. OnEach(storey => read(storey.Windows), $"windows.{field}")(style), ($"roof.gableWindows.{field}", read(style.Roof.GableWindows))];

    /// <summary>The name a library keeps a style under.</summary>
    public static IReadOnlyList<FieldRow<string>> Name { get; } =
    [
        new FieldRow<string, string?>(Document, "name", "name", HouseStyleRules.LibraryName, Severity.Complaint,
            new TextThat("at least two lowercase words joined by hyphens", HouseNames.IsJoined), name => [new("name", name, "the house")], MustState: true),
        new FieldRow<string, string?>(Document, "name", "word", HouseStyleRules.LibraryName, Severity.Complaint,
            new WordOf(HouseNames.Describing), name => HouseNames.IsJoined(name)
                ? name.Split('-')[..^1].Distinct().Select(word => new FieldPlace<string?>("name", word, $"the name '{name}'")) : []),
        new FieldRow<string, string?>(Document, "name", "last word", HouseStyleRules.LibraryName, Severity.Complaint,
            new WordOf(HouseNames.Buildings), name => HouseNames.IsJoined(name)
                ? [new("name", name.Split('-')[^1], $"the name '{name}'")] : []),
    ];
}
