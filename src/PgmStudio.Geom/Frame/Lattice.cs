namespace PgmStudio.Geom;

/// <summary>The map read in steps of one block along a direction and square to it.</summary>
/// <param name="Origin">The point step 0, 0 stands on.</param>
/// <param name="Along">The way of one step along, one block long.</param>
/// <param name="Across">The way of one step across, one block long.</param>
public readonly record struct Lattice((double X, double Z) Origin, (double X, double Z) Along, (double X, double Z) Across)
{
    /// <summary>The lattice whose steps along run in a direction and whose steps across run a quarter turn from it.</summary>
    /// <param name="origin">The point step 0, 0 stands on.</param>
    /// <param name="towards">The direction, of any length but none.</param>
    public static Lattice Toward((double X, double Z) origin, (double X, double Z) towards)
    {
        var length = Math.Sqrt(towards.X * towards.X + towards.Z * towards.Z);
        var along = (X: towards.X / length, Z: towards.Z / length);
        return new Lattice(origin, along, (-along.Z, along.X));
    }

    /// <summary>The lattice from one point toward another, along the nearer axis save on a diagonal, or null between equal points.</summary>
    /// <param name="first">The point behind.</param>
    /// <param name="second">The point ahead.</param>
    /// <param name="diagonal">How many times longer the longer way may be on a diagonal.</param>
    /// <returns>Steps across count from the middle, along an axis from coordinate 0.</returns>
    public static Lattice? Between((double X, double Z) first, (double X, double Z) second, double diagonal)
    {
        if (first == second) return null;
        var towards = (X: second.X - first.X, Z: second.Z - first.Z);
        var middle = (X: (first.X + second.X) / 2, Z: (first.Z + second.Z) / 2);
        var (alongX, alongZ) = (Math.Abs(towards.X), Math.Abs(towards.Z));
        if (Math.Max(alongX, alongZ) <= diagonal * Math.Min(alongX, alongZ)) return Toward(middle, towards);
        return alongX >= alongZ ? new Lattice((Math.Round(middle.X), 0), (1, 0), (0, 1)) : new Lattice((0, Math.Round(middle.Z)), (0, 1), (1, 0));
    }

    /// <summary>The map column a step stands in.</summary>
    public Column ToMap(int along, int across) => Column.Holding(
        Origin.X + along * Along.X + across * Across.X, Origin.Z + along * Along.Z + across * Across.Z);

    /// <summary>The steps that stand in a held column, the one along as x and the one across as z.</summary>
    public Columns Steps(Columns held)
    {
        if (held.IsEmpty) return Columns.Empty;
        var lattice = this;
        return Columns.Where(new ColumnRect(Reach(Along).Min, Reach(Across).Min, Reach(Along).Max, Reach(Across).Max), step => held.Contains(lattice.ToMap(step.X, step.Z)));

        Span Reach((double X, double Z) way)
        {
            var box = held.Bounds;
            var corners = new[] { (box.MinX, box.MinZ), (box.MaxX, box.MinZ), (box.MinX, box.MaxZ), (box.MaxX, box.MaxZ) }
                .Select(corner => (corner.Item1 - lattice.Origin.X) * way.X + (corner.Item2 - lattice.Origin.Z) * way.Z).ToList();
            return Span.FromLast((int)Math.Floor(corners.Min()), (int)Math.Ceiling(corners.Max()));
        }
    }
}
