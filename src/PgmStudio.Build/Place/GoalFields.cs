using PgmStudio.Build.Stamping;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build;

/// <summary>A monument being laid.</summary>
/// <param name="Goal">The monument as the intent states it.</param>
/// <param name="Unit">The id its copies share.</param>
public sealed record LaidMonument(DestroyableIntent Goal, string Unit);

/// <summary>The checked material of a monument.</summary>
public static class GoalFields
{
    /// <summary>The material, and how much of it may be obsidian.</summary>
    public static IReadOnlyList<FieldRow<LaidMonument>> Rows { get; } =
    [
        new FieldRow<LaidMonument, string?>("intent", "destroyables[].materials", "material", ObjectiveRules.StyleMaterial, Severity.Complaint,
            new WordOf(DestroyableMaterials.All, DestroyableBlocks.IsBuildable),
            laid => [At<string?>(laid, laid.Goal.Materials)],
            Reason: $"{DestroyableMaterials.All[0]} is taken in its place"),
        new FieldRow<LaidMonument, double?>("intent", "destroyables[].materials", "size in obsidian", ObjectiveRules.StyleMaterial, Severity.Complaint,
            new NumberIn("blocks", Most: DestroyableBlocks.ObsidianLimit), laid => [At<double?>(laid, InObsidian(laid.Goal))],
            Reason: $"it is built of {DestroyableBlocks.Bulk}"),
    ];

    private static int InObsidian(DestroyableIntent goal)
    {
        DestroyableStyles.TryParse(goal.Style, out var style);
        return DestroyableBlocks.InObsidian(style, goal.Materials, goal.Size, goal.Core);
    }

    private static FieldPlace<TValue> At<TValue>(LaidMonument laid, TValue value) =>
        new("destroyables[].materials", value, $"monument '{laid.Goal.GoalName}'", [laid.Unit]);
}
