using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Domain;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;
namespace PgmStudio.Build.Tests;

/// <summary>The build record answers a place in space: the claim owning a block, a column's stack, and the claim of its highest course.</summary>
public sealed class WorldProvenanceTests
{
    [Test]
    public async Task A_block_is_made_by_the_last_step_other_than_the_paint_over_it()
    {
        var provenance = new WorldProvenance();
        provenance.AddStep(new BuildStep("enclose lane", BuildStepKinds.Enclosure, new Dictionary<(int X, int Z), (int Floor, int TopCourse)> { [(5, 5)] = (10, 20) }));
        provenance.AddStep(new BuildStep("structures", BuildStepKinds.Structures, new Dictionary<(int X, int Z), (int Floor, int TopCourse)> { [(5, 5)] = (24, 24) }));
        provenance.AddStep(new BuildStep(BuildStepKinds.Paint, BuildStepKinds.Paint, new Dictionary<(int X, int Z), (int Floor, int TopCourse)> { [(5, 5)] = (10, 30) }));
        await Assert.That(provenance.LaidAt(5, 24, 5)!.Step.Stage).IsEqualTo(BuildStepKinds.Paint);
        await Assert.That(provenance.LaidAt(5, 24, 5, pastPaint: true)!.Step.Stage).IsEqualTo("structures");
        await Assert.That(provenance.LaidAt(5, 15, 5, pastPaint: true)!.Step.Stage).IsEqualTo("enclose lane");
        await Assert.That(provenance.LaidAt(5, 28, 5, pastPaint: true)).IsNull();
    }

    [Test]
    public async Task A_step_holds_the_claims_made_while_it_was_recorded()
    {
        var provenance = new WorldProvenance();
        provenance.Claim(5, 5, ProvenancePass.Ground);
        provenance.AddStep(Step("ground", BuildStepKinds.Ground, ((5, 5), (0, 9))));
        provenance.Claim(5, 5, ProvenancePass.Structure, new StampId("wall", "w", 0));
        provenance.Claim(6, 5, ProvenancePass.Structure, new StampId("wall", "w", 0));
        provenance.AddStep(Step("structures", BuildStepKinds.Structures, ((5, 5), (10, 12)), ((6, 5), (10, 12))));
        provenance.AddStep(Step("paint", BuildStepKinds.Paint));

        await Assert.That(provenance.Steps[0].Claims[(5, 5)].Pass).IsEqualTo(ProvenancePass.Ground);
        await Assert.That(provenance.Steps[1].Claims.Count).IsEqualTo(2);
        await Assert.That(provenance.Steps[2].Claims.Count).IsEqualTo(0);
        await Assert.That(provenance.TopAt(5, 5)?.Pass).IsEqualTo(ProvenancePass.Structure);
    }

    [Test]
    public async Task A_floating_claim_owns_its_blocks_and_the_top_read_passes_under_it()
    {
        var provenance = new WorldProvenance();
        var cloud = new StampId("cloud", "puff", 0);
        provenance.Claim(5, 5, ProvenancePass.Ground);
        provenance.AddStep(Step("ground", BuildStepKinds.Ground, ((5, 5), (0, 9))));
        provenance.Claim([(5, 5)], new Dictionary<(int X, int Z), CourseSet> { [(5, 5)] = CourseSet.Span(40, 42) },
                         ProvenancePass.Prop, cloud, aloft: true);
        provenance.AddStep(Step("props", BuildStepKinds.Props));

        await Assert.That(provenance.ClaimAt(5, 41, 5)?.Owner).IsEqualTo(cloud);
        await Assert.That(provenance.TopAt(5, 5)?.Pass).IsEqualTo(ProvenancePass.Ground);
        await Assert.That(provenance.AloftAt(5, 5)).IsEqualTo((40, 42));
        await Assert.That(provenance.Placed([cloud])[0].Aloft![(5, 5)]).IsEqualTo((40, 42));
    }

    [Test]
    public async Task An_unclaimed_place_answers_null()
    {
        var provenance = new WorldProvenance();
        await Assert.That(provenance.ClaimAt(5, 5, 5)).IsNull();
        await Assert.That(provenance.TopAt(5, 5)).IsNull();
        await Assert.That(provenance.StackAt(5, 5)).IsEmpty();
    }

    [Test]
    public async Task A_block_answers_the_newest_claim_owning_its_course()
    {
        var provenance = new WorldProvenance();
        var wall = new StampId("wall", "w", 0);
        provenance.Claim(5, 5, ProvenancePass.Ground);
        provenance.AddStep(Step("ground", BuildStepKinds.Ground, ((5, 5), (0, 5))));
        provenance.Claim(5, 5, ProvenancePass.Structure, wall);
        provenance.AddStep(Step("structures", BuildStepKinds.Structures, ((5, 5), (4, 8))));

        await Assert.That(provenance.ClaimAt(5, 3, 5)?.Pass).IsEqualTo(ProvenancePass.Ground);
        await Assert.That(provenance.ClaimAt(5, 5, 5)?.Owner).IsEqualTo(wall);
        await Assert.That(provenance.ClaimAt(5, 8, 5)?.Owner).IsEqualTo(wall);
        await Assert.That(provenance.ClaimAt(5, 9, 5)).IsNull();
    }

    [Test]
    public async Task The_top_is_the_claim_of_the_highest_course_not_the_newest_claim()
    {
        var provenance = new WorldProvenance();
        var house = new StampId("house", "h", 0);
        provenance.Claim(5, 5, ProvenancePass.Structure, house);
        provenance.AddStep(Step("structures", BuildStepKinds.Structures, ((5, 5), (0, 10))));
        provenance.Claim(5, 5, ProvenancePass.Prop, new StampId("flora", "f", 0));
        provenance.AddStep(Step("props", BuildStepKinds.Props, ((5, 5), (0, 3))));

        await Assert.That(provenance.TopAt(5, 5)?.Owner).IsEqualTo(house);
        await Assert.That(provenance.StackAt(5, 5).Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_claim_the_step_wrote_no_block_for_is_dropped()
    {
        var provenance = new WorldProvenance();
        provenance.Claim(5, 5, ProvenancePass.Structure, new StampId("spawn", "red", 0));
        provenance.AddStep(Step("structures", BuildStepKinds.Structures));

        await Assert.That(provenance.StackAt(5, 5)).IsEmpty();
        await Assert.That(provenance.TopAt(5, 5)).IsNull();
    }

    [Test]
    public async Task ClaimRect_covers_every_inclusive_column_and_nothing_outside_it()
    {
        var provenance = new WorldProvenance();
        var wool = new StampId("wool", "0", 0);
        provenance.ClaimRect(0, 0, 2, 2, ProvenancePass.Structure, wool);
        provenance.AddStep(Step("structures", BuildStepKinds.Structures,
            [.. Enumerable.Range(0, 4).SelectMany(x => Enumerable.Range(0, 3).Select(z => ((x, z), (0, 1))))]));

        await Assert.That(provenance.TopAt(0, 0)?.Owner).IsEqualTo(wool);
        await Assert.That(provenance.TopAt(2, 2)?.Owner).IsEqualTo(wool);
        await Assert.That(provenance.TopAt(3, 0)).IsNull();
        await Assert.That(provenance.ColumnsOf(("wool", "0")).Count()).IsEqualTo(9);
    }

    private static BuildStep Step(string stage, string kind, params ((int X, int Z) Cell, (int Floor, int TopCourse) Span)[] courses) =>
        new(stage, kind, courses.ToDictionary(entry => entry.Cell, entry => entry.Span));
}
