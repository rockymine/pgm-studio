using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

internal static class TeamReadings
{
    private const int PatchesNamed = 8;

    /// <summary>Everything a team has to reach and does not, on the walk of <paramref name="walk"/>.</summary>
    internal static TakesReading Unreached(MeasureWay walk) => Failing(walk, way => way.Cost is null && !way.Spare);

    /// <summary>Every score box a team does not reach and can win without.</summary>
    internal static TakesReading SpareUnreached(MeasureWay walk) => Failing(walk, way => way.Cost is null && way.Spare);

    /// <summary>Everything a team reaches only by placing more blocks than its kit holds.</summary>
    internal static TakesReading BeyondTheKit(MeasureWay walk) => Failing(walk, way => way.Cost is not null && way.Cause == WalkCauses.BeyondTheKit);

    /// <summary>The blocks a team places on its way from its spawn to its own thing.</summary>
    internal static TakesReading PlacedOnTheWay(MeasureWay walk) => (space, subject, against, broken) =>
        PlacedReadings.At(space, subject) is not { } goal
            || TeamWays.All(space, Walks.Aim(walk)).FirstOrDefault(way => way.To == goal.Subject && string.Equals(way.Team, goal.Team, StringComparison.OrdinalIgnoreCase))
                is not { Cost.Blocks: var blocks } own ? null
        : blocks == 0 ? [] : [new Reading(false, Where: goal.Blocks, Says: $"{blocks} blocks placed on the way from its own spawn"
            + string.Concat(Walks.Segments(TeamWays.Path(space, own, Walks.Aim(walk))!, TeamWays.Ground(space, own.Team)).Where(stretch => stretch.Built)
                .Select(stretch => $", {stretch.Blocks} from {stretch.Places[0].Cell} to {stretch.Places[^1].Cell}")))];

    internal static IEnumerable<Reading>? Uneditable(Space space, Subject subject, Other? against, int broken)
    {
        if (Measures.Uneditable.Patches(space) is not { } patches) return null;
        var surface = space.Ground!.Stacks;
        return patches.Take(PatchesNamed).Select(patch => new Reading(false, Where: Blocks([patch]), Subject: Subject.Map,
                Says: $"{patch.Count} columns no build region covers, with no block at height 0"))
            .Concat(patches.Count <= PatchesNamed ? [] :
            [
                new Reading(false, Where: Blocks(patches.Skip(PatchesNamed)), Subject: Subject.Map, Says: $"{patches.Count - PatchesNamed} smaller patches"),
            ]);

        IReadOnlyList<(int X, int Y, int Z)> Blocks(IEnumerable<Columns> of) =>
            [.. of.SelectMany(patch => patch).Select(cell => (cell.X, surface[(cell.X, cell.Z)][^1].Y - 1, cell.Z))];
    }

    private static TakesReading Failing(MeasureWay walk, Func<TeamWay, bool> fails) => (space, subject, against, broken) =>
        space.Ground is not { } ground || space.Stated.Spawns.Count == 0 ? null
        : TeamWays.All(space, Walks.Aim(walk)).Where(fails).GroupBy(way => (way.To, way.Cause)).Select(ways => new Reading(false,
            Where: ways.First().Blocks, Subject: ways.Key.To,
            Says: $"{string.Join(" and ", ways.Select(way => way.Team))}: {ways.Key.Cause}"
                + (ways.Max(way => way.Cost?.Blocks) is { } blocks ? $", {blocks} blocks to place" : "")));
}
