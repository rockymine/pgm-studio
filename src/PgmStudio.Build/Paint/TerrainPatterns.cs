using PgmStudio.Fields.Cells;
using PgmStudio.Fields.Grids;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Paint;

/// <summary>One stripe of a <see cref="WallRunMaterial"/>: a material and how many arc cells it runs along the wall.</summary>
public readonly record struct WallStripe(TerrainMaterial Material, int Length);

/// <summary>One band of a <see cref="VoronoiBands"/>, counted inward from the seam.</summary>
/// <param name="Material">What the band lays.</param>
/// <param name="Depth">Its width in the field; the last band takes the rest.</param>
public readonly record struct VoronoiBand(TerrainMaterial Material, int Depth);

/// <summary>Bands laid inward from the seams of a <see cref="VoronoiField"/>, the first on the seam and the last in the middle.</summary>
public sealed record VoronoiBands(uint Seed, int CellSize, IReadOnlyList<VoronoiBand> Bands, int Rise = 0) : TerrainMaterial
{
    private VoronoiField Field => new(Seed, CellSize, Rise);

    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => MaterialEntry.Listed("bands", Bands, band => band.Material);

    /// <inheritdoc/>
    public override Sampling? Sampled() => new("cellSize", CellSize, Rise);

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in MaterialContext ctx)
    {
        if (Bands is not { Count: > 0 }) return null;
        double depth = Field.At(ctx.Sample.X, ctx.Y, ctx.Sample.Z), edge = 0;
        for (var i = 0; i < Bands.Count - 1; i++)
        {
            edge += Math.Max(1, Bands[i].Depth);
            if (depth < edge) return Bands[i].Material;
        }
        return Bands[^1].Material;
    }

    /// <inheritdoc/>
    public bool Equals(VoronoiBands? other) =>
        other is not null && Field == other.Field && Bands.SequenceEqual(other.Bands);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Field, MaterialHash.Of(Bands));
}

/// <summary>One material for each cell of a <see cref="CellField"/>, drawn from a list.</summary>
public sealed record CellPalette(uint Seed, int CellSize, int Jitter, int Warp,
    IReadOnlyList<TerrainMaterial> Palette, int Rise = 0) : TerrainMaterial
{
    private CellField Field => new(Seed, CellSize, Jitter, Warp, Rise);

    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => MaterialEntry.Listed("palette", Palette, stated => stated);

    /// <inheritdoc/>
    public override Sampling? Sampled() => new("cellSize", CellSize, Rise);

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in MaterialContext ctx) => Palette is not { Count: > 0 } ? null
        : Palette[(int)(Field.Draw(ctx.Sample.X, ctx.Y, ctx.Sample.Z) % (uint)Palette.Count)];

    /// <inheritdoc/>
    public bool Equals(CellPalette? other) =>
        other is not null && Field == other.Field && Palette.SequenceEqual(other.Palette);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Field, MaterialHash.Of(Palette));
}

/// <summary>Materials along a <see cref="NoiseField"/>, each taking an equal span of its values.</summary>
internal readonly record struct NoiseStops(NoiseField Field, IReadOnlyList<TerrainMaterial> Stops)
{
    /// <summary>The stop whose span the noise reads in, or null without stops.</summary>
    public TerrainMaterial? Pick(in MaterialContext ctx) => Stops is not { Count: > 0 } ? null
        : Stops[Math.Clamp((int)(Field.At(ctx.Sample.X, ctx.Y, ctx.Sample.Z) * Stops.Count), 0, Stops.Count - 1)];

    /// <summary>Whether two state the same, their stops by value.</summary>
    public bool Equals(NoiseStops other) => Field == other.Field && Stops.SequenceEqual(other.Stops);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Field, MaterialHash.Of(Stops));
}

/// <summary>Stops along plain noise: rounded patches that fade into one another.</summary>
public sealed record PlainStops(uint Seed, int Scale, int Octaves, IReadOnlyList<TerrainMaterial> Stops, int Rise = 0) : TerrainMaterial
{
    private NoiseStops Along => new(new NoiseField(Seed, Scale, Octaves, PatternNoise.NoiseShape.Plain, Rise), Stops);

    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => MaterialEntry.Listed("stops", Stops, stop => stop);

    /// <inheritdoc/>
    public override Sampling? Sampled() => new("scale", Scale, Rise);

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in MaterialContext ctx) => Along.Pick(in ctx);

    /// <inheritdoc/>
    public bool Equals(PlainStops? other) => Along.Equals(other?.Along);

    /// <inheritdoc/>
    public override int GetHashCode() => Along.GetHashCode();
}

