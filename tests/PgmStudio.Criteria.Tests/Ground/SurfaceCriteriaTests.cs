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
    private static Space Field(int ground)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        record.LayRect(0, 0, 9, 9, 0, 9);
        var cells = ColumnRect.FromSize(0, 0, 10, 10).Cells().ToList();
        foreach (var cell in cells) world.SetBlock(cell.X, 9, cell.Z, ground);
        return new Space(record, world, Surface: cells.ToDictionary(cell => new Column(cell.X, cell.Z), _ => 10),
            Standing: Standing.Stated(new MapIntent()));
    }

    private static List<Judgement> Failing(Space space, Criterion criterion) => [.. CriteriaCatalogue.Judge(space, criterion).Where(judged => !judged.Met)];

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
}
