using PgmStudio.Build.Painting;
using PgmStudio.Build.Stamping;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Houses;

/// <summary>The blocks of a house as its builders lay them, each under the part it belongs to.</summary>
public sealed class HouseBlocks(VoxelWorld world, HouseDesign house)
{
    private readonly List<PartBlock> laid = [];

    /// <summary>Everything laid so far, each cell under the part that laid it last.</summary>
    public Stamp Stamp => Stamp.Of(laid);

    /// <summary>Lays one block, air included, where its course is inside the world.</summary>
    public void Set(string part, Column at, int y, BlockState block)
    {
        if (!InWorld(y)) return;
        var set = new LaidBlock(at.X, y, at.Z, block.Id, block.Data);
        world.SetBlock(set.X, set.Y, set.Z, set.Id, set.Data);
        laid.Add(new PartBlock(part, set));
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
            PerimeterArc = ring.HandedArc(place.Arc, house.Front, house.Reflected), PerimeterTurn = place.Turn, PerimeterRun = run ?? place.Run,
        });
    }

    /// <summary>The block a material answers at a column away from any wall.</summary>
    public BlockState Resolve(TerrainMaterial material, Column at, int y) => material.Resolve(Context(at, y, 0));

    /// <summary>Whether nothing stands at the block.</summary>
    public bool IsClear(Column at, int y) => world.GetBlock(at.X, y, at.Z).Id == Blocks.Air;

    /// <summary>A number between 0 and 1 for a block, the same on every image of the house.</summary>
    public double Noise(Column at, int y, uint seed) => Context(at, y, 0).Sample is var sample ? PatternNoise.Unit(sample.X, y, sample.Z, seed) : 0;

    private static bool InWorld(int y) => y is > 0 and < VoxelWorld.MaxHeight;

    private BucketContext Context(Column at, int y, int depth) =>
        new(at.X, y, at.Z, TerrainBucket.Fill, depth, house.Color) { Sample = house.Symmetry?.Canonical(at.X, at.Z) ?? at, Turn = house.Turn };
}
