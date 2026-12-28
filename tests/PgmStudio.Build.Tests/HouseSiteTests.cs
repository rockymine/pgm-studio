using PgmStudio.Build.Place;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Tests;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using TUnit.Assertions.Enums;

namespace PgmStudio.Build.Tests;

/// <summary>A building reads its site before a block changes there, and its recipe builds the same house wherever it stands.</summary>
public sealed class HouseSiteTests
{
    private static readonly HousePiece Hut = new() { Id = "hut", Wings = [new AuthoredWing([[10, 10], [16, 14]])] };

    private static readonly Piece Copy = new(new PieceId(PieceKinds.House, "hut", 0), new Placement(new Frame((13, 12)), Height.OnGround), Settings: Hut);

    private static Dictionary<Column, int> Ground(Func<int, int> top) =>
        ColumnRect.FromSize(0, 0, 30, 30).Cells().ToDictionary(cell => cell, cell => top(cell.X));

    private static VoxelWorld Filled(Dictionary<Column, int> ground)
    {
        var world = new VoxelWorld();
        foreach (var ((x, z), top) in ground)
            for (var y = 0; y < top; y++) world.SetBlock(x, y, z, Blocks.Dirt);
        return world;
    }

    [Test]
    public async Task The_floor_is_the_lowest_ground_and_what_stands_over_it_is_read_and_left_standing()
    {
        var ground = Ground(x => x < 14 ? 8 : 10);
        var world = Filled(ground);
        var site = HouseSite.Of(new PieceGround(ground, [Hut]).Site(new VoxelWorld()), Copy)!;
        var dig = site.Digs(world);

        await Assert.That((site.FloorY, site.Rise)).IsEqualTo((7, 2));
        await Assert.That(dig.Removed.Count).IsEqualTo(3 * 5 * 2);
        await Assert.That((dig.Deepest, site.Fails(SlopeCriteria.HouseNotDugDeep))).IsEqualTo((2, (Finding?)null));
        await Assert.That(world.GetBlock(14, 9, 12).Id).IsEqualTo(Blocks.Dirt);
    }

    [Test]
    public async Task A_site_dug_deeper_than_a_building_settles_is_a_complaint_at_its_deepest_column()
    {
        var ground = Ground(x => x < 16 ? 8 : 12);
        var dig = HouseSite.Of(new PieceGround(ground, [Hut]).Site(new VoxelWorld()), Copy)!.Fails(SlopeCriteria.HouseNotDugDeep)!;

        await Assert.That((dig.Rule, dig.Severity)).IsEqualTo((DressingRules.SiteDug, (Severity?)Severity.Complaint));
        await Assert.That(dig.Message).Contains("rises 4 blocks to (16, 10)");
    }

    [Test]
    [Arguments(null)]
    [Arguments(1)]
    public async Task A_house_with_one_column_over_no_ground_or_the_bottom_course_alone_is_declined_and_nothing_is_dug(int? top)
    {
        var ground = Ground(_ => 8);
        ground.Remove((12, 12));
        if (top is { } course) ground[(12, 12)] = course;
        var world = Filled(ground);

        var placed = PieceGround.Decorate(world, new PieceGround(ground, [Hut]), new WorldProvenance());

        await Assert.That((placed.Houses, placed.Declines.Single().Name)).IsEqualTo((0, PlacedCriteria.PieceOverGround.Name));
        await Assert.That(placed.Declines.Single().Message).Contains("(12, 12)");
        await Assert.That(world.GetBlock(11, 7, 12).Id).IsEqualTo(Blocks.Dirt);
    }

    [Test]
    [Arguments(17, true)]
    [Arguments(18, false)]
    public async Task A_house_keeps_the_columns_under_its_eaves_from_water_and_its_walls_from_a_doors_lane(int column, bool crowded)
    {
        var ground = Ground(_ => 8);
        var record = new WorldProvenance();
        record.Lay([(column, 12)], 7, 7, new PieceId(PieceKinds.Fluid, "pond", 0));
        var byWater = PieceGround.Decorate(Filled(ground), new PieceGround(ground, [Hut]), record);
        var lane = new Dictionary<string, Columns> { [PlayRegions.DoorApproach] = Columns.Of([new Column(column - 1, 12)]) };
        var byLane = PieceGround.Decorate(Filled(ground), new PieceGround(ground, [Hut]) { Regions = lane }, new WorldProvenance());

        await Assert.That(byWater.Declines.Select(said => said.Name)).IsEquivalentTo(crowded ? [PlacedCriteria.PieceOffFluid.Name] : Array.Empty<string>());
        await Assert.That(byLane.Declines.Select(said => said.Name)).IsEquivalentTo(crowded ? [PlacedCriteria.PieceOffDoorApproach.Name] : Array.Empty<string>());
    }

