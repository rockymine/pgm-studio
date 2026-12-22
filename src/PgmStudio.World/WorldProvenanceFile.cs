using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PgmStudio.World;

/// <summary>Writes a <see cref="WorldProvenance"/> beside a built world's region files and reads it back, claims as runs along a Z row.</summary>
public static class WorldProvenanceFile
{
    private const string FileName = "provenance.json";

    private sealed record Run(int Z, int MinX, int MaxX,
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

    private sealed record PlacedEntry(
        [property: JsonPropertyName("owner")] int OwnerId,
        [property: JsonPropertyName("x")] int X,
        [property: JsonPropertyName("z")] int Z,
        [property: JsonPropertyName("turn"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault),
            JsonConverter(typeof(TurnConverter))] Turn Turn = Turn.None,
        [property: JsonPropertyName("recipe"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Recipe = null);

    private sealed class TurnConverter() : JsonStringEnumConverter<Turn>(JsonNamingPolicy.CamelCase, allowIntegerValues: false);

    private sealed record StepEntry(
        [property: JsonPropertyName("stage")] string Stage,
        [property: JsonPropertyName("kind")] string Kind,
        [property: JsonPropertyName("set")] List<Run> Set,
        [property: JsonPropertyName("hold"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] GroundHold Hold = GroundHold.None,
        [property: JsonPropertyName("thing"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Thing = null,
        [property: JsonPropertyName("part"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Part = null,
        [property: JsonPropertyName("claims"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<Run>? Claims = null,
        [property: JsonPropertyName("removed"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<Run>? Removed = null,
        [property: JsonPropertyName("placed"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<PlacedEntry>? Placed = null);

    private sealed record Sidecar(
        [property: JsonPropertyName("owners")] List<OwnerEntry> Owners,
        [property: JsonPropertyName("steps")] List<StepEntry> Steps);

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
        PieceId? OwnerOf(int id) => id > 0 && id <= owners.Count
            ? new PieceId(owners[id - 1].Kind, owners[id - 1].Unit, owners[id - 1].Image)
            : null;
        var provenance = new WorldProvenance();
        foreach (var step in sidecar.Steps)
        {
            var stacks = new Dictionary<(int X, int Z), List<ColumnClaim>>();
            foreach (var run in step.Claims ?? [])
                for (var x = run.MinX; x <= run.MaxX; x++)
                {
                    if (!stacks.TryGetValue((x, run.Z), out var stack)) stacks[(x, run.Z)] = stack = [];
                    stack.Add(new ColumnClaim(OwnerOf(run.OwnerId),
                        CoursesOf(run), run.Part));
                }
            provenance.AddStep(new BuildStep(step.Stage, step.Kind, Columns(step.Set))
                               {
                                   Hold = step.Hold, Thing = step.Thing, Part = step.Part,
                                   Stacks = stacks.ToDictionary(stack => stack.Key, stack => (IReadOnlyList<ColumnClaim>)stack.Value),
                                   Removed = Columns(step.Removed ?? []),
                                   Placements = [.. (step.Placed ?? []).Where(placed => OwnerOf(placed.OwnerId) is not null)
                                       .Select(placed => new ThingPlacement(OwnerOf(placed.OwnerId)!.Value, placed.Recipe, new Frame((placed.X, placed.Z), placed.Turn)))],
                               });
        }
        return provenance;
    }

    private static Dictionary<(int X, int Z), CourseSet> Columns(IEnumerable<Run> runs) =>
        runs.SelectMany(run => Enumerable.Range(run.MinX, run.MaxX - run.MinX + 1).Select(x => (Cell: (x, run.Z), Courses: CoursesOf(run))))
            .Where(entry => entry.Courses is { IsEmpty: false })
            .ToDictionary(entry => entry.Cell, entry => entry.Courses!.Value);

    private static Sidecar Encode(WorldProvenance provenance)
    {
        var ownerIds = new Dictionary<PieceId, int>();
        int OwnerId(PieceId? owner)
        {
            if (owner is not { } stamp) return 0;
            if (ownerIds.TryGetValue(stamp, out var id)) return id;
            id = ownerIds.Count + 1;
            ownerIds[stamp] = id;
            return id;
        }

        var steps = provenance.Steps.Select(step => new StepEntry(step.Stage, step.Kind, EncodeCourses(step.Courses, OwnerId),
            step.Hold, step.Thing, step.Part, step.Stacks.Count > 0 ? EncodeStacks(step.Stacks, OwnerId) : null,
            step.Removed.Count > 0 ? EncodeCourses(step.Removed, OwnerId) : null,
            step.Placements.Count > 0
                ? [.. step.Placements.Select(placed => new PlacedEntry(OwnerId(placed.Thing), placed.Frame.Origin.X, placed.Frame.Origin.Z, placed.Frame.Turn, placed.Recipe))]
                : null)).ToList();
        var owners = new OwnerEntry[ownerIds.Count];
        foreach (var (owner, id) in ownerIds) owners[id - 1] = new OwnerEntry(owner.Kind, owner.Unit, owner.Image);
        return new Sidecar([.. owners], steps);
    }

    private static List<Run> EncodeStacks(
        IReadOnlyDictionary<(int X, int Z), IReadOnlyList<ColumnClaim>> stacks, Func<PieceId?, int> ownerId)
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
    private static List<Run> EncodeClaims(IReadOnlyDictionary<(int X, int Z), ColumnClaim> claims, Func<PieceId?, int> ownerId)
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

    private static List<Run> EncodeCourses(IReadOnlyDictionary<(int X, int Z), CourseSet> courses, Func<PieceId?, int> ownerId) =>
        EncodeClaims(courses.ToDictionary(column => column.Key, column => new ColumnClaim(null, column.Value)), ownerId);

    private static Run RunOf(int z, int minX, int maxX, ColumnClaim claim, Func<PieceId?, int> ownerId) =>
        new(z, minX, maxX, ownerId(claim.Owner), claim.Span?.Floor, claim.Span?.TopCourse,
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
