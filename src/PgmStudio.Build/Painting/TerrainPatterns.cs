using PgmStudio.Build.Paint;
using PgmStudio.Fields.Cells;
using PgmStudio.Fields.Grids;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Painting;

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

/// <summary>One band of a <see cref="VoronoiMaterial"/>: a material and how many blocks inward from the cell
/// boundary it runs. The last band's depth is ignored — it takes whatever is left of the cell.
///
/// <para><b>Deliberately not a <see cref="Band"/>, though it carries the same pair.</b> A
/// <see cref="BandStack"/> is read along an integer step and states only where its bands run out; this is read
/// along the <em>continuous</em> Worley <c>F2 − F1</c> gap, and its last band claims the remainder rather than
/// repeating or handing over. Sharing the element without the traversal would put one name on two rules, which
/// is the failure the stack was extracted to stop — so the resemblance is in the words and not in the
/// reading.</para></summary>
public readonly record struct VoronoiBand(TerrainMaterial Material, int Depth);

/// <summary>
/// A voronoi area pattern: the footprint is tiled by a jittered grid of period <paramref name="CellSize"/>,
/// one deterministic seed point per grid cell, and every block belongs to the region whose seed point is nearest —
/// straight-edged convex cells roughly <paramref name="CellSize"/> across. Pure per cell (nearest two of the 3×3
/// grid-cell neighbourhood), no global precompute.
///
/// <para><paramref name="Bands"/> is a <b>ramp measured inward from the cell boundary</b>, not a set of fills to
/// pick between. Band 0 sits on the boundary itself, so it draws the grid — one connected network of lines, which
/// is what makes the pattern read as cells at all. Each later band is a concentric ring further in, and the last
/// takes the middle. A cell too small to reach a band simply never shows it, so small cells come out filled by
/// whichever band they did reach — the ramp gives size a meaning instead of making every cell look alike.</para>
///
/// <para>Depth is the Worley <c>F2 − F1</c> gap: zero where two sites are equidistant, growing towards the
/// middle. Its contours are hyperbolic rather than straight, so the inner bands round off the cell's corners
/// while the outline stays sharp — a stone whose edges have been worn.</para>
/// </summary>
public sealed record VoronoiMaterial(uint Seed, int CellSize, IReadOnlyList<VoronoiBand> Bands, int Rise = 0)
    : TerrainMaterial
{
    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => MaterialEntry.Listed("bands", Bands, band => band.Material);

    /// <inheritdoc/>
    public override Sampling? Sampled() => new("cellSize", CellSize, Rise);

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in BucketContext ctx)
    {
        if (Bands is not { Count: > 0 }) return null;
        double depth = Gap(in ctx), edge = 0;
        for (var i = 0; i < Bands.Count - 1; i++)
        {
            edge += Math.Max(1, Bands[i].Depth);
            if (depth < edge) return Bands[i].Material;
        }
        return Bands[^1].Material;
    }

    // How far the cell reaches past this block: the Worley F2 − F1 gap, over the plane or over the volume.
    private double Gap(in BucketContext ctx)
    {
        var (sx, sz) = ctx.Sample;
        if (Rise <= 0)
        {
            var (flatNear, flatFar, _, _) = Voronoi.NearestTwo(sx, sz, Seed, CellSize);
            return flatFar - flatNear;
        }
        var (near, far, _, _, _) = Voronoi.NearestTwo(sx, ctx.Y, sz, Seed, CellSize, Rise);
        return far - near;
    }

    // Bands by value — the generated equality would compare the list by reference (see BandedMaterial).
    public bool Equals(VoronoiMaterial? other)
        => other is not null && Seed == other.Seed && CellSize == other.CellSize && Rise == other.Rise
        && Bands.SequenceEqual(other.Bands);

    public override int GetHashCode() => HashCode.Combine(Seed, CellSize, Rise, MaterialHash.Of(Bands));
}

