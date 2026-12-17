using PgmStudio.Build.Stamping;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;
using PgmStudio.Vocabulary;
namespace PgmStudio.Build.Painting;

/// <summary>One vertical run of a column assigned to a bucket, min-inclusive / max-exclusive in Y.</summary>
public readonly record struct BucketSpan(int YFloor, int YTop, TerrainBucket Bucket);

/// <summary>What paints one cell: the theme its scope resolves to, and <see cref="BucketContext.Turn"/> — how
/// the orbit image of that scope the cell lies on turns a direction, null on the authored image. The turn is
/// the fan's, read from which image of a shape claimed the cell, so ground the author drew on the far half
/// is painted exactly as drawn. <see cref="Name"/> is what the build record calls the theme.</summary>
public readonly record struct CellPaint(TerrainTheme Theme, Func<int, int, (int X, int Z)>? Turn = null,
                                        IReadOnlyList<PaintRule>? Rules = null, string Name = CellPaint.DefaultName)
{
    /// <summary>The name of a theme nothing named: the map default where the map states none.</summary>
    public const string DefaultName = "default";
}

/// <summary>What paints one column (<see cref="TerrainPainter.Decide"/>): its profile, the cell its pattern
/// samples at, its cell paint, the paint rule it meets, and the material a dropped patch takes in place of the
/// rule's or the top band's, null where its own surface stands.</summary>
public readonly record struct ColumnDecision(ColumnProfile Column, (int X, int Z) Sample, CellPaint Paint,
                                             PaintRule? Rule, TerrainMaterial? Top);

/// <summary>
/// Terrain painting: dresses the raw stone a finished world exports —
/// clay walls, quartz rims, grass surface — reading the <see cref="TerrainProfile"/> core and a
/// <see cref="TerrainTheme"/>. Two remaining stages sit here: the pure band <see cref="Resolve"/> (which Y is
/// bedrock / fill / wall / surface / rim) and the paint loop that resolves each band's
/// material and writes it. It touches <b>only stone</b>, so bedrock and every stamped structure are left
/// exactly as the terrain builder and stampers placed them and a re-run is idempotent. That rule is
/// taken block by block, which is what paints the ground under a room: a plate is one stated course and the
/// stone beneath it is ground.
/// </summary>
public static class TerrainPainter
{
    /// <summary>Paint the whole footprint with one map-wide theme. Runs last in the world build,
    /// after every stamp, so the profile reads the finished world. <paramref name="teamDamageAt"/> gives a
    /// cell's owning team as a 0–15 wool/clay damage nibble (-1 = neutral) — what a team-tinted material reads,
    /// on any bucket; the default is neutral everywhere.</summary>
    public static void Paint(VoxelWorld world, IReadOnlyDictionary<(int X, int Z), int> surfaceTop, TerrainTheme theme,
        Func<int, int, int>? teamDamageAt = null, Func<int, int, (int X, int Z)>? foldAt = null)
        => Paint(world, surfaceTop, (_, _) => new CellPaint(theme), teamDamageAt, foldAt);

    /// <summary>Paint a board one layer at a time, each against its own surface and its own theme, each block
    /// turned with the orbit image its cell's scope lies on (<see cref="CellPaint"/>).
    /// A cell on two layers is painted twice — once per surface it carries — which is what puts turf on a
    /// gallery floor and a meadow on the deck roofing it. The stone-only invariant keeps the passes from
    /// treading on each other: a course a lower layer has already finished is no longer stone.
    ///
    /// <para><b>Thing layers paint first, then the rest from the bottom of the stack up</b>, each group ordered
    /// by the lowest surface each layer carries, and layers standing at the same height keep the order the
    /// document draws them in. A thing is what it is stated to be in every course it spans, the ground's
    /// top course included, and the ground under it reads what it finished to. Each pass
    /// paints its column from the bedrock course upward, so a storey painted before the one it stands over
    /// finds that ground already finished and leaves it alone — and the storey under it never gets its own
    /// bands. Where a compile emits the ground first, that ground is not the bottom of every board: an
    /// undercroft appended after it is drawn later and stands lower, which is an authoring accident rather
    /// than a statement about the stack.</para>
    /// <para><paramref name="teamDamageAt"/> gives a cell's team colour on a layer, so a thing standing on shared
    /// ground can wear another colour than the ground under it.</para>
    /// <para><paramref name="record"/>, where given, takes what was decided for every column of every layer
    /// (<see cref="WorldProvenance.Paint"/>).</para></summary>
    public static void Paint(VoxelWorld world,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>> surfaceByLayer,
        Func<string, int, int, CellPaint> paintAt, Func<string, int, int, int>? teamDamageAt = null,
        Func<int, int, (int X, int Z)>? foldAt = null,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>>? floorByLayer = null,
        IReadOnlySet<string>? thingLayers = null, WorldProvenance? record = null)
    {
        foreach (var (layer, tops) in surfaceByLayer
                     .OrderBy(entry => thingLayers?.Contains(entry.Key) == true ? 0 : 1)
                     .ThenBy(entry => Lowest(entry.Value)))
            Paint(world, tops, (x, z) => paintAt(layer, x, z),
                  teamDamageAt is null ? null : (x, z) => teamDamageAt(layer, x, z), foldAt,
                  floorByLayer?.GetValueOrDefault(layer),
                  record is null ? null : (x, z, paint) => record.Paint(layer, x, z, paint));
    }

