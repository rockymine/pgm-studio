using PgmStudio.Analysis.Playability;
using PgmStudio.Build.Render;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Render.Debug;
using PgmStudio.Render.Colour;

namespace PgmStudio.Api.Services;

/// <summary>The debug boards of a coverage read and of a comparison of two builds.</summary>
public static class MeasuredBoards
{
    /// <summary>The ground by how it is used, with every place a walk was read from.</summary>
    public static DebugBoard Coverage(GroundCoverage.Result coverage, string title)
    {
        var area = ColumnRect.FromSize(coverage.MinX, coverage.MinZ, coverage.Width, coverage.Height);
        var board = new DebugBoard { Title = title, Ground = [area], Tones = new Dictionary<(int X, int Z), int>() };
        foreach (var held in area.Cells().Zip(coverage.Cells).GroupBy(cell => cell.Second, cell => ((int X, int Z))cell.First)
                     .Where(held => held.Key != GroundCoverage.Void).OrderBy(held => held.Key))
        {
            var name = GroundCoverage.Classes[held.Key];
            board.Painted(held, name, GroundCoverage.ClassColors[name]);
        }
        foreach (var marker in coverage.Markers) board.Mark(marker.X, marker.Z, marker.Kind, ObjectiveColors.Css(marker.Kind));
        return board;
    }

    private static readonly (WorldDiff.Changes Kind, string Label, string Color)[] ChangeKinds =
    [
        (WorldDiff.Changes.Ground, "ground changed", "#e8a33d"),
        (WorldDiff.Changes.Surface, "surface block changed", "#3db8e8"),
        (WorldDiff.Changes.Structure, "something on or in the ground changed", "#d04dd0"),
    ];

    /// <summary>The ground heights of two builds of a board, with the columns that changed coloured by what changed.</summary>
    public static DebugBoard Changed(WorldDiff world, IReadOnlyDictionary<(int X, int Z), int> before,
        IReadOnlyDictionary<(int X, int Z), int> after, string title)
    {
        var heights = new Dictionary<(int X, int Z), int>(before);
        foreach (var (cell, top) in after) heights[cell] = top;
        var board = new DebugBoard { Heights = heights, Title = title };
        foreach (var (kind, label, color) in ChangeKinds)
            if (world.Of(kind) is { Count: > 0 } cells) board.Painted(cells, $"{label}, {cells.Count} columns", color);
        return board;
    }
}
