using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using fNbt;
using PgmStudio.Build.Paint;
using PgmStudio.Measures;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

using PgmStudio.Tests;
namespace PgmStudio.Build.Tests;

/// <summary>The one placer: it lays every part of a stamp and files each part by name for its piece.</summary>
public sealed class PlacerTests
{
    private static readonly PieceId Goal = new("destroyable", "d1", 0);

    private static readonly Placement AtOrigin = new(new Frame((0, 0)), new Height.Absolute(0));

    private static Stamp TwoParts() => new(
    [
        StampPart.Of("plate", new ColumnRect(0, 0, 2, 2).Box(4, 4).Blocks(), Blocks.Bedrock),
        StampPart.Of("chest", [(0, 8, 0)], Blocks.Chest),
    ]);

    [Test]
    public async Task A_masked_part_keeps_its_tile_entity_where_its_block_lands_and_stands_inside_its_parent()
    {
        static NbtCompound Tile(int x) => new() { new NbtString("id", "Chest"), new NbtInt("x", x), new NbtInt("y", 0), new NbtInt("z", 0) };
        var (world, record) = (new VoxelWorld(), new WorldProvenance { Stage = BuildStages.Populate });
        var house = new PieceId(PieceKinds.House, "h", 0);
        Commit.Write(world, record, BuildOperations.Place, house, [(StampParts.Inside, [new(0, 4, 0, Blocks.Air, 0), new(1, 4, 0, Blocks.Air, 0), new(2, 4, 0, Blocks.Air, 0)])]);
        world.SetBlock(1, 4, 0, Blocks.Stone);
        var part = new StampPart("shelf", [new(0, 0, 0, Blocks.Chest, 2), new(1, 0, 0, Blocks.Chest, 2)], [Tile(0), Tile(1)])
        {
            Masks = [new PgmStudio.Build.Masks.BlockMask([(Blocks.Air, null)])],
        };
        Placer.Place(world, record, new Stamp([part]), new Piece(new PieceId(PieceKinds.Object, "s", 0), new Placement(default, new Height.Absolute(4)), house));

        await Assert.That(world.GetBlock(0, 4, 0).Id).IsEqualTo(Blocks.Chest);
        await Assert.That(world.GetBlock(1, 4, 0).Id).IsEqualTo(Blocks.Stone);
        await Assert.That(world.Chunks.Values.SelectMany(chunk => chunk.TileEntities).Select(tile => tile.Get<NbtInt>("x")!.Value)).IsEquivalentTo(new[] { 0 });
    }

    [Test]
    public async Task Every_block_of_every_part_is_laid()
    {
        var world = new VoxelWorld();
        Placer.Place(world, new WorldProvenance(), TwoParts(), AtOrigin, Goal);

        await Assert.That(world.GetBlock(1, 4, 1).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(world.GetBlock(0, 8, 0).Id).IsEqualTo(Blocks.Chest);
    }

    [Test]
    public async Task Each_part_is_claimed_by_its_name_at_its_own_courses()
    {
        var record = new WorldProvenance();
        Placer.Place(new VoxelWorld(), record, TwoParts(), AtOrigin, Goal);

        var plate = record.BlocksOf(Goal, "plate");
        var chest = record.BlocksOf(Goal, "chest");
        await Assert.That(plate.Count).IsEqualTo(4);
        await Assert.That(plate[(1, 1)].Highest).IsEqualTo(4);
        await Assert.That(chest.Keys).IsEquivalentTo(new Column[] { (0, 0) });
        await Assert.That(chest[(0, 0)].Lowest).IsEqualTo(8);
    }

    [Test]
    public async Task A_claimed_part_survives_the_record_file()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"placer-{Guid.NewGuid():N}");
        try
        {
            var written = new WorldProvenance();
            Placer.Place(new VoxelWorld(), written, TwoParts(), AtOrigin, Goal);
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.BlocksOf(Goal, "chest").Keys).IsEquivalentTo(new Column[] { (0, 0) });
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_block_is_answered_by_the_part_that_laid_its_course()
    {
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 12);
        Placer.Place(new VoxelWorld(), record, TwoParts(), AtOrigin, Goal);

