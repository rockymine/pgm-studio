using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>Ground of ten by ten columns whose top course is 9.</summary>
public sealed class SurfaceCriteriaTests
{
    private static readonly PieceId Snow = new(PieceKinds.Snow, "cold", 0);

    private static Space Field(int ground, int data = 0)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        record.LayRect(0, 0, 9, 9, 0, 9);
        var cells = ColumnRect.FromSize(0, 0, 10, 10).Cells().ToList();
        foreach (var cell in cells) world.SetBlock(cell.X, 9, cell.Z, ground, data);
        return new Space(record, world, Surface: cells.ToDictionary(cell => new Column(cell.X, cell.Z), _ => 10),
            Regions: new Dictionary<string, Columns> { [PlayRegions.SharedGround] = Columns.Of(cells) },
            Standing: Standing.Stated(new MapIntent { Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }] }));
    }

    private static List<Judgement> Failing(Space space, Criterion criterion) => [.. CriteriaCatalogue.Judge(space, criterion).Where(judged => !judged.Met)];

    [Test]
    [Arguments(Blocks.Leaves, 0)]
    [Arguments(Blocks.Grass, 0)]
    [Arguments(Blocks.SnowLayer, 0)]
    [Arguments(Blocks.StationaryWater, 1)]
    [Arguments(Blocks.StoneSlab, 1)]
    public async Task Snow_may_lie_on_leaves_ground_and_snow_and_not_on_water_or_a_slab(int under, int faults)
    {
        var space = Field(Blocks.Stone);
        space.World!.SetBlock(3, 9, 3, under);
        space.World.SetBlock(3, 10, 3, Blocks.SnowLayer);
        space.Record.Lay([(3, 3)], 10, 10, Snow);

        var failing = Failing(space, SurfaceCriteria.SnowCarried);

        await Assert.That(failing.Count).IsEqualTo(faults);
        if (faults > 0) await Assert.That(failing[0].Where).IsEquivalentTo(new BlockPlace[] { (3, 9, 3) });
    }

    [Test]
    public async Task Three_blocks_of_snow_over_each_other_are_too_many_and_two_are_not()
    {
        var space = Field(Blocks.Stone);
        for (var y = 10; y <= 11; y++) space.World!.SetBlock(3, y, 3, Blocks.SnowBlock);
        await Assert.That(Failing(space, SurfaceCriteria.SnowShallow)).IsEmpty();

        space.World!.SetBlock(3, 12, 3, Blocks.SnowLayer);
        var fault = Failing(space, SurfaceCriteria.SnowShallow).Single();
        await Assert.That(fault.Measured).IsEqualTo(3);
        await Assert.That(fault.Where).IsEquivalentTo(new BlockPlace[] { (3, 10, 3) });
    }

    [Test]
    public async Task A_rule_with_nothing_to_measure_is_not_judged_and_one_that_is_met_keeps_its_number()
    {
        var space = Field(Blocks.Stone);
        await Assert.That(Judge.Ask(space, SurfaceCriteria.SnowShallow)).IsEmpty();

        for (var y = 10; y <= 11; y++) space.World!.SetBlock(3, y, 3, Blocks.SnowBlock);
        var met = Judge.Ask(space, SurfaceCriteria.SnowShallow).Single();

        await Assert.That(met.Met).IsTrue();
        await Assert.That(met.Measured).IsEqualTo(2);
        await Assert.That(met.Reported().Message).Contains("Measured 2, held to ");
    }

    [Test]
    public async Task A_rule_met_because_nothing_breaks_it_says_none_was_found()
    {
        var met = Judge.Ask(Field(Blocks.Stone), GroundCriteria.GroundJoinsWithoutLip).Single();

        await Assert.That(met.Met).IsTrue();
        await Assert.That(met.Reported().Message).Contains("None found, held to ");
    }

    [Test]
    [Arguments(6, true)]
    [Arguments(5, false)]
    public async Task Shared_ground_in_a_teams_colour_past_the_limit_is_a_fault(int columns, bool faulty)
    {
        var space = Field(Blocks.Grass);
        for (var x = 0; x < columns; x++) space.World!.SetBlock(x, 9, 0, Blocks.StainedClay, WoolColors.DamageOf("red"));

        await Assert.That(Failing(space, SurfaceCriteria.SharedGroundNeutral).Count).IsEqualTo(faulty ? 1 : 0);
    }

    [Test]
    public async Task Clay_in_the_colour_of_no_team_is_no_fault_and_neither_is_ground_only_one_team_spawns_on()
    {
        await Assert.That(Failing(Field(Blocks.StainedClay, WoolColors.DamageOf("orange")), SurfaceCriteria.SharedGroundNeutral)).IsEmpty();

        var red = Field(Blocks.StainedClay, WoolColors.DamageOf("red"));
        await Assert.That(Failing(red, SurfaceCriteria.SharedGroundNeutral)).IsNotEmpty();
        await Assert.That(Failing(red with { Regions = new Dictionary<string, Columns> { [PlayRegions.SharedGround] = Columns.Empty } }, SurfaceCriteria.SharedGroundNeutral)).IsEmpty();
    }
}
