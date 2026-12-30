using PgmStudio.Vocabulary;
using PgmStudio.World;

using PgmStudio.Tests;
namespace PgmStudio.Build.Tests;

/// <summary>
/// What a provenance claim says about the thing that made it. The record is a structure, not a hand-built string: a string's
/// number would mean the orbit image at one stamp site and a running index into the already-fanned list at every
/// other, so two entries of one form would mean different things and nothing could pair a stamp with its own
/// mirror. What is asserted here is that identity and image are separate answers.
/// </summary>
public sealed class PieceIdTests
{
    [Test]
    public async Task A_stamp_id_names_its_kind_from_the_one_set_or_is_unset()
    {
        await Assert.That(() => new PieceId("ironcube", "0", 0)).Throws<ArgumentException>();
        await Assert.That(() => new PieceId(PieceKinds.Wall, "0", 0) with { Kind = "piece" }).Throws<ArgumentException>();
        await Assert.That(() => System.Text.Json.JsonSerializer.Deserialize<PieceId>("""{"kind":"wool","unit":"0","image":0}""",
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))).Throws<ArgumentException>();
        await Assert.That(default(PieceId).Kind).IsNull();
        foreach (var kind in PieceKinds.All)
            await Assert.That(new PieceId(kind, "0", 0).Kind).IsEqualTo(kind);
    }

    [Test]
    [Arguments("0")]
    [Arguments("market hall")]
    [Arguments("destroyable:destroyable-1")]
    [Arguments("north#2")]
    [Arguments("tree:north#2")]
    public async Task A_written_id_is_read_back_whole_for_every_kind(string unit)
    {
        foreach (var kind in PieceKinds.All)
            foreach (var image in new[] { 0, 3 })
                await Assert.That(PieceWord.Of(new PieceId(kind, unit, image).ToString())).IsEqualTo(new PieceWord(kind, unit, image));
    }

    [Test]
    public async Task Two_images_of_one_unit_share_an_identity_and_differ_only_in_the_image()
    {
        var authored = new PieceId("house", "w1", 0);
        var mirror = authored.At(1);

        await Assert.That(mirror.Identity).IsEqualTo(authored.Identity);
        await Assert.That(mirror.Image).IsEqualTo(1);
        await Assert.That(mirror).IsNotEqualTo(authored);
    }

    [Test]
    public async Task Two_units_of_one_kind_do_not_share_an_identity()
    {
        // The half that matters as much: collapsing the images must not collapse the things.
        await Assert.That(new PieceId("house", "w1", 0).Identity)
                    .IsNotEqualTo(new PieceId("house", "w2", 0).Identity);
        await Assert.That(new PieceId("spawn", "0", 0).Identity)
                    .IsNotEqualTo(new PieceId(PieceKinds.WoolRoom, "0", 0).Identity);
    }

    [Test]
    public async Task A_claim_answers_the_id_that_made_it()
    {
        var provenance = new WorldProvenance();
        var stamp = new PieceId(PieceKinds.House, "h1", 1);
        provenance.LayRect(0, 0, 2, 2, 0, 5, stamp);

        await Assert.That(provenance.StackAt(1, 1).LastOrDefault().Piece).IsEqualTo(stamp);
        await Assert.That(provenance.StackAt(1, 1).LastOrDefault().Piece.Image).IsEqualTo(1);
    }

    [Test]
    public async Task A_ground_claim_names_the_shape_that_laid_it()
    {
        var provenance = new WorldProvenance();
        provenance.Lay(0, 0, 0, 5);

        await Assert.That(provenance.StackAt(0, 0).LastOrDefault().Piece).IsEqualTo(RecordFixtures.Ground);
        await Assert.That(provenance.StackAt(0, 0).LastOrDefault().Piece.OfTheGround).IsTrue();
        await Assert.That(provenance.StackAt(9, 9)).IsEmpty();          // never claimed at all
    }

    [Test]
    public async Task A_piece_claim_is_not_a_structure_claim()
    {
        // The distinction the Piece layer exists for: a reader asking for buildings must not be handed a tree,
        // however the tree's blocks happen to read.
        var provenance = new WorldProvenance();
        provenance.Lay(0, 0, 0, 5, new PieceId("tree", "t1", 0));
        provenance.Lay(1, 0, 0, 5, new PieceId("house", "h1", 0));

        await Assert.That(provenance.StackAt(0, 0).LastOrDefault().Piece.Built).IsFalse();
        await Assert.That(provenance.StackAt(1, 0).LastOrDefault().Piece.Built).IsTrue();
    }

    [Test]
    public async Task An_id_survives_the_sidecar_it_is_written_to()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"stampid-{Guid.NewGuid():N}");
        try
        {
            var written = new WorldProvenance();
            written.Lay(0, 0, 0, 5, new PieceId("tree", "t1", 0));
            written.Lay(1, 0, 0, 5, new PieceId("tree", "t1", 1));
            written.Lay(2, 0, 0, 5, new PieceId("house", "h1", 0));
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;

            // Three fields, three layers, both images — all of it back, or the record proves nothing to a
            // reader that comes to it off disk rather than in memory.
            await Assert.That(read.StackAt(0, 0).LastOrDefault().Piece).IsEqualTo(new PieceId("tree", "t1", 0));
            await Assert.That(read.StackAt(1, 0).LastOrDefault().Piece).IsEqualTo(new PieceId("tree", "t1", 1));
            await Assert.That(read.StackAt(1, 0).LastOrDefault().Piece.Built).IsFalse();
            await Assert.That(read.StackAt(2, 0).LastOrDefault().Piece.Built).IsTrue();
            await Assert.That(read.StackAt(0, 0).LastOrDefault().Piece.Identity).IsEqualTo(read.StackAt(1, 0).LastOrDefault().Piece.Identity);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
