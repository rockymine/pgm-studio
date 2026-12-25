using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Build.Reading;

/// <summary>Where one captured wool is placed: a spawn seat, or the column its author stated.</summary>
/// <param name="Wool">The wool placed there.</param>
/// <param name="Index">Its place among the wools the team captures.</param>
/// <param name="Cell">The column it stands on.</param>
/// <param name="Back">The side it backs onto, away from the side its sign faces.</param>
/// <param name="Seated">Whether it stands on a seat of the spawn house.</param>
internal readonly record struct HeldMonument(WoolIntent Wool, int Index, Column Cell, Side Back, bool Seated);

/// <summary>Seats the wools a spawn's team captures: on the house's seats, unless the intent states another column.</summary>
internal static class MonumentSeats
{
    /// <summary>The monuments of <paramref name="spawn"/>, a wool stated elsewhere given only by the team's last spawn.</summary>
    public static IReadOnlyList<HeldMonument> Of(SpawnIntent spawn, IReadOnlyList<SpawnIntent> spawns,
        IReadOnlyList<WoolIntent> captured, RoomShells shells, Fold fold)
    {
        var seats = SeatsOf(spawn, shells);
        var teamSeats = TeamSeats(spawn.Team, spawns, shells);
        var stated = captured.Select(wool => Stated(wool, spawn.Team)).ToList();
        var claimed = stated.Where(column => column is { } at && teamSeats.Contains(at)).Select(column => column!.Value).ToHashSet();
        var free = new Queue<MonumentSlot>(seats.Where(seat => !claimed.Contains(new Column(seat.X, seat.Z))));
        var last = spawns.LastOrDefault(other => other.Team == spawn.Team) == spawn;

        var held = new List<HeldMonument>();
        foreach (var (wool, index) in captured.Select((wool, index) => (wool, index)))
        {
            if (stated[index] is { } at && !teamSeats.Contains(at))
            {
                if (last) held.Add(new(wool, index, at, Front(fold, at, spawn.Point).Opposite(), Seated: false));
                continue;
            }
            MonumentSlot seat;
            if (stated[index] is { } own && seats.Any(candidate => new Column(candidate.X, candidate.Z) == own))
                seat = seats.First(candidate => new Column(candidate.X, candidate.Z) == own);
            else if (!free.TryDequeue(out seat)) continue;
            held.Add(new(wool, index, new Column(seat.X, seat.Z), seat.Wall, Seated: true));
        }
        return held;
    }

    private static Side Front(Fold fold, Column at, Pt spawn)
    {
        var canonical = fold.Canonical(at.X, at.Z);
        var turn = fold.ImageTurn(Enumerable.Range(0, fold.Order).First(k => fold.ImageCell(canonical.X, canonical.Z, k) == at));
        var centre = at.Centre;
        return Sides.Toward((0, 0), turn.Inverse().Linear(spawn.X - centre[0], spawn.Z - centre[1])).Turned(turn);
    }

    /// <summary>How many of <paramref name="wools"/> the house of <paramref name="spawn"/> has to seat.</summary>
    public static int Needed(SpawnIntent spawn, IReadOnlyList<SpawnIntent> spawns, IReadOnlyList<WoolIntent> wools, RoomShells shells)
    {
        var teamSeats = TeamSeats(spawn.Team, spawns, shells);
        return wools.Count(wool => wool.Monuments.Any(monument => monument.Team == spawn.Team)
            && !(Stated(wool, spawn.Team) is { } at && !teamSeats.Contains(at)));
    }

    private static Column? Stated(WoolIntent wool, string team) =>
        wool.Monuments.FirstOrDefault(monument => monument.Team == team && monument.Placed) is { Location: var at }
            ? Column.Holding(at.X, at.Z) : null;

    private static HashSet<Column> TeamSeats(string team, IReadOnlyList<SpawnIntent> spawns, RoomShells shells) =>
        [.. spawns.Where(spawn => spawn.Team == team).SelectMany(spawn => SeatsOf(spawn, shells)).Select(seat => new Column(seat.X, seat.Z))];

    private static IReadOnlyList<MonumentSlot> SeatsOf(SpawnIntent spawn, RoomShells shells) =>
        RoomHouse.Interior(spawn.House, RoomFraming.SpawnRoom(spawn, shells.Spawn).Frame, out _).Monuments;
}
