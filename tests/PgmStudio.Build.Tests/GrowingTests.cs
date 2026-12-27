using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>Which plant stays on which block.</summary>
public sealed class GrowingTests
{
    private static bool Stands(int plant, int data, (int Id, int Data) ground, params (int X, int Y, int Z, int Id)[] around)
    {
        var world = new VoxelWorld();
        world.SetBlock(0, 10, 0, ground.Id, ground.Data);
        foreach (var (x, y, z, id) in around) world.SetBlock(x, y, z, id, 0);
        return Growing.Stands(world, new LaidBlock(0, 11, 0, plant, data), new Dictionary<BlockPlace, LaidBlock>(), (x, z) => new Column(x, z));
    }

    [Test]
    [Arguments(Blocks.TallGrass, Blocks.Grass, 0, true)]
    [Arguments(Blocks.TallGrass, Blocks.Sand, 0, false)]
    [Arguments(Blocks.Dandelion, Blocks.Stone, 0, false)]
    [Arguments(Blocks.DeadBush, Blocks.Sand, 0, true)]
    [Arguments(Blocks.DeadBush, Blocks.Dirt, 0, true)]
    [Arguments(Blocks.DeadBush, Blocks.Grass, 0, false)]
    [Arguments(Blocks.LilyPad, Blocks.StationaryWater, 0, true)]
    [Arguments(Blocks.LilyPad, Blocks.StationaryWater, 3, false)]
    [Arguments(Blocks.Wheat, Blocks.Farmland, 0, true)]
    [Arguments(Blocks.Wheat, Blocks.Dirt, 0, false)]
    [Arguments(Blocks.RedMushroom, Blocks.Dirt, 2, true)]
    [Arguments(Blocks.RedMushroom, Blocks.Stone, 0, false)]
    [Arguments(Blocks.Cactus, Blocks.Sand, 0, true)]
    [Arguments(Blocks.Cactus, Blocks.Grass, 0, false)]
    [Arguments(Blocks.SnowLayer, Blocks.Stone, 0, true)]
    [Arguments(Blocks.Cobweb, Blocks.Air, 0, true)]
    public async Task A_plant_stays_on_its_own_soil(int plant, int ground, int data, bool stays) =>
        await Assert.That(Stands(plant, 0, (ground, data))).IsEqualTo(stays);

    [Test]
    public async Task A_double_plant_needs_room_for_its_upper_half_and_is_named_by_its_lower()
    {
        await Assert.That(Stands(Blocks.DoublePlant, 2, (Blocks.Grass, 0))).IsTrue();
        await Assert.That(Stands(Blocks.DoublePlant, 2, (Blocks.Grass, 0), (0, 12, 0, Blocks.Stone))).IsFalse();
        await Assert.That(Stands(Blocks.DoublePlant, 8, (Blocks.Grass, 0))).IsFalse();
    }

    [Test]
    public async Task A_cactus_needs_four_free_sides()
    {
        await Assert.That(Stands(Blocks.Cactus, 0, (Blocks.Sand, 0), (1, 11, 0, Blocks.Stone))).IsFalse();
        await Assert.That(Stands(Blocks.Cactus, 0, (Blocks.Sand, 0), (1, 11, 0, Blocks.DeadBush))).IsTrue();
    }

    [Test]
    public async Task A_mushroom_stays_on_stone_under_a_cover_that_is_no_leaf()
    {
        await Assert.That(Stands(Blocks.BrownMushroom, 0, (Blocks.Stone, 0), (0, 20, 0, Blocks.Stone))).IsTrue();
        await Assert.That(Stands(Blocks.BrownMushroom, 0, (Blocks.Stone, 0), (0, 20, 0, Blocks.Leaves))).IsFalse();
    }

    [Test]
    public async Task Sugar_cane_needs_water_beside_its_soil()
    {
        await Assert.That(Stands(Blocks.SugarCane, 0, (Blocks.Sand, 0), (0, 10, 1, Blocks.StationaryWater))).IsTrue();
        await Assert.That(Stands(Blocks.SugarCane, 0, (Blocks.Sand, 0))).IsFalse();
    }
}
