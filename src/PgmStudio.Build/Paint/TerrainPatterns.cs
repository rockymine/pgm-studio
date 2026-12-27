using PgmStudio.Fields.Cells;
using PgmStudio.Fields.Grids;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Paint;

// Pattern materials: a TerrainMaterial that varies the block across
// a bucket's cells instead of resolving one id. A pattern only changes WHICH block a cell takes, never WHICH
// cells are in the bucket, so it plugs into the existing material seam and the geometry (profile → bands) is
// untouched. Every choice is a deterministic hash of a seed plus the cell (and, for wall-runs, the perimeter arc
// the profile computed) — never RNG, so a map exports the same pattern every time. Palette / stop / run entries
// are themselves TerrainMaterial, so a pattern nests a solid, a team tint, a layer stack, or another pattern.
//
// Every area pattern carries a Rise: the vertical period of its field, in blocks, or 0 for none. A pattern of
// the plane gives every block in a column the same answer, so it decides the surface and leaves a wall face as
// vertical stripes — which is what a wall-run already draws deliberately and what a pattern draws by accident.
// A positive Rise samples the field over the volume instead, so a wall carries the same fabric its surface
// does. It is off by default because it is the more expensive field (a voronoi searches twenty-seven sites
// rather than nine) and because on a surface, which is one to three courses deep, there is nothing for it to
// vary: it earns its cost on the buckets that are tall, and those are the wall and the fill.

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
    public override TerrainMaterial? Pick(in BucketContext ctx)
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
    public override TerrainMaterial? Pick(in BucketContext ctx) => Palette is not { Count: > 0 } ? null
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
    public TerrainMaterial? Pick(in BucketContext ctx) => Stops is not { Count: > 0 } ? null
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
    public override TerrainMaterial? Pick(in BucketContext ctx) => Along.Pick(in ctx);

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
    public override TerrainMaterial? Pick(in BucketContext ctx) => Along.Pick(in ctx);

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
    public override TerrainMaterial? Pick(in BucketContext ctx) => Along.Pick(in ctx);

    /// <inheritdoc/>
    public bool Equals(ElectricStops? other) => Along.Equals(other?.Along);

    /// <inheritdoc/>
    public override int GetHashCode() => Along.GetHashCode();
}

/// <summary>
/// A wall-run pattern: stripes that travel <em>along</em> the wall face and wrap the whole void-facing
/// perimeter, reading the arc index the profile assigned each outer-wall column (<see cref="BucketContext.PerimeterArc"/>).
/// The runs repeat in order around the loop, each <see cref="WallStripe.Length"/> arc cells long, so any number
/// of materials with any lengths cycle continuously around every corner. A cell off the outer perimeter
/// (<c>PerimeterArc &lt; 0</c> — an internal riser) reads as arc 0, taking the first run.
/// </summary>
public sealed record WallRunMaterial(IReadOnlyList<WallStripe> Runs) : TerrainMaterial
{
    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => MaterialEntry.Listed("runs", Runs, stripe => stripe.Material);

    /// <inheritdoc/>
    public override bool Draws() => true;

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in BucketContext ctx) =>
        WallStripes.Pick(Runs, WallStripes.Arc(in ctx));

    public bool Equals(WallRunMaterial? other) => other is not null && Runs.SequenceEqual(other.Runs);

    public override int GetHashCode() => MaterialHash.Of(Runs);
}

/// <summary>Walking a stripe cycle at a position along the wall. Shared so a run and a diagonal differ only in
/// the position they ask about, which is the whole of the difference between them.</summary>
internal static class WallStripes
{
    /// <summary>Where round the wall a cell sits. A cell off the outer perimeter — an internal riser — has no
    /// arc, and reads as the start of the loop rather than wrapping to the end of it.</summary>
    public static int Arc(in BucketContext ctx) => ctx.PerimeterArc < 0 ? 0 : ctx.PerimeterArc;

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
    public override TerrainMaterial? Pick(in BucketContext ctx) =>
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
    public override TerrainMaterial? Pick(in BucketContext ctx)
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
    public override TerrainMaterial? Pick(in BucketContext ctx) => Parity(in ctx, Size) == 0 ? Even : Odd;

    /// <summary>Which of the two squares a cell falls on, in the face the board is laid in. Shared with
    /// <see cref="LogCheckerMaterial"/>, which lays the same board and varies a log's axis over it rather than
    /// two materials — one board, described once.</summary>
    internal static int Parity(in BucketContext ctx, int size)
    {
        var (along, up) = ctx.PerimeterArc >= 0 ? (ctx.PerimeterArc, ctx.Y) : (ctx.Sample.X, ctx.Sample.Z);
        return (int)new CheckerField(size).At(along, 0, up);
    }
}

