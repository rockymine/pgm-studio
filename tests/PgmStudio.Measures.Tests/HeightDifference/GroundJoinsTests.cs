using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Measures.Tests;

public sealed class GroundJoinsTests
{
    private const int Low = 10, High = 18, Foot = 4;

    [Test]
    [Arguments(Low, Blocks.RedstoneWire)]
    [Arguments(Low, Blocks.TallGrass)]
    [Arguments(Low + 4, Blocks.Stone)]
    public async Task What_a_player_passes_or_what_hangs_over_the_foot_of_a_cliff_hides_no_lip(int course, int block)
    {
        var (world, surface) = Cliff();
        for (var z = 0; z < 10; z++) world.SetBlock(Foot, course, z, block);

        var lips = GroundJoins.Lips(GroundJoins.Ground(world, surface));

        await Assert.That(lips.Keys).IsEquivalentTo(Enumerable.Range(0, 10).Select(z => new Column(Foot + 1, z)));
        await Assert.That(lips.Values.All(drop => drop == High - Low)).IsTrue();
    }

    [Test]
    public async Task A_column_with_a_solid_block_or_water_on_its_ground_is_no_place_to_stand()
    {
        var (world, surface) = Cliff();
        world.SetBlock(0, Low, 0, Blocks.Stone);
        world.SetBlock(1, Low, 0, Blocks.StationaryWater);

        await Assert.That(surface.Keys.Except(GroundJoins.Ground(world, surface).Keys)).IsEquivalentTo(new Column[] { (0, 0), (1, 0) });
    }

    [Test]
    [Arguments(Blocks.Air)]
    [Arguments(Blocks.StationaryWater)]
    public async Task A_column_whose_stated_top_is_dug_away_or_water_is_no_place_to_stand(int block)
    {
        var (world, surface) = Cliff();
        world.SetBlock(0, Low - 1, 0, block);

        await Assert.That(GroundJoins.Ground(world, surface).ContainsKey((0, 0))).IsFalse();
    }

    private static (VoxelWorld World, Dictionary<Column, int> Surface) Cliff()
    {
        var world = new VoxelWorld();
        var surface = Enumerable.Range(0, 100).ToDictionary(at => new Column(at % 10, at / 10), at => at % 10 <= Foot ? Low : High);
        foreach (var ((x, z), top) in surface)
            for (var y = 0; y < top; y++) world.SetBlock(x, y, z, Blocks.Stone);
        return (world, surface);
    }
}
