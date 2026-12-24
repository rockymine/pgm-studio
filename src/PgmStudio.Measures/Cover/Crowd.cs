using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Measures;

/// <summary>What stands in the space round a player or a goal.</summary>
/// <param name="Space">How many blocks the space holds.</param>
/// <param name="Blocks">Those of them a player cannot walk through.</param>
public sealed record Crowd(int Space, IReadOnlyList<BlockPlace> Blocks)
{
    /// <summary>How far out on every side the space reaches, in blocks.</summary>
    public const int Reach = 4;

    /// <summary>How high over a player's feet the space reaches, in blocks.</summary>
    public const int Courses = 3;

    /// <summary>The share of the space that is filled.</summary>
    public double Share => Space == 0 ? 0 : (double)Blocks.Count / Space;

    /// <summary>What stands round a player at <paramref name="place"/>, from the feet up.</summary>
    public static Crowd Round(IBlockSource world, WalkPlace place) =>
        In(world, place.Cell.Within(Reach).Box(place.Y, place.Y + Courses - 1).Blocks());

    /// <summary>What stands round <paramref name="box"/>, from the feet of a player at <paramref name="seat"/> to its top.</summary>
    public static Crowd Round(IBlockSource world, BlockCuboid box, WalkPlace seat) =>
        In(world, box.Footprint.Grown(Reach).Box(Math.Min(seat.Y, box.MinY), Math.Max(box.LastY, seat.Y + Courses - 1)).Blocks()
            .Where(block => !box.Contains(block.X, block.Y, block.Z)));

    /// <summary>Which blocks of <paramref name="space"/> a player cannot walk through.</summary>
    public static Crowd In(IBlockSource world, IEnumerable<BlockPlace> space)
    {
        var places = space.ToList();
        return new Crowd(places.Count, [.. BlockRead.Among(world, places, block => block.InTheWay).Select(block => block.At)]);
    }
}