/// <summary>
/// A cell area pattern: the same jittered-grid regions a <see cref="VoronoiMaterial"/> is built from, but
/// each whole region takes one material from <paramref name="Palette"/> and the sampled position is warped before
/// the region is looked up. Where voronoi draws a diagram — a grid of lines with the cells reading off it — this
/// draws a <b>fabric</b>: flat patches of colour, any two of which may meet.
///
/// <para><paramref name="Jitter"/> (0–100%) is how far a site may sit from the middle of its grid cell: at 0 the
/// regions are the grid squares, at 100 they are shards. <paramref name="Warp"/> is how many blocks the boundary
/// wanders, and it is what separates a cell from a voronoi — a straight-edged diagram becomes organic patches
/// once the lookup position is displaced by a noise field of its own.</para>
/// </summary>
public sealed record CellMaterial(uint Seed, int CellSize, int Jitter, int Warp,
    IReadOnlyList<TerrainMaterial> Palette, int Rise = 0) : TerrainMaterial
{
    // Independent hash streams for the three warp axes, so the displacement is a direction rather than a diagonal.
    private const uint WarpX = 0x68BC21EBu;
    private const uint WarpZ = 0x02E5BE93u;
    private const uint WarpY = 0x1B56C4E9u;

    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => MaterialEntry.Listed("palette", Palette, stated => stated);

    /// <inheritdoc/>
    public override Sampling? Sampled() => new("cellSize", CellSize, Rise);

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in BucketContext ctx)
    {
        if (Palette is not { Count: > 0 }) return null;
        var region = Rise > 0 ? VolumeRegion(in ctx) : PlaneRegion(in ctx);
        return Palette[(int)(region % (uint)Palette.Count)];
    }

    private uint PlaneRegion(in BucketContext ctx)
    {
        var (sx, sz) = ctx.Sample;
        int x = sx, z = sz;
        if (Warp > 0)
        {
            int period = Math.Max(2, CellSize);
            x += Displace(PatternNoise.Value(sx, sz, Seed ^ WarpX, period));
            z += Displace(PatternNoise.Value(sx, sz, Seed ^ WarpZ, period));
        }
        var (gx, gz) = Voronoi.NearestSite(x, z, Seed, CellSize, Spread);
        return PatternNoise.Hash(gx, gz, Seed);
    }

    private uint VolumeRegion(in BucketContext ctx)
    {
        var (sx, sz) = ctx.Sample;
        int x = sx, y = ctx.Y, z = sz;
        if (Warp > 0)
        {
            int period = Math.Max(2, CellSize), lift = Math.Max(2, Rise);
            x += Displace(PatternNoise.Value(sx, ctx.Y, sz, Seed ^ WarpX, period, lift));
            y += Displace(PatternNoise.Value(sx, ctx.Y, sz, Seed ^ WarpY, period, lift));
            z += Displace(PatternNoise.Value(sx, ctx.Y, sz, Seed ^ WarpZ, period, lift));
        }
        var (gx, gy, gz) = Voronoi.NearestSite(x, y, z, Seed, CellSize, Rise, Spread);
        return PatternNoise.Hash(gx, gy, gz, Seed);
    }

    private double Spread => Math.Clamp(Jitter, 0, 100) / 100.0;

    private int Displace(double unit) => (int)Math.Round((unit - 0.5) * 2 * Warp);

    public bool Equals(CellMaterial? other)
        => other is not null && Seed == other.Seed && CellSize == other.CellSize && Jitter == other.Jitter
        && Warp == other.Warp && Rise == other.Rise && Palette.SequenceEqual(other.Palette);

    public override int GetHashCode()
        => HashCode.Combine(Seed, CellSize, Jitter, Warp, Rise, MaterialHash.Of(Palette));
}

/// <summary>What the patterns of a fractal field state, each cutting it into as many bands as it has stops.</summary>
internal interface IFieldPattern
{
    /// <summary>The field's seed.</summary>
    uint Seed { get; }

    /// <summary>The width of one patch in blocks.</summary>
    int Scale { get; }

    /// <summary>How many layers of finer detail are added.</summary>
    int Octaves { get; }

    /// <summary>The materials from the lowest value to the highest.</summary>
    IReadOnlyList<TerrainMaterial> Stops { get; }

    /// <summary>The courses a patch climbs, or zero.</summary>
    int Rise { get; }
}

