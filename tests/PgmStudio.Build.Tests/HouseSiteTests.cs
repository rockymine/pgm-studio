using PgmStudio.Build.Builder;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Houses;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using TUnit.Assertions.Enums;

namespace PgmStudio.Build.Tests;

/// <summary>A building reads its site before a block changes there, and its recipe builds the same house wherever it stands.</summary>
public sealed class HouseSiteTests
{
    private static readonly HouseProp Hut = new() { Id = "hut", Wings = [new AuthoredWing([[10, 10], [16, 14]])] };

    private static readonly Piece Copy = new(new PieceId(PieceKinds.House, "hut", 0), new Placement(new Frame((13, 12)), Height.OnGround), Settings: Hut);

    private static Dictionary<(int X, int Z), int> Ground(Func<int, int> top) =>
        ColumnRect.FromSize(0, 0, 30, 30).Cells().ToDictionary(cell => (cell.X, cell.Z), cell => top(cell.X));

    private static VoxelWorld Filled(Dictionary<(int X, int Z), int> ground)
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
        var site = HouseSite.Of(new DressingContext(ground, [Hut]), Copy)!;
        var dig = site.Digs(world);

        await Assert.That((site.FloorY, site.Rise, site.Bare)).IsEqualTo((7, 2, (Column?)null));
        await Assert.That(dig.Removed.Count).IsEqualTo(3 * 5 * 2);
        await Assert.That((dig.Deepest, dig.Complaint)).IsEqualTo((2, (Finding?)null));
        await Assert.That(world.GetBlock(14, 9, 12).Id).IsEqualTo(Blocks.Dirt);
    }

    [Test]
    public async Task A_site_dug_deeper_than_a_building_settles_is_a_complaint_at_its_deepest_column()
    {
        var ground = Ground(x => x < 16 ? 8 : 12);
        var dig = HouseSite.Of(new DressingContext(ground, [Hut]), Copy)!.Digs(Filled(ground));

        await Assert.That((dig.Complaint!.Rule, dig.Complaint.Severity)).IsEqualTo((DressingRules.SiteDug, (Severity?)Severity.Complaint));
        await Assert.That(dig.Complaint.Message).Contains("4 blocks deep at (16, 10)");
    }

    [Test]
    public async Task A_column_without_ground_is_named_and_the_recipe_is_not_told_a_floor()
    {
        var ground = Ground(_ => 8);
        ground.Remove((12, 12));

        await Assert.That(HouseSite.Of(new DressingContext(ground, [Hut]), Copy)!.Bare).IsEqualTo(new Column(12, 12));
    }

    [Test]
    public async Task Every_copy_is_laid_on_the_floor_its_site_was_judged_on_though_the_site_was_dug()
    {
        var ground = ColumnRect.FromSize(-30, -30, 60, 60).Cells().ToDictionary(cell => (cell.X, cell.Z), cell => cell.X < 0 ? 6 : cell.X < 14 ? 8 : 10);
        var (world, record) = (Filled(ground), new WorldProvenance());
        var context = new DressingContext(ground, [Hut], (_, _) => null, new Fold(FoldMode.Rot180));

        var placed = Decorator.Decorate(world, context, record);

        await Assert.That(placed.Houses).IsEqualTo(2);
        await Assert.That(record.Steps.Any(step => step.Operation == BuildOperations.Change)).IsTrue();
        var laid = new[] { 0, 1 }.Select(copy => record.Listed(Copy.Id.At(copy))!).ToList();
        var judged = laid.Select(piece => HouseSite.Of(context, piece with { Settings = Hut })!.FloorY).ToList();
        await Assert.That(judged).IsEquivalentTo([7, 5], CollectionOrdering.Matching);
        await Assert.That(laid.Select(piece => ((Height.Absolute)piece.Placement.Height).Y)).IsEquivalentTo(judged, CollectionOrdering.Matching);
        await Assert.That(record.BlocksOf(Copy.Id, "house/foundation").Values.Select(courses => courses.Highest).Distinct()).IsEquivalentTo([7]);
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