    /// <summary>Where a layer's stack position is read from: the lowest surface it carries. A layer with no
    /// cells sorts first and paints nothing, which is the same answer either way.</summary>
    private static int Lowest(IReadOnlyDictionary<(int X, int Z), int> tops) =>
        tops.Count == 0 ? int.MinValue : tops.Values.Min();

    /// <summary>Paint the footprint with a <b>per-cell</b> theme: <paramref name="paintAt"/> resolves the
    /// theme governing each cell — a piece override, its collection, or the map default — and the turn of the
    /// orbit image it lies on. Each column resolves its bands and materials against its own theme; the profile
    /// is theme-agnostic, so per-cell theming needs no new geometry. The single-theme overload is this with a
    /// constant resolver.
    /// <para><paramref name="foldAt"/> is the board's symmetry fold: a cell to the representative of its
    /// orbit, which is what a pattern samples at (<see cref="BucketContext.Sample"/>) so the two halves of a
    /// mirrored board are painted alike. Once per column rather than once per block — the fold is of the plane.
    /// Unset, every cell samples itself, which is a board with no symmetry.</para>
    /// <para><paramref name="noted"/> is told, per column, the theme, the band its top course fell in and the
    /// rule that met it.</para></summary>
    public static void Paint(VoxelWorld world, IReadOnlyDictionary<(int X, int Z), int> surfaceTop,
        Func<int, int, CellPaint> paintAt, Func<int, int, int>? teamDamageAt = null,
        Func<int, int, (int X, int Z)>? foldAt = null,
        IReadOnlyDictionary<(int X, int Z), int>? floorAt = null,
        Action<int, int, ProvenancePaint>? noted = null)
    {
        var team = teamDamageAt ?? ((_, _) => -1);
        var profile = new TerrainProfile(world, surfaceTop, floorAt);
        foreach (var (cell, decided) in Decide(profile, paintAt, team, foldAt))
        {
            if (noted is not null
                && Courses(Resolve(decided.Column, decided.Paint.Theme), decided.Column, decided.Rule) is { Count: > 0 } laid)
                noted(cell.X, cell.Z, new ProvenancePaint(decided.Paint.Name, decided.Rule?.Id, laid));
            foreach (var (y, id, data) in ColumnBlocks(cell.X, cell.Z, decided.Column, decided.Paint.Theme,
                         team(cell.X, cell.Z), decided.Sample, profile.Ground, decided.Paint.Turn, decided.Rule,
                         decided.Top))
            {
                // The stone-only invariant, over the whole block and not its id alone: stone's id is shared
                // by granite, diorite, andesite and their polished forms, so a course a lower layer has
                // already finished in one of those is still unpainted ground to an id-only test and the next
                // layer's pass writes straight through it.
                if (world.GetBlock(cell.X, y, cell.Z) != (Blocks.Stone, 0)) continue;
                if (id != Blocks.Stone || data != 0) GroundWriter.Set(world, cell.X, y, cell.Z, id, data);
            }
        }
    }

    /// <summary>The courses a column's bands lay, bottom first, each band split where the column's paint rule takes
    /// over its top courses (<see cref="ColumnBlocks"/> draws the same line).</summary>
    public static IReadOnlyList<PaintedCourses> Courses(IReadOnlyList<BucketSpan> spans, ColumnProfile column, PaintRule? rule)
    {
        var ruled = rule is null ? int.MaxValue : column.SurfaceTop - Math.Max(1, rule.Depth);
        var courses = new List<PaintedCourses>();
        foreach (var span in spans)
        {
            if (span.YTop <= span.YFloor) continue;
            var split = span.Bucket == TerrainBucket.Bedrock ? span.YTop : Math.Clamp(ruled, span.YFloor, span.YTop);
            if (split > span.YFloor) courses.Add(new PaintedCourses(span.YFloor, split - 1, span.Bucket, false));
            if (split < span.YTop) courses.Add(new PaintedCourses(split, span.YTop - 1, span.Bucket, true));
        }
        return courses;
    }

