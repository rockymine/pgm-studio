using PgmStudio.Build.Render;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Tests.Render;

/// <summary>The traversability stage image: navigable columns (ground + two blocks headroom, or a void column
/// the map's own buildable-region wiring makes bridgeable) split into connected components.</summary>
public sealed class GroundReachTests
{
    /// <summary><b>A building is not walked over.</b> A roof carries two clear blocks of headroom like any
    /// other surface, so before the rise bound the flood climbed the wall and the route ran across the
    /// building — a road blocked by a house read as one whole component, which is the direction that looks
    /// like an improvement. Past <see cref="Step.MaxSlope"/> a face is something a player goes round.</summary>
    [Test]
    public async Task A_building_standing_across_a_road_splits_the_walk()
    {
        var world = new VoxelWorld();
        // A road nine cells long, one cell wide.
        for (var x = 0; x <= 8; x++) world.SetBlock(x, 5, 0, Blocks.Stone);

        // A solid block of building standing on the middle of it, seven courses tall — a rise of seven over
        // the road on each side, past the bound.
        for (var y = 6; y <= 12; y++)
            for (var x = 3; x <= 5; x++)
                world.SetBlock(x, y, 0, Blocks.Stone);

        var result = GroundReach.Read(AnvilRegion.FromWorld(world), markers: []);

        await Assert.That(result).IsNotNull();
        await Assert.That(result!.ComponentCount).IsEqualTo(3)
            .Because("the road either side of the building, and the roof, are three separate places");
    }

    /// <summary>A rise inside the bound is ground: a bank, a ramp or a flight of steps still joins what it
    /// climbs between, so the bound separates a wall from a slope rather than flattening every step.</summary>
    [Test]
    public async Task A_bank_within_the_bound_still_joins_what_it_climbs_between()
    {
        var world = new VoxelWorld();
        for (var x = 0; x <= 3; x++) world.SetBlock(x, 5, 0, Blocks.Stone);
        for (var x = 4; x <= 8; x++) world.SetBlock(x, 10, 0, Blocks.Stone);   // a rise of five, at the bound

        var result = GroundReach.Read(AnvilRegion.FromWorld(world), markers: []);

        await Assert.That(result!.ComponentCount).IsEqualTo(1)
            .Because("five blocks is the tallest rise that is still ground");
    }

    [Test]
    public async Task Two_platforms_with_no_ground_between_them_are_separate_components()
    {
        var world = new VoxelWorld();
        for (var x = 0; x <= 1; x++)
            for (var z = 0; z <= 1; z++)
                world.SetBlock(x, 5, z, Blocks.Stone);
        for (var x = 5; x <= 6; x++)
            for (var z = 0; z <= 1; z++)
                world.SetBlock(x, 5, z, Blocks.Stone);
        // x = 2..4 stays void: nothing joins the two platforms.

        var result = GroundReach.Read(AnvilRegion.FromWorld(world), markers: []);

        await Assert.That(result).IsNotNull();
        await Assert.That(result!.ComponentCount).IsEqualTo(2);
        await Assert.That(result.NavigableCount).IsEqualTo(8);
    }

    /// <summary>The columns are named by the stretch they stand on, and a goal off the largest stretch is cut off.</summary>
    [Test]
    public async Task A_goal_on_the_smaller_platform_is_cut_off()
    {
        var world = TwoPlatforms();
        world.SetBlock(0, 5, 2, Blocks.Stone);                // the west platform is the larger one
        GroundReach.Marker near = new(new BlockCuboid(0, 6, 0, 1, 7, 1), "spawn"), far = new(new BlockCuboid(6, 6, 1, 7, 7, 2), "goal");

        var result = GroundReach.Read(AnvilRegion.FromWorld(world), [near, far])!;

        await Assert.That(result.CutOff).IsEquivalentTo([far]);
        await Assert.That(result.Stretches.Select(stretch => stretch.Count)).IsEquivalentTo([5, 4, 0]);
        await Assert.That(result.Stretches[1]).Contains((6, 1));
    }

    [Test]
    public async Task A_bridge_of_ground_joins_two_platforms_into_one_component()
    {
        var world = new VoxelWorld();
        for (var x = 0; x <= 6; x++)
            world.SetBlock(x, 5, 0, Blocks.Stone);   // one continuous run

        var result = GroundReach.Read(AnvilRegion.FromWorld(world), markers: []);

        await Assert.That(result).IsNotNull();
        await Assert.That(result!.ComponentCount).IsEqualTo(1);
    }

    [Test]
    public async Task Ground_with_something_standing_directly_on_it_is_not_navigable()
    {
        var world = new VoxelWorld();
        world.SetBlock(0, 5, 0, Blocks.Stone);
        world.SetBlock(0, 6, 0, Blocks.Log);   // a trunk stood right on the ground blocks the headroom above it

        var result = GroundReach.Read(AnvilRegion.FromWorld(world), markers: []);

        // Ground is found (the stone the trunk stands on), but the headroom check reads the trunk itself —
        // stepped past to find the ground, not stepped past again to clear the two cells above it — so the
        // column reads as blocked rather than navigable.
        await Assert.That(result).IsNotNull();
        await Assert.That(result!.NavigableCount).IsEqualTo(0);
    }

    // The two platforms from the tests above (x=0..1 and x=5..6, z=0..1), with the same x=2..4 void gap.
    private static VoxelWorld TwoPlatforms()
    {
        var world = new VoxelWorld();
        for (var x = 0; x <= 1; x++)
            for (var z = 0; z <= 1; z++)
                world.SetBlock(x, 5, z, Blocks.Stone);
        for (var x = 5; x <= 6; x++)
            for (var z = 0; z <= 1; z++)
                world.SetBlock(x, 5, z, Blocks.Stone);
        return world;
    }

    /// <summary>The columns x 2..4, z <paramref name="minZ"/>..<paramref name="maxZ"/> — the gap between the
    /// two platforms, or part of it.</summary>
    private static HashSet<(int X, int Z)> Gap(int minZ = 0, int maxZ = 1)
    {
        var cells = new HashSet<(int X, int Z)>();
        for (var x = 2; x <= 4; x++)
            for (var z = minZ; z <= maxZ; z++)
                cells.Add((x, z));
        return cells;
    }

    /// <summary><b>Exactly the void columns handed in are bridged.</b> Which columns a board opens to
    /// bridging is the caller's answer, so the read bridges the handed gap and nothing past it, and a
    /// handed column that already has ground keeps its own reading.</summary>
    [Test]
    public async Task The_read_bridges_exactly_the_void_columns_it_is_handed()
    {
        var handed = Gap();
        handed.Add((0, 0));                                   // ground: stays ground

        var result = GroundReach.Read(AnvilRegion.FromWorld(TwoPlatforms()), markers: [], handed);

        await Assert.That(result).IsNotNull();
        await Assert.That(result!.BridgeableCount).IsEqualTo(6);
        await Assert.That(result.ComponentCount).IsEqualTo(1);
    }

    /// <summary>A handed set covering only one row of the gap still joins the platforms, and bridges only
    /// that row.</summary>
    [Test]
    public async Task A_partial_bridge_is_read_as_the_part_handed()
    {
        var result = GroundReach.Read(
            AnvilRegion.FromWorld(TwoPlatforms()), markers: [], Gap(minZ: 0, maxZ: 0));

        await Assert.That(result).IsNotNull();
        await Assert.That(result!.BridgeableCount).IsEqualTo(3);
        await Assert.That(result.ComponentCount).IsEqualTo(1);
    }
}
