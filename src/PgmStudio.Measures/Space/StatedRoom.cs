using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The room a spawn or a wool states, on the board.</summary>
/// <param name="Piece">The piece it is built as.</param>
/// <param name="Id">The id of its spawn or wool.</param>
/// <param name="Word">What it is for, a spawn or a wool room.</param>
/// <param name="Team">Whose it is.</param>
/// <param name="Columns">The columns it covers.</param>
public sealed record StatedRoom(PieceId Piece, string Id, string Word, string Team, Columns Columns)
{
    /// <summary>Every room <paramref name="space"/> states, symmetry copies included.</summary>
    public static IReadOnlyList<StatedRoom> All(Space space) => space.Once(nameof(StatedRoom), () => (IReadOnlyList<StatedRoom>)
    [
        .. space.Stated.Spawns.Select(spawn => new StatedRoom(spawn.Stamp.For(PieceKinds.House), spawn.Id, PieceKinds.Spawn, spawn.Team, space.Standing!.RoomOf(spawn)))
            .Concat((space.Stated.Wools ?? []).Select(wool => new StatedRoom(wool.Stamp.For(PieceKinds.House), wool.Id, PieceKinds.WoolRoom, wool.Owner, space.Standing!.RoomOf(wool))))
            .Where(room => !room.Columns.IsEmpty),
    ]);

    /// <summary>The side of the room the nearest enemy spawn lies on, or null without one.</summary>
    public Side? Facing(Space space)
    {
        var from = Columns.Middle;
        var enemies = All(space).Where(other => other.Word == PieceKinds.Spawn && !string.Equals(other.Team, Team, StringComparison.OrdinalIgnoreCase)).Select(other => other.Columns.Middle).ToList();
        return enemies.Count == 0 ? null : enemies.MinBy(from.DistanceTo) is var enemy ? Heading.SideOf(Heading.YawTo(from.X, from.Z, enemy.X, enemy.Z)) : null;
    }
}
