using PgmStudio.Render.Debug;
using PgmStudio.Intent;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Data.Compose;

/// <summary>
/// The picture of a layout and nothing else: the ground its sketch raises, lit by height, on the void, the edges of
/// the shapes it is drawn from, the spawn and wool rooms tinted and the build zone outlined, drawn by <see cref="DebugBoardSvg"/> with no numbers, rulers, legend, title or labels. A
/// card, a probe and a library board are drawn this way, so a board reads the same wherever it is shown.
/// </summary>
public static class LayoutPicture
{
    /// <summary>The edge every shape is outlined in: darker than the ground, so the shapes read without colour.</summary>
    private const string ShapeEdge = "#3b4150";

    /// <summary>The ground of a layout, its shapes' edges, and the rooms and build areas of <paramref name="intent"/>.</summary>
    public static DebugBoard Of(string layoutJson, MapIntent? intent = null)
    {
        var board = new DebugBoard
        {
            Heights = SketchRasterizer.Courses(SketchRasterizer.RasterizeColumns(layoutJson))
                .ToDictionary(column => column.Key, column => column.Value.Highest),
        };
        foreach (var (_, _, _, columns) in SketchRasterizer.ShapeOutlines(layoutJson))
            board.Outline(columns, "", ShapeEdge);
        if (intent is null) return board;

        foreach (var room in ProjectedLayout.RoomsOf(layoutJson, intent))
        {
            var color = room.Role switch
            {
                StructuralRoles.Spawn => DebugColors.Spawn,
                StructuralRoles.WoolRoom => DebugColors.Room,
                _ => null,
            };
            if (color is null || SketchRasterizer.CoveredBy(room) is not { IsEmpty: false } columns) continue;
            board.Columns(columns, "", color, 0.45);
            board.Outline(columns, "", color);
        }
        var areas = intent.Played().Build?.Areas ?? [];
        foreach (var area in areas) board.Outline(PgmStudio.Geom.Columns.Of(area.Cells()), "", DebugColors.BuildZone);
        return board;
    }

    /// <summary>The bare picture of <paramref name="layoutJson"/>, <paramref name="cellPixels"/> pixels a block.</summary>
    public static string Svg(string layoutJson, MapIntent? intent, int cellPixels) =>
        DebugBoardSvg.Render(Of(layoutJson, intent), DebugView.Bare(cellPixels));
}
