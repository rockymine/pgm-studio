using PgmStudio.Build.Paint;
using PgmStudio.Build.Lay;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Houses;

/// <summary>The blocks of a house as its builders lay them, each under the part it belongs to.</summary>
public sealed class HouseBlocks(HouseDesign house)
{
    private readonly Dictionary<(Column At, int Y), PartBlock> laid = [];

    /// <summary>Everything laid so far, each cell under the part that laid it last.</summary>
    public Stamp Stamp => Stamp.Of(laid.Values);

    /// <summary>Lays one block, air included, where its course is inside the world.</summary>
    public void Set(string part, Column at, int y, BlockState block)
    {
        if (InWorld(y)) laid[(at, y)] = new PartBlock(part, new LaidBlock(at.X, y, at.Z, block.Id, block.Data));
    }

    /// <summary>Lays what a material answers at a column, leaving what stands there where that is air.</summary>
    public void Put(string part, Column at, int y, TerrainMaterial material, BuildingPlan ring, int depth = 0, int? run = null)
    {
        if (InWorld(y) && Resolve(material, at, y, ring, depth, run) is { IsAir: false } block) Set(part, at, y, block);
    }

    /// <summary>Lays one course of a banded part, counted from 0 at its base.</summary>
    public void PutCourse(string part, Column at, int y, RoomPart courses, int step, BuildingPlan ring)
    {
        var (material, depth) = courses.At(step);
        Put(part, at, y, material, ring, depth);
    }

    /// <summary>The block a material answers at a column of a wall, read along the outline of <paramref name="ring"/>.</summary>
    public BlockState Resolve(TerrainMaterial material, Column at, int y, BuildingPlan ring, int depth = 0, int? run = null)
    {
        var place = ring.PlaceOf(at);
        return material.Resolve(Context(at, y, depth) with
        {
            PerimeterArc = ring.HandedArc(place.Arc, house.Front), PerimeterTurn = place.Turn, PerimeterRun = run ?? place.Run,
        });
    }

    /// <summary>The block a material answers at a column away from any wall.</summary>
    public BlockState Resolve(TerrainMaterial material, Column at, int y) => material.Resolve(Context(at, y, 0));

    /// <summary>Gives the block laid at a cell to another part, leaving the block as it is.</summary>
    public void Reassign(string part, Column at, int y)
    {
        if (laid.TryGetValue((at, y), out var set)) laid[(at, y)] = set with { Part = part };
    }

    /// <summary>Lays over each block what <paramref name="over"/> answers for it, under its own part.</summary>
    public void Repaint(Func<PartBlock, LaidBlock?> over)
    {
        foreach (var (key, set) in laid.ToArray())
            if (over(set) is { } block) laid[key] = set with { Block = block };
    }

    /// <summary>Whether the house has laid nothing at the block.</summary>
    public bool IsClear(Column at, int y) => !laid.TryGetValue((at, y), out var set) || set.Block.Id == Blocks.Air;

    /// <summary>The highest course laid at a column, at least <paramref name="least"/>.</summary>
    public int TopOf(Column at, int least) =>
        Enumerable.Range(least, VoxelWorld.MaxHeight - least).Reverse().FirstOrDefault(y => !IsClear(at, y), least);

    /// <summary>A number between 0 and 1 for a block.</summary>
    public static double Noise(Column at, int y, uint seed) => PatternNoise.Unit(at.X, y, at.Z, seed);

    private static bool InWorld(int y) => y is > 0 and < VoxelWorld.MaxHeight;

    private BucketContext Context(Column at, int y, int depth) =>
        new(at.X, y, at.Z, TerrainBucket.Fill, depth, house.Color);
}