        await Assert.That(record.BlockAt(0, 12, 0)?.Piece.OfTheGround).IsTrue();
        await Assert.That(record.BlockAt(0, 4, 0)?.Part).IsEqualTo("plate");
        await Assert.That(record.BlockAt(0, 13, 0)).IsNull();
    }

    [Test]
    public async Task A_piece_on_the_ground_stands_level_on_the_highest_ground_under_it()
    {
        var world = new VoxelWorld();
        var ground = new Dictionary<Column, int> { [(10, 10)] = 5, [(11, 10)] = 7, [(10, 11)] = 6, [(11, 11)] = 5 };
        Placer.Place(world, new WorldProvenance().Grounded(ground), new Stamp([StampPart.Of("cube", new ColumnRect(0, 0, 2, 2).Box(0, 0).Blocks(), Blocks.IronBlock)]),
            new Placement(new Frame((10, 10)), Height.OnGround), Goal);

        foreach (var cell in ground.Keys)
            await Assert.That(world.GetBlock(cell.X, 7, cell.Z).Id).IsEqualTo(Blocks.IronBlock);
        await Assert.That(world.GetBlock(10, 6, 10).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_local_height_seats_each_column_on_its_own_ground()
    {
        var world = new VoxelWorld();
        var ground = new Dictionary<Column, int> { [(0, 0)] = 5, [(1, 0)] = 9 };
        Placer.Place(world, new WorldProvenance().Grounded(ground), new Stamp([StampPart.Of("line", [(0, 0, 0), (1, 0, 0)], Blocks.RedstoneWire)]),
            new Placement(new Frame((0, 0)), new Height.Local(0)), Goal);

        await Assert.That(world.GetBlock(0, 5, 0).Id).IsEqualTo(Blocks.RedstoneWire);
        await Assert.That(world.GetBlock(1, 9, 0).Id).IsEqualTo(Blocks.RedstoneWire);
    }

    [Test]
    [Arguments(0)]
    [Arguments(3)]
    public async Task A_piece_placed_at_a_height_difference_measures_that_difference(int difference)
    {
        var ground = new Dictionary<Column, int> { [(10, 10)] = 5, [(11, 10)] = 7, [(10, 11)] = 6, [(11, 11)] = 5 };
        var record = new WorldProvenance().Grounded(ground);
        Placer.Place(new VoxelWorld(), record, new Stamp([StampPart.Of("cube", new ColumnRect(0, 0, 2, 2).Box(0, 1).Blocks(), Blocks.IronBlock)]),
            new Placement(new Frame((10, 10)), new Height.Area(difference)), Goal);

        await Assert.That(HeightDifference.OfPieces(record)[Goal]).IsEqualTo(difference);
    }

    [Test]
    public async Task A_named_layer_keeps_the_ground_under_its_own_surface()
    {
        var world = new VoxelWorld();
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 4);
        record.Lay(0, 0, 10, 12);
        Placer.Place(world, record, new Stamp([StampPart.Of("chest", [(0, 0, 0)], Blocks.Chest)]),
            new Placement(new Frame((0, 0)), Height.OnGround), Goal, below: new Dictionary<Column, int> { [(0, 0)] = 5 });

        await Assert.That(world.GetBlock(0, 5, 0).Id).IsEqualTo(Blocks.Chest);
    }

    [Test]
    public async Task A_turn_moves_the_blocks_about_the_origin_and_turns_what_faces()
    {
        var world = new VoxelWorld();
        Placer.Place(world, new WorldProvenance(), new Stamp([new StampPart("chest", [new(0, 0, -1, Blocks.Chest, BlockGeometry.Fronting(Side.North))])]),
            new Placement(new Frame((5, 5), Turn.Clockwise), new Height.Absolute(3)), Goal);

        await Assert.That(world.GetBlock(6, 3, 5)).IsEqualTo((Blocks.Chest, BlockGeometry.Fronting(Side.East)));
    }

    [Test]
    public async Task A_stamp_reaching_out_of_the_world_is_not_laid()
    {
        var world = new VoxelWorld();
        Placer.Place(world, new WorldProvenance(), TwoParts(), AtOrigin with { Height = new Height.Absolute(VoxelWorld.MaxHeight - 5) }, Goal);

        await Assert.That(world.GetBlock(1, VoxelWorld.MaxHeight - 1, 1).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_recipe_set_into_another_lands_at_its_offset_and_turn_under_its_own_name()
    {
        var record = new WorldProvenance();
        var world = new VoxelWorld();
        var outer = new Stamp([new StampInStamp("arm", new Stamp([StampPart.Of("tip", [(2, 0, 0)], Blocks.Stone)]), new Frame((0, 0), Turn.Clockwise), 3)]);
        Placer.Place(world, record, outer, new Placement(new Frame((10, 10)), new Height.Absolute(0)), Goal);

        var (dx, dz) = Turn.Clockwise.Direction(2, 0);
        await Assert.That(world.GetBlock(10 + dx, 3, 10 + dz).Id).IsEqualTo(Blocks.Stone);
        await Assert.That(record.BlocksOf(Goal, "arm/tip").Keys).IsEquivalentTo(new Column[] { (10 + dx, 10 + dz) });
    }

    [Test]
    public async Task A_recipe_set_in_with_a_piece_of_its_own_is_claimed_for_that_piece()
    {
        var record = new WorldProvenance();
        var inner = new PieceId(PieceKinds.WoolMonument, "spawn:0", 0);
        var outer = new Stamp([
            StampPart.Of("pad", [(0, 0, 0)], Blocks.Wool),
            new StampInStamp(PieceKinds.WoolMonument, new Stamp([StampPart.Of("pedestal", [(0, 0, 0)], Blocks.Bedrock)]), new Frame((2, 0)), 1, inner),
        ]);
        Placer.Place(new VoxelWorld(), record, outer, AtOrigin, Goal);

        await Assert.That(record.BlocksOf(Goal, "pad").Keys).IsEquivalentTo(new Column[] { (0, 0) });
        await Assert.That(record.BlocksOf(inner, "pedestal").Keys).IsEquivalentTo(new Column[] { (2, 0) });
        await Assert.That(record.BlocksOf(Goal, "woolmonument/pedestal")).IsEmpty();
        await Assert.That(record.Pieces).IsEquivalentTo(new[] { new Piece(Goal, AtOrigin), new Piece(inner, new Placement(new Frame((2, 0)), new Height.Absolute(1)), Goal) });
    }

    [Test]
    public async Task A_piece_set_into_a_turned_one_is_listed_where_its_blocks_landed()
    {
        var record = new WorldProvenance();
        var inner = new PieceId(PieceKinds.WoolMonument, "spawn:0", 0);
        var outer = new Stamp([
            StampPart.Of("pad", [(0, 0, 0)], Blocks.Wool),
            new StampInStamp("arm", new Stamp([new StampInStamp(PieceKinds.WoolMonument,
                new Stamp([StampPart.Of("pedestal", [(0, 0, 0)], Blocks.Bedrock)]), new Frame((1, 0)), 2, inner)]), new Frame((2, 0), Turn.Clockwise), 1),
        ]);
        Placer.Place(new VoxelWorld(), record, outer, new Placement(new Frame((10, 10), Turn.Clockwise), new Height.Absolute(5)), Goal);

        var (cell, courses) = record.BlocksOf(inner).Single();
        var listed = record.ChildrenOf(Goal).Single();
        await Assert.That(listed.Placement).IsEqualTo(new Placement(new Frame(cell, Turn.HalfTurn), new Height.Absolute(courses.Lowest)));
    }

    [Test]
    public async Task A_piece_reaching_out_of_the_world_is_not_listed_and_the_record_names_it_with_its_block()
    {
        var record = new WorldProvenance();
        Placer.Place(new VoxelWorld(), record, TwoParts(), AtOrigin with { Height = new Height.Absolute(VoxelWorld.MaxHeight - 5) }, Goal);

        await Assert.That(record.Pieces).IsEmpty();
        await Assert.That(record.Steps).IsEmpty();
        await Assert.That(record.OutsideTheWorld).IsEquivalentTo(new (PieceId, BlockPlace)[] { (Goal, (0, VoxelWorld.MaxHeight + 3, 0)) });
    }

    [Test]
    public async Task The_ground_may_be_read_in_an_earlier_record()
    {
        var world = new VoxelWorld();
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 9);
        var laid = record.After(record.Steps[^1]);
        Placer.Place(world, record, new Stamp([StampPart.Of("floor", [(0, 5, 0), (0, 6, 0), (0, 7, 0), (0, 8, 0), (0, 9, 0)], Blocks.Air)]), AtOrigin, Goal);
        Placer.Place(world, record, new Stamp([StampPart.Of("cube", [(0, 0, 0)], Blocks.IronBlock)]),
            new Placement(new Frame((0, 0)), Height.OnGround), new PieceId(PieceKinds.IronCube, "c", 0), ground: laid);

        await Assert.That(world.GetBlock(0, 10, 0).Id).IsEqualTo(Blocks.IronBlock);
        await Assert.That(world.GetBlock(0, 5, 0).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_piece_that_yields_lays_into_air_and_one_that_wades_into_water_too()
    {
        var stamp = new Stamp([StampPart.Of(StampParts.Rock, [(0, 5, 0), (1, 5, 0), (2, 5, 0)], Blocks.Cobblestone)]);
        async Task Lays(Writes writes, int[] ids)
        {
            var (world, record) = (new VoxelWorld(), new WorldProvenance());
            world.SetBlock(1, 5, 0, Blocks.StationaryWater);
            world.SetBlock(2, 5, 0, Blocks.Stone);
            Placer.Place(world, record, stamp, AtOrigin with { Writes = writes }, Goal);
            await Assert.That(Enumerable.Range(0, 3).Select(x => world.GetBlock(x, 5, 0).Id)).IsEquivalentTo(ids, TUnit.Assertions.Enums.CollectionOrdering.Matching);
            await Assert.That(record.BlocksOf(Goal).Count).IsEqualTo(ids.Count(id => id == Blocks.Cobblestone));
        }
        await Lays(Writes.Yield, [Blocks.Cobblestone, Blocks.StationaryWater, Blocks.Stone]);
        await Lays(Writes.Wade, [Blocks.Cobblestone, Blocks.Cobblestone, Blocks.Stone]);
        await Lays(Writes.Replace, [Blocks.Cobblestone, Blocks.Cobblestone, Blocks.Cobblestone]);
    }

    [Test]
    public async Task A_part_with_a_mask_of_its_own_takes_the_place_of_ground_that_nothing_holds()
    {
        var world = new VoxelWorld();
        for (var x = 0; x < 2; x++) world.SetBlock(x, 5, 0, Blocks.Stone);
        var part = StampPart.Of(StampParts.Bed, [(0, 5, 0), (1, 5, 0)], Blocks.Cobblestone);
        void Place(StampPart laid) => Placer.Place(world, new WorldProvenance(), new Stamp([laid]), new Piece(Goal, AtOrigin with { Writes = Writes.Wade }),
            around: new MaskSurroundings(world, (x, z) => (x, z), at => at.X == 1));

        Place(part);
        await Assert.That(world.GetBlock(0, 5, 0).Id).IsEqualTo(Blocks.Stone);
        Place(part with { Masks = [new UnheldMask()] });

        await Assert.That((world.GetBlock(0, 5, 0).Id, world.GetBlock(1, 5, 0).Id)).IsEqualTo((Blocks.Cobblestone, Blocks.Stone));
    }

    [Test]
    public async Task A_piece_that_yields_leaves_out_what_lies_outside_the_world_and_is_unlisted_where_nothing_lands()
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        var stamp = new Stamp([StampPart.Of(StampParts.Crown, [(0, 0, 0), (0, 1, 0)], Blocks.Leaves)]);
        Placer.Place(world, record, stamp, new Placement(new Frame((0, 0)), new Height.Absolute(VoxelWorld.MaxHeight - 1), Writes.Yield), Goal);
        Placer.Place(world, record, stamp, new Placement(new Frame((0, 0)), new Height.Absolute(VoxelWorld.MaxHeight), Writes.Yield), new PieceId("tree", "t", 0));

        await Assert.That(world.GetBlock(0, VoxelWorld.MaxHeight - 1, 0).Id).IsEqualTo(Blocks.Leaves);
        await Assert.That(record.Pieces.Select(piece => piece.Id)).IsEquivalentTo([Goal]);
    }
}
