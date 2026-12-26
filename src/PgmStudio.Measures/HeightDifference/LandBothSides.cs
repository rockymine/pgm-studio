using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>Where land stands higher beside a climbing piece.</summary>
/// <param name="Sides">The sides of the columns whose height it sets.</param>
/// <param name="Both">The higher sides with higher land straight across the piece.</param>
/// <param name="Higher">The columns of the piece beside higher land.</param>
public sealed record BothSides(int Sides, int Both, IReadOnlyList<Column> Higher);

/// <summary>The land of a group that stands higher on both sides of a climbing piece.</summary>
public static class LandBothSides
{
    /// <summary>The blocks higher land stands over the shape at least.</summary>
    public const int Deep = 4;

    /// <summary>The share of tones alike from which a floor wears the ground beside it.</summary>
    public const double AlikeFloor = 0.25;

    /// <summary>The higher land beside every piece that climbs and does not wear the ground beside it.</summary>
    /// <param name="space">What is read.</param>
    /// <param name="ground">The blocks that make higher ground land.</param>
    /// <param name="asked">Whether a piece is read.</param>
    public static IEnumerable<(PieceId Piece, BothSides Sides)> All(Space space, BlockGroup ground, Func<PieceId, bool> asked)
    {
        if (space is not { World: { } world, Surface: { } surface }) yield break;
        var last = new Dictionary<Column, PieceId>();
        foreach (var step in space.Record.Steps.Where(step => asked(step.Piece)))
            foreach (var cell in step.Laid.Concat(step.Removed).SelectMany(part => part.Columns.Keys))
                last[cell] = step.Piece;
        foreach (var piece in last.Where(cell => surface.GetValueOrDefault(cell.Key) > 0)
                     .GroupBy(cell => cell.Value, cell => cell.Key).OrderBy(piece => piece.Key.Stated, StringComparer.Ordinal))
            if (Of(world, surface, ground, [.. piece]) is { } sides) yield return (piece.Key, sides);
    }

    /// <summary>Whether land stands higher on both sides of these columns, or null where nothing climbs or they wear it.</summary>
    /// <param name="world">The built blocks.</param>
    /// <param name="surface">The height of the ground in each column.</param>
    /// <param name="ground">The blocks that make higher ground land.</param>
    /// <param name="floor">The columns.</param>
    public static BothSides? Of(VoxelWorld world, IReadOnlyDictionary<Column, int> surface, BlockGroup ground, IReadOnlyList<Column> floor)
    {
        if (floor.Max(cell => surface[cell]) - floor.Min(cell => surface[cell]) < HeightDifference.ClimbingLeast) return null;
        var foot = floor.ToHashSet();
        var sides = floor.SelectMany(cell => Enum.GetValues<Side>().Select(side => (Inside: cell, Outside: cell.Toward(side), Side: side)))
            .Where(edge => !foot.Contains(edge.Outside)).ToList();
        var higher = sides.Where(edge => surface.GetValueOrDefault(edge.Outside) >= surface[edge.Inside] + Deep
            && Top(edge.Outside) is var top && ground.Holds(top.Id, top.Data)).ToList();
        if (higher.Count == 0) return new BothSides(sides.Count, 0, []);
        var ring = sides.Select(edge => edge.Outside).Distinct().Where(cell => surface.GetValueOrDefault(cell) > 0).Select(Top).ToList();
        if (GroupShare.ToneShare([.. floor.Select(Top)], ring) is >= AlikeFloor) return null;

        var beside = higher.Select(edge => (edge.Inside, edge.Side)).ToHashSet();
        return new BothSides(sides.Count, beside.Count(edge => beside.Contains(Across(edge.Inside, edge.Side.Opposite()))), [.. higher.Select(edge => edge.Inside).Distinct()]);

        (Column, Side) Across(Column cell, Side way)
        {
            while (foot.Contains(cell.Toward(way))) cell = cell.Toward(way);
            return (cell, way);
        }

        BlockRead Top(Column cell) => BlockRead.Of(world, cell.X, surface[cell] - 1, cell.Z);
    }
}
