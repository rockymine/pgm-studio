using PgmStudio.Intent;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>One stated spawn, wool, monument or core, on the ground nearest its point.</summary>
/// <param name="Id">The id the intent gives it.</param>
/// <param name="Word">What it is called.</param>
/// <param name="Team">Whose it is.</param>
/// <param name="Role">What it is to that team.</param>
/// <param name="Image">Which symmetry image it is, 0 for the authored one.</param>
/// <param name="Seat">Where a player stands.</param>
public sealed record Seated(string Id, string Word, string Team, PlayRole Role, int Image, WalkPlace Seat)
{
    /// <summary>Whether <paramref name="team"/> is its team.</summary>
    public bool Of(string team) => string.Equals(Team, team, StringComparison.OrdinalIgnoreCase);

    /// <summary>Everything of <paramref name="space"/> stated beside the ground, whether or not it is built.</summary>
    public static IReadOnlyList<Seated> All(Space space) => space.Once(nameof(Seated), () => (IReadOnlyList<Seated>)
    [
        .. from thing in space.Stated.Spawns.Select(spawn => (spawn.Id, spawn.Stamp, Word: PieceKinds.Spawn, spawn.Team, Role: PlayRole.Start, At: space.Standing!.PointOf(spawn)))
               .Concat((space.Stated.Wools ?? []).Select(wool => (wool.Id, wool.Stamp, Word: PieceKinds.WoolRoom, Team: wool.Owner, Role: PlayRole.Goal, At: space.Standing!.PointOf(wool))))
               .Concat((space.Stated.Destroyables ?? []).Select(goal => (goal.Id, goal.Stamp, Word: PlayRegions.Goal, Team: goal.Owner, Role: PlayRole.Goal, At: goal.Anchor)))
               .Concat((space.Stated.Cores ?? []).Select(core => (core.Id, core.Stamp, Word: PlayRegions.Goal, Team: core.Owner, Role: PlayRole.Goal, At: core.Anchor)))
           let seat = space.SeatNear(thing.At)
           where seat is not null
           select new Seated(string.IsNullOrEmpty(thing.Id) ? thing.Stamp.Unit : thing.Id, thing.Word, thing.Team, thing.Role, thing.Stamp.Image, seat.Value),
    ]);
}
