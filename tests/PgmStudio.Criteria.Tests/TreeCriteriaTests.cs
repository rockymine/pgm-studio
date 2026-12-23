using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>Trees on flat grass of courses 0 to 9, a trunk of six logs each.</summary>
public sealed class TreeCriteriaTests
{
    private static readonly PieceId Oak = new(PieceKinds.Tree, "oak", 0);

    private static (VoxelWorld World, WorldProvenance Record) Meadow(int ground = Blocks.Grass)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        record.LayRect(-20, -20, 20, 20, 0, 9);
        for (var x = -20; x <= 20; x++)
            for (var z = -20; z <= 20; z++) world.SetBlock(x, 9, z, ground);
        return (world, record);
    }

    private static Piece Tree(PieceId id, int x, int z) => new(id, new Placement(new Frame((x, z)), Height.OnGround, Writes.Yield));

    private static Space With(VoxelWorld world, WorldProvenance record, (string Word, Column At)? region, params Piece[] trees)
    {
        foreach (var tree in trees)
        {
            record.List(tree);
            record.Lay([tree.Placement.Frame.Origin], 10, 15, tree.Id, StampParts.Foot);
        }
        return new Space(record, world, Regions: region is { } drawn
            ? new Dictionary<string, Columns> { [drawn.Word] = Columns.Of([drawn.At]) } : null);
    }

    [Test]
    [Arguments("tree off goal", PlayRegions.Goal, 5)]
    [Arguments("tree off goal marker", PlayRegions.GoalMarker, 10)]
    [Arguments("tree off spawn ground", PlayRegions.SpawnGround, 3)]
    [Arguments("tree off wool ground", PlayRegions.WoolGround, 3)]
    [Arguments("tree off door approach", PlayRegions.DoorApproach, 1)]
    [Arguments("tree off kept clear", PlayRegions.KeptClear, 1)]
    public async Task A_tree_a_column_short_of_a_regions_limit_fails_it_and_one_at_the_limit_does_not(string name, string region, int least)
    {
        foreach (var (columns, failing) in new[] { (least - 1, new[] { name }), (least, Array.Empty<string>()) })
        {
            var (world, record) = Meadow();
            var space = With(world, record, (region, new Column(columns, 0)), Tree(Oak, 0, 0));
            await Assert.That(CriteriaCatalogue.AtPlacement(space, Tree(Oak, 0, 0)).Select(judgement => judgement.Criterion.Name)).IsEquivalentTo(failing);
        }
    }

    [Test]
    [Arguments(PieceKinds.Boulder, 0, new[] { "tree off boulder" })]
    [Arguments(PieceKinds.Boulder, 1, new string[0])]
    [Arguments(PieceKinds.Chest, 0, new[] { "tree off chest" })]
    [Arguments(PieceKinds.Fluid, 0, new[] { "tree off fluid" })]
    [Arguments(PieceKinds.House, 0, new[] { "tree outside house", "tree back from house" })]
    [Arguments(PieceKinds.House, 1, new[] { "tree back from house" })]
    [Arguments(PieceKinds.House, 2, new string[0])]
    [Arguments(PieceKinds.Spawner, 2, new[] { "tree off spawner" })]
    [Arguments(PieceKinds.Enclosure, 2, new[] { "tree off enclosure" })]
    [Arguments(PieceKinds.Schematic, 2, new[] { "tree off schematic" })]
    [Arguments(PieceKinds.Schematic, 3, new string[0])]
    public async Task A_tree_keeps_its_columns_from_each_kind_of_piece(string kind, int columns, string[] failing)
    {
        var (world, record) = Meadow();
        record.Lay(columns, 0, 9, 9, new PieceId(kind, "it", 0));
        var space = With(world, record, null, Tree(Oak, 0, 0));

        await Assert.That(CriteriaCatalogue.AtPlacement(space, Tree(Oak, 0, 0)).Select(judgement => judgement.Criterion.Name)).IsEquivalentTo(failing);
    }

    [Test]
    public async Task A_tree_by_a_road_states_what_was_measured_and_the_least_move_that_clears_it()
    {
        var (world, record) = Meadow();
        record.Road(new PieceId(PieceKinds.Stroke, "lane", 0), [.. Enumerable.Range(-20, 41).Select(x => (x, 0))], 9);
        var space = With(world, record, null, Tree(Oak, 4, 2));

        var fault = CriteriaCatalogue.AtPlacement(space, Tree(Oak, 4, 2)).Single();

        await Assert.That((fault.Criterion.Name, fault.Measured, fault.Subject)).IsEqualTo(("tree back from road", 2, new Subject(Oak, StampParts.Foot)));
        await Assert.That(fault.Edit!.Path).IsEqualTo("dressing.props[oak]");
        await Assert.That(fault.Edit.Says).Contains("1 block south to (4, 3)");
    }

    [Test]
    public async Task Two_trees_sharing_a_face_are_each_named_with_where_they_meet_and_two_at_a_corner_are_not()
    {
        var (world, record) = Meadow();
        var (ash, elm) = (new PieceId(PieceKinds.Tree, "ash", 0), new PieceId(PieceKinds.Tree, "elm", 0));
        var space = With(world, record, null, Tree(Oak, 0, 0), Tree(ash, 1, 0), Tree(elm, 2, 1));

        var faults = Failing.Of(space, TreeCriteria.All);

        await Assert.That(faults.Select(fault => (fault.Criterion.Name, fault.Subject.Thing().Unit, fault.Where[0])))
            .IsEquivalentTo(new (string, string, BlockPlace)[] { ("trees apart", "oak", (1, 10, 0)), ("trees apart", "ash", (0, 10, 0)) });
    }

    [Test]
    [Arguments(Blocks.Grass, new string[0])]
    [Arguments(Blocks.Stone, new[] { "tree on soil" })]
    public async Task A_tree_whose_own_column_holds_only_a_bough_is_read_by_the_ground_under_it(int ground, string[] failing)
    {
        var (world, record) = Meadow(ground);
        record.List(Tree(Oak, 0, 0));
        record.Lay(0, 0, 13, 15, Oak);
        record.Lay(1, 0, 10, 15, Oak, StampParts.Foot);

        await Assert.That(Failing.Of(new Space(record, world), TreeCriteria.All).Select(fault => fault.Criterion.Name)).IsEquivalentTo(failing);
    }

    [Test]
    public async Task The_images_of_one_tree_failing_alike_are_one_fault_on_the_finished_map()
    {
        var (world, record) = Meadow(Blocks.Stone);
        var space = With(world, record, null, Tree(Oak, 5, 5), Tree(Oak.At(1), -6, -6));

        await Assert.That(Failing.Of(space, TreeCriteria.All).Select(fault => fault.Criterion.Name)).IsEquivalentTo(["tree on soil"]);
    }

    [Test]
    [Arguments(6, true)]
    [Arguments(8, false)]
    public async Task A_rim_of_stone_beside_a_tree_among_soil_does_not_count(int land, bool met)
    {
        var (world, record) = Meadow(Blocks.Stone);
        for (var z = 4; z <= 6; z++) world.SetBlock(4, 9, z, Blocks.Grass);
        var surface = Enumerable.Range(0, land + 1).SelectMany(x => Enumerable.Range(0, 11).Select(z => new Column(x, z))).ToDictionary(cell => cell, _ => 10);
        var space = With(world, record, null, Tree(Oak, 5, 5)) with { Surface = surface };

        await Assert.That(CriteriaCatalogue.Judge(space, TreeCriteria.TreeOnSoil).Single().Met).IsEqualTo(met);
    }

    [Test]
    [Arguments(4, true)]
    [Arguments(3, false)]
    public async Task A_tree_stands_among_soil_where_half_the_ground_round_its_foot_is_soil(int soil, bool met)
    {
        var (world, record) = Meadow(Blocks.Stone);
        foreach (var (x, z) in Column.Steps(Neighbours.Eight).Take(soil)) world.SetBlock(5 + x, 9, 5 + z, Blocks.Dirt, 2);
        var space = With(world, record, null, Tree(Oak, 5, 5));

        await Assert.That(CriteriaCatalogue.Judge(space, TreeCriteria.TreeOnSoil).Single().Met).IsEqualTo(met);
    }

    [Test]
    public async Task Snow_over_the_soil_round_a_tree_is_no_fault()
    {
        var (world, record) = Meadow();
        foreach (var (x, z) in Column.Steps(Neighbours.Eight)) world.SetBlock(5 + x, 10, 5 + z, Blocks.SnowBlock);

        await Assert.That(CriteriaCatalogue.Judge(With(world, record, null, Tree(Oak, 5, 5)), TreeCriteria.TreeOnSoil).Single().Met).IsTrue();
    }

    [Test]
    public async Task A_tree_clear_of_everything_meets_each_criterion_once_and_none_whose_regions_are_not_drawn()
    {
        var (world, record) = Meadow();
        var bare = With(world, record, null, Tree(Oak, 5, 5), Tree(Oak.At(1), -6, -6));

        var judged = CriteriaCatalogue.Judge(bare, TreeCriteria.All);
        await Assert.That(judged.Select(judgement => judgement.Criterion)).IsEquivalentTo(
            TreeCriteria.All.Where(criterion => Array.IndexOf(PlayRegions.All, criterion.Against?.Word) < 0));

        var drawn = CriteriaCatalogue.Judge(bare with { Regions = new Dictionary<string, Columns>() }, TreeCriteria.All);
        await Assert.That(drawn.Where(judgement => judgement.Met).Select(judgement => judgement.Criterion)).IsEquivalentTo(TreeCriteria.All);
    }
}
