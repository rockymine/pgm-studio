using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Render;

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

        var lines = BuildRecordText.Of("board", provenance).Split('\n', StringSplitOptions.RemoveEmptyEntries);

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
        var provenance = new WorldProvenance();
        provenance.AddClip(new ProvenanceClip(new PgmStudio.World.StampId("tree", "oak", 1), 4, 12, -3, 18, 1));

        var text = BuildRecordText.Of("board", provenance);

        await Assert.That(text).Contains("=== clips: 1 blocks of 1 prop images did not land ===");
        var row = text.Split('\n').Single(line => line.Contains("oak"));
        await Assert.That(row).Contains("(4, 12, -3)");
        await Assert.That(row).Contains("Stone");
    }

    [Test]
    public async Task Paint_reads_as_one_row_per_decision_and_a_route_as_its_ends_line_and_paved_courses()
    {
        var provenance = new WorldProvenance();
        for (var x = 0; x < 6; x++)
            provenance.Paint("ground", x, 0, new ProvenancePaint("meadow", x < 2 ? "scree" : null,
                [new PaintedCourses(0, 6, PgmStudio.Vocabulary.TerrainBucket.Fill, false), new PaintedCourses(7, 7, PgmStudio.Vocabulary.TerrainBucket.Surface, x < 2)]));
        provenance.AddRoute(new ProvenanceRoute(new PgmStudio.World.StampId("stroke", "lane", 0), true,
            [(0, 0), (1, 0), (2, 0)], [(0, 7, 0), (1, 7, 0)]));

        var text = BuildRecordText.Of("board", provenance);

        await Assert.That(text).Contains("=== paint: 6 columns, 2 decisions ===");
        var meadow = text.Split('\n').Single(line => line.Contains("meadow") && line.Contains("scree"));
        await Assert.That(meadow).Contains("surface");
        await Assert.That(meadow).Contains("0..1");
        await Assert.That(text).Contains("=== routes: 1 ===");
        var lane = text.Split('\n').Single(line => line.Contains("lane"));
        await Assert.That(lane).Contains("(0, 0)");
        await Assert.That(lane).Contains("(2, 0)");
        await Assert.That(lane.TrimEnd()).EndsWith("3       2");
    }
}
