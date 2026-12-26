using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;
using PgmStudio.Build.Render;
using PgmStudio.Vocabulary;

using PgmStudio.Tests;
namespace PgmStudio.Build.Tests.Render;

/// <summary>A built ground's artefacts, each named by the build step that last laid the ground under it.</summary>
public sealed class GroundArtefactReadTests
{
    private static Dictionary<Column, int> Level(int size, int top)
    {
        var surface = new Dictionary<Column, int>();
        for (var x = 0; x < size; x++) for (var z = 0; z < size; z++) surface[(x, z)] = top;
        return surface;
    }

    private static VoxelWorld Built(IReadOnlyDictionary<Column, int> surface)
    {
        var world = new VoxelWorld();
        foreach (var ((x, z), top) in surface)
            for (var y = 0; y < top; y++) world.SetBlock(x, y, z, Blocks.Stone);
        return world;
    }

    [Test]
    public async Task An_artefact_is_laid_by_the_last_ground_step_that_wrote_its_cell()
    {
        var surface = Level(9, 11);
        surface[(4, 4)] = 9;
        var provenance = new WorldProvenance();
        provenance.Lay(surface.Keys, 0, 10);
        provenance.Lay(surface.Keys, 0, 10, new PieceId(PieceKinds.Shape, "land", 0));
        provenance.Lay([(4, 4), (4, 5)], 0, 10, new PieceId(PieceKinds.Shape, "main-road", 0));
        provenance.Paint(surface.Keys, 0, 10, "grass");

        var read = GroundArtefactRead.Of(surface, provenance, Built(surface));

        var hole = read.Found.Single(laid => laid.Kind == ArtefactKinds.Hole);
        await Assert.That(hole.LaidBy).IsEqualTo("shape:main-road#0");
        await Assert.That(hole.Y).IsEqualTo(8);
        var seam = read.Found.Single(laid => laid.Kind == ArtefactKinds.UnevenSeam);
        await Assert.That((seam.LaidBy, seam.Artefact.Beside, seam.Artefact.Measure)).IsEqualTo(("shape:land#0", "shape:main-road#0", 2))
            .Because("the road's hole is two under the land round it, a step no walk takes");
        await Assert.That(read.Found.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_column_with_a_solid_block_on_its_ground_is_not_ground_to_the_read()
    {
        var surface = Level(9, 11);
        surface[(4, 4)] = 14;
        var world = Built(surface);
        await Assert.That(GroundArtefactRead.Of(surface, new WorldProvenance(), world).Found.Select(laid => laid.Kind))
            .IsEquivalentTo([ArtefactKinds.LoneBlock, ArtefactKinds.Lip]);

        world.SetBlock(4, 14, 4, Blocks.Stone);
        await Assert.That(GroundArtefactRead.Of(surface, new WorldProvenance(), world).Found).IsEmpty();
    }

    [Test]
    public async Task Narrowing_keeps_the_kinds_asked_for_whose_middle_cell_lies_in_the_box()
    {
        var surface = Level(20, 11);
        surface[(3, 3)] = 9;
        surface[(15, 15)] = 9;
        surface[(10, 10)] = 13;
        var read = GroundArtefactRead.Of(surface, new WorldProvenance(), Built(surface));

        var holes = read.Where(null, new HashSet<string> { ArtefactKinds.Hole });
        await Assert.That(holes.Found.Count).IsEqualTo(2);

        var boxed = read.Where(new ColumnRect(0, 0, 6, 6), null);
        await Assert.That(boxed.Found.Single().Artefact.At).IsEqualTo((3, 3));
        await Assert.That(boxed.Columns).IsEqualTo(read.Columns);
    }

    [Test]
    public async Task The_text_counts_every_kind_and_lists_no_more_than_it_is_asked_to()
    {
        var surface = Level(20, 11);
        surface[(3, 3)] = 9;
        surface[(15, 15)] = 9;
        var text = GroundArtefactRead.Of(surface, new WorldProvenance(), Built(surface)).Text("board", limit: 1);

        foreach (var kind in ArtefactKinds.All) await Assert.That(text).Contains($"     {kind} ");
        await Assert.That(text).Contains("=== artefacts: 1 of 2 ===");
    }
}
