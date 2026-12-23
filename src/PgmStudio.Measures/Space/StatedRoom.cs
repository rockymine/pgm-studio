using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The room a spawn or a wool states, on the board.</summary>
/// <param name="Piece">The piece it is built as.</param>
/// <param name="Id">The id of its spawn or wool.</param>
/// <param name="Word">The piece kind.</param>
/// <param name="Team">Whose it is.</param>
/// <param name="Columns">The columns it covers.</param>
public sealed record StatedRoom(PieceId Piece, string Id, string Word, string Team, Columns Columns)
{
    /// <summary>Every room <paramref name="space"/> states, symmetry copies included.</summary>
    public static IReadOnlyList<StatedRoom> All(Space space) => space.Once(nameof(StatedRoom), () => (IReadOnlyList<StatedRoom>)
    [
        .. space.Stated.Spawns.Select(spawn => new StatedRoom(spawn.Stamp, spawn.Id, PieceKinds.Spawn, spawn.Team, space.Standing!.RoomOf(spawn)))
            .Concat((space.Stated.Wools ?? []).Select(wool => new StatedRoom(wool.Stamp, wool.Id, PieceKinds.WoolRoom, wool.Owner, space.Standing!.RoomOf(wool))))
            .Where(room => !room.Columns.IsEmpty),
    ]);
}
