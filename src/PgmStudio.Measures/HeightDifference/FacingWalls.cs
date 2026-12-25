using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>What walls a climbing piece.</summary>
/// <param name="Sides">The sides of the columns whose height it sets.</param>
/// <param name="Facing">The walled sides that have as many facing them.</param>
/// <param name="Walled">The columns of the piece beside a wall.</param>
/// <param name="Taken">The blocks of other pieces it turned to air.</param>
public sealed record Walls(int Sides, int Facing, IReadOnlyList<Column> Walled, int Taken);

/// <summary>The walls that ground of a group stands into on two facing sides of a climbing piece.</summary>
public static class FacingWalls
{
    /// <summary>The blocks a wall stands over the shape at least.</summary>
    public const int Deep = 4;

    /// <summary>The share of tones alike from which a floor wears the ground beside it.</summary>
    public const double AlikeFloor = 0.25;

    private const int Climb = 2;

    /// <summary>The walls of every piece that climbs and does not wear the ground beside it.</summary>
    /// <param name="space">What is read.</param>
    /// <param name="ground">The blocks that make a wall one of the land.</param>
    /// <param name="asked">Whether a piece is read.</param>
    public static IEnumerable<(PieceId Piece, Walls Walls)> All(Space space, BlockGroup ground, Func<PieceId, bool> asked)
    {
        if (space is not { World: { } world, Surface: { } surface }) yield break;
        var taken = Losses.Of(space.Record).Where(loss => loss.How == Measures.Taken.Removed)
            .GroupBy(loss => loss.By.Piece).ToDictionary(piece => piece.Key, piece => piece.Sum(loss => loss.Courses.Count));
        var last = new Dictionary<Column, PieceId>();
        foreach (var step in space.Record.Steps.Where(step => asked(step.Piece)))
            foreach (var cell in step.Laid.Concat(step.Removed).SelectMany(part => part.Columns.Keys))
                last[cell] = step.Piece;
        foreach (var piece in last.Where(cell => surface.GetValueOrDefault(cell.Key) > 0)
                     .GroupBy(cell => cell.Value, cell => cell.Key).OrderBy(piece => piece.Key.Stated, StringComparer.Ordinal))
            if (Across(world, surface, ground, [.. piece]) is { } walls) yield return (piece.Key, walls with { Taken = taken.GetValueOrDefault(piece.Key) });
    }

    /// <summary>Whether walls of the ground face each other across these columns, or null where nothing climbs or they wear it.</summary>
    /// <param name="world">The built blocks.</param>
    /// <param name="surface">The height of the ground in each column.</param>
    /// <param name="ground">The blocks that make a wall one of the land.</param>
    /// <param name="floor">The columns.</param>
    public static Walls? Across(VoxelWorld world, IReadOnlyDictionary<Column, int> surface, BlockGroup ground, IReadOnlyList<Column> floor)
    {
        if (floor.Max(cell => surface[cell]) - floor.Min(cell => surface[cell]) < Climb) return null;
        var foot = floor.ToHashSet();
        var sides = floor.SelectMany(cell => Enum.GetValues<Side>().Select(side => (Inside: cell, Outside: cell.Toward(side), Side: side)))
            .Where(edge => !foot.Contains(edge.Outside)).ToList();
        var walls = sides.Where(edge => surface.GetValueOrDefault(edge.Outside) >= surface[edge.Inside] + Deep
            && Top(edge.Outside) is var beside && ground.Holds(beside.Id, beside.Data)).ToList();
        if (walls.Count == 0) return new Walls(sides.Count, 0, [], 0);
        var ring = sides.Select(edge => edge.Outside).Distinct().Where(cell => surface.GetValueOrDefault(cell) > 0).Select(Top).ToList();
        if (GroupShare.ToneShare([.. floor.Select(Top)], ring) is >= AlikeFloor) return null;

        var facing = new[] { Side.North, Side.West }
            .Sum(side => 2 * Math.Min(walls.Count(edge => edge.Side == side), walls.Count(edge => edge.Side == side.Opposite())));
        return new Walls(sides.Count, facing, [.. walls.Select(edge => edge.Inside).Distinct()], 0);

        BlockRead Top(Column cell) => BlockRead.Of(world, cell.X, surface[cell] - 1, cell.Z);
    }
}
