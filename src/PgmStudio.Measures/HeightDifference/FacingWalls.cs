using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>What walls a climbing piece.</summary>
/// <param name="Sides">The sides of the columns whose height it sets.</param>
/// <param name="Facing">The walled sides with a wall straight across the piece.</param>
/// <param name="Walled">The columns of the piece beside a wall.</param>
public sealed record Walls(int Sides, int Facing, IReadOnlyList<Column> Walled);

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
        var last = new Dictionary<Column, PieceId>();
        foreach (var step in space.Record.Steps.Where(step => asked(step.Piece)))
            foreach (var cell in step.Laid.Concat(step.Removed).SelectMany(part => part.Columns.Keys))
                last[cell] = step.Piece;
        foreach (var piece in last.Where(cell => surface.GetValueOrDefault(cell.Key) > 0)
                     .GroupBy(cell => cell.Value, cell => cell.Key).OrderBy(piece => piece.Key.Stated, StringComparer.Ordinal))
            if (Of(world, surface, ground, [.. piece]) is { } walls) yield return (piece.Key, walls);
    }

    /// <summary>Whether walls of the ground face each other across these columns, or null where nothing climbs or they wear it.</summary>
    /// <param name="world">The built blocks.</param>
    /// <param name="surface">The height of the ground in each column.</param>
    /// <param name="ground">The blocks that make a wall one of the land.</param>
    /// <param name="floor">The columns.</param>
    public static Walls? Of(VoxelWorld world, IReadOnlyDictionary<Column, int> surface, BlockGroup ground, IReadOnlyList<Column> floor)
    {
        if (floor.Max(cell => surface[cell]) - floor.Min(cell => surface[cell]) < Climb) return null;
        var foot = floor.ToHashSet();
        var sides = floor.SelectMany(cell => Enum.GetValues<Side>().Select(side => (Inside: cell, Outside: cell.Toward(side), Side: side)))
            .Where(edge => !foot.Contains(edge.Outside)).ToList();
        var walls = sides.Where(edge => surface.GetValueOrDefault(edge.Outside) >= surface[edge.Inside] + Deep
            && Top(edge.Outside) is var beside && ground.Holds(beside.Id, beside.Data)).ToList();
        if (walls.Count == 0) return new Walls(sides.Count, 0, []);
        var ring = sides.Select(edge => edge.Outside).Distinct().Where(cell => surface.GetValueOrDefault(cell) > 0).Select(Top).ToList();
        if (GroupShare.ToneShare([.. floor.Select(Top)], ring) is >= AlikeFloor) return null;

        var walled = walls.Select(edge => (edge.Inside, edge.Side)).ToHashSet();
        return new Walls(sides.Count, walled.Count(edge => walled.Contains(Across(edge.Inside, edge.Side.Opposite()))), [.. walls.Select(edge => edge.Inside).Distinct()]);

        (Column, Side) Across(Column cell, Side way)
        {
            while (foot.Contains(cell.Toward(way))) cell = cell.Toward(way);
            return (cell, way);
        }

        BlockRead Top(Column cell) => BlockRead.Of(world, cell.X, surface[cell] - 1, cell.Z);
    }
}