/// <summary>What the three fractal patterns share.</summary>
internal static class FieldPattern
{
    /// <summary>The stop whose band the field reads in, each octave bent by <paramref name="shape"/>.</summary>
    public static TerrainMaterial? Pick(IFieldPattern pattern, in BucketContext ctx, PatternNoise.NoiseShape shape)
    {
        if (pattern.Stops is not { Count: > 0 } stops) return null;
        var (x, z) = ctx.Sample;
        var value = PatternNoise.Field(x, ctx.Y, z, pattern.Seed, pattern.Scale, pattern.Rise, pattern.Octaves, shape);
        return stops[Math.Clamp((int)(value * stops.Count), 0, stops.Count - 1)];
    }

    /// <summary>The entries of a fractal pattern.</summary>
    public static IReadOnlyList<MaterialEntry> Entries(IFieldPattern pattern) =>
        MaterialEntry.Listed("stops", pattern.Stops, stop => stop);

    /// <summary>How a fractal pattern samples.</summary>
    public static Sampling Sampled(IFieldPattern pattern) => new("scale", pattern.Scale, pattern.Rise);

    /// <summary>Whether two patterns of one kind state the same, their stops by value.</summary>
    public static bool Same(IFieldPattern one, IFieldPattern? other) =>
        other is not null && (one.Seed, one.Scale, one.Octaves, one.Rise) == (other.Seed, other.Scale, other.Octaves, other.Rise)
        && one.Stops.SequenceEqual(other.Stops);

    /// <summary>The hash that goes with <see cref="Same"/>.</summary>
    public static int Hash(IFieldPattern pattern) =>
        HashCode.Combine(pattern.Seed, pattern.Scale, pattern.Octaves, pattern.Rise, MaterialHash.Of(pattern.Stops));
}

/// <summary>The plain fractal field: cloudy, rounded regions that fade into one another. The base every other
/// field pattern is a bend of.</summary>
public sealed record NoiseMaterial(uint Seed, int Scale, int Octaves, IReadOnlyList<TerrainMaterial> Stops, int Rise = 0)
    : TerrainMaterial, IFieldPattern
{
    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => FieldPattern.Entries(this);

    /// <inheritdoc/>
    public override Sampling? Sampled() => FieldPattern.Sampled(this);

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in BucketContext ctx) =>
        FieldPattern.Pick(this, in ctx, PatternNoise.NoiseShape.Plain);

    /// <inheritdoc/>
    public bool Equals(NoiseMaterial? other) => FieldPattern.Same(this, other);

    /// <inheritdoc/>
    public override int GetHashCode() => FieldPattern.Hash(this);
}

/// <summary>The field folded at every zero crossing, so it creases instead of fading: billowed, marbled bands
/// that swirl round one another. The same stops as a noise ramp, laid out like smoke rather than cloud.</summary>
public sealed record TurbulenceMaterial(uint Seed, int Scale, int Octaves, IReadOnlyList<TerrainMaterial> Stops, int Rise = 0)
    : TerrainMaterial, IFieldPattern
{
    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => FieldPattern.Entries(this);

    /// <inheritdoc/>
    public override Sampling? Sampled() => FieldPattern.Sampled(this);

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in BucketContext ctx) =>
        FieldPattern.Pick(this, in ctx, PatternNoise.NoiseShape.Billow);

    /// <inheritdoc/>
    public bool Equals(TurbulenceMaterial? other) => FieldPattern.Same(this, other);

    /// <inheritdoc/>
    public override int GetHashCode() => FieldPattern.Hash(this);
}

