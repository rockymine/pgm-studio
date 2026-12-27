using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>A room on its ground: the stone that levels it and the house it carries.</summary>
public sealed class RoomOnItsGroundTests
{
    private static readonly ColumnRect Walls = new(2, 2, 6, 6);

    private static readonly PieceId Room = new(PieceKinds.House, "woolRoom:wool", 0);

    private static Dictionary<Column, int> Slope() => new ColumnRect(0, 0, 20, 11).Cells().ToDictionary(cell => cell, cell => 10 + cell.Z);

    private static Piece Stated(IReadOnlyList<ColumnRect> plan, StatedHouse? house = null, bool levels = true)
    {
        var frame = new Frame(plan.Aggregate((all, rect) => all.Around(rect)).Centre);
        return new Piece(Room, new Placement(frame, Height.OnGround), Settings: new RoomSettings([.. plan.Select(frame.ToLocal)], 8, house, levels));
    }

    private static (VoxelWorld World, Piece Laid) Lay(IReadOnlyDictionary<Column, int> tops, Piece room, int from = 0)
    {
        var world = new VoxelWorld();
        foreach (var (cell, top) in tops)
            for (var y = from; y < top; y++) world.SetBlock(cell.X, y, cell.Z, Blocks.Stone);
        var read = SiteReadings.RoomOn(tops, room);
        var laid = room with { Placement = read.At! };
        Placer.Place(world, new WorldProvenance(), RecipeCatalogue.Build(room, read.Settings), laid);
        return (world, laid);
    }

    [Test]
    public async Task Sloping_ground_is_level_under_the_walls_and_untouched_beside_them()
    {
        var (world, laid) = Lay(Slope(), Stated([Walls]));

        await Assert.That(laid.Placement.Height).IsEqualTo(new Height.Absolute(14)).Because("the floor lies flush with the highest column under the walls");
        foreach (var cell in Walls.Cells())
        {
            await Assert.That(world.GetBlock(cell.X, 14, cell.Z).Id).IsEqualTo(Blocks.Stone);
            await Assert.That(world.GetBlock(cell.X, 15, cell.Z).Id).IsEqualTo(Blocks.Air);
        }
        await Assert.That(world.GetBlock(6, 14, 2).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task Each_wing_is_levelled_to_its_own_highest_ground_and_the_paint_is_told_so()
    {
        var wing = new ColumnRect(6, 6, 9, 9);
        var room = Stated([Walls, wing]);
        var (world, _) = Lay(Slope(), room);

        await Assert.That(world.GetBlock(7, 17, 6).Id).IsEqualTo(Blocks.Stone).Because("the wing's highest column is filled to 18");
        await Assert.That(world.GetBlock(3, 15, 2).Id).IsEqualTo(Blocks.Air);
        await Assert.That(SiteReadings.LevelledBy(Slope(), room))
            .IsEquivalentTo(Walls.Cells().Select(cell => KeyValuePair.Create(cell, 15)).Concat(wing.Cells().Select(cell => KeyValuePair.Create(cell, 18))));
    }

    [Test]
    public async Task A_column_without_ground_gets_no_stone_and_no_level()
    {
        var tops = Slope();
        tops.Remove((3, 3));
        var room = Stated([Walls]);
        var (world, _) = Lay(tops, room);

        await Assert.That(Enumerable.Range(0, 20).All(y => world.GetBlock(3, y, 3).Id == Blocks.Air)).IsTrue();
        await Assert.That(SiteReadings.LevelledBy(tops, room).ContainsKey((3, 3))).IsFalse();
    }

    [Test]
    public async Task Ground_that_floats_keeps_the_void_under_it()
    {
        var (world, _) = Lay(Slope(), Stated([Walls]), from: 5);

        await Assert.That(world.GetBlock(3, 5, 3).Id).IsEqualTo(Blocks.Stone);
        await Assert.That(world.GetBlock(3, 4, 3).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_room_that_levels_no_ground_leaves_the_slope_under_it()
    {
        var (world, _) = Lay(Slope(), Stated([Walls], levels: false));

        await Assert.That(world.GetBlock(3, 13, 2).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task The_house_of_a_room_stands_on_its_floor_with_the_wings_joined_to_it()
    {
        var (room, wing) = (new ColumnRect(2, 2, 10, 10), new ColumnRect(10, 4, 14, 8));
        var tops = Slope();
        VoxelWorld Built(params ColumnRect[] plan) =>
            Lay(tops, Stated(plan, new StatedHouse(new BuildingPlan([.. plan.Select(rect => new Wing(rect))]), 0, HouseStyle.Spawn))).World;

        await Assert.That(Built(room).GetBlock(13, 20, 6).Id).IsEqualTo(Blocks.Air);
        await Assert.That(Built(room, wing).GetBlock(13, 20, 6).Id).IsNotEqualTo(Blocks.Air).Because("the far wall of the wing stands");
    }

    [Test]
    public async Task A_pad_is_a_piece_of_its_own_and_measured_as_part_of_its_room()
    {
        var record = new WorldProvenance();
        var stated = new PieceId(PieceKinds.WoolRoom, "wool", 0);
        var pad = stated with { Kind = PieceKinds.WoolSpawn };
        record.LayRect(0, 0, 4, 4, 9, 9, stated);
        record.LayPad(stated, 2, 2, 2, 2, 9);

        await Assert.That(record.BlockAt(2, 9, 2)!.Value.Piece).IsEqualTo(pad);
        await Assert.That(record.WholePieceOf(pad)).IsEqualTo(Room);
        await Assert.That(record.WholePieceOf(Room)).IsEqualTo(Room);
        await Assert.That(record.BlocksOf(Room).ContainsKey((2, 2))).IsFalse();
        await Assert.That(record.WholeOf(Room).Count).IsEqualTo(25);
    }
}
