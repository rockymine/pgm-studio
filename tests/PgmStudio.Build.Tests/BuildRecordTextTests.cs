using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Render;
using PgmStudio.Geom;

using PgmStudio.Tests;

namespace PgmStudio.Build.Tests;

/// <summary>The build record read as a table, one row per step.</summary>
public sealed class BuildRecordTextTests
{
    [Test]
    public async Task Every_step_is_a_row_with_its_columns_courses_and_reach_and_an_empty_one_says_so()
    {
        var provenance = new WorldProvenance();
        provenance.AddStep(new BuildStep("ground", BuildStepKinds.Ground, (new Dictionary<(int X, int Z), (int Floor, int TopCourse)>
        {
            [(-2, 0)] = (0, 4), [(3, 5)] = (0, 9),
        }).Sets()));
        provenance.AddStep(new BuildStep("paint", BuildStepKinds.Paint, (new Dictionary<(int X, int Z), (int Floor, int TopCourse)>()).Sets()));

        var lines = BuildRecordText.Of("board", provenance, default).Split('\n', StringSplitOptions.RemoveEmptyEntries);

        await Assert.That(lines[0]).Contains("build record of board: 2 steps");
        await Assert.That(lines[2]).Contains("ground");
        await Assert.That(lines[2]).Contains("0..9");
        await Assert.That(lines[2]).Contains("-2..3");
        await Assert.That(lines[2]).Contains("0..5");
        await Assert.That(lines[3]).Contains("paint");
        await Assert.That(lines[3].TrimEnd()).EndsWith("-");
    }

    [Test]
    public async Task A_clip_reads_as_its_prop_image_block_and_both_materials()
    {
        var dressing = new DressingPlacement(Clipped: [new PropClip(new PieceId("tree", "oak", 1), 4, 12, -3, 18, 1)]);

        var text = BuildRecordText.Of("board", new WorldProvenance(), dressing);

        await Assert.That(text).Contains("=== clips: 1 blocks of 1 prop images did not land ===");
        var row = text.Split('\n').Single(line => line.Contains("oak"));
        await Assert.That(row).Contains("(4, 12, -3)");
        await Assert.That(row).Contains("Stone");
    }

    [Test]
    public async Task A_paint_step_reads_as_its_theme_and_band_and_a_route_as_its_ends_line_and_owned_courses()
    {
        var provenance = new WorldProvenance();
        provenance.AddStep(new BuildStep(BuildStepKinds.Paint, BuildStepKinds.Paint,
            new Dictionary<(int X, int Z), CourseSet> { [(0, 0)] = CourseSet.Span(7, 7) }) { Thing = "meadow", Part = "surface rule scree" });
        var lane = new PieceId(PieceKinds.Stroke, "lane", 0);
        provenance.Claim([(0, 0), (1, 0)], new Dictionary<(int X, int Z), CourseSet> { [(0, 0)] = CourseSet.Span(7, 7), [(1, 0)] = CourseSet.Span(7, 7) }, lane);
        provenance.AddStep(new BuildStep(BuildStepKinds.Props, BuildStepKinds.Props, new Dictionary<(int X, int Z), CourseSet>()));
        var dressing = new DressingPlacement(Laid: [new StrokeRoute(lane, true, [(0, 0), (1, 0), (2, 0)])]);

        var text = BuildRecordText.Of("board", provenance, dressing);

        await Assert.That(text.Split('\n').Single(line => line.Contains("meadow"))).Contains("paint (meadow surface rule scree)");
        await Assert.That(text).Contains("=== routes: 1 ===");
        var row = text.Split('\n').Single(line => line.Contains("lane"));
        await Assert.That(row).Contains("(0, 0)");
        await Assert.That(row).Contains("(2, 0)");
        await Assert.That(row.TrimEnd()).EndsWith("3       2");
    }
}
