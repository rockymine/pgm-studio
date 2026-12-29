using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>Pieces on flat ground of courses 0 to 9, each a foot of three columns by three with its middle at x 0, z 0.</summary>
public sealed class PlacedCriteriaTests
{
    private static readonly string[] Kinds = [PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.Object, PieceKinds.Chest, PieceKinds.House];

    private static (Space Space, Piece Piece) Standing(string kind, Action<WorldProvenance>? before = null, (string Word, Column At)? region = null, int ground = 20)
    {
        var record = new WorldProvenance();
        record.LayRect(-20, -20, ground, 20, 0, 9);
        before?.Invoke(record);
        var piece = new Piece(new PieceId(kind, "it", 0), new Placement(new Frame((0, 0)), Height.OnGround, Writes.Yield));
        record.List(piece);
        record.LayRect(-1, -1, 1, 1, 10, 12, piece.Id, StampParts.Foot);
        return (new Space(record, Surface: ColumnRect.FromLast(-20, -20, ground, 20).Cells().ToDictionary(cell => cell, _ => 10),
            Regions: region is { } drawn ? new Dictionary<string, Columns> { [drawn.Word] = Columns.Of([drawn.At]) } : null), piece);
    }

    private static string Says((Space Space, Piece Piece) at, Criterion rule) =>
        Judge.Ask(at.Space, rule).SingleOrDefault(judgement => !judgement.Met)?.Raised().Message ?? "met";

    private static IEnumerable<string> Failed((Space Space, Piece Piece) at) =>
        CriteriaCatalogue.AtPlacement(at.Space, at.Piece).Where(judgement => judgement.Criterion.Verdict == Severity.Decline).Select(judgement => judgement.Criterion.Name);

    [Test]
    [Arguments("piece off goal", PlayRegions.Goal, 5)]
    [Arguments("piece off goal marker", PlayRegions.GoalMarker, 10)]
    [Arguments("piece keeps clear", PlayRegions.SpawnGround, 3)]
    [Arguments("piece keeps clear", PlayRegions.WoolGround, 3)]
    [Arguments("piece off door approach", PlayRegions.DoorApproach, 1)]
    [Arguments("piece off kept clear", PlayRegions.KeptClear, 1)]
    public async Task Every_kind_of_piece_a_column_short_of_a_regions_limit_fails_it_and_at_the_limit_does_not(string name, string region, int least)
    {
        foreach (var kind in Kinds)
        {
            var asked = PlacedCriteria.All.Single(row => row.Name == name && row.Subject.Only!.Contains(kind)).AgainstOf(kind)!.Word is var own && kind == PieceKinds.House
                && name.StartsWith("piece off goal", StringComparison.Ordinal) ? own! : region;
            await Assert.That(Failed(Standing(kind, region: (asked, new Column(least, 0))))).IsEquivalentTo([name]);
            await Assert.That(Failed(Standing(kind, region: (asked, new Column(least + 1, 0))))).IsEmpty();
        }
    }

    [Test]
    public async Task A_rule_against_a_list_fails_for_each_piece_in_it_and_names_the_one_that_is_near()
    {
        var rule = PlacedCriteria.PieceKeepsClear with { Against = Other.AnyOf([PlayRegions.SpawnGround, BuildStages.GamePieces, PieceKinds.Spawner]) };
        var region = Standing(PieceKinds.Boulder, region: (PlayRegions.SpawnGround, new Column(3, 0)));
        var staged = Standing(PieceKinds.Boulder, record =>
        {
            var stage = record.Stage;
            record.Stage = BuildStages.GamePieces;
            record.Lay([(3, 0)], 9, 9, new PieceId(PieceKinds.WoolMonument, "other", 0));
            record.Stage = stage;
        });
        var spawner = Standing(PieceKinds.Boulder, record => record.Lay([(3, 0)], 9, 9, new PieceId(PieceKinds.Spawner, "other", 0)));

        await Assert.That(Says(region, rule)).Contains("from spawn ground at (3, 0)");
        await Assert.That(Says(staged, rule)).Contains("woolMonument:other");
        await Assert.That(Says(spawner, rule)).Contains("spawner:other");
    }

    [Test]
    public async Task A_column_two_listed_regions_hold_is_called_by_the_first_one_of_the_list()
    {
        var at = Standing(PieceKinds.Boulder);
        var both = at.Space with { Regions = new Dictionary<string, Columns> { [PlayRegions.WoolGround] = Columns.Of([new Column(3, 0)]), [PlayRegions.SpawnGround] = Columns.Of([new Column(3, 0)]) } };
        var rule = PlacedCriteria.PieceKeepsClear with { Against = Other.AnyOf([PlayRegions.SpawnGround, PlayRegions.WoolGround]) };

        await Assert.That(Says((both, at.Piece), rule)).Contains("from spawn ground at (3, 0)");
    }

