using PgmStudio.Build.Recipes.Destroyables;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Place;

/// <summary>The checked material of the monuments that are built.</summary>
public static class GoalFields
{
    /// <summary>The recipe, the material, and how much of it may be obsidian.</summary>
    public static IReadOnlyList<FieldRow<MapIntent>> Rows { get; } =
    [
        new FieldRow<MapIntent, object?>("intent", "destroyables[].recipe", "recipe", ObjectiveRules.UnknownStyle, Severity.Refusal,
            new AnyValue(), intent => (intent.Destroyables ?? []).Select((goal, at) => (goal, at))
                .Where(entry => entry.goal.Box is null && IntentCheck.Authored(entry.goal.Stamp))
                .Select(entry => new FieldPlace<object?>($"destroyables[{entry.at}].recipe", entry.goal.Shape,
                    $"monument '{entry.goal.GoalName}'", [entry.goal.Stamp.Unit])), MustState: true),
        new FieldRow<MapIntent, string?>("intent", "destroyables[].materials", "material", ObjectiveRules.StyleMaterial, Severity.Complaint,
            new WordOf(DestroyableMaterials.All, DestroyableBlocks.IsBuildable), intent => Monuments<string?>(intent, goal => goal.Materials),
            Reason: $"{DestroyableMaterials.All[0]} is counted in its place"),
        new FieldRow<MapIntent, double?>("intent", "destroyables[].materials", "count of its material", ObjectiveRules.NothingToBreak, Severity.Refusal,
            new NumberIn("blocks", Least: 1), intent => Monuments<double?>(intent, goal =>
                DestroyableBlocks.IsBuildable(goal.Materials) ? goal.Shape!.Count(DestroyableBlocks.BlockId(goal.Materials)) : null)),
        new FieldRow<MapIntent, double?>("intent", "destroyables[].materials", "size in obsidian", ObjectiveRules.StyleMaterial, Severity.Complaint,
            new NumberIn("blocks", Most: DestroyableBlocks.ObsidianLimit), intent => Monuments<double?>(intent, goal => DestroyableBlocks.InObsidian(goal))),
    ];

    private static IEnumerable<FieldPlace<TValue>> Monuments<TValue>(MapIntent intent, Func<DestroyableIntent, TValue> read) =>
        (intent.Destroyables ?? []).Where(goal => goal.Shape is not null)
            .Select(goal => new FieldPlace<TValue>("destroyables[].materials", read(goal), $"monument '{goal.GoalName}'", [goal.Stamp.Unit]));
}
