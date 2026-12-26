namespace PgmStudio.Geom;

/// <summary>The share of its half-width a line reaches at each of its points.</summary>
public sealed class LineWidths
{
    private const double TaperEnds = 0.35;

    private readonly IReadOnlyList<(double Left, double Right)>? _shares;
    private readonly Func<double, double, double>? _place;
    private readonly bool _tapers;

    private LineWidths(IReadOnlyList<(double Left, double Right)>? shares, Func<double, double, double>? place, bool tapers) =>
        (_shares, _place, _tapers) = (shares, place, tapers);

    /// <summary>Whole at the middle of the line and 0.35 at both ends.</summary>
    public static LineWidths Tapered { get; } = new(null, null, true);

    /// <summary>A share for each point and side, <c>Left</c> where <see cref="PolylineHit.Side"/> is positive.</summary>
    public static LineWidths Of(IReadOnlyList<(double Left, double Right)> shares) => new(shares, null, false);

    /// <summary>A share for each place of the plan, however many points the line has.</summary>
    /// <param name="share">The share at a place, at most 2.</param>
    /// <param name="tapers">Whether the line also narrows as <see cref="Tapered"/> does.</param>
    public static LineWidths ByPlace(Func<double, double, double> share, bool tapers = false) => new(null, share, tapers);

    /// <summary>Whether the share depends on the place and not only on the way along the line.</summary>
    internal bool IsByPlace => _place is not null;

    /// <summary>The share <paramref name="position"/> points along a line, straight between two points.</summary>
    /// <param name="position">How many points along the line, in parts of a point too.</param>
    /// <param name="count">How many points the line has.</param>
    /// <param name="side">The side of the line, as <see cref="PolylineHit.Side"/> states it.</param>
    /// <param name="x">The place that is asked about.</param>
    /// <param name="z">The place that is asked about.</param>
    public double ShareAt(double position, int count, int side, double x, double z)
    {
        if (_shares is null)
            return (_tapers ? TaperEnds + (1 - TaperEnds) * Math.Sin(Math.PI * (count > 1 ? position / (count - 1) : 0)) : 1) * (_place?.Invoke(x, z) ?? 1);
        double At(int point) => side >= 0 ? _shares[point].Left : _shares[point].Right;
        var below = (int)Math.Floor(position);
        var blend = position - below;
        return blend <= 0 ? At(below) : At(below) * (1 - blend) + At(below + 1) * blend;
    }
}
