using PgmStudio.Build.Recipes.Destroyables;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Place;

/// <summary>The checked recipes of the monuments and cores that are built.</summary>
public static class GoalFields
{
    /// <summary>A monument's recipe and material, a core's recipe and its lava.</summary>
    public static IReadOnlyList<FieldRow<MapIntent>> Rows { get; } =
    [
        new FieldRow<MapIntent, object?>("intent", "destroyables[].recipe", "recipe", ObjectiveRules.UnknownStyle, Severity.Refusal,
            new AnyValue(), intent => (intent.Destroyables ?? []).Select((goal, at) => (goal, at))
                .Where(entry => entry.goal.Box is null && IntentCheck.Authored(entry.goal.Stamp))
                .Select(entry => new FieldPlace<object?>($"destroyables[{entry.at}].recipe", entry.goal.Shape,
                    $"monument '{entry.goal.GoalName}'", [entry.goal.Stamp.Unit])), MustState: true),
        new FieldRow<MapIntent, double?>("intent", "destroyables[].materials", "count of its material", ObjectiveRules.NothingToBreak, Severity.Refusal,
            new NumberIn("blocks", Least: 1), intent => Monuments<double?>(intent, goal => goal.CountedInRecipe)),
        new FieldRow<MapIntent, double?>("intent", "destroyables[].materials", "size in obsidian", ObjectiveRules.StyleMaterial, Severity.Complaint,
            new NumberIn("blocks", Most: DestroyableBlocks.ObsidianLimit), intent => Monuments<double?>(intent, goal => DestroyableBlocks.InObsidian(goal))),
        new FieldRow<MapIntent, object?>("intent", "cores[].recipe", "recipe", ObjectiveRules.UnknownStyle, Severity.Refusal,
            new AnyValue(), intent => (intent.Cores ?? []).Select((core, at) => (core, at))
                .Where(entry => entry.core.Box is null && IntentCheck.Authored(entry.core.Stamp))
                .Select(entry => new FieldPlace<object?>($"cores[{entry.at}].recipe", entry.core.Shape,
                    $"core '{entry.core.GoalName}'", [entry.core.Stamp.Unit])), MustState: true),
        new FieldRow<MapIntent, double?>("intent", "cores[].recipe", "count of lava", ObjectiveRules.CoreWithoutLava, Severity.Refusal,
            new NumberIn("blocks", Least: 1), intent => Cored<double?>(intent, core => core.Shape!.Lava)),
        new FieldRow<MapIntent, double?>("intent", "cores[].recipe", "count of obsidian", ObjectiveRules.CoreWithoutObsidian, Severity.Refusal,
            new NumberIn("blocks", Least: 1), intent => Cored<double?>(intent, core => core.Shape!.Count(Blocks.Obsidian))),
        new FieldRow<MapIntent, double?>("intent", "cores[].recipe", "count of lava open to a side or below", ObjectiveRules.CoreLavaOpen, Severity.Refusal,
            new NumberIn("blocks", Most: 0), intent => Cored<double?>(intent, core => core.Shape!.OpenLava)),
    ];

    private static IEnumerable<FieldPlace<TValue>> Cored<TValue>(MapIntent intent, Func<CoreIntent, TValue> read) =>
        (intent.Cores ?? []).Where(core => core.Shape is not null)
            .Select(core => new FieldPlace<TValue>("cores[].recipe", read(core), $"core '{core.GoalName}'", [core.Stamp.Unit]));

    private static IEnumerable<FieldPlace<TValue>> Monuments<TValue>(MapIntent intent, Func<DestroyableIntent, TValue> read) =>
        (intent.Destroyables ?? []).Where(goal => goal.Shape is not null)
            .Select(goal => new FieldPlace<TValue>("destroyables[].materials", read(goal), $"monument '{goal.GoalName}'", [goal.Stamp.Unit]));
}
