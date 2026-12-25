using PgmStudio.Geom;
using PgmStudio.Render.Isometric;

namespace PgmStudio.Render.Tests;

public sealed class MoldPictureTests
{
    private static readonly IReadOnlyList<(string Piece, IReadOnlyCollection<BlockPlace> Blocks)> Removed =
        [("carve:way", [new BlockPlace(0, 4, 0), new BlockPlace(1, 4, 0), new BlockPlace(1, 5, 0), new BlockPlace(1, 7, 0)])];

    [Test]
    public async Task The_mold_is_drawn_both_ways_up()
    {
        var upright = BoardIsometric.Mold([Removed[0].Blocks], 0, 4, "test", upsideDown: false);
        var turned = BoardIsometric.Mold([Removed[0].Blocks], 0, 4, "test", upsideDown: true);

        await Assert.That(upright).IsNotNull();
        await Assert.That(turned!.SequenceEqual(upright!)).IsFalse();
    }

    [Test]
    public async Task The_text_counts_each_piece_and_its_floor_by_height() =>
        await Assert.That(BoardIsometric.MoldText(Removed))
            .Contains("carve:way  4 blocks  y 4..7\n  floor  y4 x2");
}
