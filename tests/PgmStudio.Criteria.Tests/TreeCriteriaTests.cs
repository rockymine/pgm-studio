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
    public async Task Two_trees_sharing_a_face_are_each_named_with_where_they_meet_and_two_at_a_corner_are_not()
    {
        var (world, record) = Meadow();
        var (ash, elm) = (new PieceId(PieceKinds.Tree, "ash", 0), new PieceId(PieceKinds.Tree, "elm", 0));
        var space = With(world, record, null, Tree(Oak, 0, 0), Tree(ash, 1, 0), Tree(elm, 2, 1));

        var faults = Failing.Of(space, TreeCriteria.All);

        await Assert.That(faults.Select(fault => (fault.Criterion.Name, fault.Subject.OnePiece().Unit, fault.Where[0])))
            .IsEquivalentTo(new (string, string, BlockPlace)[] { ("trees apart", "oak", (1, 10, 0)), ("trees apart", "ash", (0, 10, 0)) });
    }

    [Test]
    public async Task Two_trees_that_meet_are_told_the_shortest_move_that_parts_them()
    {
        var (world, record) = Meadow();
        var ash = new PieceId(PieceKinds.Tree, "ash", 0);
        record.Lay(ColumnRect.FromLast(-3, -5, 1, 5).Cells(), 12, 13, Oak);
        var space = With(world, record, null, Tree(Oak, 0, 0), Tree(ash, 2, 0));

        var fault = Failing.Of(space, [TreeCriteria.TreesApart]).Single(fault => fault.Subject.OnePiece() == ash);

        await Assert.That(fault.Says).IsEqualTo("it meets tree:oak#0 there, and stands clear of every tree 1 block further east");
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
    public async Task A_tree_on_bare_ground_is_told_no_move_measured_by_distance_alone()
    {
        var (world, record) = Meadow(Blocks.Stone);
        var judged = CriteriaCatalogue.Judge(With(world, record, null, Tree(Oak, 5, 5)), TreeCriteria.TreeOnSoil).Single();

        await Assert.That((judged.Met, judged.Edit)).IsEqualTo((false, null));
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