/// <summary>The fold inverted and sharpened, so the crossings become thin branching filaments and everything
/// else falls away from them — veins through a body rather than bands across one.</summary>
public sealed record ElectricMaterial(uint Seed, int Scale, int Octaves, IReadOnlyList<TerrainMaterial> Stops, int Rise = 0)
    : TerrainMaterial, IFieldPattern
{
    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => FieldPattern.Entries(this);

    /// <inheritdoc/>
    public override Sampling? Sampled() => FieldPattern.Sampled(this);

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in BucketContext ctx) =>
        FieldPattern.Pick(this, in ctx, PatternNoise.NoiseShape.Ridge);

    /// <inheritdoc/>
    public bool Equals(ElectricMaterial? other) => FieldPattern.Same(this, other);

    /// <inheritdoc/>
    public override int GetHashCode() => FieldPattern.Hash(this);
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
        WallStripes.Pick(Runs, Stripes.Leaning(WallStripes.Arc(in ctx), ctx.Y, Slope));

    public bool Equals(WallDiagonalMaterial? other) =>
        other is not null && Slope == other.Slope && Runs.SequenceEqual(other.Runs);

    public override int GetHashCode() => HashCode.Combine(MaterialHash.Of(Runs), Slope);
}

/// <summary>
/// A frame drawn round the wall itself: <paramref name="Edge"/> along the top and bottom courses and down the
/// shape's corners, <paramref name="Fill"/> in the panel those enclose. On a rectangle it inks the outline the
/// way a comic panel is inked.
///
/// <para><b>What counts as a corner is an angle, not a change of direction.</b> A wall exists only as squares,
/// so a boundary that is not axis-aligned is drawn as steps and its direction changes constantly — asking where
/// the direction changed would find a corner at nearly every cell of a circle and along every shallow edge. The
/// profile instead measures how far the boundary turns over a span of cells either side, which cancels the
/// staircase and leaves real curvature (<see cref="PgmStudio.Geom.Algorithms.GridBoundary.TurnAt"/>). A vertex
/// reads its exterior angle: <paramref name="Angle"/> is simply how sharp a turn has to be to be inked.</para>
///
/// <para>That one number decides the shape's whole character. A rectangle's corners turn 90° and are always
/// inked; a shallow bend in a polygon is not; a circle of any reasonable radius never reaches a usable
/// threshold, so it has <b>no corners at all</b> and the frame falls back to its top and bottom courses — a
/// banded material, which is the right answer for a shape with nothing to pick out. A very tight arc does ink,
/// which is also right, since a fillet a few blocks across is a corner.</para>
///
/// <para>The same number sets how far the ink wraps round each corner, because the measured turn ramps to a
/// vertex rather than switching on at it — a low threshold inks a broad return, a high one only the vertex.
/// <paramref name="Thickness"/> is the courses taken at the top and bottom, and a wall too short to hold two
/// of them is all edge, which is what a one-course sill should be.</para>
/// </summary>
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
        var (along, up) = ctx.PerimeterArc >= 0 ? (ctx.PerimeterArc, ctx.Y) : ctx.Sample;
        return Checker.Parity(along, up, size);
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
    /// <summary>The two bits of a log's data that carry its axis, above the two that carry its species.</summary>
    public const int Upright = 0, AlongX = 4, AlongZ = 8;

    private const int PillarUpright = 2;

    /// <summary>The data of a log or a quartz pillar on one of the axes above.</summary>
    public static int Turned(int id, int data, int axis) => Blocks.MeaningOf(id) == DataMeaning.PillarAxis
        ? PillarUpright + axis / AlongX
        : (data & 3) | axis;

    /// <summary>The axis a log lies on here, or <see cref="Upright"/> where none of its faces may be sawn.</summary>
    public static int Laid(in BucketContext ctx) => ctx.PerimeterRun switch
    {
        GridBoundary.RunAlongX => AlongX,
        GridBoundary.RunAlongZ => AlongZ,
        GridBoundary.RunsBothWays => Upright,
        _ => ReadFromAbove(ctx.Bucket) ? LogFloor(in ctx) : Upright,
    };

    /// <summary>The axis a log floor lies on: along x as authored, turned with the image it is painted on.</summary>
    private static int LogFloor(in BucketContext ctx) =>
        BlockGeometry.Turned(Blocks.Log, AlongX, ctx.Turn);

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

    public override (int Id, int Data) Resolve(in BucketContext ctx) => (Id, LogAxis.Turned(Id, Data, LogAxis.Laid(in ctx)));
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
        var axis = CheckerMaterial.Parity(in ctx, Size) == 0 ? LogAxis.Upright : LogAxis.Laid(in ctx);
        return (Id, LogAxis.Turned(Id, Data, axis));
    }
}
