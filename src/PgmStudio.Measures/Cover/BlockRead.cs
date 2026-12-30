using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Measures;

/// <summary>One block read of the world.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Data">Its data.</param>
/// <param name="At">Where it stands.</param>
public readonly record struct BlockRead(int Id, int Data, BlockPlace At)
{
    /// <summary>What stands at x, y, z; for a run of blocks ask Extent.Run, for free courses Cover.Above or Cover.Below.</summary>
    public static BlockRead Of(IBlockSource world, int x, int y, int z) => world.GetBlock(x, y, z) is var (id, data) ? new(id, data, (x, y, z)) : default;

    /// <summary>The highest block of a column from <paramref name="from"/> down, or null; for free courses ask Cover.Above or Cover.Below.</summary>
    public static BlockRead? Top(IBlockSource world, int x, int z, int from = VoxelWorld.MaxHeight - 1)
    {
        for (var y = from; y >= 0; y--)
            if (Of(world, x, y, z) is { IsAir: false } top) return top;
        return null;
    }

    /// <summary>The lowest block of a column from <paramref name="from"/> up, or null; for free courses ask Cover.Above or Cover.Below.</summary>
    public static BlockRead? Bottom(IBlockSource world, int x, int z, int from = 0)
    {
        for (var y = from; y < VoxelWorld.MaxHeight; y++)
            if (Of(world, x, y, z) is { IsAir: false } bottom) return bottom;
        return null;
    }

    /// <summary>The blocks at the stated places that <paramref name="matches"/> takes, in the order of the places.</summary>
    public static IReadOnlyList<BlockRead> Among(IBlockSource world, IEnumerable<BlockPlace> places, Func<BlockRead, bool> matches) =>
        [.. places.Select(place => Of(world, place.X, place.Y, place.Z)).Where(matches)];

    /// <summary>Its id and data as one value.</summary>
    public (int Id, int Data) Block => (Id, Data);

    /// <summary>Whether nothing stands there.</summary>
    public bool IsAir => Id == Blocks.Air;

    /// <summary>Whether it stops a player's eye.</summary>
    public bool StopsSight => Blocks.Is(Id, BlockTag.StopsSight);

    /// <summary>Whether it stops a player's hand.</summary>
    public bool StopsHand => Blocks.StopsHand(Id);

    /// <summary>Whether a player cannot walk through it.</summary>
    public bool InTheWay => Blocks.InTheWay(Id);

    /// <summary>Whether a player can stand on it.</summary>
    public bool CarriesAPlayer => InTheWay && !Is(BlockTag.Liquid);

    /// <summary>Whether it carries any of <paramref name="tags"/>.</summary>
    public bool Is(BlockTag tags) => Blocks.Is(Id, Data, tags);

    /// <summary>Whether it belongs to <paramref name="group"/>.</summary>
    public bool Is(BlockGroup group) => group.Holds(Id, Data);
}
