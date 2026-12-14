using PgmStudio.Pgm.Compose;
using PgmStudio.Pgm.Render;

namespace PgmStudio.Pgm.Tests.Render;

/// <summary>A layout's picture is its ground and nothing else: no numbers, labels, legend, title or rulers, and
/// no margin round the plot.</summary>
public sealed class LayoutPictureTests
{
    [Test]
    public async Task A_composed_board_draws_as_its_ground_alone()
    {
        var sketch = ComposedSketch.Of(Composer.ComposeStages(new ComposeRequest(10, seed: 1)));

        var svg = LayoutPicture.Svg(sketch.Layout, 2);
        var board = LayoutPicture.Of(sketch.Layout);

        await Assert.That(board.Heights!.Count).IsGreaterThan(0);
        await Assert.That(svg.Contains("<text")).IsFalse().Because("a bare picture prints no number, label or legend");
        var plot = Geom.ColumnRect.Around(board.Heights.Keys);
        await Assert.That(svg.Contains($"width='{plot.Width * 2}' height='{plot.Depth * 2}'")).IsTrue()
            .Because("the picture is the plot, two pixels a block, with nothing round it");
    }
}
