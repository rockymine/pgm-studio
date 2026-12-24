using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Measures;

/// <summary>One place a team plays for or spawns at.</summary>
/// <param name="Subject">The piece, or the part of it a player breaks.</param>
/// <param name="Word">The region or piece kind it counts as.</param>
/// <param name="Team">The team it belongs to, or empty for none.</param>
/// <param name="Seat">Where a player stands at it.</param>
/// <param name="Blocks">The blocks a reading of it names.</param>
public sealed record Placed(Subject Subject, string Word, string Team, WalkPlace Seat, IReadOnlyList<BlockPlace> Blocks)
{
    /// <summary>Whether both belong to one team.</summary>
    public bool Beside(Placed other) => string.Equals(Team, other.Team, StringComparison.OrdinalIgnoreCase);
}
