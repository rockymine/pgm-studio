using PgmStudio.Build.Render;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Tests.Render;

/// <summary>What the walk from a spawn says of each patch of ground: on foot, with blocks, or not at all.</summary>
public sealed class GroundReachTests
{
    private static Space Board(VoxelWorld world, IEnumerable<Column>? granted = null, bool spawn = true)
    {
        var spans = WorldColumns.Of(world).SelectMany(column => column.Runs.Select(run => (column.X, column.Z, run.YBottom, run.YTopCourse)));
        var intent = new MapIntent { Spawns = spawn ? [new SpawnIntent { Id = "red", Team = "red", X = 0.5, Z = 0.5, Height = new Height.Absolute(6) }] : [] };
        return new Space(new WorldProvenance(), world, WalkGround.OfBuilt(spans, [], granted ?? []), Standing: Standing.Stated(intent));
    }

    private static VoxelWorld Floors(params (ColumnRect Cells, int Y)[] floors)
    {
        var world = new VoxelWorld();
        foreach (var (cells, y) in floors)
            foreach (var cell in cells.Cells()) world.SetBlock(cell.X, y, cell.Z, Blocks.Stone);
        return world;
    }

    private static readonly ColumnRect Main = new(0, 0, 21, 5), Island = new(40, 0, 45, 3), Gap = new(21, 0, 40, 3);

    [Test]
    public async Task An_island_nothing_reaches_is_not_reached_at_all()
    {
        var read = GroundReach.Read(Board(Floors((Main, 5), (Island, 5))), markers: [])!;

        await Assert.That((read.OnFoot, read.WithBlocks, read.NotAtAll)).IsEqualTo((105, 0, 15));
        await Assert.That(read.Unreached).IsEquivalentTo([new GroundReach.Patch(15, Island, 6, null, "no-build-zone")]);
        await Assert.That(read.Built).IsEmpty();
        await Assert.That((read.Columns[(0, 0)], read.Columns[(40, 0)])).IsEqualTo(((int?)0, (int?)null));
    }

    [Test]
    public async Task Void_open_to_bridging_makes_the_island_reached_with_blocks()
    {
        var read = GroundReach.Read(Board(Floors((Main, 5), (Island, 5)), Gap.Cells()), markers: [])!;

        await Assert.That(read.Unreached).IsEmpty();
        await Assert.That(read.Built.Single().Bounds).IsEqualTo(Island);
        await Assert.That(read.Built.Single().Blocks).IsEqualTo(Gap.Width);
        await Assert.That(read.Bridged.Count).IsEqualTo(Gap.Area);
    }

    [Test]
    public async Task A_roof_is_reached_with_blocks_and_not_on_foot()
    {
        var roof = new ColumnRect(8, 1, 11, 4);
        var world = Floors((Main, 5), (roof, 12));
        for (var y = 6; y < 12; y++) foreach (var cell in roof.Cells()) world.SetBlock(cell.X, y, cell.Z, Blocks.Stone);

        var read = GroundReach.Read(Board(world), markers: [])!;

        await Assert.That(read.Built.Single().Bounds).IsEqualTo(roof);
        await Assert.That(read.Built.Single().Blocks!.Value).IsGreaterThan(0);
        await Assert.That(read.NotAtAll).IsEqualTo(0);
    }

    [Test]
    public async Task A_deck_walked_onto_over_a_passage_is_ground_on_foot()
    {
        var deck = new ColumnRect(8, 0, 14, 5);
        var ramp = Enumerable.Range(0, 7).Select(step => (new ColumnRect(1 + step, 4, 2 + step, 5), 5 + step));
        var read = GroundReach.Read(Board(Floors([(Main, 5), (deck, 12), .. ramp])), markers: [])!;

        await Assert.That(read.Built).IsEmpty();
        await Assert.That(read.Unreached).IsEmpty();
        await Assert.That(read.OnFoot).IsGreaterThan(Main.Area).Because("the deck and the passage under it are two places of one column");
    }

    [Test]
    public async Task Ground_over_the_ceiling_is_named_for_it()
    {
        var space = Board(Floors((Main, 5), (Island, 90)));

        await Assert.That(GroundReach.Read(space, [], maxBuildHeight: 64)!.Unreached.Single().Reason).IsEqualTo("above-ceiling");
        await Assert.That(GroundReach.Read(space, [])!.Unreached.Single().Reason).IsEqualTo("no-build-zone");
    }

    [Test]
    public async Task A_goal_no_walk_reaches_is_cut_off_and_its_patch_is_left_to_the_criterion()
    {
        GroundReach.Marker near = new(BlockCuboid.FromLast(3, 6, 2, 3, 7, 2), "spawn"), far = new(BlockCuboid.FromLast(42, 6, 1, 42, 7, 1), "goal");
        var read = GroundReach.Read(Board(Floors((Main, 5), (Island, 5))), [near, far])!;

        await Assert.That(read.CutOff).IsEquivalentTo([far]);
        await Assert.That(read.Unreached).IsEmpty();
        await Assert.That(read.NotAtAll).IsEqualTo(15);
        await Assert.That(read.Held.Single().Patch.Cells).IsEqualTo(15);
        await Assert.That(read.Held.Single().Labels).IsEquivalentTo(["goal"]);
        await Assert.That(ReachText.Render(read, null)).Contains("15 places on 1 patch(es)");
    }

    [Test]
    public async Task Blocks_counted_over_the_ceiling_are_said_to_be_placed_below_it_or_broken_out()
    {
        var read = GroundReach.Read(Board(Floors((Main, 5), (Island, 12)), Gap.Cells()), markers: [], maxBuildHeight: 10)!;

        await Assert.That(read.Built.Single().Reason).IsEqualTo("above-ceiling");
        await Assert.That(ReachText.Render(read, 10)).Contains("placed below it or broken out of a face");
    }

    [Test]
    public async Task Ground_with_no_room_over_it_is_told_apart()
    {
        var world = Floors((Main, 5));
        world.SetBlock(20, 6, 0, Blocks.Log);
        world.SetBlock(20, 7, 0, Blocks.Log);
        var ground = WalkGround.OfBuilt(Main.Cells().Select(cell => (cell.X, cell.Z, 5, 5)), [(20, 0, 6, 7)], []);

        var read = GroundReach.Read(Board(world) with { Ground = ground }, markers: [])!;

        await Assert.That(read.NoRoom).IsEquivalentTo([new Column(20, 0)]);
    }

    [Test]
    public async Task A_board_without_a_spawn_on_ground_has_no_answer()
        => await Assert.That(GroundReach.Read(Board(Floors((Main, 5)), spawn: false), markers: [])).IsNull();

    [Test]
    public async Task The_text_says_each_answer_and_names_no_fault()
    {
        var read = GroundReach.Read(Board(Floors((Main, 5), (Island, 5), (new ColumnRect(0, 10, 3, 13), 5)), new ColumnRect(0, 5, 3, 10).Cells()), markers: [])!;
        var text = ReachText.Render(read, maxBuildHeight: null);

        await Assert.That(text).Contains("105 on foot · 9 with blocks · 15 not at all");
        await Assert.That(text).Contains("x 40..44, z 0..2");
        await Assert.That(text).Contains("x 0..2, z 10..12");
        await Assert.That(text).Contains("None of this is a fault");
    }

    [Test]
    public async Task A_board_walked_everywhere_says_so()
        => await Assert.That(ReachText.Render(GroundReach.Read(Board(Floors((Main, 5))), markers: [])!, null)).Contains("not at all: no patch");
}
