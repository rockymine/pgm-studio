namespace PgmStudio.Geom;

/// <summary>A stretch of one side of a rectangle: the side it lies on and the span it covers along that side.</summary>
/// <param name="Side">The side the stretch lies on.</param>
/// <param name="Span">The cells it covers along that side.</param>
public readonly record struct EdgeSpan(Side Side, Span Span)
{
    /// <summary>The stretch counted from the first cell of <paramref name="rect"/>'s side.</summary>
    public EdgeSpan LocalTo(ColumnRect rect) => this with { Span = Span.Shifted(-rect.Along(Side).Min) };
}
