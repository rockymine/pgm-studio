using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PgmStudio.World;

/// <summary>
/// Persists a <see cref="WorldProvenance"/> beside a built world's region files — the "survives the build"
/// half of the record. A block carries no provenance byte of its own, so the
/// record has to live somewhere the voxels do not; this writes it into the same folder the <c>.mca</c> files
/// land in, one JSON file per region directory, so the two travel together and a render reading a region back
/// off disk — the corpus harness, a second look at a map already built — finds the same answer a freshly built
/// world would have given it in memory.
///
/// <para>Each step's claims are encoded as one run per contiguous stretch of a Z row rather than one entry per column: a stamped
/// footprint and the terrain around it are each one run far more often than not, so a board of tens of
/// thousands of columns costs a few hundred rows' worth of runs rather than a dictionary entry per cell. A
/// run breaks on an owner change as well as a pass change — two buildings that stand wall to wall are
/// two runs even though both are <see cref="ProvenancePass.Structure"/> — and the owner itself is written
/// once into a small id table rather than once per run: every distinct owner string in the record gets one
/// slot, and a run carries a slot number rather than the string, so an identity per column costs an int per
/// run rather than a string per cell.</para>
///
/// <para>The paint stage's decisions are runs the same way, against a table of the distinct themes, rules and
/// course runs under the top course a board paints with; a stroke image is its owner's slot, its line and its paved courses as flat
/// integer lists.</para>
/// </summary>
public static class WorldProvenanceFile
{
    private const string FileName = "provenance.json";

