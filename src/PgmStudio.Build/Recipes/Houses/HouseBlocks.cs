using PgmStudio.Build.Place;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Lay;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>The blocks of a house as its builders lay them, in oak, each under the part it belongs to.</summary>
public sealed class HouseBlocks
{
    private readonly Dictionary<(Column At, int Y), PartBlock> laid = [];

    /// <summary>Everything laid so far, each cell under the part that laid it last.</summary>
    public Stamp Stamp => Stamp.Of(laid.Values);

    /// <summary>Lays one block, air included, where its course is inside the world.</summary>
    public void Set(string part, Column at, int y, BlockState block)
    {
        if (InWorld(y)) laid[(at, y)] = new PartBlock(part, new LaidBlock(at.X, y, at.Z, block.Id, block.Data));
    }

    /// <summary>Lays one plank.</summary>
    public void Set(string part, Column at, int y) => Set(part, at, y, HouseOak.Plank);

    /// <summary>Gives the block laid at a cell to another part, leaving the block as it is.</summary>
    public void Reassign(string part, Column at, int y)
    {
        if (laid.TryGetValue((at, y), out var set)) laid[(at, y)] = set with { Part = part };
    }

    /// <summary>Whether the house has laid nothing at the block.</summary>
    public bool IsClear(Column at, int y) => !laid.TryGetValue((at, y), out var set) || set.Block.Id == Blocks.Air;

    /// <summary>The highest course laid at a column, at least <paramref name="least"/>.</summary>
    public int TopOf(Column at, int least) =>
        Enumerable.Range(least, VoxelWorld.MaxHeight - least).Reverse().FirstOrDefault(y => !IsClear(at, y), least);

    private static bool InWorld(int y) => y is > 0 and < VoxelWorld.MaxHeight;
}
