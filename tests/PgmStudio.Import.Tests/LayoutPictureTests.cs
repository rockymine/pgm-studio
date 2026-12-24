using PgmStudio.Export.Authors.Composition;
using PgmStudio.Render.Debug;
using PgmStudio.Data.Compose;
using PgmStudio.Geom;

namespace PgmStudio.Import.Tests;

/// <summary>A layout's picture is its ground, its shapes' edges, its rooms and its build zone and nothing else: no numbers, labels, legend,
/// title or rulers, and no margin round the plot.</summary>
public sealed class LayoutPictureTests
{
    [Test]
    public async Task A_composed_board_draws_as_its_ground_and_build_zone_alone()
    {
        var sketch = ComposedSketch.Of(Composer.ComposeStages(new ComposeRequest(10, seed: 1)));

        var svg = LayoutPicture.Svg(sketch.Layout.ToJson(), sketch.Intent, 2);
        var board = LayoutPicture.Of(sketch.Layout.ToJson(), sketch.Intent);

        await Assert.That(board.Heights!.Count).IsGreaterThan(0);
        await Assert.That(board.EdgeSets.Count(set => set.Color == DebugColors.BuildZone)).IsGreaterThan(0).Because("the build zone is outlined");
        await Assert.That(board.ColumnSets.Count(set => set.Color == DebugColors.Spawn)).IsEqualTo(2).Because("each team's spawn room is tinted");
        await Assert.That(board.ColumnSets.Count(set => set.Color == DebugColors.Room))
            .IsEqualTo(PgmStudio.Intent.SymmetryExpander.Expand(sketch.Intent).Wools!.Count).Because("each wool room is tinted");
        await Assert.That(board.EdgeSets.Count).IsGreaterThan(0).Because("every shape is outlined");
        await Assert.That(board.Regions).IsEmpty().Because("the build zone is outlined inside its blocks");
        await Assert.That(svg.Contains("<text")).IsFalse().Because("a bare picture prints no number, label or legend");
        await Assert.That(svg.Contains("viewBox='34 34 ")).IsTrue().Because("the picture starts at the plot, with no margin");
    }
}