    [Test]
    [Arguments(18, true)]
    [Arguments(19, false)]
    public async Task A_house_keeps_a_free_column_between_its_eaves_and_a_spawn_room(int column, bool crowded)
    {
        var ground = Ground(_ => 8);
        var record = new WorldProvenance();
        var room = new PieceId(PieceKinds.House, "spawn:red", 0);
        record.List(new Piece(room, new Placement(new Frame((column, 12)), Height.OnGround), Use: PieceKinds.Spawn));
        record.Lay([(column, 12)], 8, 11, room);

        var placed = PieceGround.Decorate(Filled(ground), new PieceGround(ground, [Hut]), record);

        await Assert.That(placed.Declines.Select(said => said.Name)).IsEquivalentTo(crowded ? [PlacedCriteria.PieceBackFromHouse.Name] : Array.Empty<string>());
    }

    [Test]
    public async Task Every_copy_is_laid_on_the_floor_its_site_was_judged_on_though_the_site_was_dug()
    {
        var ground = ColumnRect.FromSize(-30, -30, 60, 60).Cells().ToDictionary(cell => cell, cell => cell.X < 0 ? 6 : cell.X < 14 ? 8 : 10);
        var (world, record) = (Filled(ground), new WorldProvenance());
        var context = new PieceGround(ground, [Hut], new Fold(FoldMode.Rot180));

        var placed = PieceGround.Decorate(world, context, record);

        await Assert.That(placed.Houses).IsEqualTo(2);
        var dug = new[] { 0, 1 }.SelectMany(copy => HouseSite.Of(context.Site(new VoxelWorld()), record.Listed(Copy.Id.At(copy))! with { Settings = Hut })!.Digs(Filled(ground)).Removed).ToList();
        await Assert.That(dug).IsNotEmpty();
        await Assert.That(dug.Select(block => world.GetBlock(block.At.X, block.At.Y, block.At.Z).Id)).DoesNotContain(Blocks.Dirt);
        var laid = new[] { 0, 1 }.Select(copy => record.Listed(Copy.Id.At(copy))!).ToList();
        var judged = laid.Select(piece => HouseSite.Of(context.Site(new VoxelWorld()), piece with { Settings = Hut })!.FloorY).ToList();
        await Assert.That(judged).IsEquivalentTo([7, 5], CollectionOrdering.Matching);
        await Assert.That(laid.Select(piece => ((Height.Absolute)piece.Placement.Height).Y)).IsEquivalentTo(judged, CollectionOrdering.Matching);
        await Assert.That(record.BlocksOf(Copy.Id, "house/foundation").Values.Select(courses => courses.Highest).Distinct()).IsEquivalentTo([7]);
    }

    [Test]
    public async Task A_house_its_image_overlaps_is_stamped_whole_on_both_sides()
    {
        var ground = ColumnRect.FromSize(-30, -30, 60, 60).Cells().ToDictionary(cell => cell, _ => 6);
        IReadOnlyList<StatedPiece> Stamps(Fold fold) => PieceGround.Decorate(Filled(ground), new PieceGround(ground, [Hut], fold), new WorldProvenance()).WholeStamps;

        var alone = Stamps(Fold.None).Single().Blocks.Count;
        var mirrored = Stamps(new Fold(FoldMode.MirrorX, 13, 12));

        await Assert.That(mirrored.Select(stamp => stamp.Blocks.Count)).IsEquivalentTo([alone, alone]);
    }

    [Test]
    public async Task The_recipe_builds_one_stamp_wherever_the_house_is_drawn_with_its_floor_on_course_0()
    {
        var here = new StatedHouse(new BuildingPlan(ColumnRect.FromSize(0, 0, 8, 6)), 5, HouseStyle.Wool);
        var there = here with { Plan = new BuildingPlan(ColumnRect.FromSize(40, -30, 8, 6)), FloorY = 60 };

        await Assert.That(Laid(there)).IsEquivalentTo(Laid(here));
        await Assert.That(HouseRecipe.Build(here).Walk(default).Where(owned => owned.Part.Name == "house/floor" || owned.Part.Name == "house/foundation")
            .Max(owned => owned.Part.Blocks.Max(block => block.Y))).IsEqualTo(0);

        static List<LaidBlock> Laid(StatedHouse house) => [.. HouseRecipe.Build(house).Walk(default).SelectMany(owned => owned.Part.Blocks)];
    }
}
