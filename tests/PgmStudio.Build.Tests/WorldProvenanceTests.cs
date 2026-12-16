using PgmStudio.World;
using PgmStudio.Domain;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;
namespace PgmStudio.Build.Tests;

/// <summary>The build-pass provenance record: which layer claimed each column, last, so a renderer
/// can answer Ground/Structure from a recorded fact rather than from the block's own material.</summary>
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
        provenance.AddStep(new BuildStep("ground", BuildStepKinds.Ground, new Dictionary<(int X, int Z), (int Floor, int TopCourse)>()));
        provenance.Claim(5, 5, ProvenancePass.Structure, new StampId("wall", "w", 0));
        provenance.Claim(6, 5, ProvenancePass.Structure, new StampId("wall", "w", 0));
        provenance.AddStep(new BuildStep("structures", BuildStepKinds.Structures, new Dictionary<(int X, int Z), (int Floor, int TopCourse)>()));
        provenance.AddStep(new BuildStep("paint", BuildStepKinds.Paint, new Dictionary<(int X, int Z), (int Floor, int TopCourse)>()));

        await Assert.That(provenance.Steps[0].Claims[(5, 5)].Pass).IsEqualTo(ProvenancePass.Ground);
        await Assert.That(provenance.Steps[1].Claims.Count).IsEqualTo(2);
        await Assert.That(provenance.Steps[2].Claims.Count).IsEqualTo(0);
        await Assert.That(provenance.PassAt(5, 5)).IsEqualTo(ProvenancePass.Structure);
    }

    [Test]
    public async Task An_unclaimed_column_answers_null()
    {
        var provenance = new WorldProvenance();
        await Assert.That(provenance.PassAt(5, 5)).IsNull();
    }

    [Test]
    public async Task A_claimed_column_answers_its_layer()
    {
        var provenance = new WorldProvenance();
        provenance.Claim(5, 5, ProvenancePass.Structure);
        await Assert.That(provenance.PassAt(5, 5)).IsEqualTo(ProvenancePass.Structure);
    }

    [Test]
    public async Task A_later_claim_overwrites_an_earlier_one_at_the_same_column()
    {
        // The whole of "placement order": the rasterizer claims Ground first, a stamp claims Structure over
        // it later, and the later claim is what a render must read.
        var provenance = new WorldProvenance();
        provenance.Claim(5, 5, ProvenancePass.Ground);
        provenance.Claim(5, 5, ProvenancePass.Structure);
        await Assert.That(provenance.PassAt(5, 5)).IsEqualTo(ProvenancePass.Structure);
    }

    [Test]
    public async Task An_earlier_claim_after_a_later_one_still_wins_because_it_was_called_last()
    {
        // The record has no notion of "pass order" beyond call order — a caller claiming Ground after
        // Structure genuinely means the column reverted, which is not a case any pass produces today but is
        // worth the record being honest about rather than pinning Structure as sticky.
        var provenance = new WorldProvenance();
        provenance.Claim(5, 5, ProvenancePass.Structure);
        provenance.Claim(5, 5, ProvenancePass.Ground);
        await Assert.That(provenance.PassAt(5, 5)).IsEqualTo(ProvenancePass.Ground);
    }

    [Test]
    public async Task ClaimRect_covers_every_inclusive_column_and_nothing_outside_it()
    {
        var provenance = new WorldProvenance();
        provenance.ClaimRect(0, 0, 2, 2, ProvenancePass.Structure);

        await Assert.That(provenance.PassAt(0, 0)).IsEqualTo(ProvenancePass.Structure);
        await Assert.That(provenance.PassAt(2, 2)).IsEqualTo(ProvenancePass.Structure);   // inclusive corner
        await Assert.That(provenance.PassAt(1, 1)).IsEqualTo(ProvenancePass.Structure);
        await Assert.That(provenance.PassAt(3, 0)).IsNull();                               // one past the edge
        await Assert.That(provenance.Count).IsEqualTo(9);
    }

    [Test]
    public async Task Claim_over_a_cell_set_writes_every_cell_once()
    {
        var provenance = new WorldProvenance();
        provenance.Claim([(0, 0), (1, 0), (1, 1)], ProvenancePass.Ground);
        await Assert.That(provenance.Count).IsEqualTo(3);
        await Assert.That(provenance.PassAt(1, 1)).IsEqualTo(ProvenancePass.Ground);
    }

    [Test]
    public async Task An_unclaimed_column_answers_no_owner_as_well_as_no_layer()
    {
        var provenance = new WorldProvenance();
        await Assert.That(provenance.OwnerAt(5, 5)).IsNull();
    }

    [Test]
    public async Task A_claim_with_no_owner_answers_null_while_its_layer_still_answers()
    {
        // NoOwner is a real, recorded answer — the column was claimed, by nothing identified — and has to
        // read differently from a column nothing ever claimed at all.
        var provenance = new WorldProvenance();
        provenance.Claim(5, 5, ProvenancePass.Ground);
        await Assert.That(provenance.OwnerAt(5, 5)).IsNull();
    }

    [Test]
    public async Task A_claim_carries_the_owner_it_was_given()
    {
        var provenance = new WorldProvenance();
        provenance.Claim(5, 5, ProvenancePass.Structure, new StampId("house", "d-h1", 0));
        await Assert.That(provenance.OwnerAt(5, 5)).IsEqualTo(new StampId("house", "d-h1", 0));
    }

    [Test]
    public async Task A_later_claim_overwrites_an_earlier_claims_owner_too()
    {
        var provenance = new WorldProvenance();
        provenance.Claim(5, 5, ProvenancePass.Structure, new StampId("house", "d-h1", 0));
        provenance.Claim(5, 5, ProvenancePass.Structure, new StampId("house", "d-h2", 0));
        await Assert.That(provenance.OwnerAt(5, 5)).IsEqualTo(new StampId("house", "d-h2", 0));
    }

    [Test]
    public async Task ClaimRect_gives_every_column_in_it_the_same_owner()
    {
        var provenance = new WorldProvenance();
        provenance.ClaimRect(0, 0, 2, 2, ProvenancePass.Structure, new StampId("wool", "0", 0));
        await Assert.That(provenance.OwnerAt(0, 0)).IsEqualTo(new StampId("wool", "0", 0));
        await Assert.That(provenance.OwnerAt(2, 2)).IsEqualTo(new StampId("wool", "0", 0));
    }

    [Test]
    public async Task Claim_over_a_cell_set_gives_every_cell_the_same_owner()
    {
        var provenance = new WorldProvenance();
        provenance.Claim([(0, 0), (1, 0)], ProvenancePass.Structure, new StampId("house", "d-h1", 0));
        await Assert.That(provenance.OwnerAt(0, 0)).IsEqualTo(new StampId("house", "d-h1", 0));
        await Assert.That(provenance.OwnerAt(1, 0)).IsEqualTo(new StampId("house", "d-h1", 0));
    }

    [Test]
    [Arguments(ProvenancePass.Prop, "tree", true)]
    [Arguments(ProvenancePass.Prop, "boulder", true)]
    [Arguments(ProvenancePass.Prop, "flora", false)]
    [Arguments(ProvenancePass.Prop, "fluid", false)]
    [Arguments(ProvenancePass.Prop, "stroke", false)]
    [Arguments(ProvenancePass.Structure, "house", false)]
    public async Task Only_a_tree_or_a_boulder_stands_as_a_prop_volume(ProvenancePass pass, string kind, bool volume)
    {
        var provenance = new WorldProvenance();
        provenance.Claim(0, 0, pass, new StampId(kind, "p", 0));
        await Assert.That(provenance.PropVolumeAt(0, 0)).IsEqualTo(volume);
        await Assert.That(provenance.PropVolumeAt(1, 0)).IsFalse();
    }

    [Test]
    public async Task A_column_remembers_every_identified_claim_it_held_in_order()
    {
        var provenance = new WorldProvenance();
        var spawn = new StampId("spawn", "red", 0);
        var road = new StampId("stroke", "the-road", 0);
        provenance.Claim(0, 0, ProvenancePass.Ground);
        provenance.Claim(0, 0, ProvenancePass.Structure, spawn);
        provenance.Claim(0, 0, ProvenancePass.Structure, spawn);
        provenance.Claim(0, 0, ProvenancePass.Prop, road);

        await Assert.That(provenance.OwnerAt(0, 0)).IsEqualTo(road);
        await Assert.That(provenance.HeldAt(0, 0)).IsEquivalentTo(
            new[] { (ProvenancePass.Structure, spawn), (ProvenancePass.Prop, road) },
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(provenance.HeldAt(1, 0)).IsEmpty();
    }
}
