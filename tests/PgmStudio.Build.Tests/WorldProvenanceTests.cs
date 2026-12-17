using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Domain;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;
using PgmStudio.Tests;
namespace PgmStudio.Build.Tests;

/// <summary>The build record answers a place in space: the claim owning a block, a column's stack, and the claim of its highest course.</summary>
public sealed class WorldProvenanceTests
{
    [Test]
    public async Task A_block_is_made_by_the_last_step_other_than_the_paint_over_it()
    {
        var provenance = new WorldProvenance();
        provenance.AddStep(new BuildStep("enclose lane", BuildStepKinds.Enclosure, (new Dictionary<(int X, int Z), (int Floor, int TopCourse)> { [(5, 5)] = (10, 20) }).Sets()));
        provenance.AddStep(new BuildStep("structures", BuildStepKinds.Structures, (new Dictionary<(int X, int Z), (int Floor, int TopCourse)> { [(5, 5)] = (24, 24) }).Sets()));
        provenance.AddStep(new BuildStep(BuildStepKinds.Paint, BuildStepKinds.Paint, (new Dictionary<(int X, int Z), (int Floor, int TopCourse)> { [(5, 5)] = (10, 30) }).Sets()));
        await Assert.That(provenance.LaidAt(5, 24, 5)!.Step.Stage).IsEqualTo(BuildStepKinds.Paint);
        await Assert.That(provenance.LaidAt(5, 24, 5, pastPaint: true)!.Step.Stage).IsEqualTo("structures");
        await Assert.That(provenance.LaidAt(5, 15, 5, pastPaint: true)!.Step.Stage).IsEqualTo("enclose lane");
        await Assert.That(provenance.LaidAt(5, 28, 5, pastPaint: true)).IsNull();
    }

    [Test]
    public async Task A_step_holds_the_claims_made_while_it_was_recorded()
    {
        var provenance = new WorldProvenance();
        provenance.Claim(5, 5, 0, 9, ProvenancePass.Ground);
        provenance.AddStep(Step("ground", BuildStepKinds.Ground, ((5, 5), (0, 9))));
        provenance.Claim(5, 5, 10, 12, ProvenancePass.Structure, new StampId("wall", "w", 0));
        provenance.Claim(6, 5, 10, 12, ProvenancePass.Structure, new StampId("wall", "w", 0));
        provenance.AddStep(Step("structures", BuildStepKinds.Structures, ((5, 5), (10, 12)), ((6, 5), (10, 12))));
        provenance.AddStep(Step("paint", BuildStepKinds.Paint));

        await Assert.That(provenance.Steps[0].Claims[(5, 5)].Pass).IsEqualTo(ProvenancePass.Ground);
        await Assert.That(provenance.Steps[1].Claims.Count).IsEqualTo(2);
        await Assert.That(provenance.Steps[2].Claims.Count).IsEqualTo(0);
        await Assert.That(provenance.TopAt(5, 5)?.Pass).IsEqualTo(ProvenancePass.Structure);
    }

    [Test]
    public async Task A_cloud_owns_its_blocks_and_the_top_read_can_pass_under_it()
    {
        var provenance = new WorldProvenance();
        var cloud = new StampId("cloud", "puff", 0);
        provenance.Claim(5, 5, 0, 9, ProvenancePass.Ground);
        provenance.AddStep(Step("ground", BuildStepKinds.Ground, ((5, 5), (0, 9))));
        provenance.Claim([(5, 5)], new Dictionary<(int X, int Z), CourseSet> { [(5, 5)] = CourseSet.Span(40, 42) },
                         ProvenancePass.Prop, cloud);
        provenance.AddStep(Step("props", BuildStepKinds.Props));

        await Assert.That(provenance.ClaimAt(5, 41, 5)?.Owner).IsEqualTo(cloud);
        await Assert.That(provenance.TopAt(5, 5)?.Owner).IsEqualTo(cloud);
        await Assert.That(provenance.TopAt(5, 5, claim => claim.Owner != cloud)?.Pass).IsEqualTo(ProvenancePass.Ground);
    }

