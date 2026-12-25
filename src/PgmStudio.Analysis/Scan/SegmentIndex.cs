using PgmStudio.Geom;

namespace PgmStudio.Analysis.Scan;

/// <summary>
/// Vertical-segment terrain index: solid Y-ranges per (x,z) column, and the floor marks, the y=0 blocks no
/// segment holds. The single source for Y=0 presence (buildability void) and for which columns hold a block.
/// </summary>
public sealed class SegmentIndex
{
    private readonly Dictionary<Column, List<(int ys, int ye)>> _byCol = new();
    private readonly HashSet<Column> _floorMarks;

    public SegmentIndex(IEnumerable<(int x, int z, int ys, int ye)> rows, IEnumerable<Column>? floorMarks = null)
    {
        foreach (var (x, z, ys, ye) in rows)
        {
            if (!_byCol.TryGetValue((x, z), out var list)) { list = []; _byCol[(x, z)] = list; }
            list.Add((ys, ye));
        }
        _floorMarks = floorMarks is null ? [] : [.. floorMarks];
    }

    /// <summary>Columns whose block at y 0 is a floor mark: solid to PGM's void filter, and nothing to stand on.</summary>
    public IReadOnlySet<Column> FloorMarks => _floorMarks;

    /// <summary>Columns PGM's void filter reads as solid: a block at y 0, a segment's or a floor mark's.</summary>
    public HashSet<Column> Y0Columns()
    {
        var columns = _byCol.Where(kv => kv.Value.Any(s => s.ys <= 0 && 0 <= s.ye)).Select(kv => kv.Key).ToHashSet();
        columns.UnionWith(_floorMarks);
        return columns;
    }

    /// <summary>Every column a solid block stands in, at any height.</summary>
    public HashSet<Column> OccupiedColumns() => [.. _byCol.Keys];
}
