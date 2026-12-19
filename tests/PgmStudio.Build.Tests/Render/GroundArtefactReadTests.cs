using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Build.Render;
using PgmStudio.Vocabulary;

using PgmStudio.Tests;
namespace PgmStudio.Build.Tests.Render;

/// <summary>A built ground's artefacts, each named by the build step that last laid the ground under it.</summary>
public sealed class GroundArtefactReadTests
{
    private static Dictionary<(int X, int Z), int> Level(int size, int top)
    {
        var surface = new Dictionary<(int X, int Z), int>();
        for (var x = 0; x < size; x++) for (var z = 0; z < size; z++) surface[(x, z)] = top;
        return surface;
    }

    private static Dictionary<(int X, int Z), (int Floor, int TopCourse)> Spans(IEnumerable<(int X, int Z)> cells)
        => cells.ToDictionary(cell => cell, _ => (0, 10));

    [Test]
    public async Task An_artefact_is_laid_by_the_last_ground_step_that_wrote_its_cell()
    {
        var surface = Level(9, 11);
        surface[(4, 4)] = 9;
        var provenance = new WorldProvenance();
        provenance.AddStep(new BuildStep("shapes", BuildStepKinds.Shapes, (Spans(surface.Keys)).Sets()));
        provenance.AddStep(new BuildStep("shape land", BuildStepKinds.Place, (Spans(surface.Keys)).Sets()));
        provenance.AddStep(new BuildStep("shape main-road", BuildStepKinds.Road, (Spans([(4, 4), (4, 5)])).Sets()));
        provenance.AddStep(new BuildStep("ground", BuildStepKinds.Ground, (Spans(surface.Keys)).Sets()));
        provenance.AddStep(new BuildStep("paint", BuildStepKinds.Paint, (Spans(surface.Keys)).Sets()));

        var read = GroundArtefactRead.Of(surface, provenance);

        var hole = read.Found.Single(laid => laid.Kind == ArtefactKinds.Hole);
        await Assert.That(hole.LaidBy).IsEqualTo("shape main-road");
        await Assert.That(hole.Y).IsEqualTo(8);
        var seam = read.Found.Single(laid => laid.Kind == ArtefactKinds.Seam);
        await Assert.That((seam.LaidBy, seam.Artefact.Beside, seam.Artefact.Measure)).IsEqualTo(("shape land", "shape main-road", 2))
            .Because("the road's hole is two under the land round it, a step no walk takes");
        await Assert.That(read.Found.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_column_a_structure_claims_is_not_ground_to_the_read()
    {
        var surface = Level(9, 11);
        surface[(4, 4)] = 14;
        var provenance = new WorldProvenance();
        provenance.Claim(4, 4, 0, 14, new StampId("house", "h", 0));
        provenance.AddStep(new BuildStep("structures", BuildStepKinds.Structures,
            (new Dictionary<(int X, int Z), (int Floor, int TopCourse)> { [(4, 4)] = (0, 14) }).Sets()));

        await Assert.That(GroundArtefactRead.Of(surface, provenance).Found).IsEmpty();

        var bare = new WorldProvenance();
        await Assert.That(GroundArtefactRead.Of(surface, bare).Found.Select(laid => laid.Kind))
            .IsEquivalentTo([ArtefactKinds.LoneBlock, ArtefactKinds.Lip]);
    }

    [Test]
    public async Task Narrowing_keeps_the_kinds_asked_for_whose_middle_cell_lies_in_the_box()
    {
        var surface = Level(20, 11);
        surface[(3, 3)] = 9;
        surface[(15, 15)] = 9;
        surface[(10, 10)] = 13;
        var read = GroundArtefactRead.Of(surface, new WorldProvenance());

        var holes = read.Where(null, new HashSet<string> { ArtefactKinds.Hole });
        await Assert.That(holes.Found.Count).IsEqualTo(2);

        var boxed = read.Where(ColumnRect.Between(0, 0, 5, 5), null);
        await Assert.That(boxed.Found.Single().Artefact.At).IsEqualTo((3, 3));
        await Assert.That(boxed.Columns).IsEqualTo(read.Columns);
    }

    [Test]
    public async Task The_text_counts_every_kind_and_lists_no_more_than_it_is_asked_to()
    {
        var surface = Level(20, 11);
        surface[(3, 3)] = 9;
        surface[(15, 15)] = 9;
        var text = GroundArtefactRead.Of(surface, new WorldProvenance()).Text("board", limit: 1);

        foreach (var kind in ArtefactKinds.All) await Assert.That(text).Contains($"     {kind} ");
        await Assert.That(text).Contains("=== artefacts: 1 of 2 ===");
    }
}
