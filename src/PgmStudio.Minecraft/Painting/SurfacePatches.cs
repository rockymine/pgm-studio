namespace PgmStudio.Minecraft.Painting;

/// <summary>What decided a column's top courses: the bucket its top band is, the paint rule it met, and the
/// material its ground conditions picked (<see cref="Materials.Decided"/>). Two columns with equal choices under one
/// theme show one surface.</summary>
public readonly record struct SurfaceChoice(TerrainBucket Bucket, PaintRule? Rule, TerrainMaterial Material);

/// <summary>One column as the patch floor reads it: its choice, the theme it paints with, the cell its orbit folds
/// to, and whether a rule held to a place or a modifier decided it.</summary>
public readonly record struct PatchColumn(SurfaceChoice Choice, TerrainTheme Theme, (int X, int Z) Fold, bool Held);

/// <summary>
/// The patch floor (<c>docs/world-export/terrain-painting.md</c>, TP29): a connected patch of one surface smaller
/// than its theme's <see cref="TerrainTheme.PatchFloor"/> takes the surface of the ground around it, so a cut placed
/// on a common slope paints a few patches rather than a speckle.
/// </summary>
public static class SurfacePatches
{
    /// <summary>The choice each column of a dropped patch takes. A patch is the 4-connected columns of one theme and
    /// one choice; it takes the choice most of its bordering columns hold among those of its theme and bucket in
    /// patches that are kept, ties going to the choice whose bordering column folds to the least cell, so every
    /// image of a symmetric board settles alike. A column a held rule decided is never part of a patch and never
    /// what one takes; a patch with no such neighbour keeps its own surface.</summary>
    public static IReadOnlyDictionary<(int X, int Z), SurfaceChoice> Settle(
        IReadOnlyDictionary<(int X, int Z), PatchColumn> columns)
    {
        var patchOf = new Dictionary<(int X, int Z), int>(columns.Count);
        var patches = new List<List<(int X, int Z)>>();
        foreach (var (start, column) in columns)
        {
            if (column.Held || patchOf.ContainsKey(start)) continue;
            var patch = new List<(int X, int Z)> { start };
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
        var settled = new Dictionary<(int X, int Z), SurfaceChoice>();
        for (var index = 0; index < patches.Count; index++)
        {
            if (!dropped[index]) continue;
            var own = columns[patches[index][0]];
            var tally = new List<(SurfaceChoice Choice, int Count, (int X, int Z) Least)>();
            var seen = new HashSet<(int X, int Z)>();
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

    private static (int X, int Z) Least((int X, int Z) one, (int X, int Z) other) =>
        one.X < other.X || (one.X == other.X && one.Z <= other.Z) ? one : other;

    private static IEnumerable<(int X, int Z)> Neighbours((int X, int Z) cell)
    {
        yield return (cell.X + 1, cell.Z);
        yield return (cell.X - 1, cell.Z);
        yield return (cell.X, cell.Z + 1);
        yield return (cell.X, cell.Z - 1);
    }
}
