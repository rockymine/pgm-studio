using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>The ground of a board as its shapes and modifiers leave it, before the first fix runs.</summary>
internal static class UnfixedGround
{
    public static IReadOnlyList<ColumnSegment> ColumnsOf(string board) =>
        StagedGround.After(board, SketchRasterizer.GroundHistory(board).TakeWhile(move => move.Kind != GroundKinds.Fix).Count()).Columns;

    /// <summary>The exclusive top of the highest run in each column.</summary>
    public static Dictionary<Column, int> Tops(IEnumerable<ColumnSegment> columns) =>
        columns.GroupBy(run => run.Cell).ToDictionary(runs => runs.Key, runs => runs.Max(run => run.YTop));
}