    // OwnerId 0 is reserved for a claim with no id and never appears in the table — every such claim shares
    // that reading without needing a slot, since it is one value rather than one per pass. `pass` likewise
    // defaults away: Ground is the commonest claim on any board by a wide margin, so writing it only where it
    // is something else keeps the file to the runs that say something.
    private sealed record Run(int Z, int MinX, int MaxX,
        [property: JsonPropertyName("pass"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Pass,
        [property: JsonPropertyName("owner"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int OwnerId,
        [property: JsonPropertyName("floor"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Floor = null,
        [property: JsonPropertyName("top"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? TopCourse = null,
        [property: JsonPropertyName("courses"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<int>? Courses = null,
        [property: JsonPropertyName("part"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Part = null);

    /// <summary>One entry of the id table: a stamp's three fields, written once however many runs carry it.
    /// Fields rather than one packed string, because the reader groups on the pair and pairs on the image, and
    /// a string it had to split back apart would be the ambiguity the id exists to remove.</summary>
    private sealed record OwnerEntry(
        [property: JsonPropertyName("kind")] string Kind,
        [property: JsonPropertyName("unit")] string Unit,
        [property: JsonPropertyName("image")] int Image);

    /// <summary>One stretch of a Z row that one stage wrote at the same lowest and highest course.</summary>
    private sealed record SpanRun(
        [property: JsonPropertyName("z")] int Z,
        [property: JsonPropertyName("minX")] int MinX,
        [property: JsonPropertyName("maxX")] int MaxX,
        [property: JsonPropertyName("floor")] int Floor,
        [property: JsonPropertyName("top")] int Top);

    /// <summary>One step of the build record, its kind and the courses it wrote, as runs, with what holds its
    /// ground, the thing and the part that laid it where one did, and the columns it claimed, as runs. A fix's reach and a standing shape's lofted
    /// sides are the ground station's to read while the sketch is laid, and are not kept.</summary>
    private sealed record StepEntry(
        [property: JsonPropertyName("stage")] string Stage,
        [property: JsonPropertyName("kind")] string Kind,
        [property: JsonPropertyName("spans")] List<SpanRun> Spans,
        [property: JsonPropertyName("hold"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] GroundHold Hold = GroundHold.None,
        [property: JsonPropertyName("thing"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Thing = null,
        [property: JsonPropertyName("part"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Part = null,
        [property: JsonPropertyName("claims"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<Run>? Claims = null,
        [property: JsonPropertyName("holds"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<LayerRuns>? Holds = null);

    private sealed record LayerRuns(
        [property: JsonPropertyName("layer")] string Layer,
        [property: JsonPropertyName("runs")] List<Run> Runs);

    /// <summary>One entry of the paint table: a theme, the rule that met the column, and the courses it laid as
    /// four integers a run, flat: how far under the column's top course the run's lowest and highest course stand,
    /// its band, and 1 where the rule laid it. Written once however many columns share them.</summary>
    private sealed record PaintKey(
        [property: JsonPropertyName("theme")] string Theme,
        [property: JsonPropertyName("rule"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Rule,
        [property: JsonPropertyName("courses")] List<int> Courses);

    /// <summary>One stretch of a Z row that the paint stage decided alike under one top course, as a slot of the
    /// paint table.</summary>
    private sealed record PaintRun(
        [property: JsonPropertyName("z")] int Z,
        [property: JsonPropertyName("minX")] int MinX,
        [property: JsonPropertyName("maxX")] int MaxX,
        [property: JsonPropertyName("paint")] int Paint,
        [property: JsonPropertyName("top")] int Top);

    /// <summary>One layer the paint stage painted, as runs.</summary>
    private sealed record PaintLayer(
        [property: JsonPropertyName("layer")] string Layer,
        [property: JsonPropertyName("runs")] List<PaintRun> Runs);

    /// <summary>One stroke image: its owner as a slot of the id table, its line as x, z pairs and its paved
    /// courses as x, y, z triples, flat.</summary>
    private sealed record RouteEntry(
        [property: JsonPropertyName("owner")] int OwnerId,
        [property: JsonPropertyName("claimsGround")] bool ClaimsGround,
        [property: JsonPropertyName("line")] List<int> Line,
        [property: JsonPropertyName("paved")] List<int> Paved);

    private sealed record Sidecar(
        [property: JsonPropertyName("owners")] List<OwnerEntry> Owners,
        [property: JsonPropertyName("steps")] List<StepEntry> Steps,
        [property: JsonPropertyName("paints")] List<PaintKey>? Paints = null,
        [property: JsonPropertyName("paint")] List<PaintLayer>? Paint = null,
        [property: JsonPropertyName("routes")] List<RouteEntry>? Routes = null,
        [property: JsonPropertyName("aloft"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        List<SpanRun>? Aloft = null,
        [property: JsonPropertyName("clips"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        List<int>? Clips = null);

    /// <summary>Write the sidecar into <paramref name="regionDir"/>, creating it if needed.</summary>
    public static void Write(WorldProvenance provenance, string regionDir)
    {
        Directory.CreateDirectory(regionDir);
        File.WriteAllText(Path.Combine(regionDir, FileName), JsonSerializer.Serialize(Encode(provenance)));
    }

    /// <summary>Read the sidecar back, or null when the region carries none a renderer can use — a world the
    /// studio scanned rather than built, one written before this recording existed, or one written by an
    /// earlier revision of this same file whose shape has since moved on (the sidecar has no version field of
    /// its own to gate on, so an incompatible shape is read the same way a missing file is: as no record). A
    /// renderer reading null falls back to the material estimate rather than treating either as an error.</summary>
    public static WorldProvenance? TryRead(string regionDir)
    {
        var path = Path.Combine(regionDir, FileName);
        if (!File.Exists(path)) return null;

        // The record has no version field to gate on, so an incompatible shape is read the same way a missing
        // file is: as no record. That covers both a parse failure outright (the pre-owner sidecar this file
        // wrote in an earlier revision was a bare JSON array, which fails to convert to this object shape and raises
        // JsonException rather than returning null the way a mismatched shape normally would) and a shape that
        // parses but is missing the one field this reader cannot proceed without.
        Sidecar? sidecar;
        try { sidecar = JsonSerializer.Deserialize<Sidecar>(File.ReadAllText(path)); }
        catch (JsonException) { return null; }
        if (sidecar?.Steps is null) return null;

        var owners = sidecar.Owners ?? [];
        StampId? OwnerOf(int id) => id > 0 && id <= owners.Count
            ? new StampId(owners[id - 1].Kind, owners[id - 1].Unit, owners[id - 1].Image)
            : null;
        var provenance = new WorldProvenance();
        foreach (var step in sidecar.Steps)
        {
            var stacks = new Dictionary<(int X, int Z), List<ColumnClaim>>();
            foreach (var run in step.Claims ?? [])
                for (var x = run.MinX; x <= run.MaxX; x++)
                {
                    if (!stacks.TryGetValue((x, run.Z), out var stack)) stacks[(x, run.Z)] = stack = [];
                    stack.Add(new ColumnClaim((ProvenancePass)run.Pass, OwnerOf(run.OwnerId),
                        CoursesOf(run), run.Part));
                }
            var holds = new Dictionary<(string Layer, int X, int Z), ColumnClaim>();
            foreach (var layer in step.Holds ?? [])
                foreach (var run in layer.Runs)
                    for (var x = run.MinX; x <= run.MaxX; x++)
                        holds[(layer.Layer, x, run.Z)] = new ColumnClaim((ProvenancePass)run.Pass, OwnerOf(run.OwnerId));
            provenance.AddStep(new BuildStep(step.Stage, step.Kind, Spans(step.Spans))
                               {
                                   Hold = step.Hold, Thing = step.Thing, Part = step.Part, Holds = holds,
                                   Stacks = stacks.ToDictionary(stack => stack.Key, stack => (IReadOnlyList<ColumnClaim>)stack.Value),
                               });
        }
        provenance.ClaimAloft(Spans(sidecar.Aloft ?? []));
        var paints = sidecar.Paints ?? [];
        foreach (var layer in sidecar.Paint ?? [])
            foreach (var run in layer.Runs.Where(run => run.Paint >= 0 && run.Paint < paints.Count))
            {
                var key = paints[run.Paint];
                List<PaintedCourses> courses =
                [
                    .. key.Courses.Chunk(4).Where(entry => entry.Length == 4).Select(entry =>
                        new PaintedCourses(run.Top - entry[0], run.Top - entry[1], (TerrainBucket)entry[2], entry[3] == 1)),
                ];
                if (courses.Count == 0) continue;
                var paint = new ProvenancePaint(key.Theme, key.Rule, courses);
                for (var x = run.MinX; x <= run.MaxX; x++) provenance.Paint(layer.Layer, x, run.Z, paint);
            }
        foreach (var route in sidecar.Routes ?? [])
            if (OwnerOf(route.OwnerId) is { } owner && route.Line.Count >= 2)
                provenance.AddRoute(new ProvenanceRoute(owner, route.ClaimsGround,
                    [.. route.Line.Chunk(2).Where(pair => pair.Length == 2).Select(pair => (pair[0], pair[1]))],
                    [.. route.Paved.Chunk(3).Where(triple => triple.Length == 3).Select(triple => (triple[0], triple[1], triple[2]))]));
        foreach (var clip in (sidecar.Clips ?? []).Chunk(6).Where(row => row.Length == 6))
            if (OwnerOf(clip[0]) is { } owner)
                provenance.AddClip(new ProvenanceClip(owner, clip[1], clip[2], clip[3], clip[4], clip[5]));
        return provenance;
    }

    /// <summary>Span runs back out into one span per column.</summary>
    private static Dictionary<(int X, int Z), (int Floor, int TopCourse)> Spans(IEnumerable<SpanRun> runs)
    {
        var spans = new Dictionary<(int X, int Z), (int Floor, int TopCourse)>();
        foreach (var run in runs)
            for (var x = run.MinX; x <= run.MaxX; x++)
                spans[(x, run.Z)] = (run.Floor, run.Top);
        return spans;
    }

    /// <summary>One stage's spans grouped into maximal runs along X within each Z row that share a lowest and a
    /// highest course.</summary>
    private static List<SpanRun> EncodeSpans(IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> spans)
    {
        var runs = new List<SpanRun>();
        foreach (var row in spans.GroupBy(entry => entry.Key.Z).OrderBy(group => group.Key))
        {
            var sorted = row.OrderBy(entry => entry.Key.X).ToList();
            var runStartX = sorted[0].Key.X;
            var runSpan = sorted[0].Value;
            var previousX = runStartX;
            for (var i = 1; i < sorted.Count; i++)
            {
                var (cell, span) = (sorted[i].Key, sorted[i].Value);
                if (cell.X == previousX + 1 && span == runSpan) { previousX = cell.X; continue; }
                runs.Add(new SpanRun(row.Key, runStartX, previousX, runSpan.Floor, runSpan.TopCourse));
                runStartX = cell.X;
                runSpan = span;
                previousX = cell.X;
            }
            runs.Add(new SpanRun(row.Key, runStartX, previousX, runSpan.Floor, runSpan.TopCourse));
        }
        return runs;
    }

    /// <summary>The paint stage's columns, layer by layer, grouped into maximal runs along X within each Z row that
    /// share one decision and one top course, with every distinct decision collapsed to one slot of the paint
    /// table.</summary>
    private static (List<PaintKey> Paints, List<PaintLayer> Layers) EncodePaint(WorldProvenance provenance)
    {
        var slots = new Dictionary<string, (int Slot, PaintKey Key)>(StringComparer.Ordinal);
        var layers = new List<PaintLayer>();
        foreach (var (layer, cells) in provenance.Painted.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            var runs = new List<PaintRun>();
            foreach (var row in cells.GroupBy(entry => entry.Key.Z).OrderBy(group => group.Key))
            {
                var sorted = row.OrderBy(entry => entry.Key.X).ToList();
                var runStartX = sorted[0].Key.X;
                var (runSlot, runTop) = Slot(sorted[0].Value);
                var previousX = runStartX;
                for (var i = 1; i < sorted.Count; i++)
                {
                    var cell = sorted[i].Key;
                    var (slot, top) = Slot(sorted[i].Value);
                    if (cell.X == previousX + 1 && slot == runSlot && top == runTop) { previousX = cell.X; continue; }
                    runs.Add(new PaintRun(row.Key, runStartX, previousX, runSlot, runTop));
                    runStartX = cell.X;
                    (runSlot, runTop) = (slot, top);
                    previousX = cell.X;
                }
                runs.Add(new PaintRun(row.Key, runStartX, previousX, runSlot, runTop));
            }
            layers.Add(new PaintLayer(layer, runs));
        }
        var paints = new PaintKey[slots.Count];
        foreach (var (slot, key) in slots.Values) paints[slot] = key;
        return ([.. paints], layers);

        (int Slot, int Top) Slot(ProvenancePaint paint)
        {
            var top = paint.Courses[^1].TopCourse;
            List<int> courses = [.. paint.Courses.SelectMany(run =>
                new[] { top - run.Floor, top - run.TopCourse, (int)run.Band, run.Ruled ? 1 : 0 })];
            var named = $"{paint.Theme}\n{paint.Rule}\n{string.Join(',', courses)}";
            if (!slots.TryGetValue(named, out var held))
                slots[named] = held = (slots.Count, new PaintKey(paint.Theme, paint.Rule, courses));
            return (held.Slot, top);
        }
    }

    /// <summary>Every claimed column, grouped into maximal same-pass, same-owner runs along X within each Z
    /// row, with every distinct stamp collapsed to one id-table slot.</summary>
    private static Sidecar Encode(WorldProvenance provenance)
    {
        var ownerIds = new Dictionary<StampId, int>();
        int OwnerId(StampId? owner)
        {
            if (owner is not { } stamp) return 0;
            if (ownerIds.TryGetValue(stamp, out var id)) return id;
            id = ownerIds.Count + 1;
            ownerIds[stamp] = id;
            return id;
        }

        var steps = provenance.Steps.Select(step => new StepEntry(step.Stage, step.Kind, EncodeSpans(step.Courses),
            step.Hold, step.Thing, step.Part, step.Stacks.Count > 0 ? EncodeStacks(step.Stacks, OwnerId) : null,
            step.Holds.Count > 0 ? EncodeHolds(step.Holds, OwnerId) : null)).ToList();
        var routes = provenance.Routes.Select(route => new RouteEntry(OwnerId(route.Owner), route.ClaimsGround,
            [.. route.Line.SelectMany(cell => new[] { cell.X, cell.Z })],
            [.. route.Paved.SelectMany(cell => new[] { cell.X, cell.Y, cell.Z })])).ToList();
        var (paints, paint) = EncodePaint(provenance);
        var clips = provenance.Clips
            .SelectMany(clip => new[] { OwnerId(clip.Owner), clip.X, clip.Y, clip.Z, clip.Wanted, clip.Stood }).ToList();

        var owners = new OwnerEntry[ownerIds.Count];
        foreach (var (owner, id) in ownerIds) owners[id - 1] = new OwnerEntry(owner.Kind, owner.Unit, owner.Image);
        return new Sidecar([.. owners], steps, paints, paint, routes,
                           provenance.Aloft.Count > 0 ? EncodeSpans(provenance.Aloft) : null,
                           clips.Count > 0 ? clips : null);
    }

    private static List<LayerRuns> EncodeHolds(
        IReadOnlyDictionary<(string Layer, int X, int Z), ColumnClaim> holds, Func<StampId?, int> ownerId) =>
        [.. holds.GroupBy(hold => hold.Key.Layer).OrderBy(layer => layer.Key, StringComparer.Ordinal)
            .Select(layer => new LayerRuns(layer.Key,
                EncodeClaims(layer.ToDictionary(hold => (hold.Key.X, hold.Key.Z), hold => hold.Value), ownerId)))];

    private static List<Run> EncodeStacks(
        IReadOnlyDictionary<(int X, int Z), IReadOnlyList<ColumnClaim>> stacks, Func<StampId?, int> ownerId)
    {
        var runs = new List<Run>();
        for (var depth = 0; ; depth++)
        {
            var level = stacks.Where(stack => stack.Value.Count > depth).ToDictionary(stack => stack.Key, stack => stack.Value[depth]);
            if (level.Count == 0) return runs;
            runs.AddRange(EncodeClaims(level, ownerId));
        }
    }

    /// <summary>A step's claims as runs: one per contiguous stretch of a Z row claimed alike, its owner a slot of the
    /// id table.</summary>
    private static List<Run> EncodeClaims(IReadOnlyDictionary<(int X, int Z), ColumnClaim> claims, Func<StampId?, int> ownerId)
    {
        var runs = new List<Run>();
        foreach (var row in claims.GroupBy(claim => claim.Key.Z).OrderBy(group => group.Key))
        {
            var sorted = row.OrderBy(claim => claim.Key.X).ToList();
            var runStartX = sorted[0].Key.X;
            var runClaim = sorted[0].Value;
            var previousX = runStartX;

            for (var i = 1; i < sorted.Count; i++)
            {
                var (cell, claim) = sorted[i];
                if (cell.X == previousX + 1 && claim == runClaim) { previousX = cell.X; continue; }
                runs.Add(RunOf(row.Key, runStartX, previousX, runClaim, ownerId));
                runStartX = cell.X;
                runClaim = claim;
                previousX = cell.X;
            }
            runs.Add(RunOf(row.Key, runStartX, previousX, runClaim, ownerId));
        }
        return runs;
    }

    private static Run RunOf(int z, int minX, int maxX, ColumnClaim claim, Func<StampId?, int> ownerId) =>
        new(z, minX, maxX, (int)claim.Pass, ownerId(claim.Owner), claim.Span?.Floor, claim.Span?.TopCourse,
            claim.Courses is { IsRun: false, IsEmpty: false } broken
                ? [.. broken.Runs().SelectMany(run => new[] { run.Floor, run.TopCourse })] : null, claim.Part);

    private static CourseSet? CoursesOf(Run run)
    {
        if (run.Courses is { } broken)
            return broken.Chunk(2).Where(pair => pair.Length == 2)
                .Aggregate(default(CourseSet), (set, pair) => set.Union(CourseSet.Span(pair[0], pair[1])));
        return run.Floor is { } floor && run.TopCourse is { } top ? CourseSet.Span(floor, top) : null;
    }
}
