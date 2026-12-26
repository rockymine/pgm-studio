using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;
using PgmStudio.Vocabulary;
namespace PgmStudio.Build.Paint;

/// <summary>One vertical run of a column assigned to a bucket, min-inclusive / max-exclusive in Y.</summary>
public readonly record struct BucketSpan(int YFloor, int YTop, TerrainBucket Bucket);

/// <summary>One run of courses a column's paint decided: the lowest and highest course, its band, and whether the paint rule took it.</summary>
public readonly record struct PaintedCourses(int Floor, int TopCourse, TerrainBucket Band, bool Ruled);

/// <summary>What paints one cell: its theme, the image it lies on, its paint rules and the theme's name.</summary>
/// <param name="Theme">What paints the column.</param>
/// <param name="Image">The image whose piece paints it, 0 for the drawn one.</param>
/// <param name="Rules">The paint rules laid over it, in order.</param>
/// <param name="Name">The theme's name in the build record.</param>
/// <param name="Over">What the painted shape stands on, or null for a whole column.</param>
public readonly record struct CellPaint(TerrainTheme Theme, int Image = 0,
                                        IReadOnlyList<PaintRule>? Rules = null, string Name = PieceDefaults.Theme, StoodOn? Over = null);

/// <summary>What paints one column.</summary>
/// <param name="Column">The column's facts.</param>
/// <param name="Sample">The column whose noise it shares.</param>
/// <param name="Paint">What paints its cell.</param>
/// <param name="Rule">The paint rule laid over its top courses, or null.</param>
/// <param name="Top">The material a dropped patch takes, or null.</param>
/// <param name="Turn">The turn of the piece that paints it.</param>
public readonly record struct ColumnDecision(ColumnProfile Column, Column Sample, CellPaint Paint,
                                             PaintRule? Rule, TerrainMaterial? Top, Turn Turn = Turn.None)
{
    /// <summary>The block the theme shows on top, read where a rule lays over some blocks alone.</summary>
    public (int Id, int Data) Themed { get; init; }

    /// <summary>How many top courses the rule lays.</summary>
    public int Laid { get; init; } = Rule?.Depth ?? 0;
}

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
    /// <summary>Paints the whole footprint with one theme.</summary>
    public static void Paint(VoxelWorld world, WorldProvenance record, IReadOnlyDictionary<Column, int> surfaceTop, TerrainTheme theme,
        Func<int, int, int>? teamDamageAt = null, Func<int, int, Column>? sampleOf = null)
        => Paint(world, record, surfaceTop, (_, _) => new CellPaint(theme), teamDamageAt, sampleOf);

    /// <summary>Paint each layer against its own surface and theme, lowest layer first and pieces' layers ahead of the ground's.</summary>
    public static void Paint(VoxelWorld world, WorldProvenance record,
        IReadOnlyDictionary<string, IReadOnlyDictionary<Column, int>> surfaceByLayer,
        Func<string, int, int, CellPaint> paintAt, Func<string, int, int, int>? teamDamageAt = null,
        Func<int, int, Column>? sampleOf = null,
        IReadOnlyDictionary<string, IReadOnlyDictionary<Column, int>>? floorByLayer = null,
        IReadOnlySet<string>? pieceLayers = null, IReadOnlyList<GroundMove>? moves = null, IReadOnlyList<Frame>? images = null)
    {
        foreach (var (layer, tops) in surfaceByLayer
                     .OrderBy(entry => pieceLayers?.Contains(entry.Key) == true ? 0 : 1)
                     .ThenBy(entry => Lowest(entry.Value)))
            Paint(world, record, tops, (x, z) => paintAt(layer, x, z),
                  teamDamageAt is null ? null : (x, z) => teamDamageAt(layer, x, z), sampleOf,
                  floorByLayer?.GetValueOrDefault(layer), moves, images);
    }

    private static int Lowest(IReadOnlyDictionary<Column, int> tops) =>
        tops.Count == 0 ? int.MinValue : tops.Values.Min();

    /// <summary>Paint every stone block of a layer, one step a theme and image.</summary>
    /// <param name="world">The world painted.</param>
    /// <param name="record">The log each step is appended to.</param>
    /// <param name="surfaceTop">The first air course over each column.</param>
    /// <param name="paintAt">What paints each cell.</param>
    /// <param name="teamDamageAt">The team colour of each cell, or -1.</param>
    /// <param name="sampleOf">The column each column shares its noise with.</param>
    /// <param name="floorAt">The lowest course of each column, 0 where null.</param>
    /// <param name="moves">What made the ground, in order.</param>
    /// <param name="images">The frame of each image.</param>
    public static void Paint(VoxelWorld world, WorldProvenance record, IReadOnlyDictionary<Column, int> surfaceTop,
        Func<int, int, CellPaint> paintAt, Func<int, int, int>? teamDamageAt = null,
        Func<int, int, Column>? sampleOf = null,
        IReadOnlyDictionary<Column, int>? floorAt = null, IReadOnlyList<GroundMove>? moves = null, IReadOnlyList<Frame>? images = null)
    {
        var team = teamDamageAt ?? ((_, _) => -1);
        var profile = new TerrainProfile(world, surfaceTop, floorAt, sampleOf: sampleOf);
        var painted = new OrderedDictionary<PieceId, OrderedDictionary<string, List<LaidBlock>>>();
        var own = new OwnCourses(world, moves ?? [], surfaceTop, paintAt, images);
        foreach (var (cell, whole) in Decide(profile, paintAt, team, sampleOf, images))
        foreach (var (decided, from) in own.Split(cell, whole, team(cell.X, cell.Z), profile.Ground))
        {
            var bands = Courses(Resolve(decided.Column, decided.Paint.Theme), decided.Column, decided.Rule, decided.Laid);
            var piece = new PieceId(PieceKinds.Paint, decided.Paint.Name, decided.Paint.Image);
            if (!painted.TryGetValue(piece, out var parts)) painted[piece] = parts = [];
            foreach (var (y, id, data) in ColumnBlocks(cell.X, cell.Z, decided.Column, decided.Paint.Theme,
                         team(cell.X, cell.Z), decided.Sample, profile.Ground, decided.Turn, decided.Rule,
                         decided.Top, decided.Laid))
            {
                if (y < from) continue;
                // The stone-only invariant, over the whole block and not its id alone: stone's id is shared
                // by granite, diorite, andesite and their polished forms, so a course a lower layer has
                // already finished in one of those is still unpainted ground to an id-only test and the next
                // layer's pass writes straight through it.
                var top = decided.Column.SurfaceTop - 1;
                if (!OnBareStone.Holds(new MaskPosition(cell, decided.Sample, top, top - y, decided.Column.Slope,
                        There: BlockRead.Of(world, cell.X, y, cell.Z).Block))) continue;
                var part = PartAt(bands, y, decided.Rule);
                if (!parts.TryGetValue(part, out var blocks)) parts[part] = blocks = [];
                blocks.Add(new LaidBlock(cell.X, y, cell.Z, id, data));
            }
        }
        foreach (var (piece, parts) in painted)
            Commit.Write(world, record, BuildOperations.Paint, piece, [],
                [.. parts.Select(part => ((string?)part.Key, (IReadOnlyList<LaidBlock>)part.Value))]);
    }

    /// <summary>The turn of the piece that lays <paramref name="paint"/>, none where no images are given.</summary>
    internal static Turn TurnOf(IReadOnlyList<Frame>? images, in CellPaint paint) => images?[paint.Image].Turn ?? Turn.None;

    private static string PartAt(IReadOnlyList<PaintedCourses> runs, int y, PaintRule? rule)
    {
        foreach (var run in runs)
            if (y >= run.Floor && y <= run.TopCourse)
                return run.Band.ToString().ToLowerInvariant() + (run.Ruled && rule?.Id is { } id ? $" rule {id}" : "");
        return "unbanded";
    }

    /// <summary>The courses each band of a column lays, bottom first, split where its rule takes over.</summary>
    /// <param name="spans">The bands.</param>
    /// <param name="column">The column's facts.</param>
    /// <param name="rule">The paint rule laid over its top courses, or null.</param>
    /// <param name="laid">How many top courses the rule lays, its depth where null.</param>
    public static IReadOnlyList<PaintedCourses> Courses(IReadOnlyList<BucketSpan> spans, ColumnProfile column, PaintRule? rule, int? laid = null)
    {
        var ruled = rule is null ? int.MaxValue : column.SurfaceTop - (laid ?? rule.Depth);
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

    /// <summary>What paints each column of <paramref name="profile"/>, dropped patches settled (<see cref="SurfacePatches"/>).</summary>
    public static IEnumerable<KeyValuePair<Column, ColumnDecision>> Decide(
        TerrainProfile profile, Func<int, int, CellPaint> paintAt, Func<int, int, int> teamDamageAt,
        Func<int, int, Column>? sampleOf = null, IReadOnlyList<Frame>? images = null)
    {
        var decided = new List<KeyValuePair<Column, ColumnDecision>>();
        var patchColumns = new Dictionary<Column, PatchColumn>();
        foreach (var (cell, column) in profile.Columns())
        {
            var sample = sampleOf?.Invoke(cell.X, cell.Z) ?? cell;
            var paint = paintAt(cell.X, cell.Z);
            var turn = TurnOf(images, paint);
            var decision = DecisionOf(cell, column, sample, paint, teamDamageAt(cell.X, cell.Z), profile.Ground, turn);
            var rule = decision.Rule;
            decided.Add(new(cell, decision));
            if (!column.Structure
                && Choice(cell.X, cell.Z, column, paint.Theme, teamDamageAt(cell.X, cell.Z), sample, profile.Ground,
                          turn, rule) is { } choice)
                patchColumns[cell] = new PatchColumn(choice, paint.Theme, sample, rule?.Held ?? false);
        }
        var settled = SurfacePatches.Settle(patchColumns);
        if (settled.Count == 0) return decided;
        return decided.Select(entry => settled.TryGetValue(entry.Key, out var taken)
            ? new KeyValuePair<Column, ColumnDecision>(entry.Key, Settled(entry.Key, entry.Value, taken))
            : entry);

        ColumnDecision Settled(Column cell, ColumnDecision own, SurfaceChoice taken)
        {
            var laid = LaidBy(taken.Rule, cell, own.Column, own.Sample, own.Paint.Theme, teamDamageAt(cell.X, cell.Z), profile.Ground, own.Turn);
            return taken.Rule is not null && laid == 0 ? own with { Rule = null, Laid = 0 }
                : own with { Rule = taken.Rule, Top = taken.Material, Laid = laid };
        }
    }

    /// <summary>What paints one column by its own facts: its theme, and the first rule it meets.</summary>
    internal static ColumnDecision DecisionOf(Column cell, in ColumnProfile column, Column sample, in CellPaint paint, int teamDamage,
        SmoothedGround ground, Turn turn)
    {
        var themed = paint.Rules?.Any(rule => rule.Picks) == true
            && TopBlock(cell.X, cell.Z, column, paint.Theme, teamDamage, sample, ground, turn) is { } top ? (top.Id, top.Data) : default;
        var rule = PaintRule.First(paint.Rules, cell, column, sample, themed);
        return new ColumnDecision(column, sample, paint, rule, null, turn)
            { Themed = themed, Laid = LaidBy(rule, cell, column, sample, paint.Theme, teamDamage, ground, turn) };
    }

    private static int LaidBy(PaintRule? rule, Column cell, in ColumnProfile column, Column sample, TerrainTheme theme, int teamDamage,
        SmoothedGround ground, Turn turn) =>
        rule is not { Picks: true } ? rule?.Depth ?? 0
            : ColumnBlocks(cell.X, cell.Z, column, theme, teamDamage, sample, ground, turn).Take(rule.Depth)
                .TakeWhile(block => rule.Replaces((block.Id, block.Data))).Count();

    /// <summary>The blocks one column paints, top course first, over whatever the world holds there.</summary>
    /// <param name="x">The column's east coordinate.</param>
    /// <param name="z">The column's south coordinate.</param>
    /// <param name="column">The column's facts.</param>
    /// <param name="theme">What paints it.</param>
    /// <param name="teamDamage">The team colour of the cell, or -1.</param>
    /// <param name="sample">The column whose noise it shares, itself where null.</param>
    /// <param name="ground">What a height stack measures from, world Y where null.</param>
    /// <param name="turn">The turn of the piece that paints it.</param>
    /// <param name="rule">The paint rule laid over its top courses, or null.</param>
    /// <param name="top">The material a dropped patch takes, or null.</param>
    /// <param name="laid">How many top courses the rule lays, its depth where null.</param>
    public static IEnumerable<(int Y, int Id, int Data)> ColumnBlocks(
        int x, int z, ColumnProfile column, TerrainTheme theme, int teamDamage = -1,
        Column? sample = null, SmoothedGround? ground = null, Turn turn = Turn.None,
        PaintRule? rule = null, TerrainMaterial? top = null, int? laid = null)
    {
        var spans = Resolve(column, theme);
        var ruled = rule is null ? int.MaxValue : column.SurfaceTop - (laid ?? rule.Depth);
        for (var i = spans.Count - 1; i >= 0; i--)   // top band first — the preview wants only its top cell
        {
            var span = spans[i];
            var material = span.Bucket == TerrainBucket.Bedrock ? Bedrock
                : rule is null && top is not null && i == spans.Count - 1 ? top
                : theme.MaterialFor(span.Bucket);
            for (var y = span.YTop - 1; y >= span.YFloor; y--)
            {
                var fill = rule is not null && y >= ruled && span.Bucket != TerrainBucket.Bedrock ? top ?? rule.Material : material;
                var (id, data) = fill.Resolve(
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
        Column? sample = null, SmoothedGround? ground = null, Turn turn = Turn.None,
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
        Column? sample = null, SmoothedGround? ground = null, Turn turn = Turn.None,
        PaintRule? rule = null, TerrainMaterial? top = null)
    {
        foreach (var block in ColumnBlocks(x, z, column, theme, teamDamage, sample, ground, turn, rule, top)) return block;
        return null;
    }

    private static readonly BlockMask OnBareStone = new([(Blocks.Stone, 0)]);
    private static readonly TerrainMaterial Bedrock = new SolidMaterial(Blocks.Bedrock);

    /// <summary>The pure band resolver: split one column into bedrock / fill / wall / (rim|surface) by the
    /// theme's depth knobs and toggles. Resolution order is bottom-up bedrock, then top-down rim-or-surface,
    /// then the wall filling the exposed riser below the top course, then fill takes the middle — each band
    /// claiming only what the band above it left.</summary>
    public static IReadOnlyList<BucketSpan> Resolve(ColumnProfile column, TerrainTheme theme)
    {
        var top = column.SurfaceTop;
        var spans = new List<BucketSpan>();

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
