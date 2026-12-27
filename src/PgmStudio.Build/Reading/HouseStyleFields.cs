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
    private const string Windowed = "windows, roof.gableWindows, storeys[].windows";
    private const string Planes = "roof.body, roof.verge, porch.canopy";
    private const string Walls = "wall, head, storeys[], roof.gable";

    /// <summary>What no house takes, as a material of its style or of a paint rule on it.</summary>
    internal static readonly BlockOf NoOre = BlockOf.Tagged("an ore", BlockTag.Ore, outside: true);

    /// <summary>What no wall of a house takes.</summary>
    internal static readonly BlockOf NoSurfacing = new("a surfacing block", block => Blocks.Is(block.Id, block.Data, BlockTag.Surfacing), Outside: true);

    /// <summary>What no wall or roof of a house takes.</summary>
    internal static readonly BlockOf NoFrozen = BlockOf.Tagged("a block of snow or ice", BlockTag.Frozen, outside: true);

    /// <summary>What no part of a house takes.</summary>
    internal static readonly BlockOf NoBareLight = new("a bare light", block => block.Id == Blocks.Glowstone, Outside: true);

    /// <summary>The fields of the shell.</summary>
    public static IReadOnlyList<FieldRow<HouseStyle>> Shell { get; } =
    [
        Block<HouseStyle>(HouseBlockKinds.DoorHeadBlock, style =>
            style.Doorway.Head is { Form: not DoorHeadForm.None } head ? head.Block : null),
        Block<HouseStyle>(HouseBlockKinds.DoorHeadFill, style =>
            style.Doorway.Head is { Form: not DoorHeadForm.None, Fill: DoorHeadFill.UpperSlab } head ? head.FillBlock : null),
        Block<HouseStyle>(HouseBlockKinds.Beams, style => style.Beams.Block >= 0 ? style.Beams.Block : null),
        Laid("every part", HouseStyleRules.OreMaterial, NoOre, HouseStyleValidation.NamedMaterials),
        Laid(Walls, HouseStyleRules.SurfacingWall, NoSurfacing,
            style => HouseStyleValidation.Faces(style).Where(face => face.Field is not ("roof.body" or "roof.verge" or "porch.canopy"))),
        Laid($"{Walls}, {Planes}", HouseStyleRules.SnowAndIce, NoFrozen,
            HouseStyleValidation.Faces),
        Laid("every part and floor", HouseStyleRules.GlowstoneLight, NoBareLight,
            style => HouseStyleValidation.NamedMaterials(style).Concat(HouseStyleValidation.FloorMaterials(style))),
        new FieldRow<HouseStyle, object?>(Document, "storeys[].deck", "deck or field over it", HouseStyleRules.FloorlessStorey, Severity.Complaint,
            new AnyValue(), style => style.ResolvedStoreys.Select((storey, at) => (storey, at)).Skip(1).Select(entry =>
                new FieldPlace<object?>($"storeys[{entry.at}].deck",
                    !entry.storey.Deck.IsAir() ? entry.storey.Deck : (entry.storey.Surface?.Field).IsAir() ? null : entry.storey.Surface,
                    $"storey {entry.at} of the house")), MustState: true),
    ];

    /// <summary>The fields of a roof.</summary>
    public static IReadOnlyList<FieldRow<RoofStyle>> Roof { get; } =
    [
        Block<RoofStyle>(HouseBlockKinds.RoofSlab, roof => roof.Slab >= 0 ? roof.Slab : null),
        Block<RoofStyle>(HouseBlockKinds.RoofStair, roof => roof.Stair >= 0 ? roof.Stair : null),
        new FieldRow<RoofStyle, object?>(Document, "roof.slab", "`roof.slab`", HouseStyleRules.RoofOfSlabs, Severity.Refusal, new AnyValue(),
            roof => roof.Body is SolidMaterial body && Blocks.Is(body.Id, BlockTag.Slab)
                ? [new("roof.slab", roof.Slab >= 0 ? roof.Slab : null, "the roof with a `roof.body` of slabs")] : [], MustState: true),
    ];

    /// <summary>The form of a roof, a porch or a wing.</summary>
    public static IReadOnlyList<FieldRow<PartAt<RoofForm>>> Form { get; } =
    [
        new FieldRow<PartAt<RoofForm>, string?>(Document, "roof.form, porch.roof, wings[].spec.form", "roof form", HouseStyleRules.ShedRoof, Severity.Complaint,
            new WordOf(RoofForms.Offered), form => [new(form.Field, form.Part.ToString().ToLowerInvariant(), $"`{form.Field}`")]),
    ];

    /// <summary>The material of one plane of a roof.</summary>
    public static IReadOnlyList<FieldRow<PartAt<TerrainMaterial>>> Plane { get; } =
    [
        new FieldRow<PartAt<TerrainMaterial>, string?>(Document, Planes, "material kind", HouseStyleRules.RoofMaterial, Severity.Complaint,
            new WordOf([MaterialKind.Solid, MaterialKind.LaidLog]),
            plane => [new(plane.Field, TerrainThemeParts.KindOf(plane.Part), $"`{plane.Field}`")]),
        Plank(BlockOf.Tagged("a log", BlockTag.Log), material => material is LaidLogMaterial laid ? (laid.Id, laid.Data) : null),
        Plank(BlockOf.Tagged("a log that is not laid", BlockTag.Log, outside: true), Solid),
        Plank(BlockOf.Tagged("a ground material", BlockTag.Soil, outside: true), Solid),
    ];

    /// <summary>The block of a window.</summary>
    public static IReadOnlyList<FieldRow<PartAt<WindowStyle>>> Window { get; } =
    [
        Pane(HouseBlockKinds.WindowStair, WindowForm.StairLattice, WindowForm.Arched),
        Pane(HouseBlockKinds.WindowSlab, WindowForm.SlabBanded),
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

    private static (int Id, int Data)? Solid(TerrainMaterial material) => material is SolidMaterial solid ? (solid.Id, solid.Data) : null;

    private static FieldRow<TPart> Block<TPart>(HouseBlockField field, Func<TPart, int?> read) =>
        new FieldRow<TPart, IReadOnlyList<(int Id, int Data)>?>(Document, field.Field, "block", HouseStyleRules.BlockKind, Severity.Refusal, Kind(field),
            part => [new(field.Field, read(part) is { } id ? [(id, 0)] : null, $"`{field.Field}`")]);

    private static FieldRow<PartAt<WindowStyle>> Pane(HouseBlockField field, params WindowForm[] forms) =>
        new FieldRow<PartAt<WindowStyle>, IReadOnlyList<(int Id, int Data)>?>(Document, $"{Windowed} .block", "block", HouseStyleRules.BlockKind,
            Severity.Refusal, Kind(field), window => forms.Contains(window.Part.Form)
                ? [new($"{window.Field}.block", [(window.Part.Block, 0)], $"`{window.Field}.block`")] : []);

    private static BlockOf Kind(HouseBlockField field) =>
        new(HouseBlockKinds.Spoken(field.Kind), block => HouseBlockKinds.Accepts(field.Kind, block.Id));

    private static FieldRow<PartAt<TerrainMaterial>> Plank(BlockOf takes, Func<TerrainMaterial, (int Id, int Data)?> read) =>
        new FieldRow<PartAt<TerrainMaterial>, IReadOnlyList<(int Id, int Data)>?>(Document, Planes, "block", HouseStyleRules.RoofMaterial,
            Severity.Complaint, takes, plane => [new(plane.Field, read(plane.Part) is { } block ? [block] : null, $"`{plane.Field}`")]);

    private static FieldRow<HouseStyle> Laid(string field, string rule, BlockOf takes,
        Func<HouseStyle, IEnumerable<PartAt<TerrainMaterial>>> read) =>
        new FieldRow<HouseStyle, IReadOnlyList<(int Id, int Data)>?>(Document, field, "block", rule, Severity.Complaint, takes,
            style => read(style).GroupBy(entry => entry.Field).Select(part => new FieldPlace<IReadOnlyList<(int Id, int Data)>?>(
                part.Key, [.. part.SelectMany(entry => Materials.Laid(entry.Part))], $"the `{part.Key}` of the house")));
}