    [Test]
    public async Task A_block_laid_over_belongs_only_to_its_last_writer_and_the_steps_keep_both()
    {
        var provenance = new WorldProvenance();
        var path = new StampId("stroke", "road", 0);
        provenance.Claim(5, 5, 0, 9, ProvenancePass.Ground);
        provenance.AddStep(Step("ground", BuildStepKinds.Ground, ((5, 5), (0, 9))));
        provenance.Claim([(5, 5)], new Dictionary<(int X, int Z), CourseSet> { [(5, 5)] = CourseSet.Span(9, 9) },
                         ProvenancePass.Prop, path);
        provenance.AddStep(Step("props", BuildStepKinds.Props));

        var stack = provenance.StackAt(5, 5);
        await Assert.That(stack.Count).IsEqualTo(2);
        await Assert.That(stack[0].Courses!.Value.Highest).IsEqualTo(8);
        await Assert.That(provenance.ClaimAt(5, 9, 5)?.Owner).IsEqualTo(path);
        await Assert.That(provenance.Steps[0].Stacks[(5, 5)][0].Courses!.Value.Highest).IsEqualTo(9);
    }

    [Test]
    public async Task A_thing_laid_over_entirely_leaves_the_column()
    {
        var provenance = new WorldProvenance();
        var first = new StampId("stroke", "a", 0);
        var second = new StampId("stroke", "b", 0);
        var course = new Dictionary<(int X, int Z), CourseSet> { [(1, 1)] = CourseSet.Span(4, 4) };
        provenance.Claim([(1, 1)], course, ProvenancePass.Prop, first);
        provenance.Claim([(1, 1)], course, ProvenancePass.Prop, second);
        provenance.AddStep(Step("props", BuildStepKinds.Props));

        await Assert.That(provenance.StackAt(1, 1).Select(claim => claim.Owner)).IsEquivalentTo(new StampId?[] { second });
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
        provenance.Claim(5, 5, 0, 5, ProvenancePass.Ground);
        provenance.AddStep(Step("ground", BuildStepKinds.Ground, ((5, 5), (0, 5))));
        provenance.Claim(5, 5, 4, 8, ProvenancePass.Structure, wall);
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
        provenance.Claim(5, 5, 0, 10, ProvenancePass.Structure, house);
        provenance.AddStep(Step("structures", BuildStepKinds.Structures, ((5, 5), (0, 10))));
        provenance.Claim(5, 5, 0, 3, ProvenancePass.Prop, new StampId("flora", "f", 0));
        provenance.AddStep(Step("props", BuildStepKinds.Props, ((5, 5), (0, 3))));

        await Assert.That(provenance.TopAt(5, 5)?.Owner).IsEqualTo(house);
        await Assert.That(provenance.StackAt(5, 5).Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_claim_owning_no_course_is_dropped()
    {
        var provenance = new WorldProvenance();
        provenance.Claim([(5, 5)], new Dictionary<(int X, int Z), CourseSet> { [(5, 5)] = default },
                         ProvenancePass.Structure, new StampId("spawn", "red", 0));
        provenance.AddStep(Step("structures", BuildStepKinds.Structures));

        await Assert.That(provenance.StackAt(5, 5)).IsEmpty();
        await Assert.That(provenance.TopAt(5, 5)).IsNull();
    }

    [Test]
    public async Task A_block_a_step_removed_belongs_to_no_claim()
    {
        var provenance = new WorldProvenance();
        provenance.Claim(5, 5, 0, 9, ProvenancePass.Ground);
        provenance.AddStep(Step("ground", BuildStepKinds.Ground, ((5, 5), (0, 9))));
        provenance.AddStep(Step("carve cave", BuildStepKinds.Carve, ((5, 5), (4, 6))) with
            { Removed = new Dictionary<(int X, int Z), CourseSet> { [(5, 5)] = CourseSet.Span(4, 6) } });

        await Assert.That(provenance.ClaimAt(5, 5, 5)).IsNull();
        await Assert.That(provenance.ClaimAt(5, 3, 5)?.Owner).IsEqualTo(RecordFixtures.Ground);
        await Assert.That(provenance.ClaimAt(5, 7, 5)?.Owner).IsEqualTo(RecordFixtures.Ground);
    }

    private static BuildStep Step(string stage, string kind, params ((int X, int Z) Cell, (int Floor, int TopCourse) Span)[] courses) =>
        new(stage, kind, courses.ToDictionary(entry => entry.Cell, entry => CourseSet.Span(entry.Span.Floor, entry.Span.TopCourse)));
}
