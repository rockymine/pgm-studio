using PgmStudio.Build.Masks;
using PgmStudio.Build.Paint;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The checked fields of a theme.</summary>
public static class ThemeFields
{
    private const string Document = "theme";

    private static readonly IReadOnlyList<FieldRow<IReadOnlyList<PaintRuleJson>>> Left =
    [
        PaintListFields.Refused(Document, "paint[].masks[].of", "id", $"`{PieceKinds.Void}` or left out: a theme is laid before the pieces of a map", mask => mask.Of == PieceKinds.Void ? null : mask.Of),
        PaintListFields.Refused(Document, "paint[].masks[].parts", "part", "left out: a theme paints ground without parts", mask => mask.Parts is null ? null : "parts"),
        PaintListFields.RefusedRule(Document, "paint[].masks", "masks", "masks that take ground: a theme lays nothing into the air", rule => PaintRuleFields.TakesAir(rule) ? "air" : null),
        PaintListFields.RefusedRule(Document, "paint[].outline", "outline", "left out: a theme paints the ground of its shape or map", rule => rule.Outline is null ? null : "outline"),
        PaintListFields.RefusedRule(Document, "paint[].recipe", "field", "left out: a block list is laid by a rule of the map", rule => rule.Recipe is null ? null : "recipe"),
        PaintListFields.RefusedRule(Document, "paint[].label", "label", "left out: a theme is no path", rule => rule.Label),
        PaintListFields.RefusedRule(Document, "paint[].biome", "field", "left out: a theme paints blocks, not a biome", rule => rule.Biome is null ? null : "biome"),
        PaintListFields.RefusedRule(Document, "paint[].patchFloor", "number", "left out: a theme has one smallest patch for every rule", rule => rule.PatchFloor?.ToString()),
        .. PaintListFields.Rows(Document),
    ];

    /// <summary>Every fault in the rules of a theme, by their paths.</summary>
    public static Findings Check(IReadOnlyList<PaintRuleJson> paint)
    {
        var stated = PaintListFields.Check(paint, Left, rules => new SketchLayout { Paint = [.. rules] });
        return stated.Refuses ? stated : new Findings(stated.Concat(PaintRuleReader.OfTheme(new TerrainTheme { Paint = paint }).Zip(paint.Index().Where(rule => !rule.Item.Off))
            .SelectMany(rule => TerrainThemeValidation.Check(rule.First.Material!, $"paint[{rule.Second.Index}].material", onAFace: !rule.First.Masks.Any(mask => mask is DepthMask)))));
    }
}
