using System.Text.Json;
using PgmStudio.Pgm.Derive;
using PgmStudio.Pgm.Evaluate;
using PgmStudio.Pgm.Boards;
using PgmStudio.Pgm.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>
/// The evaluator's measures read off the ground a sketch builds — the board's structure and the walks between its
/// markers. Every term answers a seed compiled to a layout and an intent, and a measure outside its band is a
/// complaint carrying its number.
/// </summary>
public sealed class SketchMeasuresTests
{
    private static (BoardModel Plan, string Layout, PgmStudio.Pgm.Authoring.MapIntent Intent) Compiled(string seed)
    {
        var plan = BoardModel.Parse(BoardTestSupport.ReadFixture(seed))!;
        var (layout, intent) = BoardCompiler.Compile(plan);
        return (plan, JsonSerializer.Serialize(layout, SketchLayout.Json), intent);
    }

    [Test]
    public async Task Every_hard_term_answers_a_board_read_off_no_plan()
    {
        foreach (var seed in Directory.GetFiles(BoardTestSupport.FixtureDir(), "*.plan.json").Select(Path.GetFileName).Order())
        {
            var (_, layout, intent) = Compiled(seed!);
            if (SketchMeasures.Context(layout, intent, SketchLayout.Parse(layout)?.Setup?.Board) is not { } sketched) continue;
            foreach (var term in LayoutEvaluator.AllTerms.Where(term => term.Kind == TermKind.Hard))
                await Assert.That(() => term.Measure(sketched)).ThrowsNothing().Because($"{term.Id} on {seed}");
        }
    }

    [Test]
    public async Task A_measure_outside_its_band_is_a_complaint_carrying_its_number()
    {
        var (_, layout, intent) = Compiled("four-team-wool-two-sided.plan.json");

        foreach (var finding in SketchMeasures.Check(layout, intent))
        {
            await Assert.That(finding.Severity).IsEqualTo(Vocabulary.Severity.Complaint);
            await Assert.That(finding.Measured).IsNotNull();
        }
    }
}