    [Test]
    [Arguments(PieceKinds.Tree, PieceKinds.Boulder, 0, new[] { "piece off boulder" })]
    [Arguments(PieceKinds.Tree, PieceKinds.Boulder, 1, new string[0])]
    [Arguments(PieceKinds.Boulder, PieceKinds.Boulder, 0, new[] { "piece off boulder" })]
    [Arguments(PieceKinds.Chest, PieceKinds.Chest, 0, new[] { "piece off chest" })]
    [Arguments(PieceKinds.Object, PieceKinds.Tree, 0, new[] { "piece off tree" })]
    [Arguments(PieceKinds.Tree, PieceKinds.Fluid, 0, new[] { "piece off fluid" })]
    [Arguments(PieceKinds.Boulder, PieceKinds.Fluid, 0, new string[0])]
    [Arguments(PieceKinds.Object, PieceKinds.Fluid, 0, new string[0])]
    [Arguments(PieceKinds.Chest, PieceKinds.Fluid, 0, new[] { "piece off fluid" })]
    [Arguments(PieceKinds.Boulder, PieceKinds.House, 0, new[] { "piece back from house" })]
    [Arguments(PieceKinds.Chest, PieceKinds.House, 1, new[] { "piece back from house" })]
    [Arguments(PieceKinds.Tree, PieceKinds.House, 2, new string[0])]
    [Arguments(PieceKinds.Boulder, PieceKinds.Spawner, 2, new[] { "piece keeps clear" })]
    [Arguments(PieceKinds.Chest, PieceKinds.Enclosure, 2, new[] { "piece keeps clear" })]
    [Arguments(PieceKinds.Tree, PieceKinds.Object, 1, new[] { "tree off object" })]
    [Arguments(PieceKinds.Boulder, PieceKinds.Object, 0, new[] { "piece off object" })]
    [Arguments(PieceKinds.Object, PieceKinds.Object, 1, new string[0])]
    public async Task A_piece_keeps_its_foot_from_each_kind_of_piece(string piece, string kind, int columns, string[] failing) =>
        await Assert.That(Failed(Standing(piece, record => record.Lay([(1 + columns, 0)], 9, 9, new PieceId(kind, "other", 0))))).IsEquivalentTo(failing);

    [Test]
    [Arguments(10, 12, new[] { "piece keeps clear" })]
    [Arguments(13, 14, new string[0])]
    [Arguments(5, 9, new[] { "piece keeps clear" })]
    [Arguments(5, 8, new string[0])]
    public async Task An_enclosure_beside_a_piece_counts_at_its_courses_and_not_under_ground_or_over_its_top(int low, int high, string[] failing) =>
        await Assert.That(Failed(Standing(PieceKinds.Boulder, record => record.Lay([(3, 0)], low, high, new PieceId(PieceKinds.Enclosure, "hall", 0))))).IsEquivalentTo(failing);

    [Test]
    public async Task An_enclosure_with_ground_for_its_roof_counts_as_ground() =>
        await Assert.That(Failed(Standing(PieceKinds.Boulder, record =>
        {
            record.Lay([(3, 0)], 5, 20, new PieceId(PieceKinds.Enclosure, "hall", 0));
            record.Lay([(3, 0)], 21, 21, new PieceId(PieceKinds.Shape, "roof", 0));
        }))).IsEmpty();

    [Test]
    public async Task Every_piece_but_a_tree_keeps_three_blocks_from_a_drawn_object()
    {
        foreach (var kind in Kinds)
        {
            await Assert.That(Failed(Standing(kind, region: (PlayRegions.DrawnObject, new Column(3, 0))))).IsEquivalentTo(kind == PieceKinds.Tree ? Array.Empty<string>() : ["piece off drawn object"]);
            await Assert.That(Failed(Standing(kind, region: (PlayRegions.DrawnObject, new Column(4, 0))))).IsEmpty();
        }
    }

    [Test]
    [Arguments(PieceKinds.Boulder, -1, new string[0])]
    [Arguments(PieceKinds.Boulder, 0, new string[0])]
    [Arguments(PieceKinds.Tree, -1, new[] { "piece back from road" })]
    [Arguments(PieceKinds.Chest, 0, new[] { "piece off paving" })]
    [Arguments(PieceKinds.Chest, -2, new string[0])]
    public async Task A_boulder_may_be_placed_on_a_road_and_a_tree_and_chest_may_not(string kind, int row, string[] failing) =>
        await Assert.That(Failed(Standing(kind, record => record.Road(new PieceId(PieceKinds.Path, "lane", 0), [.. Enumerable.Range(-20, 41).Select(x => (x, row))], 9)))).IsEquivalentTo(failing);

