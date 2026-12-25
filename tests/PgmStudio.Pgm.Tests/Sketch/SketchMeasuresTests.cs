using PgmStudio.Tests;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>The criteria read off the ground a sketch builds: each answers a checked-in sketch, and one it fails is a
/// complaint with its number.</summary>
public sealed class SketchMeasuresTests
{
    private static (string Layout, PgmStudio.Intent.MapIntent Intent) Sketch(string name)
    {
        var intent = BoardTestSupport.LoadIntent($"{name}.intent.json");
        return (ProjectedLayout.Of(BoardTestSupport.ReadFixture($"{name}.layout.json"), intent), intent);
    }

    [Test]
    public async Task Every_criterion_answers_every_checked_in_sketch()
    {
        foreach (var seed in Directory.GetFiles(BoardTestSupport.FixtureDir(), "*.layout.json").Select(Path.GetFileName).Order())
        {
            var (layout, intent) = Sketch(seed!.Replace(".layout.json", ""));
            if (BoardReading.Space(layout, intent) is not { } space) continue;
            foreach (var criterion in SketchMeasures.Asked)
                await Assert.That(() => Judge.Ask(space, criterion)).ThrowsNothing().Because($"{criterion.Name} on {seed}");
        }
    }

    [Test]
    public async Task A_measure_outside_its_band_is_a_complaint_carrying_its_number()
    {
        var (layout, intent) = Sketch("four-team-wool-two-sided");

        foreach (var finding in SketchMeasures.Check(layout, intent))
        {
            await Assert.That(finding.Severity).IsEqualTo(Vocabulary.Severity.Complaint);
            await Assert.That(finding.Measured).IsNotNull();
        }
    }

    [Test]
    public async Task Unused_ground_is_judged_on_the_built_map_and_never_on_the_drawn_one()
    {
        await Assert.That(SketchMeasures.Asked).DoesNotContain(LayoutCriteria.GroundOffWays).And.Contains(LayoutCriteria.SpawnFromCrossing);
        await Assert.That(CriteriaCatalogue.All).Contains(LayoutCriteria.GroundOffWays);
    }
}
