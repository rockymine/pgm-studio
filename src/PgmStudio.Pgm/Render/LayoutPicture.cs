using PgmStudio.Geom.Render;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Compose;
using PgmStudio.Pgm.Sketch;

namespace PgmStudio.Pgm.Render;

/// <summary>
/// The picture of a layout and nothing else: the ground its sketch raises, lit by height, on the void, with the
/// build zone outlined, drawn by <see cref="DebugBoardSvg"/> with no numbers, rulers, legend, title or labels. A
/// card, a probe and a library board are drawn this way, so a board reads the same wherever it is shown.
/// </summary>
public static class LayoutPicture
{
    /// <summary>The ground of <paramref name="layout"/> as a <see cref="DebugBoard"/>: the top of every column it
    /// raises, and the build areas of <paramref name="intent"/> at every symmetry image as outlines.</summary>
    public static DebugBoard Of(SketchLayout layout, MapIntent? intent = null)
    {
        var board = new DebugBoard
        {
            Heights = SketchRasterizer.Courses(SketchRasterizer.RasterizeColumns(layout))
                .ToDictionary(column => column.Key, column => column.Value.TopCourse),
        };
        var areas = intent is null ? [] : SymmetryExpander.Expand(intent).Build?.Areas ?? [];
        foreach (var area in areas) board.Region(area.Rect, "", DebugColors.BuildZone, filled: false);
        return board;
    }

    /// <summary>The bare picture of <paramref name="layout"/>, <paramref name="cellPixels"/> pixels a block.</summary>
    public static string Svg(SketchLayout layout, MapIntent? intent, int cellPixels) =>
        DebugBoardSvg.Render(Of(layout, intent), DebugView.Bare(cellPixels));

    /// <summary>The bare picture of the sketch a composed board compiles to.</summary>
    public static string Svg(ComposedSketch sketch, int cellPixels) => Svg(sketch.Layout, sketch.Intent, cellPixels);

    /// <summary>The bare picture of the sketch a composed board with no team unit compiles to.</summary>
    public static string Svg(ComposedBoard board, int cellPixels) => Svg(ComposedSketch.Of(board), cellPixels);
}
