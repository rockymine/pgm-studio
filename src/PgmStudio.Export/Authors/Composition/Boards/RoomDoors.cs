using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>The walls a spawn room of a composed board opens through; a wool room opens at every opening.</summary>
public static class RoomDoors
{
    /// <summary>The most doors a spawn room is cut with.</summary>
    public const int SpawnMax = 2;

    /// <summary>The widest open sides, at most <see cref="SpawnMax"/>, of two as wide the one faced first.</summary>
    /// <param name="openings">Where the room's rectangle opens onto more board.</param>
    /// <param name="facing">The way the player looks, as a facing word.</param>
    public static IReadOnlyList<Side> ForSpawn(IReadOnlyList<EdgeSpan> openings, string facing)
    {
        var direction = SpawnFacings.Direction(facing);
        return [.. openings.GroupBy(opening => opening.Side, opening => opening.Span.Length)
            .OrderByDescending(side => side.Max())
            .ThenByDescending(side => side.Key.Lean(direction))
            .ThenBy(side => Array.IndexOf(Sides.All, side.Key))
            .Take(SpawnMax)
            .Select(side => side.Key)];
    }
}
