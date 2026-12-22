using System.Text.Json.Serialization;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Intent;

/// <summary>A region of a map drawn as a ring of block corners.</summary>
/// <param name="Points">Its <c>[x, z]</c> corners on whole blocks, in ring order.</param>
public record RegionRing(int[][] Points)
{
    /// <summary>The ring round <paramref name="rect"/>, its corners from the low one round.</summary>
    public static implicit operator RegionRing(Rectangle rect) => new(CornersOf(rect));

    [JsonIgnore] public IReadOnlyList<(int X, int Z)> Corners => [.. Points.Select(point => (point[0], point[1]))];

    /// <summary>The rectangle round it.</summary>
    [JsonIgnore] public Rectangle Bounds => new(
        Points.Min(point => point[0]), Points.Min(point => point[1]), Points.Max(point => point[0]), Points.Max(point => point[1]));

    /// <summary>The columns it holds, each tested at its centre.</summary>
    public IEnumerable<(int X, int Z)> Cells() => Shape.Inside([.. Points.Select(point => new double[] { point[0], point[1] })]);

    /// <summary>The columns it holds, as one set.</summary>
    public Columns Columns() => PgmStudio.Geom.Columns.Of(Cells().Select(column => (Column)column));

    /// <summary>The ring with each corner carried by <paramref name="map"/>, rounded, wound and begun as a rectangle's.</summary>
    public virtual RegionRing Mapped(Func<double, double, (double X, double Z)> map) => this with { Points = Carried(map) };

    /// <summary>Whether <paramref name="other"/> has the same corners in any order and rotation of the ring.</summary>
    public bool SameGround(RegionRing other) => Corners.ToHashSet().SetEquals(other.Corners);

    /// <inheritdoc />
    public virtual bool Equals(RegionRing? other) =>
        other is not null && EqualityContract == other.EqualityContract && Corners.SequenceEqual(other.Corners);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Points.Length, Points.Length > 0 ? Points[0][0] : 0);

    /// <summary>The corners carried by <paramref name="map"/>, rounded, wound and begun as a rectangle's.</summary>
    protected int[][] Carried(Func<double, double, (double X, double Z)> map)
    {
        var ring = Points.Select(point => map(point[0], point[1]))
            .Select(moved => new[] { (int)Math.Round(moved.X), (int)Math.Round(moved.Z) }).ToList();
        long twiceArea = 0;
        for (var i = 0; i < ring.Count; i++)
            twiceArea += (long)ring[i][0] * ring[(i + 1) % ring.Count][1] - (long)ring[(i + 1) % ring.Count][0] * ring[i][1];
        if (twiceArea < 0) ring.Reverse();
        var first = ring.IndexOf(ring.MinBy(point => (point[0], point[1]))!);
        return [.. ring.Skip(first), .. ring.Take(first)];
    }

    /// <summary>The corners of <paramref name="rect"/> from the low one round.</summary>
    /// <exception cref="ArgumentException">A bound is off the block grid.</exception>
    protected static int[][] CornersOf(Rectangle rect)
    {
        static int Whole(double bound) => bound == Math.Floor(bound) ? (int)bound
            : throw new ArgumentException($"a region is on whole blocks, and {bound} is not", nameof(rect));
        int west = Whole(rect.MinX), north = Whole(rect.MinZ), east = Whole(rect.MaxX), south = Whole(rect.MaxZ);
        return [[west, north], [east, north], [east, south], [west, south]];
    }
}

/// <summary>A build area or water lane, with the id the piece route finds it by.</summary>
/// <param name="Points">Its <c>[x, z]</c> corners on whole blocks, in ring order.</param>
/// <param name="Id">The piece's id.</param>
/// <param name="StampsOff">Its switched off <see cref="StampSwitches"/>; null runs every stamp.</param>
[method: JsonConstructor]
public sealed record PieceArea(
    int[][] Points, string Id = "",
    [property: WordSet(typeof(StampSwitches))] string[]? StampsOff = null) : RegionRing(Points)
{
    /// <summary>The area over a rectangle on whole blocks, its corners from the low one round.</summary>
    /// <exception cref="ArgumentException">A bound is off the block grid.</exception>
    public static PieceArea Rectangle(double minX, double minZ, double maxX, double maxZ, string id = "", string[]? stampsOff = null) =>
        new(CornersOf(new Rectangle(minX, minZ, maxX, maxZ)), id, stampsOff);

    /// <summary>An unnamed area over <paramref name="rect"/>.</summary>
    public static implicit operator PieceArea(Rectangle rect) => new(CornersOf(rect));

    /// <inheritdoc />
    public override PieceArea Mapped(Func<double, double, (double X, double Z)> map) => this with { Points = Carried(map) };

    /// <inheritdoc />
    public bool Equals(PieceArea? other) =>
        base.Equals(other) && Id == other.Id && (StampsOff ?? []).SequenceEqual(other.StampsOff ?? []);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Id, base.GetHashCode());
}

/// <summary>What a region stated as several rings covers.</summary>
public static class RegionRings
{
    /// <summary>The columns the rings hold, as one set.</summary>
    public static Columns Ground(this IEnumerable<RegionRing> region) =>
        Columns.Of(region.SelectMany(ring => ring.Cells()).Select(column => (Column)column));

    /// <summary>Whether the rings hold every one of <paramref name="cells"/>.</summary>
    public static bool HoldsAll(this IEnumerable<RegionRing> region, ColumnRect cells) => Columns.Of(cells).Except(region.Ground()).IsEmpty;

    /// <summary>The rectangle round every ring; null for a region of none.</summary>
    public static Rectangle? Bounds(this IReadOnlyCollection<RegionRing> region) =>
        region.Count == 0 ? null : Rectangle.Around(region.Select(ring => ring.Bounds));
}
