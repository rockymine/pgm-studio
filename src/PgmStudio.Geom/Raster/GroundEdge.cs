namespace PgmStudio.Geom;

/// <summary>Where a column lies by the outer edge of a set of columns.</summary>
/// <param name="Arc">Its place round the edge, clockwise, or -1 off it.</param>
/// <param name="Turn">How sharply the edge turns there, in degrees.</param>
/// <param name="Run">The axis the edge runs along (<see cref="GridBoundary.RunAlongX"/>), 0 off it.</param>
/// <param name="Inset">Steps in from the edge, or -1 off the columns.</param>
public readonly record struct EdgePlace(int Arc = -1, int Turn = 0, int Run = 0, int Inset = -1)
{
    /// <summary>A column off the set.</summary>
    public static EdgePlace None { get; } = new(-1, 0, 0, -1);
}

/// <summary>The outer edge of a piece of ground, read off its columns alone.</summary>
public sealed class GroundEdge
{
    private readonly Dictionary<Column, EdgePlace> places = [];

    /// <summary>Reads the edge of <paramref name="ground"/>.</summary>
    /// <param name="ground">The columns of the ground.</param>
    /// <param name="sampleOf">The column whose arc a column shares.</param>
    public GroundEdge(Columns ground, Func<int, int, Column> sampleOf)
    {
        foreach (var (cell, step) in ground.StepsIn(Neighbours.Eight)) places[cell] = EdgePlace.None with { Inset = step };
        var traced = new Dictionary<Column, int>();
        foreach (var landmass in ground.Components())
        {
            var ring = GridBoundary.TracePerimeter(landmass);
            foreach (var (cell, arc) in ring) traced[cell] = arc;
            foreach (var (cell, turn) in GridBoundary.Turns(ring, GridBoundary.CornerWindow))
                places[cell] = At(cell) with { Turn = (int)Math.Round(turn) };
            foreach (var (cell, run) in GridBoundary.Runs(ring, GridBoundary.CornerWindow))
                places[cell] = At(cell) with { Run = run };
        }
        foreach (var (cell, arc) in traced)
            places[cell] = At(cell) with { Arc = traced.GetValueOrDefault(sampleOf(cell.X, cell.Z), arc) };
    }

    /// <summary>Where <paramref name="cell"/> lies.</summary>
    public EdgePlace At(Column cell) => places.GetValueOrDefault(cell, EdgePlace.None);
}
