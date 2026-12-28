using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Chests;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>A house clears its inside and keeps the blocks of other pieces out of it.</summary>
public sealed class InsideTests
{
    private const int Floor = 9;
    private static readonly ColumnRect Walls = ColumnRect.FromLast(4, -4, 14, 4);
    private static readonly PieceId House = new(PieceKinds.House, "mill", 0);
    private static readonly PieceId Oak = new(PieceKinds.Tree, "oak", 0);

    private static (VoxelWorld World, WorldProvenance Record) Standing(int groundTop = Floor)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        var cells = Walls.Grown(20).Cells().ToList();
        Commit.Write(world, record, BuildOperations.Lay, RecordFixtures.Ground,
            [(null, [.. cells.SelectMany(cell => Enumerable.Range(0, groundTop + 1).Select(y => new LaidBlock(cell.X, y, cell.Z, Blocks.Stone, 0)))])]);
        Place(world, record);
        return (world, record);
    }

    private static void Place(VoxelWorld world, WorldProvenance record)
    {
        var stated = new StatedHouse(new BuildingPlan(Walls), Floor, HouseStyle.Wool with { Doorway = HouseStyle.Wool.Doorway with { Door = DoorMaterial.Web } });
        Placer.Place(world, record, HouseRecipe.Build(stated), stated.PlacedBy(), House);
    }

    private static IEnumerable<BlockPlace> Room => Walls.Grown(-1).Cells().Select(cell => new BlockPlace(cell.X, Floor + 1, cell.Z));

    [Test]
    public async Task Ground_a_house_is_sunk_into_is_cut_out_of_its_inside_and_stays_round_it()
    {
        var (world, record) = Standing(Floor + 3);

        await Assert.That(Room.All(at => world.GetBlock(at.X, at.Y, at.Z).Id == Blocks.Air)).IsTrue();
        await Assert.That(record.BlockAt(Walls.MinX - 5, Floor + 3, 0)!.Value.Piece).IsEqualTo(RecordFixtures.Ground);
        await Assert.That(Losses.Of(record).Where(loss => loss.How == Taken.Removed).Select(loss => (loss.Piece, loss.By.Piece)).Distinct())
            .IsEquivalentTo([(RecordFixtures.Ground, House)]);
    }

    [Test]
    public async Task A_block_another_piece_lays_inside_is_taken_back_and_counts_as_lost_to_the_house()
    {
        var (world, record) = Standing();
        var (inside, outside) = (new LaidBlock(9, Floor + 2, 0, Blocks.Leaves, 0), new LaidBlock(0, Floor + 2, 0, Blocks.Leaves, 0));

        Commit.Write(world, record, BuildOperations.Place, Oak, [(null, [inside, outside])]);

        await Assert.That(world.GetBlock(inside.X, inside.Y, inside.Z).Id).IsEqualTo(Blocks.Air);
        await Assert.That(world.GetBlock(outside.X, outside.Y, outside.Z).Id).IsEqualTo(Blocks.Leaves);
        await Assert.That(record.BlocksOf(Oak).Keys).IsEquivalentTo(new Column[] { (0, 0) });
        await Assert.That(Losses.Of(record).Where(loss => loss.Piece == Oak).SelectMany(loss => loss.Blocks)).IsEquivalentTo(new BlockPlace[] { (9, Floor + 2, 0) });
    }

    [Test]
    public async Task What_belongs_to_the_house_stands_inside_it()
    {
        var (world, record) = Standing();
        var chest = new Piece(new PieceId(PieceKinds.Chest, "loot", 0), new Placement(new Frame((9, 0)), new Height.Absolute(Floor + 1)), House);

        Placer.Place(world, record, ChestRecipe.Chest([]), chest);

        await Assert.That(world.GetBlock(9, Floor + 1, 0).Id).IsEqualTo(Blocks.Chest);
        await Assert.That(Contents.Foreign(record, House)).IsEmpty();
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task What_the_match_is_played_with_stands_inside_a_house_laid_before_or_after_it(bool houseFirst)
    {
        var (world, record) = houseFirst ? Standing() : (new VoxelWorld(), new WorldProvenance());
        record.Stage = BuildStages.GamePieces;
        Commit.Write(world, record, BuildOperations.Lay, new PieceId(PieceKinds.IronCube, "iron", 0), [(null, [new LaidBlock(9, Floor + 1, 0, Blocks.IronBlock, 0)])]);
        record.Stage = BuildStages.Populate;
        if (!houseFirst) Place(world, record);

        await Assert.That(world.GetBlock(9, Floor + 1, 0).Id).IsEqualTo(Blocks.IronBlock);
        await Assert.That(world.GetBlock(10, Floor + 1, 0).Id).IsEqualTo(Blocks.Air);
        await Assert.That(Contents.Foreign(record, House)).IsEmpty();
    }

    [Test]
    public async Task A_piece_built_across_a_house_takes_no_chest_and_no_door_out_of_it()
    {
        var (world, record) = Standing();
        Commit.Write(world, record, BuildOperations.Lay, new PieceId(PieceKinds.Chest, "loot", 0), [(null, [new LaidBlock(9, Floor + 1, 0, Blocks.Chest, 2)])], parent: House);
        var doors = record.KeptClearBy(House).SelectMany(column => column.Value.Courses().Select(y => (column.Key.X, y, column.Key.Z))).ToHashSet();
        var before = doors.ToDictionary(at => at, at => world.GetBlock(at.X, at.y, at.Z));

        Commit.Write(world, record, BuildOperations.Lay, new PieceId(PieceKinds.Shape, "ridge", 0),
            [(null, [.. doors.Select(at => new LaidBlock(at.X, at.y, at.Z, Blocks.Stone, 0))])]);

        await Assert.That(doors.All(at => world.GetBlock(at.X, at.y, at.Z) == before[at])).IsTrue();
        await Assert.That(before.Values.Select(block => block.Id).Distinct()).IsEquivalentTo([(int)Blocks.Air, Blocks.Chest, Blocks.Cobweb]);
        await Assert.That(record.BlockAt(9, Floor + 1, 0)!.Value.Piece.Kind).IsEqualTo(PieceKinds.Chest);
    }

    [Test]
    [Arguments(3, true)]
    [Arguments(4, false)]
    public async Task A_boulder_is_not_placed_where_a_house_takes_over_a_third_of_it(int inside, bool placed)
    {
        var (_, record) = Standing();

        var lost = Asking.Loses(record, [Reaching(record, new PieceId(PieceKinds.Boulder, "rock", 0), inside)], [], []);

        await Assert.That(lost is null).IsEqualTo(placed);
        await Assert.That(lost?.Severity ?? Severity.Decline).IsEqualTo(Severity.Decline);
    }

    [Test]
    [Arguments(StampParts.Crown, 6, null, 1)]
    [Arguments(StampParts.Crown, 5, null, 0)]
    [Arguments(StampParts.Trunk, 1, "tree keeps its trunk", 0)]
    public async Task A_house_may_take_most_of_a_trees_crown_and_no_block_of_its_trunk(string part, int inside, string? stopped, int complaints)
    {
        var (world, record) = Standing();
        var (images, remarks) = (new[] { Reaching(record, Oak, inside, part) }, new List<Finding>());

        await Assert.That(Asking.Stops(new Space(record, world), images, [])).IsNull();
        await Assert.That(Asking.Loses(record, images, [], remarks)?.Name).IsEqualTo(stopped);
        await Assert.That(remarks.Count(remark => remark is { Name: "tree keeps its crown", Severity: Severity.Complaint })).IsEqualTo(complaints);
    }

    private static (Piece Piece, BuildStep Step) Reaching(WorldProvenance record, PieceId piece, int inside, string? part = null) =>
        (new Piece(piece, new Placement(new Frame((0, 0)), Height.OnGround, Writes.Yield)), Commit.Step(record, BuildOperations.Place, piece,
            [(part, [.. Enumerable.Range(0, 10).Select(at => new LaidBlock(at < inside ? 6 + at : -at, Floor + 2, 0, Blocks.Leaves, 0))])]));

    [Test]
    public async Task A_house_with_an_open_roof_keeps_the_place_under_the_hole_clear()
    {
        var style = HouseStyle.Wool with { Roof = HouseStyle.Wool.Roof with { Form = RoofForm.Flat, Hole = true } };

        var cleared = HouseStamper.Stamp(new StatedHouse(new BuildingPlan(Walls), Floor, style)).Walk(House)
            .Where(owned => owned.Part.Name == StampParts.Inside).SelectMany(owned => owned.Part.Blocks).ToList();

        await Assert.That(cleared.All(block => block.Id == Blocks.Air)).IsTrue();
        await Assert.That(Room.Except(cleared.Select(block => new BlockPlace(block.X, block.Y, block.Z)))).IsEmpty();
    }
}
