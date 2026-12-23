using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>Reads a goal over the void against the land beside it; a goal over land gives none.</summary>
internal static class VoidGoalReadings
{
    internal static IEnumerable<Reading>? ToLand(Space space, Subject subject, Other? against, int broken) =>
        VoidGoals.Of(space, subject) is { } goal
            ? [new(Value: goal.Nearest, Says: goal.OverLand > 0 ? $"{Wording.Count(goal.OverLand, "column")} of it lie over land and the others over void"
                : $"{Wording.Count(goal.Nearest, "block")} of void to the nearest land")]
            : null;

    internal static IEnumerable<Reading>? ToSecondLand(Space space, Subject subject, Other? against, int broken) =>
        VoidGoals.Of(space, subject) is not { } goal ? null
        : goal.Sides is [var first, var second, ..]
            ? [new(Value: second.Gap, Says: $"land lies {first.Gap} blocks off on its {first.Side.Word()} side and {second.Gap} on its {second.Side.Word()} side")]
            : [new(false, Says: goal.Sides is [var only] ? $"land lies on its {only.Side.Word()} side alone, {only.Gap} blocks off" : "no land lies beside it")];

    internal static IEnumerable<Reading>? OverLand(Space space, Subject subject, Other? against, int broken)
    {
        if (VoidGoals.Of(space, subject) is not { Sides.Count: > 0 } goal) return null;
        var top = goal.Sides.Take(2).Max(land => land.Top);
        return [new(Value: goal.Lowest - top - 1, Says: $"its lowest block is at y {goal.Lowest}, the land beside it ends at y {top}")];
    }
}
