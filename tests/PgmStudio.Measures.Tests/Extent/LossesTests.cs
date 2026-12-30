using PgmStudio.Geom;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

public sealed class LossesTests
{
    private static readonly PieceId Boulder = new(PieceKinds.Boulder, "rock", 0);
    private static readonly PieceId House = new(PieceKinds.House, "mill", 0);
    private static readonly PieceId Deck = new(PieceKinds.Object, "deck", 0);

    private static WorldProvenance Standing()
    {
        var record = SpaceFixtures.Record();
        record.LayRect(0, 0, 3, 0, 10, 11, Boulder);
        return record;
    }

    private static IEnumerable<(int X, int Y, int Z, PieceId By, Taken How)> Of(WorldProvenance record, PieceId piece) =>
        Losses.Of(record).Where(loss => loss.Piece == piece).SelectMany(loss => loss.Blocks.Select(at => (at.X, at.Y, at.Z, loss.By.Piece, loss.How)));

    [Test]
    public async Task A_block_laid_over_removed_or_coloured_by_another_piece_is_lost_and_names_it()
    {
        var record = Standing();
        record.Lay(1, 0, 10, 10, House);
        record.AddStep(new BuildStep(BuildStages.Caves, BuildOperations.Change, Deck) { Removed = [new StepPart(null, RecordFixtures.Courses([(2, 0)], 11, 11))] });
        record.Paint([(3, 0)], 11, 11, "moss");

        await Assert.That(Of(record, Boulder)).IsEquivalentTo(new[]
        {
            (1, 10, 0, House, Taken.Replaced), (2, 11, 0, Deck, Taken.Removed),
            (3, 11, 0, new PieceId(PieceKinds.Paint, "moss", 0), Taken.Coloured),
        });
    }

    [Test]
    public async Task A_block_its_own_piece_changes_or_lays_again_is_kept()
    {
        var record = Standing();
        record.Lay(0, 0, 10, 10, Boulder);
        record.Lay(1, 0, 10, 11, House);
        record.Lay(1, 0, 11, 11, Boulder);

        await Assert.That(Of(record, Boulder)).IsEquivalentTo([(1, 10, 0, House, Taken.Replaced)]);
        await Assert.That(Of(record, House)).IsEquivalentTo([(1, 11, 0, Boulder, Taken.Replaced)]);
    }

    [Test]
    public async Task A_block_taken_twice_is_lost_once_by_each_piece_that_held_it()
    {
        var record = Standing();
        record.Paint([(1, 0)], 10, 10, "moss");
        record.Lay(1, 0, 10, 10, House);
        record.Lay(1, 0, 10, 10, Deck);

        await Assert.That(Of(record, Boulder)).IsEquivalentTo([(1, 10, 0, House, Taken.Replaced)]);
        await Assert.That(Of(record, House)).IsEquivalentTo([(1, 10, 0, Deck, Taken.Replaced)]);
    }

    [Test]
    public async Task The_losses_of_one_piece_read_the_same_alone_as_among_all()
    {
        var record = Standing();
        record.Lay(1, 0, 10, 10, House);
        record.Lay(1, 0, 10, 11, Deck);

        var alone = Losses.Of(record, new HashSet<PieceId> { Boulder });

        await Assert.That(alone.All(loss => loss.Piece == Boulder)).IsTrue();
        await Assert.That(alone.SelectMany(loss => loss.Blocks.Select(at => (at.X, at.Y, at.Z, loss.By.Piece, loss.How)))).IsEquivalentTo(Of(record, Boulder));
    }

    [Test]
    public async Task The_share_counts_the_blocks_gone_out_of_those_laid_and_leaves_colours_out()
    {
        var record = Standing();
        record.Lay(0, 0, 10, 11, House);
        record.Paint([(3, 0)], 10, 11, "moss");

        var lost = Losses.Of(record).Where(loss => loss.Piece == Boulder);

        await Assert.That(Losses.Share(record, Boulder, lost)).IsEqualTo(0.25);
        await Assert.That(Losses.Share(record, Boulder, [])).IsEqualTo(0.0);
    }

    [Test]
    public async Task The_catalogue_reads_the_blocks_and_the_share_a_piece_lost_and_what_took_them()
    {
        var record = Standing();
        record.Lay(0, 0, 10, 11, House);
        var space = new Space(record);
        TakesReading Taking(MeasureValue value) => MeasureCatalogue.Row(new(MeasureName.Extent, MeasureWay.Count, value, MeasuredPlaces.Lost))!.Read!;

        var blocks = Taking(MeasureValue.Count)(space, Boulder, null, 1)!.Single();
        var share = Taking(MeasureValue.Ratio)(space, Boulder, null, 1)!.Single();

        await Assert.That((blocks.Value, share.Value, blocks.Against)).IsEqualTo((2.0, 0.25, (Subject?)House));
        await Assert.That(blocks.Where!).IsEquivalentTo(new BlockPlace[] { (0, 10, 0), (0, 11, 0) });
        await Assert.That(Taking(MeasureValue.Count)(space, House, null, 1)!).IsEmpty();
    }
}