    [Test]
    public async Task A_piece_over_the_edge_of_the_ground_names_the_columns_without_any()
    {
        var at = Standing(PieceKinds.Boulder, ground: 0);
        var fault = CriteriaCatalogue.AtPlacement(at.Space, at.Piece).Single(judgement => judgement.Criterion == PlacedCriteria.PieceOverGround);

        await Assert.That((fault.Measured, fault.Where[0])).IsEqualTo((3, new BlockPlace(1, 10, -1)));
    }

    [Test]
    public async Task A_tree_by_a_road_states_what_was_measured_and_the_least_move_that_clears_it()
    {
        var at = Standing(PieceKinds.Tree, record => record.Road(new PieceId(PieceKinds.Path, "lane", 0), [.. Enumerable.Range(-20, 41).Select(x => (x, -3))], 9));
        var fault = CriteriaCatalogue.AtPlacement(at.Space, at.Piece).Single(judgement => judgement.Criterion == PlacedCriteria.PieceBackFromRoad);

        await Assert.That((fault.Measured, fault.Suggestions![0].Path)).IsEqualTo((2, "dressing.pieces[it]"));
        await Assert.That(fault.Suggestions[0].Says).Contains("1 block south to (0, 1)");
        await Assert.That(fault.Raised().Message).Contains("Cause: the position of tree:it at (0, 0) and of path:lane at (0, -3). Suggested: move ");
    }

    [Test]
    public async Task A_chest_the_game_pieces_lay_is_told_no_move_of_a_piece()
    {
        var at = Standing(PieceKinds.Tree, record =>
        {
            record.Road(new PieceId(PieceKinds.Path, "lane", 0), [.. Enumerable.Range(-20, 41).Select(x => (x, -3))], 9);
            record.Stage = BuildStages.GamePieces;
        });
        var fault = CriteriaCatalogue.AtPlacement(at.Space, at.Piece).Single(judgement => judgement.Criterion == PlacedCriteria.PieceBackFromRoad);

        await Assert.That(fault.Suggestions!).IsEmpty();
        await Assert.That(fault.Raised().Message).EndsWith("No suggestion.");
    }

    [Test]
    public async Task A_chest_at_a_stated_height_has_no_foot_and_is_asked_for_a_block_under_it_alone()
    {
        var (record, world) = (new WorldProvenance(), new Minecraft.Anvil.VoxelWorld());
        record.LayRect(-20, -20, 20, 20, 0, 9);
        record.LayRect(-5, -5, 5, 5, 10, 14, new PieceId(PieceKinds.House, "hut", 0));
        var chest = new Piece(new PieceId(PieceKinds.Chest, "it", 0), new Placement(new Frame((0, 0)), new Height.Absolute(12)));
        record.List(chest);
        record.Lay([(0, 0)], 12, 12, chest.Id, StampParts.Chest);

        await Assert.That(Failed((new Space(record, world), chest))).IsEquivalentTo(["chest on a block"]);
        world.SetBlock(0, 11, 0, Minecraft.Palette.Blocks.Planks);
        await Assert.That(Failed((new Space(record, world), chest))).IsEmpty();
    }

    [Test]
    [Arguments(PieceKinds.Keeper, StampParts.Inside, "keeper on a block")]
    [Arguments(PieceKinds.Spawner, StampParts.Drop, "spawner on a block")]
    public async Task A_keeper_or_spawner_with_air_under_it_is_a_complaint(string kind, string part, string rule)
    {
        var (record, world) = (new WorldProvenance(), new Minecraft.Anvil.VoxelWorld());
        record.LayRect(-20, -20, 20, 20, 0, 9);
        var piece = new Piece(new PieceId(kind, "it", 0), new Placement(new Frame((0, 0)), new Height.Absolute(12)));
        record.List(piece);
        record.Lay([(0, 0)], 12, 12, piece.Id, part);
        var at = (Space: new Space(record, world), Piece: piece);
        IEnumerable<string> Complaints() => CriteriaCatalogue.AtPlacement(at.Space, at.Piece)
            .Where(judgement => !judgement.Met).Select(judgement => judgement.Criterion.Name);

        await Assert.That(Complaints()).Contains(rule);
        world.SetBlock(0, 11, 0, Minecraft.Palette.Blocks.Planks);
        await Assert.That(Complaints()).DoesNotContain(rule);
    }
}