    /// <summary>What paints each column of <paramref name="profile"/>: its cell paint, the cell its pattern samples
    /// at, the paint rule it meets, and the material a dropped patch takes (<see cref="SurfacePatches"/>). Every
    /// column's surface is decided before any is drawn, because a patch is a fact about its neighbours too.</summary>
    public static IEnumerable<KeyValuePair<(int X, int Z), ColumnDecision>> Decide(
        TerrainProfile profile, Func<int, int, CellPaint> paintAt, Func<int, int, int> teamDamageAt,
        Func<int, int, (int X, int Z)>? foldAt = null)
    {
        var decided = new List<KeyValuePair<(int X, int Z), ColumnDecision>>();
        var patchColumns = new Dictionary<(int X, int Z), PatchColumn>();
        foreach (var (cell, column) in profile.Columns())
        {
            var sample = foldAt?.Invoke(cell.X, cell.Z) ?? cell;
            var paint = paintAt(cell.X, cell.Z);
            var rule = PaintRule.First(paint.Rules, cell, column, sample);
            decided.Add(new(cell, new ColumnDecision(column, sample, paint, rule, null)));
            if (!column.Structure
                && Choice(cell.X, cell.Z, column, paint.Theme, teamDamageAt(cell.X, cell.Z), sample, profile.Ground,
                          paint.Turn, rule) is { } choice)
                patchColumns[cell] = new PatchColumn(choice, paint.Theme, sample, rule?.Cells is not null);
        }
        var settled = SurfacePatches.Settle(patchColumns);
        if (settled.Count == 0) return decided;
        return decided.Select(entry => settled.TryGetValue(entry.Key, out var taken)
            ? new KeyValuePair<(int X, int Z), ColumnDecision>(entry.Key,
                entry.Value with { Rule = taken.Rule, Top = taken.Material })
            : entry);
    }

    /// <summary>
    /// The blocks one column paints, <b>top cell first</b>, as <c>(y, id, data)</c>. This is where a resolved
    /// band becomes actual blocks, and it is deliberately the only such place: <c>Paint</c> walks the
    /// whole sequence and writes it into the world, while a top-down preview takes the first element and
    /// stops. Neither can resolve a cell differently from the other, and the preview pays one material
    /// resolve per column rather than one per block — the difference between reading a footprint's surface
    /// and building its every block to read one of them.
    /// <para>What the world already holds is not consulted here: the caller applies the stone-only invariant,
    /// because whether a cell may be overwritten is a fact about the world, not about the column.</para>
    /// <para><paramref name="ground"/> is the painted layer's <see cref="TerrainProfile.Ground"/>, which a height
    /// stack that follows the ground measures from; left null, such a stack reads world Y.
    /// <paramref name="turn"/> is the cell's <see cref="CellPaint.Turn"/>. <paramref name="rule"/> is the paint
    /// rule the column met, which lays its material over that many top courses of whatever band holds
    /// them, bedrock aside. <paramref name="top"/> is the material a dropped patch takes: it stands in for
    /// the rule's material where a rule is met, and for the top band's material where none is.</para>
    /// </summary>
    public static IEnumerable<(int Y, int Id, int Data)> ColumnBlocks(
        int x, int z, ColumnProfile column, TerrainTheme theme, int teamDamage = -1,
        (int X, int Z)? sample = null, SmoothedGround? ground = null, Func<int, int, (int X, int Z)>? turn = null,
        PaintRule? rule = null, TerrainMaterial? top = null)
    {
        var spans = Resolve(column, theme);
        var ruled = rule is null ? int.MaxValue : column.SurfaceTop - Math.Max(1, rule.Depth);
        for (var i = spans.Count - 1; i >= 0; i--)   // top band first — the preview wants only its top cell
        {
            var span = spans[i];
            var material = span.Bucket == TerrainBucket.Bedrock ? Bedrock
                : rule is null && top is not null && i == spans.Count - 1 ? top
                : theme.MaterialFor(span.Bucket);
            for (var y = span.YTop - 1; y >= span.YFloor; y--)
            {
                var laid = rule is not null && y >= ruled && span.Bucket != TerrainBucket.Bedrock ? top ?? rule.Material : material;
                var (id, data) = laid.Resolve(
                    new BucketContext(x, y, z, span.Bucket, span.YTop - 1 - y, teamDamage, column.PerimeterArc,
                        y - span.YFloor, column.PerimeterTurn, column.PerimeterRun, column.Inset, column.Slope)
                    { Sample = sample ?? (x, z), Ground = ground, Turn = turn });
                yield return (y, id, data);
            }
        }
    }

