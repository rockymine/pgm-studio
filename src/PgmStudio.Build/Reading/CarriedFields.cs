using PgmStudio.Intent;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>How a raw field holds what it holds: the whole field is one, it maps keys to them, or it lists them.</summary>
public enum CarriedForm { Whole, Values, Items }

/// <summary>Whether a field is any one of its types, or all of them at once.</summary>
public enum CarriedJoin { AnyOf, AllOf }

/// <summary>A field declared as raw JSON, and what it holds.</summary>
/// <param name="Declaring">The record the field is declared on.</param>
/// <param name="Property">The field, by its C# name.</param>
/// <param name="Form">Whether it is one of them, a map or a list.</param>
/// <param name="Shapes">The types its JSON is read as, wherever the studio reads it.</param>
/// <param name="Join">How the types combine.</param>
/// <param name="Null">Whether a stated <c>null</c> is a value of its own.</param>
public sealed record Carried(
    Type Declaring, string Property, CarriedForm Form, Type[] Shapes,
    CarriedJoin Join = CarriedJoin.AnyOf, bool Null = false);

/// <summary>The fields of a layout declared as raw JSON, and what each holds.</summary>
public static class CarriedFields
{
    /// <summary>One row for each such field of a layout and its parts.</summary>
    public static readonly IReadOnlyList<Carried> OfLayout =
    [
        new(typeof(SketchLayout), nameof(SketchLayout.Dressing), CarriedForm.Whole, [typeof(DressingDoc)]),
        new(typeof(SketchLayout), nameof(SketchLayout.Biome), CarriedForm.Whole, [typeof(BiomeField)]),
        new(typeof(SketchLayout), nameof(SketchLayout.Loadouts), CarriedForm.Values, [typeof(List<ChestItem>)]),
        new(typeof(SketchLayout), nameof(SketchLayout.Themes), CarriedForm.Values, [typeof(TerrainTheme)]),
        new(typeof(SketchRoomStyles), nameof(SketchRoomStyles.Wool), CarriedForm.Whole, [typeof(RoomShell)], Null: true),
        new(typeof(SketchRoomStyles), nameof(SketchRoomStyles.Spawn), CarriedForm.Whole, [typeof(RoomShell)], Null: true),
        new(typeof(SketchShape), nameof(SketchShape.Material), CarriedForm.Whole, [typeof(TerrainMaterial)]),
        new(typeof(RoomGround), nameof(RoomGround.Material), CarriedForm.Whole, [typeof(TerrainMaterial)]),
        new(typeof(PaintRuleJson), nameof(PaintRuleJson.Material), CarriedForm.Whole, [typeof(TerrainMaterial)]),
        new(typeof(PaintRuleJson), nameof(PaintRuleJson.Biome), CarriedForm.Whole, [typeof(BiomeField)]),
        new(typeof(PaintRuleJson), nameof(PaintRuleJson.Recipe), CarriedForm.Whole, [typeof(BlocksRecipe)]),
    ];
}
