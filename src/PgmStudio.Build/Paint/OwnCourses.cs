using PgmStudio.Minecraft.Anvil;
using PgmStudio.Measures;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Painting;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Paint;

/// <summary>The courses each shape of one material adds to the ground, which are the ones its material paints.</summary>
internal sealed class OwnCourses
{
    private readonly Dictionary<Column, List<(string Shape, CourseSet Courses)>> _added = [];
    private readonly VoxelWorld _world;
    private readonly IReadOnlyDictionary<Column, int> _tops;
    private readonly Func<int, int, CellPaint> _paintAt;
    private readonly IReadOnlyList<Frame>? _images;

    /// <summary>Reads what each shape that stands on ground added to the columns of a layer.</summary>
    /// <param name="world">The world before its paint.</param>
    /// <param name="moves">What made the ground, in order.</param>
    /// <param name="tops">The first air course over each column of the layer.</param>
    /// <param name="paintAt">What paints each cell of the layer.</param>
    /// <param name="images">The frames of the paint pieces.</param>
    public OwnCourses(VoxelWorld world, IReadOnlyList<GroundMove> moves, IReadOnlyDictionary<Column, int> tops,
        Func<int, int, CellPaint> paintAt, IReadOnlyList<Frame>? images = null)
    {
        (_world, _tops, _paintAt, _images) = (world, tops, paintAt, images);
        if (tops.Keys.Select(cell => paintAt(cell.X, cell.Z).Over).FirstOrDefault(over => over is not null) is not { Standing: var standing }) return;
        foreach (var move in moves)
        {
            foreach (var drawn in move.Drawn)
                if (standing.TryGetValue(drawn.Piece.Unit, out var shape) && shape.Solid) Add(drawn.Piece.Unit, drawn.Courses);
            if (move.Maker is { Kind: PieceKinds.Shape } maker && standing.ContainsKey(maker.Unit)) Add(maker.Unit, move.Courses);
        }
    }

    private void Add(string shape, IReadOnlyDictionary<Column, CourseSet> columns)
    {
        foreach (var (cell, courses) in columns)
            if (_added.TryGetValue(cell, out var here)) here.Add((shape, courses));
            else _added[cell] = [(shape, courses)];
    }

    /// <summary>The parts of a column by what paints them, top part first, each with its lowest course.</summary>
    /// <param name="cell">The column.</param>
    /// <param name="whole">What paints it by its surface.</param>
    /// <param name="teamDamage">The team colour there, or -1.</param>
    /// <param name="ground">The layer's smoothed ground.</param>
    public IEnumerable<(ColumnDecision Part, int From)> Split(Column cell, ColumnDecision whole, int teamDamage, SmoothedGround ground)
    {
        if (whole.Paint.Over is not { } over)
        {
            yield return (whole, 0);
            yield break;
        }
        var (part, lowest) = (whole, Lowest(cell, over));
        yield return (part, lowest);
        foreach (var (shape, courses) in Enumerable.Reverse(_added.GetValueOrDefault(cell) ?? []))
        {
            var own = courses.Intersect(CourseSet.Span(0, lowest - 1));
            if (shape == over.Shape || own.IsEmpty) continue;
            if (own.Highest < lowest - 1)
            {
                part = Under(over.Ground);
                lowest = own.Highest + 1;
                yield return (part, lowest);
            }
            part = Under(over.Standing[shape].Paint with { Image = whole.Paint.Image });
            lowest = own.Lowest;
            yield return (part, lowest);
        }
        if (lowest > whole.Column.Base) yield return (Under(over.Ground), 0);

        ColumnDecision Under(CellPaint paint)
        {
            var top = BlockRead.Top(_world, cell.X, cell.Z, lowest - 1) is { } solid ? solid.At.Y + 1 : 0;
            var covered = top == lowest && TerrainPainter.ColumnBlocks(cell.X, cell.Z, part.Column, part.Paint.Theme, teamDamage, whole.Sample, ground, part.Turn)
                .Any(block => block.Y == lowest && TerrainProfile.Covers(block.Id));
            var column = whole.Column with { SurfaceTop = top, Covered = covered, Structure = false };
            return new ColumnDecision(column, whole.Sample, paint, PaintRule.First(paint.Rules, cell, column, whole.Sample), null, TerrainPainter.TurnOf(_images, paint));
        }
    }

    private int Lowest(Column cell, StoodOn over)
    {
        var top = _tops[cell];
        var added = _added.GetValueOrDefault(cell)?.LastOrDefault(one => one.Shape == over.Shape).Courses.Count ?? 0;
        var lowest = top - Math.Max(1, added);
        if (over.Standing[over.Shape] is { Drapes: false, Solid: false })
            foreach (var beside in new Column(cell.X, cell.Z).Beside())
                if (_tops.TryGetValue(beside, out var stands) && _paintAt(beside.X, beside.Z).Over?.Shape == over.Shape)
                    lowest = Math.Min(lowest, stands);
        return Math.Max(0, lowest);
    }
}
