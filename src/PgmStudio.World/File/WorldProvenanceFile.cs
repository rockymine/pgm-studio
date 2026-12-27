using PgmStudio.Geom;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PgmStudio.World;

/// <summary>Writes a <see cref="WorldProvenance"/> beside a built world's region files and reads it back, blocks as runs along a Z row.</summary>
public static class WorldProvenanceFile
{
    private const string FileName = "provenance.json";

    private sealed record Run(int Z, int MinX, int MaxX,
        [property: JsonPropertyName("floor")] int Floor,
        [property: JsonPropertyName("top")] int TopCourse,
        [property: JsonPropertyName("courses"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<int>? Courses = null);

    private sealed record PieceEntry(
        [property: JsonPropertyName("kind")] string Kind,
        [property: JsonPropertyName("unit")] string Unit,
        [property: JsonPropertyName("image")] int Image,
        [property: JsonPropertyName("parent"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int ParentId = 0,
        [property: JsonPropertyName("x"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? X = null,
        [property: JsonPropertyName("z"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Z = null,
        [property: JsonPropertyName("turn"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault),
            JsonConverter(typeof(TurnConverter))] Turn Turn = Turn.None,
        [property: JsonPropertyName("height"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Height? Height = null,
        [property: JsonPropertyName("writes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault),
            JsonConverter(typeof(WritesConverter))] Writes Writes = Writes.Replace,
        [property: JsonPropertyName("recipe"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Recipe = null,
        [property: JsonPropertyName("line"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] LineEntry? Line = null,
        [property: JsonPropertyName("material"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Material = null,
        [property: JsonPropertyName("use"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Use = null);

    private sealed record LineEntry(
        [property: JsonPropertyName("points")] IReadOnlyList<double[]> Points,
        [property: JsonPropertyName("half_width")] double HalfWidth);

    private static LineEntry? Encode(Shape? shape) => shape switch
    {
        null => null,
        { Kind: ShapeKind.Line } => new LineEntry(shape.Points, shape.HalfWidth),
        _ => throw new NotSupportedException($"A piece drawn as {shape.Kind} has no entry in {FileName}."),
    };

    private sealed class TurnConverter() : JsonStringEnumConverter<Turn>(JsonNamingPolicy.CamelCase, allowIntegerValues: false);

    private sealed class WritesConverter() : JsonStringEnumConverter<Writes>(JsonNamingPolicy.CamelCase, allowIntegerValues: false);

    private sealed record PartEntry(
        [property: JsonPropertyName("part"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Part,
        [property: JsonPropertyName("blocks")] List<Run> Blocks,
        [property: JsonPropertyName("block"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int[]? Block = null);

    private sealed record StepEntry(
        [property: JsonPropertyName("stage")] string Stage,
        [property: JsonPropertyName("operation")] string Operation,
        [property: JsonPropertyName("piece")] int PieceSlot,
        [property: JsonPropertyName("laid"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<PartEntry>? Laid = null,
        [property: JsonPropertyName("coloured"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<PartEntry>? Coloured = null,
        [property: JsonPropertyName("removed"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<PartEntry>? Removed = null,
        [property: JsonPropertyName("number"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Number = null,
        [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name = null,
        [property: JsonPropertyName("move"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Move = null);

    private sealed record Sidecar(
        [property: JsonPropertyName("pieces")] List<PieceEntry> Pieces,
        [property: JsonPropertyName("steps")] List<StepEntry> Steps);

    /// <summary>Write the sidecar into <paramref name="regionDir"/>, creating it if needed.</summary>
    public static void Write(WorldProvenance provenance, string regionDir)
    {
        Directory.CreateDirectory(regionDir);
        File.WriteAllText(Path.Combine(regionDir, FileName), JsonSerializer.Serialize(Encode(provenance)));
    }

    /// <summary>Some steps of a record in the sidecar's shape, with the pieces they name.</summary>
    /// <param name="provenance">The record the pieces are listed in.</param>
    /// <param name="steps">The steps written.</param>
    /// <param name="numbered">Whether each step carries its number and name.</param>
    public static string Json(WorldProvenance provenance, IReadOnlyList<BuildStep> steps, bool numbered = false)
    {
        var named = steps.Select(step => step.Piece).ToHashSet();
        foreach (var piece in provenance.Pieces.Where(piece => named.Contains(piece.Id)))
            if (piece.Parent is { } parent) named.Add(parent);
        return JsonSerializer.Serialize(Encode(provenance.Pieces.Where(piece => named.Contains(piece.Id)).ToList(), steps, numbered));
    }

    /// <summary>Read the record back, or null for a folder without one or with one of another shape.</summary>
    public static WorldProvenance? TryRead(string regionDir)
    {
        var path = Path.Combine(regionDir, FileName);
        if (!File.Exists(path)) return null;

        Sidecar? sidecar;
        try { sidecar = JsonSerializer.Deserialize<Sidecar>(File.ReadAllText(path)); }
        catch (JsonException) { return null; }
        if (sidecar is not { Pieces: { } pieces, Steps: { } steps }
            || steps.Any(step => step.Operation is null || step.PieceSlot < 1 || step.PieceSlot > pieces.Count
                || (step.Removed ?? []).Any(part => part.Blocks is null))) return null;

        PieceId IdOf(int slot) => new(pieces[slot - 1].Kind, pieces[slot - 1].Unit, pieces[slot - 1].Image);
        var provenance = new WorldProvenance();
        foreach (var (entry, slot) in pieces.Select((entry, at) => (entry, at + 1)))
            if (entry is { X: { } x, Z: { } z, Height: { } height })
                provenance.List(new Piece(IdOf(slot), new Placement(new Frame((x, z), entry.Turn), height, entry.Writes),
                    entry.ParentId > 0 ? IdOf(entry.ParentId) : null, entry.Recipe,
                    entry.Line is { } line ? Shape.Line(line.Points, line.HalfWidth) : null, Material: entry.Material, Use: entry.Use));
        foreach (var step in steps)
            provenance.AddStep(new BuildStep(step.Stage, step.Operation, IdOf(step.PieceSlot))
                { Move = step.Move, Laid = Parts(step.Laid), Coloured = Parts(step.Coloured), Removed = Parts(step.Removed) });
        return provenance;
    }

    private static List<StepPart> Parts(List<PartEntry>? parts) =>
        [.. (parts ?? []).Select(part => new StepPart(part.Part, Columns(part.Blocks)) { Block = part.Block is [var id, var data] ? (id, data) : null })];

    private static Dictionary<Column, CourseSet> Columns(IEnumerable<Run> runs) =>
        runs.SelectMany(run => ColumnRect.FromLast(run.MinX, run.Z, run.MaxX, run.Z).Cells().Select(cell => (Cell: cell, Courses: CoursesOf(run))))
            .ToDictionary(entry => entry.Cell, entry => entry.Courses);

    private static Sidecar Encode(WorldProvenance provenance) => Encode(provenance.Pieces, provenance.Steps);

    private static Sidecar Encode(IReadOnlyList<Piece> listed, IReadOnlyList<BuildStep> built, bool numbered = false)
    {
        var slots = new OrderedDictionary<PieceId, int>();
        int SlotOf(PieceId piece)
        {
            slots.TryAdd(piece, slots.Count + 1);
            return slots[piece];
        }

        foreach (var piece in listed) SlotOf(piece.Id);
        foreach (var piece in listed) if (piece.Parent is { } parent) SlotOf(parent);
        var steps = built.Select(step => new StepEntry(step.Stage, step.Operation, SlotOf(step.Piece),
            Encode(step.Laid), Encode(step.Coloured), Encode(step.Removed),
            numbered ? step.Index + 1 : null, numbered ? step.Called : null, step.Move)).ToList();
        var placed = listed.ToDictionary(piece => piece.Id);
        var pieces = slots.Keys.Select(id =>
        {
            var entry = new PieceEntry(id.Kind, id.Unit, id.Image);
            return !placed.TryGetValue(id, out var piece) ? entry : entry with
            {
                ParentId = piece.Parent is { } parent ? slots[parent] : 0,
                X = piece.Placement.Frame.Origin.X, Z = piece.Placement.Frame.Origin.Z,
                Turn = piece.Placement.Frame.Turn, Height = piece.Placement.Height,
                Writes = piece.Placement.Writes, Recipe = piece.Recipe, Line = Encode(piece.Shape), Material = piece.Material, Use = piece.Use,
            };
        });
        return new Sidecar([.. pieces], steps);
    }

    private static List<PartEntry>? Encode(IReadOnlyList<StepPart> parts) =>
        parts.Count == 0 ? null : [.. parts.Select(part => new PartEntry(part.Name, Runs(part.Columns), part.Block is { } block ? [block.Id, block.Data] : null))];

    private static List<Run> Runs(IReadOnlyDictionary<Column, CourseSet> columns)
    {
        var runs = new List<Run>();
        foreach (var row in columns.Where(column => !column.Value.IsEmpty).GroupBy(column => column.Key.Z).OrderBy(row => row.Key))
        {
            (int From, int To, CourseSet Courses)? open = null;
            foreach (var ((x, _), courses) in row.OrderBy(column => column.Key.X))
            {
                if (open is { } run && x == run.To + 1 && courses == run.Courses) { open = run with { To = x }; continue; }
                if (open is { } ended) runs.Add(RunOf(row.Key, ended.From, ended.To, ended.Courses));
                open = (x, x, courses);
            }
            if (open is { } last) runs.Add(RunOf(row.Key, last.From, last.To, last.Courses));
        }
        return runs;
    }

    private static Run RunOf(int z, int minX, int maxX, CourseSet courses) =>
        new(z, minX, maxX, courses.Lowest, courses.Highest,
            courses.IsRun ? null : [.. courses.Runs().SelectMany(run => new[] { run.Floor, run.TopCourse })]);

    private static CourseSet CoursesOf(Run run) => run.Courses is { } broken
        ? broken.Chunk(2).Where(pair => pair.Length == 2)
            .Aggregate(default(CourseSet), (set, pair) => set.Union(CourseSet.Span(pair[0], pair[1])))
        : CourseSet.Span(run.Floor, run.TopCourse);
}
