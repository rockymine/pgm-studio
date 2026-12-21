using PgmStudio.Geom.Render;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Compose;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Render;

/// <summary>
/// The picture of a layout and nothing else: the ground its sketch raises, lit by height, on the void, the edges of
/// the shapes it is drawn from, the spawn and wool rooms tinted and the build zone outlined, drawn by <see cref="DebugBoardSvg"/> with no numbers, rulers, legend, title or labels. A
/// card, a probe and a library board are drawn this way, so a board reads the same wherever it is shown.
/// </summary>
public static class LayoutPicture
{
    /// <summary>The edge every shape is outlined in: darker than the ground, so the shapes read without colour.</summary>
    private const string ShapeEdge = "#3b4150";

    /// <summary>The ground of <paramref name="layout"/> as a <see cref="DebugBoard"/>: the top of every column it
    /// raises with every shape's edge, and the spawn rooms, wool rooms and build areas of <paramref name="intent"/>
    /// at every symmetry image.</summary>
    public static DebugBoard Of(SketchLayout layout, MapIntent? intent = null)
    {
        var board = new DebugBoard
        {
            Heights = SketchRasterizer.Courses(SketchRasterizer.RasterizeColumns(layout))
                .ToDictionary(column => column.Key, column => column.Value.Highest),
        };
        foreach (var (_, _, _, columns) in SketchRasterizer.ShapeOutlines(layout))
            board.Outline(columns, "", ShapeEdge);
        if (intent is null) return board;

        foreach (var room in RoomShapes.Of(intent, layout.Rooms))
        {
            var color = room.Role switch
            {
                StructuralRoles.Spawn => DebugColors.Spawn,
                StructuralRoles.WoolRoom => DebugColors.Room,
                _ => null,
            };
            if (color is null || SketchRasterizer.CoveredBy(room) is not { IsEmpty: false } columns) continue;
            board.Columns(columns.Select(column => (column.X, column.Z)), "", color, 0.45);
            board.Outline(columns, "", color);
        }
        var areas = SymmetryExpander.Expand(intent).Build?.Areas ?? [];
        foreach (var area in areas) board.Outline(PgmStudio.Geom.Columns.Of(area.Cells().Select(column => (Geom.Column)column)), "", DebugColors.BuildZone);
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
