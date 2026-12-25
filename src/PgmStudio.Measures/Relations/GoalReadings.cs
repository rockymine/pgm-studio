using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>What a monument or core still holds of the blocks it laid.</summary>
internal static class GoalReadings
{
    internal static IEnumerable<Reading>? OwnMaterial(Space space, Subject map, Other? against, int broken) =>
        space.World is { } world && space.Standing is { } standing && Monuments(space.Stated, standing).ToList() is { Count: > 0 } monuments
            ? monuments.Select(goal =>
            {
                var left = Extent.Selected(world, goal.Box, goal.Materials);
                return new Reading(Value: left, Where: [.. goal.Box.Blocks()], Subject: goal.Piece,
                    Says: $"{left} blocks of {goal.Materials} in its region" + (Taken(space, goal.Piece) is { Count: > 0 } lost
                        ? $", {Readings.Of(lost, left, "taken by", loss => loss.By.Piece).Says}" : ""));
            })
            : null;

    internal static IEnumerable<Reading>? LostToGoal(Space space, Subject map, Other? against, int broken) => Lost(space, toGoal: true);

    internal static IEnumerable<Reading>? LostToOther(Space space, Subject map, Other? against, int broken) => Lost(space, toGoal: false);

    private static IEnumerable<Reading>? Lost(Space space, bool toGoal)
    {
        if (space.Standing is null) return null;
        var goals = Goals(space);
        if (goals.Count == 0) return null;
        return goals.SelectMany(goal => Taken(space, goal).Where(loss => goals.Contains(loss.By.Piece) == toGoal)
            .GroupBy(loss => toGoal ? loss.By.Piece : goal)
            .Select(group => Readings.Of([.. group], group.Sum(loss => loss.Courses.Count), "taken by", loss => loss.By.Piece) with { Subject = goal }));
    }

    private static IReadOnlyList<Loss> Taken(Space space, PieceId goal) =>
        space.Once(nameof(GoalReadings), () => Losses.Of(space.Record, Goals(space)).ToLookup(loss => loss.Piece))[goal].ToList();

    private static IReadOnlySet<PieceId> Goals(Space space) =>
        (space.Stated.Destroyables ?? []).Select(goal => goal.Stamp).Concat((space.Stated.Cores ?? []).Select(core => core.Stamp)).ToHashSet();

    private static IEnumerable<(PieceId Piece, BlockCuboid Box, string Materials)> Monuments(MapIntent stated, Standing standing) =>
        from goal in stated.Destroyables ?? []
        let box = standing.BoxOf(goal)
        where box is not null
        select (goal.Stamp, box.Value, standing.MaterialOf(goal) ?? goal.Materials);
}