/// <summary>Stops along noise that creases in the middle: marbled bands.</summary>
public sealed record TurbulenceStops(uint Seed, int Scale, int Octaves, IReadOnlyList<TerrainMaterial> Stops, int Rise = 0) : TerrainMaterial
{
    private NoiseStops Along => new(new NoiseField(Seed, Scale, Octaves, PatternNoise.NoiseShape.Billow, Rise), Stops);

    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => MaterialEntry.Listed("stops", Stops, stop => stop);

    /// <inheritdoc/>
    public override Sampling? Sampled() => new("scale", Scale, Rise);

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in MaterialContext ctx) => Along.Pick(in ctx);

    /// <inheritdoc/>
    public bool Equals(TurbulenceStops? other) => Along.Equals(other?.Along);

    /// <inheritdoc/>
    public override int GetHashCode() => Along.GetHashCode();
}

/// <summary>Stops along noise sharpened into thin, branching veins.</summary>
public sealed record ElectricStops(uint Seed, int Scale, int Octaves, IReadOnlyList<TerrainMaterial> Stops, int Rise = 0) : TerrainMaterial
{
    private NoiseStops Along => new(new NoiseField(Seed, Scale, Octaves, PatternNoise.NoiseShape.Ridge, Rise), Stops);

    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => MaterialEntry.Listed("stops", Stops, stop => stop);

    /// <inheritdoc/>
    public override Sampling? Sampled() => new("scale", Scale, Rise);

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in MaterialContext ctx) => Along.Pick(in ctx);

    /// <inheritdoc/>
    public bool Equals(ElectricStops? other) => Along.Equals(other?.Along);

    /// <inheritdoc/>
    public override int GetHashCode() => Along.GetHashCode();
}

/// <summary>Stripes along the wall at the void, repeating round the whole edge.</summary>
public sealed record WallRunMaterial(IReadOnlyList<WallStripe> Runs) : TerrainMaterial
{
    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => MaterialEntry.Listed("runs", Runs, stripe => stripe.Material);

    /// <inheritdoc/>
    public override bool Draws() => true;

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in MaterialContext ctx) =>
        WallStripes.Pick(Runs, WallStripes.Arc(in ctx));

    public bool Equals(WallRunMaterial? other) => other is not null && Runs.SequenceEqual(other.Runs);

    public override int GetHashCode() => MaterialHash.Of(Runs);
}

/// <summary>Walking a stripe cycle at a position along the wall. Shared so a run and a diagonal differ only in
/// the position they ask about, which is the whole of the difference between them.</summary>
internal static class WallStripes
{
    /// <summary>The place round the wall, 0 off it.</summary>
    public static int Arc(in MaterialContext ctx) => ctx.PerimeterArc < 0 ? 0 : ctx.PerimeterArc;

    public static TerrainMaterial? Pick(IReadOnlyList<WallStripe> runs, int at)
    {
        if (runs is not { Count: > 0 }) return null;
        int[] lengths = [.. runs.Select(run => run.Length)];
        return runs[Stripes.At(lengths, at)].Material;
    }
}

/// <summary>
/// A diagonal wall pattern: the stripes of a <see cref="WallRunMaterial"/> sheared, by starting each course
/// <paramref name="Slope"/> cells further round the perimeter than the one beneath it.
///
/// <para>A wall-run is constant up a column, so its stripes stand vertical. Offsetting the read by the height
/// tilts them, and the angle is the ratio of the two: at a slope of one the stripe moves one cell along for
/// every course up, which on a square-blocked face is 45°. Larger slopes lay it flatter, a negative slope
/// leans it the other way, and zero is the vertical run again.</para>
///
/// <para>The height is taken from the cell's own Y rather than from the foot of the wall, so the shear is
/// continuous across a face that steps: two walls of different heights standing side by side meet with their
/// diagonals in line, because both are reading the same world courses.</para>
/// </summary>
public sealed record WallDiagonalMaterial(IReadOnlyList<WallStripe> Runs, int Slope = 1) : TerrainMaterial
{
    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => MaterialEntry.Listed("runs", Runs, stripe => stripe.Material);

