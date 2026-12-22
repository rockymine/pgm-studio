using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

internal static class PastReadings
{
    /// <summary>How much longer a way through a piece is round it, or that none is left.</summary>
    internal static TakesReading Longer(WalkAim aim) => (space, subject, against, broken) =>
        Taken(space, subject) is not { } taken ? null
        : WaysPast.Of(space, taken, aim).OrderBy(entry => entry.Past.Again is not null).ThenByDescending(entry => entry.Past.Longer).Take(1)
            .Select(entry => entry.Past.Again is null ? new Reading(false, Says: $"no other way {Named(entry.Way)}")
                : new Reading(Value: entry.Past.Longer, Says: $"the way {Named(entry.Way)} is {entry.Past.Longer} blocks longer round it"));

    /// <summary>The ways that ask for more blocks once the columns of a piece are taken out.</summary>
    internal static TakesReading Placed(WalkAim aim) => (space, subject, against, broken) =>
        Taken(space, subject) is not { } taken ? null
        : WaysPast.Of(space, taken, aim).Where(entry => entry.Past.Placed > 0).OrderByDescending(entry => entry.Past.Placed).Take(1)
            .Select(entry => new Reading(false, Says: $"the way {Named(entry.Way)} asks for {entry.Past.Placed} more blocks round it"));

    /// <summary>The width of the way past a piece that leaves one.</summary>
    internal static TakesReading Width(WalkAim aim) => (space, subject, against, broken) =>
        Taken(space, subject) is not { } taken ? null
        : WaysPast.Width(space, taken, broken, aim) is not (> 0 and var width, var way) ? []
        : [new Reading(Value: width, Says: $"the way {Named(way)} is {width} blocks wide beside it")];

    /// <summary>The width of the way to a wool past a piece, 0 where it leads through.</summary>
    internal static TakesReading WidthToWools(WalkAim aim) => (space, subject, against, broken) =>
        Taken(space, subject) is not { } taken ? null
        : WaysPast.Width(space, taken, broken, aim, PieceKinds.WoolRoom) is not var (width, way) ? []
        : [new Reading(Value: width, Says: $"the way {Named(way)} is {width} blocks wide beside it")];

    private static string Named(TeamWay way) => $"of {way.Team} to {way.To}";

    private static Columns? Taken(Space space, Subject subject) =>
        space.Ground is null || space.Stated.Spawns.Count == 0 || subject.Piece is not { } piece ? null
        : space.Stated.Spawns.FirstOrDefault(spawn => spawn.Stamp == piece) is { } spawn && space.Standing!.RoomOf(spawn) is { IsEmpty: false } room ? room
        : Columns.Of(subject.BlocksIn(space.Record).Keys.Select(cell => (Column)cell));
}