/// <summary>
/// How a log is turned where it is written.
///
/// <para>A log's data nibble <em>is</em> its axis, and the two faces that axis picks out are its sawn ends. So
/// the turn is decided by what a player can see of the block, and there are three answers. A wall states its
/// own run (<see cref="BucketContext.PerimeterRun"/>) and the log takes it, which buries both ends in the
/// neighbouring wall blocks and leaves only bark showing. A corner has faces on two axes and no laid log shows
/// bark to both, so it stands.</para>
///
/// <para>Where there is no run at all the <b>bucket</b> answers, because the two halves of a theme are read
/// from different directions: a surface or a rim is met from above, where a laid log shows its bark upward and
/// lying down is the whole point — a log floor. A wall or a fill with no run is a face met edge-on with no
/// direction to follow, which is what a freestanding pillar is, and a laid log there puts a sawn end straight
/// at the viewer. It stands instead: upright, a log shows bark on all four sides a pillar has.</para>
///
/// <para>A run is read off the image being painted, so it is already that image's and is never turned. A log
/// floor's axis is stated rather than read, so it turns with the image (<see cref="BucketContext.Turn"/>): the
/// floor on a quarter-turned image lies along z where the authored one lies along x.</para>
/// </summary>
internal static class LogAxis
{
    /// <summary>A side the sawn ends of a log face here, or null where it stands upright.</summary>
    public static Side? Laid(in BucketContext ctx) => ctx.PerimeterRun switch
    {
        GridBoundary.RunAlongX => Side.East,
        GridBoundary.RunAlongZ => Side.South,
        GridBoundary.RunsBothWays => null,
        _ => ReadFromAbove(ctx.Bucket) ? Side.East.Turned(ctx.Turn) : null,
    };

    /// <summary>Whether this bucket writes what a player meets from above. The surface and the rim do; the
    /// wall, the fill and the bedrock are met edge-on.</summary>
    private static bool ReadFromAbove(TerrainBucket bucket) =>
        bucket is TerrainBucket.Surface or TerrainBucket.Rim;
}

/// <summary>
/// A log <b>laid along the wall</b>, everywhere — the course that reads as a beam running through the masonry.
///
/// <para>It is the log checkerboard with one of its two states taken away, and it exists for the same reason
/// that one does: a log's data nibble is its axis, so a solid cannot lie a log down and a material resolving
/// the nibble from the cell would point half of them out of the wall. The wall's own run answers it
/// (<see cref="BucketContext.PerimeterRun"/>), and the log takes the axis the wall is going, so the sawn ends
/// are buried in the neighbouring wall blocks and only bark shows.</para>
///
/// <para>At a <b>corner</b> the wall has faces on both axes and a laid log would show a sawn end on one of
/// them, so the log stands up there — which is what a corner post is, and what the checkerboard does for the
/// same reason. A beam that wants to carry on <em>past</em> the corner and show its end is a different thing
/// and belongs to the building rather than to the wall (<c>HouseStyle.Beams</c>).</para>
/// </summary>
public sealed record LaidLogMaterial(int Id, int Data = 0) : TerrainMaterial
{
    /// <inheritdoc/>
    public override (int Id, int Data)? Block() => (Id, Data);

    /// <inheritdoc/>
    public override bool Draws() => true;

    public override (int Id, int Data) Resolve(in BucketContext ctx) => (Id, BlockGeometry.Log(Id, Data, LogAxis.Laid(in ctx)));
}

/// <summary>
/// A checkerboard of <b>one</b> log, alternating the way it is turned rather than what it is made of: standing
/// upright on one square, lying on its side on the next. The grain runs vertically on the first and across on
/// the second, so a wall reads as a woven board out of a single block — the timbering nearly every hand-built
/// house on the corpus uses (`alpine_mining_ii` does it in acacia).
///
/// <para>It is its own material rather than a <see cref="CheckerMaterial"/> over two solids because the two
/// squares are not two blocks. They are one block and two orientations, and an orientation is not something a
/// solid can carry: a log's data nibble <em>is</em> its axis, so a material that resolved the nibble from the
/// cell's coordinates would turn every log the same way and paint a flat patch of wall.</para>
///
/// <para><b>A log on its side lies along the wall, never across it.</b> The axis a log is laid on decides which
/// two of its six faces are the sawn ends, and a log laid across a wall puts one of them straight out at the
/// viewer — the one thing the pattern must not do. The wall's own run answers that
/// (<see cref="BucketContext.PerimeterRun"/>): the log takes the axis the wall is going. Off a wall there is no
/// face to protect and the flat squares read as bark against sawn end, which is what a log floor is.</para>
/// </summary>
public sealed record LogCheckerMaterial(int Size, int Id, int Data = 0) : TerrainMaterial
{
    /// <inheritdoc/>
    public override (int Id, int Data)? Block() => (Id, Data);

    /// <inheritdoc/>
    public override bool Draws() => true;

    public override (int Id, int Data) Resolve(in BucketContext ctx)
    {
        // One square of the two stands whatever the geometry says; the other takes the turn the geometry
        // allows, which on a face with no run to follow is upright as well (LogAxis).
        var axis = CheckerMaterial.Parity(in ctx, Size) == 0 ? null : LogAxis.Laid(in ctx);
        return (Id, BlockGeometry.Log(Id, Data, axis));
    }
}