    /// <summary>What decided a column's top courses (<see cref="SurfaceChoice"/>), read at its top course; null
    /// for a column with no top of its own — one something rests on, or one that is bedrock to the top.</summary>
    public static SurfaceChoice? Choice(
        int x, int z, ColumnProfile column, TerrainTheme theme, int teamDamage = -1,
        (int X, int Z)? sample = null, SmoothedGround? ground = null, Func<int, int, (int X, int Z)>? turn = null,
        PaintRule? rule = null)
    {
        if (column.Covered) return null;
        var spans = Resolve(column, theme);
        if (spans.Count == 0 || spans[^1] is not { Bucket: not TerrainBucket.Bedrock } span) return null;
        var y = span.YTop - 1;
        var context = new BucketContext(x, y, z, span.Bucket, 0, teamDamage, column.PerimeterArc, y - span.YFloor,
                column.PerimeterTurn, column.PerimeterRun, column.Inset, column.Slope)
            { Sample = sample ?? (x, z), Ground = ground, Turn = turn };
        return new SurfaceChoice(span.Bucket, rule,
            Materials.Decided(rule?.Material ?? theme.MaterialFor(span.Bucket), in context));
    }

    /// <summary>The block a column shows from directly above — <see cref="ColumnBlocks"/>'s first entry, which
    /// is the top cell of the topmost band. Null only for a column that paints nothing at all.</summary>
    public static (int Y, int Id, int Data)? TopBlock(
        int x, int z, ColumnProfile column, TerrainTheme theme, int teamDamage = -1,
        (int X, int Z)? sample = null, SmoothedGround? ground = null, Func<int, int, (int X, int Z)>? turn = null,
        PaintRule? rule = null, TerrainMaterial? top = null)
    {
        foreach (var block in ColumnBlocks(x, z, column, theme, teamDamage, sample, ground, turn, rule, top)) return block;
        return null;
    }

    private static readonly TerrainMaterial Bedrock = new SolidMaterial(Blocks.Bedrock);

    /// <summary>The pure band resolver: split one column into bedrock / fill / wall / (rim|surface) by the
    /// theme's depth knobs and toggles. Resolution order is bottom-up bedrock, then top-down rim-or-surface,
    /// then the wall filling the exposed riser below the top course, then fill takes the middle — each band
    /// claiming only what the band above it left.</summary>
    public static IReadOnlyList<BucketSpan> Resolve(ColumnProfile column, TerrainTheme theme)
    {
        var top = column.SurfaceTop;
        var spans = new List<BucketSpan>();

        // Bedrock claims the bottom, and only ground has a bottom to claim: a column that starts at a
        // thing's own floor is the thing and nothing beneath it, so its bands run over its span alone.
        // Nothing left above ⇒ the whole column is bedrock, no rim/wall.
        var paintFloor = column.Base > 0 ? column.Base : theme.Bedrock.PaintFloor(top);
        if (column.Base == 0) spans.Add(new BucketSpan(0, paintFloor, TerrainBucket.Bedrock));
        if (paintFloor >= top) return spans;

        // The top course: the rim on an edge (else it falls to the surface), the surface on an interior.
        // Which edges count is the theme's — the void alone, every drop, or every plateau boundary.
        var isRim = theme.RimEdges switch
        {
            RimEdges.Void => column.VoidEdge,
            RimEdges.Boundary => column.ClosedEdge,
            _ => column.OpenEdge,
        };
        // A column something already rests on has no top course of its own: the wall takes it where its
        // face is exposed and the fill where it is not, so ground under another layer's stone reads as rock in
        // the face it shows rather than as a buried stripe of turf.
        TerrainBucket topBucket;
        int topDepth;
        if (column.Covered) { topBucket = TerrainBucket.Fill; topDepth = 0; }
        else if (isRim && theme.Rim.Enabled) { topBucket = TerrainBucket.Rim; topDepth = Math.Max(1, theme.Rim.Depth); }
        else if (theme.Surface.Enabled && theme.Surface.DepthAt(column.Slope) is > 0 and var soil)
        { topBucket = TerrainBucket.Surface; topDepth = soil; }
        else { topBucket = TerrainBucket.Fill; topDepth = 0; }
        var treatLo = topDepth > 0 ? Math.Max(paintFloor, top - topDepth) : top;

        // The wall is the exposed riser below the top course, from the shallowest drop up. Off, or a
        // drop shallower than one course, leaves no wall — those blocks stay fill.
        var drop = -1;
        if (theme.WallEnabled)
            drop = MinNonNeg(column.VoidDrop, theme.WallOnTerrainFaces ? column.TerrainDrop : -1);
        var wallLo = drop >= 0 ? Math.Clamp(drop, paintFloor, treatLo) : treatLo;

        if (paintFloor < wallLo) spans.Add(new BucketSpan(paintFloor, wallLo, TerrainBucket.Fill));
        if (wallLo < treatLo) spans.Add(new BucketSpan(wallLo, treatLo, TerrainBucket.Wall));
        if (treatLo < top) spans.Add(new BucketSpan(treatLo, top, topBucket));
        return spans;
    }

    private static int MinNonNeg(int a, int b)
        => a < 0 ? b : b < 0 ? a : Math.Min(a, b);
}
