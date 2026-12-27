using PgmStudio.Build.Masks;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using TUnit.Assertions.Enums;

namespace PgmStudio.Build.Tests;

/// <summary>What each mask holds on.</summary>
public sealed class MaskTests
{
    private static MaskPosition At(int top = 20, int depth = 0, int? slope = 0, int below = Blocks.Grass, int data = 0) =>
        new((3, 4), (3, 4), top, depth, slope, There: (Blocks.Stone, 0), Below: (below, data));

    [Test]
    public async Task A_span_of_degrees_and_one_of_heights_take_both_ends()
    {
        var slope = new SlopeMask(10, 30);
        await Assert.That(new[] { 9, 10, 30, 31 }.Select(degrees => slope.Holds(At(slope: degrees))))
            .IsEquivalentTo([false, true, true, false], CollectionOrdering.Matching);
        var height = new HeightMask(15, 25);
        await Assert.That(new[] { 14, 15, 25, 26 }.Select(top => height.Holds(At(top)))).IsEquivalentTo([false, true, true, false], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_slope_nobody_read_never_passes_a_slope_mask()
    {
        await Assert.That(new SlopeMask(To: 90).Holds(At(slope: null))).IsFalse();
        await Assert.That(new SlopeMask().Holds(At(slope: null))).IsTrue();
    }

    [Test]
    public async Task A_depth_takes_that_many_courses_from_the_top()
    {
        var depth = new DepthMask(To: 2);
        await Assert.That(new[] { 0, 1, 2 }.Select(under => depth.Holds(At(depth: under)))).IsEquivalentTo([true, true, false], CollectionOrdering.Matching);
        await Assert.That(new[] { 0, 1, 2, 3 }.Select(under => new DepthMask(2, 3).Holds(At(depth: under)))).IsEquivalentTo([false, true, true, false], CollectionOrdering.Matching);
        await Assert.That(new HeightMask(To: 18).Holds(At(top: 20, depth: 2))).IsTrue();
    }

    [Test]
    public async Task A_block_mask_reads_the_block_it_is_told_to_and_its_data_where_stated()
    {
        await Assert.That(new BlockMask([(Blocks.Stone, 0)]).Holds(At())).IsTrue();
        await Assert.That(new BlockMask([(Blocks.Stone, 0)], Side: MaskSides.Below).Holds(At())).IsFalse();
        await Assert.That(new BlockMask([(Blocks.Dirt, 2)], Side: MaskSides.Below).Holds(At(below: Blocks.Dirt, data: 1))).IsFalse();
        await Assert.That(new BlockMask([(Blocks.Dirt, null)], Side: MaskSides.Below).Holds(At(below: Blocks.Dirt, data: 1))).IsTrue();
        await Assert.That(new BlockMask([(Blocks.StationaryWater, 0)], Side: MaskSides.Below).Holds(At(below: Blocks.StationaryWater, data: 3))).IsFalse();
    }

    [Test]
    public async Task A_draw_passes_its_share_of_the_columns()
    {
        var cells = Enumerable.Range(0, 100).SelectMany(x => Enumerable.Range(0, 100).Select(z => (x, z))).ToList();
        int Passing(Mask mask) => cells.Count(cell => mask.Holds(new MaskPosition(cell, cell, 20)));

        await Assert.That(Passing(new DrawMask(0.3, 5))).IsBetween(2700, 3300);
        await Assert.That(Passing(new DrawMask(0, 5))).IsEqualTo(0);
        await Assert.That(Passing(new PatchMask(0, 9, 5))).IsEqualTo(0);
    }

    [Test]
    public async Task A_block_mask_that_says_not_passes_every_other_block()
    {
        await Assert.That(new BlockMask([(Blocks.Stone, null)], Not: true).Holds(At())).IsFalse();
        await Assert.That(new BlockMask([(Blocks.Sand, null)], Not: true).Holds(At())).IsTrue();
    }

    [Test]
    public async Task Lone_draws_never_lie_side_by_side_off_the_mirror_line_and_repeat_in_the_image()
    {
        var fold = new Fold(FoldMode.MirrorX);
        var around = new MaskSurroundings(new VoxelWorld(), fold.Canonical);
        var lone = new LoneDrawMask(0.5, 9);
        var cells = Enumerable.Range(-20, 40).SelectMany(x => Enumerable.Range(0, 40).Select(z => new Column(x, z))).ToList();
        var passing = cells.Where(cell => lone.Holds(new MaskPosition(cell, fold.Canonical(cell.X, cell.Z), 20, Around: around))).ToHashSet();

        await Assert.That(passing.Count).IsGreaterThan(100);
        await Assert.That(passing.Where(cell => cell.X is not (-1 or 0)).SelectMany(cell => cell.Beside()).Any(passing.Contains)).IsFalse();
        await Assert.That(passing.All(cell => passing.Contains(fold.ImageCell(cell.X, cell.Z, 1)))).IsTrue();
    }

    [Test]
    public async Task Open_sides_hold_beside_air_and_plants_and_not_beside_a_solid_block()
    {
        var world = new VoxelWorld();
        var at = new MaskPosition((3, 4), (3, 4), 20, Around: new MaskSurroundings(world, (x, z) => (x, z)));
        var open = new OpenSidesMask(BlockTag.Growing);
        world.SetBlock(4, 20, 4, Blocks.TallGrass, 1);
        world.SetBlock(2, 21, 4, Blocks.Stone, 0);

        await Assert.That(open.Holds(at)).IsTrue();
        await Assert.That(open.Holds(at.At(21))).IsFalse();
    }

    [Test]
    public async Task An_owner_mask_asks_who_laid_the_block_and_null_stands_for_nobody()
    {
        var record = new WorldProvenance();
        record.Lay(3, 4, 0, 19, new PieceId(PieceKinds.Shape, "hill", 0));
        var over = new MaskPosition((3, 4), (3, 4), 19, Around: new MaskSurroundings(new VoxelWorld(), (x, z) => (x, z), Record: record)).At(20);

        await Assert.That(new OwnerMask([PieceKinds.Shape], Below: true).Holds(over)).IsTrue();
        await Assert.That(new OwnerMask([PieceKinds.House, null], Below: true).Holds(over)).IsFalse();
        await Assert.That(new OwnerMask([null]).Holds(over)).IsTrue();
        await Assert.That(new OwnerMask([null]).Holds(over.At(19))).IsFalse();
    }

    private static readonly PieceId Oak = new(PieceKinds.Tree, "oak", 0);

    private static MaskPosition Over(WorldProvenance record, int x, int y, int z) =>
        new MaskPosition((x, z), (x, z), 30, Around: new MaskSurroundings(new VoxelWorld(), (atX, atZ) => (atX, atZ), Record: record,
            Stands: (named, _, seen, lowest) => new Space(record).Holding(Other.Called(named), seen, lowest: lowest))).At(y);

    private static bool Reaches(WorldProvenance record, string named, double within, int x, int y, int z)
    {
        var around = Over(record, x, y, z);
        return new BlockMask([], named, MaskSides.Across, within).Read(around.Around!).Holds(around);
    }

    [Test]
    public async Task Across_counts_blocks_over_the_ground_whatever_the_height_and_a_diagonal_as_one()
    {
        var record = new WorldProvenance();
        for (var y = 20; y <= 22; y++) record.Lay(10, 10, y, y, Oak);
        for (var x = 8; x <= 12; x++) record.Lay(x, 10, 23, 23, Oak);

        await Assert.That(new[] { 10, 11, 12 }.Select(x => Reaches(record, PieceKinds.Tree, 0, x, 19, 10))).IsEquivalentTo([true, false, false], CollectionOrdering.Matching);
        await Assert.That(new[] { 11, 12 }.Select(x => Reaches(record, PieceKinds.Tree, 1, x, 19, 11))).IsEquivalentTo([true, false], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Across_finds_what_lies_lower_and_not_what_ground_covers()
    {
        var record = new WorldProvenance();
        var path = new PieceId(PieceKinds.Path, "lane", 0);
        record.Lay(11, 10, 0, 9, path);
        record.Lay(20, 10, 0, 9, path);
        record.Lay(20, 10, 10, 15, new PieceId(PieceKinds.Shape, "hill", 0));

        await Assert.That(Reaches(record, PieceKinds.Path, 1, 10, 30, 10)).IsTrue();
        await Assert.That(Reaches(record, PieceKinds.Path, 1, 19, 30, 10)).IsFalse();
        await Assert.That(new BlockMask([], PieceKinds.Path, MaskSides.Across, 1, Not: true).Read(Over(record, 10, 30, 10).Around!).Holds(Over(record, 10, 30, 10))).IsFalse();
    }

    [Test]
    public async Task A_word_of_the_lists_never_names_an_id_or_a_recipe_and_a_part_is_no_word()
    {
        var record = new WorldProvenance();
        var tree = new Piece(new PieceId(PieceKinds.Tree, "paving", 0), new Placement(default, Height.OnGround), Recipe: PieceKinds.Boulder);
        var lantern = new Piece(new PieceId(PieceKinds.Object, "lamp", 0), new Placement(default, Height.OnGround), Recipe: "lantern");
        record.List(tree);
        record.List(lantern);
        record.Lay(10, 10, 20, 22, tree.Id);
        record.Lay(30, 10, 20, 22, lantern.Id);

        await Assert.That(Reaches(record, PieceKinds.Boulder, 0, 10, 19, 10)).IsFalse();
        await Assert.That(Reaches(record, StampParts.Paving, 0, 10, 19, 10)).IsTrue();
        await Assert.That(Reaches(record, PieceKinds.Tree, 0, 10, 19, 10)).IsTrue();
        await Assert.That(Reaches(record, "lantern", 0, 30, 19, 10)).IsTrue();
        await Assert.That(Reaches(record, "lamp", 0, 30, 19, 10)).IsTrue();
        await Assert.That(Reaches(record, "lamp", 0, 10, 19, 10)).IsFalse();
    }

    private static MaskPosition In(VoxelWorld world, int x, int y, int z, IReadOnlyDictionary<Column, CourseSet>? cave = null) =>
        new MaskPosition((x, z), (x, z), 30, Around: new MaskSurroundings(world, (atX, atZ) => (atX, atZ), PlacesOf: (id, _) => id == "adit" ? cave! : new Dictionary<Column, CourseSet>())).At(y);

    [Test]
    public async Task A_block_is_found_on_the_side_the_mask_names_and_no_further_than_it_says()
    {
        var world = new VoxelWorld();
        world.SetBlock(10, 10, 10, Blocks.Obsidian);
        bool Finds(string side, double within, int x, int y, int z) =>
            new BlockMask([(Blocks.Obsidian, null)], Side: side, Within: within).Holds(In(world, x, y, z));

        await Assert.That(Finds(MaskSides.At, 1, 10, 10, 10)).IsTrue();
        await Assert.That(new[] { 10, 9, 8, 7, 11 }.Select(y => Finds(MaskSides.Above, 2, 10, y, 10))).IsEquivalentTo([false, true, true, false, false], CollectionOrdering.Matching);
        await Assert.That(new[] { 10, 11, 12, 13, 9 }.Select(y => Finds(MaskSides.Below, 2, 10, y, 10))).IsEquivalentTo([false, true, true, false, false], CollectionOrdering.Matching);
        await Assert.That(Finds(MaskSides.Beside, 2, 12, 10, 10)).IsTrue();
        await Assert.That(Finds(MaskSides.Beside, 2, 12, 11, 10)).IsFalse();
        await Assert.That(Finds(MaskSides.Around, 2, 10, 12, 10)).IsTrue();
        await Assert.That(Finds(MaskSides.Around, 2, 12, 10, 10)).IsTrue();
        await Assert.That(Finds(MaskSides.Around, 2, 12, 10, 12)).IsFalse();
        await Assert.That(Finds(MaskSides.Around, 2, 11, 11, 11)).IsTrue();
        await Assert.That(Finds(MaskSides.Around, 3, 11, 12, 12)).IsTrue();
        await Assert.That(new BlockMask([(Blocks.Obsidian, null)], Side: MaskSides.Around, Within: 2, Not: true).Holds(In(world, 12, 10, 12))).IsTrue();
    }

    [Test]
    public async Task The_blocks_of_a_cave_find_its_floor_its_roof_its_walls_and_its_hull()
    {
        var world = new VoxelWorld();
        var cave = new Dictionary<Column, CourseSet>();
        foreach (var x in Enumerable.Range(0, 9))
            foreach (var y in Enumerable.Range(1, 12))
                if (x is >= 3 and <= 5 && y is >= 5 and <= 7) cave[(x, 0)] = cave.GetValueOrDefault((x, 0)).With(y);
                else world.SetBlock(x, y, 0, Blocks.Stone);
        List<(int X, int Y)> Found(string side) =>
            [.. from x in Enumerable.Range(0, 9) from y in Enumerable.Range(1, 12)
                where BlockRead.Of(world, x, y, 0).Id == Blocks.Stone && new BlockMask([], "adit", side).Holds(In(world, x, y, 0, cave))
                select (x, y)];

        await Assert.That(Found(MaskSides.Above)).IsEquivalentTo([(3, 4), (4, 4), (5, 4)]);
        await Assert.That(Found(MaskSides.Below)).IsEquivalentTo([(3, 8), (4, 8), (5, 8)]);
        await Assert.That(Found(MaskSides.Beside)).IsEquivalentTo([(2, 5), (2, 6), (2, 7), (6, 5), (6, 6), (6, 7)]);
        await Assert.That(Found(MaskSides.Around).Count).IsEqualTo(12);
    }

    [Test]
    public async Task A_mask_read_once_keeps_its_answer_while_its_own_block_is_laid()
    {
        var world = new VoxelWorld();
        world.SetBlock(0, 5, 0, Blocks.Gravel);
        var beside = new BlockMask([(Blocks.Gravel, null)], Side: MaskSides.Beside);
        var read = beside.Read(In(world, 0, 5, 0).Around!);
        await Assert.That(read.Holds(In(world, 1, 5, 0))).IsTrue();
        await Assert.That(read.Holds(In(world, 2, 5, 0))).IsFalse();

        world.SetBlock(1, 5, 0, Blocks.Gravel);

        await Assert.That(read.Holds(In(world, 2, 5, 0))).IsFalse();
        await Assert.That(beside.Holds(In(world, 2, 5, 0))).IsTrue();
    }

    [Test]
    public async Task A_field_mask_takes_both_ends_of_its_span()
    {
        var mask = new FieldMask((x, _, _) => x / 10.0, 0.2, 0.4);
        await Assert.That(new[] { 1, 2, 4, 5 }.Select(x => mask.Holds(new MaskPosition((x, 0), (x, 0), 20)))).IsEquivalentTo([false, true, true, false], CollectionOrdering.Matching);
    }
}
