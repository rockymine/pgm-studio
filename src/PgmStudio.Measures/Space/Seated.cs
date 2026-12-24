using PgmStudio.Intent;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>One stated spawn, wool, monument, core, control point, flag post or score box, on the ground nearest its point.</summary>
/// <param name="Id">The id the intent gives it.</param>
/// <param name="Kind">The kind of piece it is, to label it by.</param>
/// <param name="Word">What criteria ask for it by, <c>goal</c> for a monument and a core alike.</param>
/// <param name="Team">Whose it is.</param>
/// <param name="Role">What it is to that team.</param>
/// <param name="Image">Which symmetry image it is, 0 for the authored one.</param>
/// <param name="Seat">Where a player stands.</param>
public sealed record Seated(string Id, string Kind, string Word, string Team, PlayRole Role, int Image, WalkPlace Seat)
{
    /// <summary>Whether <paramref name="team"/> is its team.</summary>
    public bool Of(string team) => string.Equals(Team, team, StringComparison.OrdinalIgnoreCase);

    /// <summary>Everything of <paramref name="space"/> stated beside the ground, whether or not it is built.</summary>
    public static IReadOnlyList<Seated> All(Space space) => space.Once(nameof(Seated), () => (IReadOnlyList<Seated>)
    [
        .. from place in space.Stated.Spawns.Select(spawn => (spawn.Id, spawn.Stamp, Word: PieceKinds.Spawn, spawn.Team, Role: PlayRole.Start, At: space.Standing!.PointOf(spawn)))
               .Concat((space.Stated.Wools ?? []).Select(wool => (wool.Id, wool.Stamp, Word: PieceKinds.WoolRoom, Team: wool.Owner, Role: PlayRole.Goal, At: space.Standing!.PointOf(wool))))
               .Concat((space.Stated.Destroyables ?? []).Select(goal => (goal.Id, goal.Stamp, Word: PlayRegions.Goal, Team: goal.Owner, Role: PlayRole.Goal, At: goal.Anchor)))
               .Concat((space.Stated.Cores ?? []).Select(core => (core.Id, core.Stamp, Word: PlayRegions.Goal, Team: core.Owner, Role: PlayRole.Goal, At: core.Anchor)))
               .Concat((space.Stated.ControlPoints ?? []).Select(point => (point.Id, point.Stamp, Word: PieceKinds.ControlPoint, Team: "", Role: PlayRole.Goal, At: point.Anchor)))
               .Concat((space.Stated.Flags ?? []).SelectMany(flag => flag.Posts.Select(post => (Id: "", post.Stamp, Word: PieceKinds.FlagPost, flag.Team, Role: PlayRole.Goal, post.At))))
               .Concat((space.Stated.ScoreBoxes ?? []).Select(score => (Id: "", score.Stamp, Word: PieceKinds.ScoreBox, score.Team, Role: PlayRole.Score,
                   At: new Pt(score.Box.Footprint.CenterX, score.Box.MinY, score.Box.Footprint.CenterZ))))
           let seat = space.SeatNear(place.At)
           where seat is not null
           select new Seated(string.IsNullOrEmpty(place.Id) ? place.Stamp.Unit : place.Id, place.Stamp.Kind, place.Word, place.Team, place.Role, place.Stamp.Image, seat.Value),
    ]);
}
