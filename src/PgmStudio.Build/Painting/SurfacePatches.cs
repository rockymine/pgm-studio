using PgmStudio.Geom;
using PgmStudio.Vocabulary;
namespace PgmStudio.Build.Painting;

/// <summary>What decided a column's top courses: the bucket its top band is, the paint rule it met, and the
/// material its ground conditions picked (<see cref="Materials.Decided"/>). Two columns with equal choices under one
/// theme show one surface.</summary>
public readonly record struct SurfaceChoice(TerrainBucket Bucket, PaintRule? Rule, TerrainMaterial Material);

/// <summary>One column as the patch floor reads it, <paramref name="Fold"/> the cell its orbit folds to.</summary>
public readonly record struct PatchColumn(SurfaceChoice Choice, TerrainTheme Theme, Column Fold, bool Held);

/// <summary>
/// The patch floor: a connected patch of one surface smaller
/// than its theme's <see cref="TerrainTheme.PatchFloor"/> takes the surface of the ground around it, so a cut placed
/// on a common slope paints a few patches rather than a speckle.
/// </summary>
public static class SurfacePatches
{
    /// <summary>The choice each column of a dropped patch takes: the one most of its kept bordering columns hold.</summary>
    public static IReadOnlyDictionary<Column, SurfaceChoice> Settle(
        IReadOnlyDictionary<Column, PatchColumn> columns)
    {
        var patchOf = new Dictionary<Column, int>(columns.Count);
        var patches = new List<List<Column>>();
        foreach (var (start, column) in columns)
        {
            if (column.Held || patchOf.ContainsKey(start)) continue;
            var patch = new List<Column> { start };
            patchOf[start] = patches.Count;
            for (var i = 0; i < patch.Count; i++)
                foreach (var next in Neighbours(patch[i]))
                    if (!patchOf.ContainsKey(next) && columns.TryGetValue(next, out var other) && !other.Held
                        && SamePatch(column, other))
                    {
                        patchOf[next] = patches.Count;
                        patch.Add(next);
                    }
            patches.Add(patch);
        }

        var dropped = patches.Select(patch => patch.Count < Floor(columns[patch[0]].Theme)).ToArray();
        var settled = new Dictionary<Column, SurfaceChoice>();
        for (var index = 0; index < patches.Count; index++)
        {
            if (!dropped[index]) continue;
            var own = columns[patches[index][0]];
            var tally = new List<(SurfaceChoice Choice, int Count, Column Least)>();
            var seen = new HashSet<Column>();
            foreach (var cell in patches[index])
                foreach (var next in Neighbours(cell))
                {
                    if (!seen.Add(next) || !patchOf.TryGetValue(next, out var at) || at == index || dropped[at]) continue;
                    var border = columns[next];
                    if (border.Choice.Bucket != own.Choice.Bucket || !border.Theme.Equals(own.Theme)) continue;
                    var found = tally.FindIndex(entry => entry.Choice.Equals(border.Choice));
                    if (found < 0) tally.Add((border.Choice, 1, border.Fold));
                    else tally[found] = (tally[found].Choice, tally[found].Count + 1, Least(tally[found].Least, border.Fold));
                }
            if (tally.Count == 0) continue;
            var taken = tally.OrderByDescending(entry => entry.Count)
                             .ThenBy(entry => entry.Least.X).ThenBy(entry => entry.Least.Z).First().Choice;
            foreach (var cell in patches[index]) settled[cell] = taken;
        }
        return settled;
    }

    private static int Floor(TerrainTheme theme) => Math.Max(0, theme.PatchFloor ?? TerrainTheme.DefaultPatchFloor);

    private static bool SamePatch(PatchColumn one, PatchColumn other) =>
        one.Choice.Equals(other.Choice) && one.Theme.Equals(other.Theme);

    private static Column Least(Column one, Column other) =>
        one.X < other.X || (one.X == other.X && one.Z <= other.Z) ? one : other;

    private static IEnumerable<Column> Neighbours(Column cell)
    {
        yield return (cell.X + 1, cell.Z);
        yield return (cell.X - 1, cell.Z);
        yield return (cell.X, cell.Z + 1);
        yield return (cell.X, cell.Z - 1);
    }
}
