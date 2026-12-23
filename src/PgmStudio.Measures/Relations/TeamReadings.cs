using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

internal static class TeamReadings
{
    private const int PatchesNamed = 8;

    /// <summary>Everything a team has to reach and does not, on the walk of <paramref name="aim"/>.</summary>
    internal static TakesReading Unreached(WalkAim aim) => Failing(aim, way => way.Cost is null && !way.Spare);

    /// <summary>Every score box a team does not reach and can win without.</summary>
    internal static TakesReading SpareUnreached(WalkAim aim) => Failing(aim, way => way.Cost is null && way.Spare);

    /// <summary>Everything a team reaches only by placing more blocks than its kit holds.</summary>
    internal static TakesReading BeyondTheKit(WalkAim aim) => Failing(aim, way => way.Cost is not null && way.Cause == WalkCauses.BeyondTheKit);

    /// <summary>The blocks a team places on its way from its spawn to its own thing.</summary>
    internal static TakesReading PlacedOnTheWay(WalkAim aim) => (space, subject, against, broken) =>
        PlacedReadings.At(space, subject) is not { } goal
            || TeamWays.All(space, aim).FirstOrDefault(way => way.To == goal.Subject && string.Equals(way.Team, goal.Team, StringComparison.OrdinalIgnoreCase))
                is not { Cost.Blocks: var blocks } ? null
        : blocks == 0 ? [] : [new Reading(false, Where: goal.Blocks, Says: $"{blocks} blocks placed on the way from its own spawn")];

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

    private static TakesReading Failing(WalkAim aim, Func<TeamWay, bool> fails) => (space, subject, against, broken) =>
        space.Ground is not { } ground || space.Stated.Spawns.Count == 0 ? null
        : TeamWays.All(space, aim).Where(fails).GroupBy(way => (way.To, way.Cause)).Select(ways => new Reading(false,
            Where: ways.First().Blocks, Subject: ways.Key.To,
            Says: $"{string.Join(" and ", ways.Select(way => way.Team))}: {ways.Key.Cause}"
                + (ways.Max(way => way.Cost?.Blocks) is { } blocks ? $", {blocks} blocks to place" : "")));
}
