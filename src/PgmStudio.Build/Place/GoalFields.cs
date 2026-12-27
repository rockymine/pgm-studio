using PgmStudio.Build.Recipes.Destroyables;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Place;

/// <summary>The checked material of the monuments that are built.</summary>
public static class GoalFields
{
    /// <summary>The material, and how much of it may be obsidian.</summary>
    public static IReadOnlyList<FieldRow<MapIntent>> Rows { get; } =
    [
        new FieldRow<MapIntent, string?>("intent", "destroyables[].materials", "material", ObjectiveRules.StyleMaterial, Severity.Complaint,
            new WordOf(DestroyableMaterials.All, DestroyableBlocks.IsBuildable), intent => Monuments<string?>(intent, goal => goal.Materials),
            Reason: $"{DestroyableMaterials.All[0]} is taken in its place"),
        new FieldRow<MapIntent, double?>("intent", "destroyables[].materials", "size in obsidian", ObjectiveRules.StyleMaterial, Severity.Complaint,
            new NumberIn("blocks", Most: DestroyableBlocks.ObsidianLimit), intent => Monuments<double?>(intent, InObsidian),
            Reason: $"it is built of {DestroyableBlocks.Bulk}"),
    ];

    private static double? InObsidian(DestroyableIntent goal)
    {
        DestroyableStyles.TryParse(goal.Style, out var style);
        return DestroyableBlocks.InObsidian(style, goal.Materials, goal.Size, goal.Core);
    }

    private static IEnumerable<FieldPlace<TValue>> Monuments<TValue>(MapIntent intent, Func<DestroyableIntent, TValue> read) =>
        (intent.Destroyables ?? []).Where(DestroyableBlocks.IsBuildable)
            .Select(goal => new FieldPlace<TValue>("destroyables[].materials", read(goal), $"monument '{goal.GoalName}'", [goal.Stamp.Unit]));
}
