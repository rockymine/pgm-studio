using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>How high the ground of a column reaches.</summary>
/// <param name="Top">The course of its highest ground block.</param>
/// <param name="Owner">The piece of the ground that owns that block.</param>
public readonly record struct GroundHeight(int Top, PieceId Owner)
{
    /// <summary>The course a player's feet are in on that block, one over it.</summary>
    public int Standing => Top + 1;
}
