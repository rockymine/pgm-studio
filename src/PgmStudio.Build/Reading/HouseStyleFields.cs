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
