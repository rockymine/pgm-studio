using PgmStudio.Geom;
using PgmStudio.Render.Isometric;

namespace PgmStudio.Render.Tests;

public sealed class CubePictureTests
{
    private static readonly Dictionary<BlockPlace, int> Blocks = new()
    {
        [new(0, 4, 0)] = 0x3C7EC8, [new(1, 4, 0)] = 0x3C7EC8, [new(1, 5, 0)] = 0xC8603C,
    };

    private static readonly BoardIsometric.LegendRow[] Legend = [new("laid", 0x3C7EC8, 2), new("removed", 0xC8603C, 1)];

    [Test]
    public async Task The_legend_stands_beside_the_cubes()
    {
        var bare = BoardIsometric.Cubes(Blocks, [], 0, 4, false, "test")!;
        var listed = BoardIsometric.Cubes(Blocks, Legend, 0, 4, false, "test")!;

        await Assert.That(Width(listed)).IsGreaterThan(Width(bare));
    }

    [Test]
    public async Task The_picture_is_drawn_both_ways_up()
    {
        var upright = BoardIsometric.Cubes(Blocks, Legend, 0, 4, false, "test")!;
        var turned = BoardIsometric.Cubes(Blocks, Legend, 0, 4, true, "test")!;

        await Assert.That(turned.SequenceEqual(upright)).IsFalse();
    }

    [Test]
    public async Task No_block_draws_nothing() =>
        await Assert.That(BoardIsometric.Cubes(new Dictionary<BlockPlace, int>(), Legend, 0, 4, false, "test")).IsNull();

    // the width stands in the header of a PNG, big-endian at byte 16
    private static int Width(byte[] png) => png[16] << 24 | png[17] << 16 | png[18] << 8 | png[19];
}
