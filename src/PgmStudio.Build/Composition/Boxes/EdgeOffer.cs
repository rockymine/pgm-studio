using PgmStudio.Geom;
using PgmStudio.Build.Composition.Shapes;

namespace PgmStudio.Build.Composition;

/// <summary>An offer a box publishes: the edge stretch a neighbour may dock on and the lane width that run can carry.</summary>
/// <param name="Interval">The stretch along a box edge a neighbour may dock.</param>
/// <param name="Width">The lane width, in cells, the run can carry.</param>
public sealed record EdgeOffer(EdgeSpan Interval, int Width)
{
    /// <summary>The box edge the offer sits on.</summary>
    public Side Edge => Interval.Side;
}
