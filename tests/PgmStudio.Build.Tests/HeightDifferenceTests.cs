using PgmStudio.Build.Measures;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

using PgmStudio.Tests;
namespace PgmStudio.Build.Tests;

public class HeightDifferenceTests
{
    private static WorldProvenance Field(params (StampId Thing, int X, int Floor, int Top)[] things)
    {
        var record = new WorldProvenance();
        for (var x = 0; x < 4; x++) record.Claim(x, 0, 0, 9, ProvenancePass.Ground);
        record.AddStep(new BuildStep("ground", BuildStepKinds.Ground,
            (Enumerable.Range(0, 4).ToDictionary(x => (x, 0), _ => (0, 9))).Sets()));
        foreach (var (thing, x, floor, top) in things)
            record.Claim([(x, 0)], new Dictionary<(int X, int Z), CourseSet> { [(x, 0)] = CourseSet.Span(floor, top) },
                         ProvenancePass.Prop, thing);
        record.AddStep(new BuildStep("props", BuildStepKinds.Props, (new Dictionary<(int X, int Z), (int Floor, int TopCourse)>()).Sets()));
        return record;
    }

    [Test]
    public async Task A_thing_resting_on_the_ground_in_one_column_has_none()
    {
        var tree = new StampId("tree", "oak", 0);
        var record = Field((tree, 0, 10, 14), (tree, 1, 13, 14));
        await Assert.That(HeightDifference.OfThings(record)[tree]).IsEqualTo(0);
    }

    [Test]
    public async Task A_cloud_counts_the_air_under_its_lowest_block()
    {
        var cloud = new StampId("cloud", "puff", 0);
        var record = Field((cloud, 2, 40, 42));
        await Assert.That(HeightDifference.OfThings(record)[cloud]).IsEqualTo(30);
        await Assert.That(HeightDifference.Spans(record, 1)[(2, 0)]).IsEqualTo((40, 42));
        await Assert.That(HeightDifference.TopOnGround(record)(2, 0)?.Pass).IsEqualTo(ProvenancePass.Ground);
    }

    [Test]
    public async Task A_thing_over_nothing_has_no_height_difference()
    {
        var line = new StampId("outline", "build", 0);
        var record = new WorldProvenance();
        record.Claim([(9, 9)], new Dictionary<(int X, int Z), CourseSet> { [(9, 9)] = CourseSet.Span(1, 1) }, ProvenancePass.Structure, line);
        record.AddStep(new BuildStep("gameplay", BuildStepKinds.Gameplay, (new Dictionary<(int X, int Z), (int Floor, int TopCourse)>()).Sets()));
        await Assert.That(HeightDifference.OfThings(record).ContainsKey(line)).IsFalse();
    }
}
