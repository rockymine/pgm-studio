using PgmStudio.Build.Composition.Derive;
using PgmStudio.Build.Composition.Evaluate;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>
/// The evaluator's measures read off the ground a sketch builds — the board's structure and the walks between its
/// markers. Every term answers a checked-in sketch, a layout and an intent, and a measure outside its band is a
/// complaint carrying its number.
/// </summary>
public sealed class SketchMeasuresTests
{
    private static (string Layout, PgmStudio.Intent.MapIntent Intent) Sketch(string name)
    {
        var intent = BoardTestSupport.LoadIntent($"{name}.intent.json");
        return (ProjectedLayout.Of(BoardTestSupport.ReadFixture($"{name}.layout.json"), intent), intent);
    }

    [Test]
    public async Task Every_hard_term_answers_a_board_read_off_no_plan()
    {
        foreach (var seed in Directory.GetFiles(BoardTestSupport.FixtureDir(), "*.layout.json").Select(Path.GetFileName).Order())
        {
            var (layout, intent) = Sketch(seed!.Replace(".layout.json", ""));
            if (SketchMeasures.Context(layout, intent) is not { } sketched) continue;
            foreach (var term in LayoutEvaluator.AllTerms.Where(term => term.Kind == TermKind.Hard))
                await Assert.That(() => term.Measure(sketched)).ThrowsNothing().Because($"{term.Id} on {seed}");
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
}
