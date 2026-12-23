using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Measures;

/// <summary>What a place is to the team that belongs there.</summary>
public enum PlayRole
{
    /// <summary>It starts there.</summary>
    Start,

    /// <summary>It is played for.</summary>
    Goal,

    /// <summary>It brings a flag or itself there to score.</summary>
    Score,

    /// <summary>It brings a wool there.</summary>
    Deliver,
}

/// <summary>One place of the match, whether or not a player can stand at it.</summary>
/// <param name="Subject">What stands there.</param>
/// <param name="Word">The region or piece kind of it.</param>
/// <param name="Team">The team it belongs to, or empty for none.</param>
/// <param name="Role">What it is to that team.</param>
/// <param name="Seat">Where a player stands, or null.</param>
/// <param name="Blocks">The blocks a reading names there.</param>
public sealed record Stood(Subject Subject, string Word, string Team, PlayRole Role, WalkPlace? Seat, IReadOnlyList<BlockPlace> Blocks);
