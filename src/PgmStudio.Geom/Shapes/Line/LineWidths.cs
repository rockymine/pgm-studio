namespace PgmStudio.Geom;

/// <summary>The share of its half-width a line reaches at each of its points.</summary>
public sealed class LineWidths
{
    private const double TaperEnds = 0.35;

    private readonly IReadOnlyList<(double Left, double Right)>? _shares;

    private LineWidths(IReadOnlyList<(double Left, double Right)>? shares) => _shares = shares;

    /// <summary>Whole at the middle of the line and 0.35 at both ends.</summary>
    public static LineWidths Tapered { get; } = new(null);

    /// <summary>A share for each point and side, <c>Left</c> where <see cref="Algorithms.PolylineHit.Side"/> is positive.</summary>
    public static LineWidths Of(IReadOnlyList<(double Left, double Right)> shares) => new(shares);

    /// <summary>The share <paramref name="position"/> points along a line, straight between two points.</summary>
    /// <param name="position">How many points along the line, in parts of a point too.</param>
    /// <param name="count">How many points the line has.</param>
    /// <param name="side">The side of the line, as <see cref="Algorithms.PolylineHit.Side"/> states it.</param>
    public double ShareAt(double position, int count, int side)
    {
        if (_shares is null)
            return TaperEnds + (1 - TaperEnds) * Math.Sin(Math.PI * (count > 1 ? position / (count - 1) : 0));
        double At(int point) => side >= 0 ? _shares[point].Left : _shares[point].Right;
        var below = (int)Math.Floor(position);
        var blend = position - below;
        return blend <= 0 ? At(below) : At(below) * (1 - blend) + At(below + 1) * blend;
    }
}
