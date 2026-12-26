using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Tests;

/// <summary>Steps a test states by column and course span, each of a named piece.</summary>
internal static class RecordFixtures
{
    /// <summary>The ground shape a test's ground names as its owner.</summary>
    public static readonly PieceId Ground = new(PieceKinds.Shape, "ground", 0);

    /// <summary>The house a test's built blocks name as their owner.</summary>
    public static readonly PieceId Built = new(PieceKinds.House, "built", 0);

    /// <summary>The same span of courses at every cell.</summary>
    public static Dictionary<Column, CourseSet> Courses(IEnumerable<Column> cells, int floor, int top) =>
        cells.Distinct().ToDictionary(cell => cell, _ => CourseSet.Span(floor, top));

    /// <summary>The courses a step sets, from one floor to top span per column.</summary>
    public static Dictionary<Column, CourseSet> Sets(this IEnumerable<KeyValuePair<Column, (int, int)>> spans) =>
        spans.ToDictionary(span => span.Key, span => CourseSet.Span(span.Value.Item1, span.Value.Item2));

    /// <summary>Lays each column's ground from course 0 up to under its first air course.</summary>
    public static WorldProvenance Grounded(this WorldProvenance record, IReadOnlyDictionary<Column, int> firstAir)
    {
        record.Lay(Ground, firstAir.ToDictionary(column => column.Key, column => CourseSet.Span(0, column.Value - 1)));
        return record;
    }

    /// <summary>Lays the stated courses of each column for one part of a piece, in one step; a path colours them.</summary>
    public static void Lay(this WorldProvenance record, PieceId owner, IReadOnlyDictionary<Column, CourseSet> courses, string? part = null) =>
        record.AddStep(owner.Kind == PieceKinds.Path
            ? new BuildStep(record.Stage, BuildOperations.Paint, owner) { Coloured = [new StepPart(part, courses)] }
            : new BuildStep(record.Stage, BuildOperations.Lay, record.Housed(owner)) { Laid = [new StepPart(part, courses)] });

    /// <summary>The piece a stated id is listed as: a spawn or a wool room as the house with that use, any other as it is.</summary>
    public static PieceId Housed(this WorldProvenance record, PieceId stated)
    {
        if (!PieceKinds.HouseUses.Contains(stated.Kind)) return stated;
        var house = new Piece(stated.For(PieceKinds.House), new Placement(default, new Height.Absolute(0)), Use: stated.Kind);
        record.List(house);
        return house.Id;
    }

    /// <summary>Lays courses <paramref name="floor"/> to <paramref name="top"/> of one column.</summary>
    public static void Lay(this WorldProvenance record, int x, int z, int floor, int top, PieceId? owner = null, string? part = null) =>
        record.Lay([(x, z)], floor, top, owner, part);

    /// <summary>Lays courses <paramref name="floor"/> to <paramref name="top"/> of every column in a set.</summary>
    public static void Lay(this WorldProvenance record, IEnumerable<Column> cells, int floor, int top, PieceId? owner = null, string? part = null) =>
        record.Lay(owner ?? Ground, Courses(cells, floor, top), part);

    /// <summary>Lays courses <paramref name="floor"/> to <paramref name="top"/> of every column in an inclusive rectangle.</summary>
    public static void LayRect(this WorldProvenance record, int minX, int minZ, int maxX, int maxZ, int floor, int top,
                               PieceId? owner = null, string? part = null) =>
        record.Lay([.. Enumerable.Range(minZ, maxZ - minZ + 1).SelectMany(z => Enumerable.Range(minX, maxX - minX + 1).Select(x => (x, z)))],
                   floor, top, owner, part);

    /// <summary>Lists the pad of a stated <paramref name="room"/> as a piece of its own and lays it over an inclusive rectangle.</summary>
    public static void LayPad(this WorldProvenance record, PieceId room, int minX, int minZ, int maxX, int maxZ, int course)
    {
        var pad = room with { Kind = room.Kind == PieceKinds.Spawn ? PieceKinds.SpawnPoint : PieceKinds.WoolSpawn };
        record.List(new Piece(pad, new Placement(new Frame((minX, minZ)), new Height.Absolute(course)), record.Housed(room)));
        record.LayRect(minX, minZ, maxX, maxZ, course, course, pad, StampParts.Pad);
    }

    /// <summary>Clears courses <paramref name="floor"/> to <paramref name="top"/> of every column in a set for one part of a piece.</summary>
    public static void Clear(this WorldProvenance record, IEnumerable<Column> cells, int floor, int top, PieceId owner, string? part = null) =>
        record.AddStep(new BuildStep(record.Stage, BuildOperations.Lay, record.Housed(owner)) { Removed = [new StepPart(part, Courses(cells, floor, top))] });

    /// <summary>Lists <paramref name="path"/> as a road whose line runs along <paramref name="line"/>, which it colours at <paramref name="course"/>.</summary>
    public static void Road(this WorldProvenance record, PieceId path, IReadOnlyList<Column> line, int course)
    {
        record.Path(path, line);
        record.Lay(line, course, course, path, StampParts.Paving);
    }

    /// <summary>Lists <paramref name="path"/> with a line along <paramref name="line"/>, colouring nothing.</summary>
    public static void Path(this WorldProvenance record, PieceId path, IReadOnlyList<Column> line) =>
        record.List(new Piece(path, new Placement(new Frame(line[0], Turn.None), Height.OnGround),
            Shape: Shape.Line([.. line.Select(cell => (Column)cell)], 1)));

    /// <summary>Paints courses <paramref name="floor"/> to <paramref name="top"/> of every column in a set with a theme's band.</summary>
    public static void Paint(this WorldProvenance record, IEnumerable<Column> cells, int floor, int top, string theme, string? band = null) =>
        record.AddStep(new BuildStep(BuildStages.Paint, BuildOperations.Paint, new PieceId(PieceKinds.Paint, theme, 0))
            { Coloured = [new StepPart(band, Courses(cells, floor, top))] });
}