    /// <inheritdoc/>
    public override bool Draws() => true;

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in MaterialContext ctx) =>
        WallStripes.Pick(Runs, Stripes.Leaning(WallStripes.Arc(in ctx), ctx.Y - ctx.Floor, Slope));

    public bool Equals(WallDiagonalMaterial? other) =>
        other is not null && Slope == other.Slope && Runs.SequenceEqual(other.Runs);

    public override int GetHashCode() => HashCode.Combine(MaterialHash.Of(Runs), Slope);
}

/// <summary><paramref name="Edge"/> frames <paramref name="Fill"/> on <paramref name="Thickness"/> top and bottom courses and corners from
/// <paramref name="Angle"/> degrees; round walls have no corners, low walls are all edge.</summary>
public sealed record WallFrameMaterial(TerrainMaterial Edge, TerrainMaterial Fill, int Angle = 45,
                                       int Thickness = 1) : TerrainMaterial
{
    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => [new("edge", Edge), new("fill", Fill)];

    /// <inheritdoc/>
    public override bool Draws() => true;

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in MaterialContext ctx)
    {
        var courses = Math.Max(1, Thickness);
        var framed = ctx.DepthFromTop < courses
            || ctx.HeightFromBottom < courses
            || ctx.PerimeterTurn >= Math.Max(1, Angle);
        return framed ? Edge : Fill;
    }
}

/// <summary>
/// A checkerboard: two materials alternating over squares <paramref name="Size"/> blocks on a side.
///
/// <para>The board is laid <b>in the face it paints</b>, which is what keeps it a checkerboard on both a wall
/// and the ground. On the outer wall the two axes are the perimeter arc and height, so the squares tile the
/// face an author is looking at; anywhere else they are the two ground axes, so the squares tile the plane
/// underfoot. Taking world x and z everywhere would be simpler and wrong: a plane pattern gives every block in
/// a column the same answer, and a wall painted with one comes out as vertical stripes rather than squares.</para>
///
/// <para>Parity is the sum of the two square indices, floored so it does not fold at the origin — the
/// arithmetic negative of a truncating divide would put two squares of a colour together across x = 0.</para>
/// </summary>
public sealed record CheckerMaterial(int Size, TerrainMaterial Even, TerrainMaterial Odd) : TerrainMaterial
{
    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => [new("even", Even), new("odd", Odd)];

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in MaterialContext ctx) => Parity(in ctx, Size) == 0 ? Even : Odd;

    /// <summary>Which of the two squares a cell falls on.</summary>
    internal static int Parity(in MaterialContext ctx, int size)
    {
        var (along, up) = ctx.PerimeterArc >= 0 ? (ctx.PerimeterArc, ctx.Y) : (ctx.Sample.X, ctx.Sample.Z);
        return (int)new CheckerField(size).At(along, 0, up);
    }
}

/// <summary>The axis a log is laid on: along a wall, upright at a corner or a pillar, flat on open ground.</summary>
internal static class LogAxis
{
    /// <summary>A side the sawn ends of a log face here, or null where it stands upright.</summary>
    public static Side? Laid(in MaterialContext ctx) => ctx.PerimeterRun switch
    {
        GridBoundary.RunAlongX => Side.East,
        GridBoundary.RunAlongZ => Side.South,
        GridBoundary.RunsBothWays => null,
        _ => ctx.OnTop ? Side.East.Turned(ctx.Turn) : null,
    };
}

/// <summary>A log laid along the wall, upright at a corner.</summary>
public sealed record LaidLogMaterial(int Id, int Data = 0) : TerrainMaterial
{
    /// <inheritdoc/>
    public override (int Id, int Data)? Block() => (Id, Data);

    /// <inheritdoc/>
    public override bool Draws() => true;

    public override (int Id, int Data) Resolve(in MaterialContext ctx) => (Id, BlockGeometry.Log(Id, Data, LogAxis.Laid(in ctx)));
}

/// <summary>A checkerboard of one log, upright on one square and laid along the wall on the next.</summary>
public sealed record LogCheckerMaterial(int Size, int Id, int Data = 0) : TerrainMaterial
{
    /// <inheritdoc/>
    public override (int Id, int Data)? Block() => (Id, Data);

    /// <inheritdoc/>
    public override bool Draws() => true;

    public override (int Id, int Data) Resolve(in MaterialContext ctx)
    {
        // One square of the two stands whatever the geometry says; the other takes the turn the geometry
        // allows, which on a face with no run to follow is upright as well (LogAxis).
        var axis = CheckerMaterial.Parity(in ctx, Size) == 0 ? null : LogAxis.Laid(in ctx);
        return (Id, BlockGeometry.Log(Id, Data, axis));
    }
}
