using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>An outline a document states.</summary>
/// <param name="Outline">The outline.</param>
/// <param name="Where">The path of the outline in the document.</param>
/// <param name="Named">What the outline belongs to, as a message names it.</param>
/// <param name="Subjects">The ids a fault is about, or null.</param>
public sealed record OutlineAt(StatedOutline Outline, string Where, string Named, IReadOnlyList<string>? Subjects);

/// <summary>What one use of an outline takes and cites.</summary>
/// <param name="Document">The document, as a message names it.</param>
/// <param name="Field">The path of the outline, <c>[]</c> for each list entry.</param>
/// <param name="Kinds">The words the use takes.</param>
/// <param name="UnknownKind">The rule a word it does not take cites.</param>
/// <param name="DrawsNothing">The rule a missing or too small field cites.</param>
/// <param name="TooSmall">The verdict on too few points or a radius of 0.</param>
/// <param name="Flat">The words whose points take no height.</param>
/// <param name="Ends">The words a polyline may end with; null, it always stops square.</param>
/// <param name="Rough">The words whose edge may be <c>rough</c>; null, none.</param>
/// <param name="Loosens">Whether blocks may come loose from a rough edge.</param>
internal sealed record OutlineUse(string Document, string Field, IReadOnlyCollection<string> Kinds, string UnknownKind, string DrawsNothing, Severity TooSmall,
    IReadOnlyCollection<string>? Flat = null, IReadOnlyCollection<string>? Ends = null, IReadOnlyCollection<string>? Rough = null, bool Loosens = true);

/// <summary>The checked fields of a stated outline, for whatever is drawn with it.</summary>
internal static class OutlineFields
{
    private static readonly string[] Centred = [OutlineKinds.Ellipse, ShapeKinds.Cylinder, ShapeKinds.Sphere];
    private static readonly string[] Wide = [.. Centred, OutlineKinds.Polyline];
    private const double RoughCellLeast = 2;
    internal const double RoughShareMost = 0.5;
    private const double RoughSwingMost = 0.3;

    private static readonly string[] Pointed = [OutlineKinds.Point, OutlineKinds.Polygon, OutlineKinds.Polyline];

    /// <summary>The words drawn between four edges.</summary>
    public static readonly string[] Boxes = [OutlineKinds.Rectangle, ShapeKinds.Box];

    /// <summary>The rows on the numbers of each point and handle, checked before the rest.</summary>
    public static IReadOnlyList<FieldRow<TDocument>> Paired<TDocument>(OutlineUse use, Func<TDocument, IEnumerable<OutlineAt>> outlines) =>
    [
        Of<TDocument, double?>(use, outlines, "vertices", "numbers in a point", use.DrawsNothing, new NumberIn("numbers", Least: 2),
            outline => Pointed.Contains(outline.Type) ? outline.Vertices?.Select(point => (double?)(point?.Length ?? 0)).DefaultIfEmpty().Min() : null,
            Severity.Refusal),
        Of<TDocument, double?>(use, outlines, "controls", "numbers in a handle", use.DrawsNothing, new NumberIn("numbers", Least: 2, Most: 2),
            outline => outline.Controls?.Values.SelectMany(at => new[] { at?.In, at?.Out }).OfType<double[]>()
                .Select(handle => (double?)handle.Length).Where(length => length != 2).FirstOrDefault(),
            Severity.Refusal),
        .. use.Flat is not { } flat ? [] : new[]
        {
            Of<TDocument, double?>(use, outlines, "vertices", "numbers in a flat point", use.DrawsNothing, new NumberIn("numbers", Most: 2),
                outline => flat.Contains(outline.Type) ? outline.Vertices?.Select(point => (double?)(point?.Length ?? 0)).DefaultIfEmpty().Max() : null,
                Severity.Refusal),
        },
        new FieldRow<TDocument, string?>(use.Document, use.Field, "numbers", use.DrawsNothing, Severity.Refusal, new FiniteNumbers(),
            document => outlines(document).Select(at => (At: at, Field: Endless(at.Outline))).Where(at => at.Field is not null)
                .Select(at => new FieldPlace<string?>($"{at.At.Where}.{at.Field}", at.Field, at.At.Named, at.At.Subjects))),
    ];

    /// <summary>Every checked field of an outline.</summary>
    public static IReadOnlyList<FieldRow<TDocument>> Rows<TDocument>(OutlineUse use, Func<TDocument, IEnumerable<OutlineAt>> outlines)
    {
        FieldRow<TDocument> Stated(string field, string noun, string[] kinds, Func<StatedOutline, object?> read) =>
            new FieldRow<TDocument, object?>(use.Document, $"{use.Field}.{field}", noun, use.DrawsNothing, Severity.Refusal, new AnyValue(),
                document => outlines(document).Where(at => use.Kinds.Contains(at.Outline.Type) && kinds.Contains(at.Outline.Type))
                    .Select(at => Place(at, field, read(at.Outline))), MustState: true);

        FieldRow<TDocument> Number(string field, string noun, NumberIn takes, Func<StatedOutline, double?> read) =>
            Of(use, outlines, field, noun, use.DrawsNothing, takes, read, use.TooSmall);

        FieldRow<TDocument>[] points = use.Kinds.Contains(OutlineKinds.Point)
            ? [Number("vertices", "points", new NumberIn("points", Least: 1, Most: 1), outline => outline.Type == OutlineKinds.Point ? outline.Vertices?.Length : null)]
            : [];

        bool TakesEnds(StatedOutline outline) => use.Ends is not null && outline.Type == OutlineKinds.Polyline;
        bool TakesRough(StatedOutline outline) => use.Rough?.Contains(outline.Type) == true;

        return
        [
            Of<TDocument, string?>(use, outlines, "type", "kind", use.UnknownKind, new WordOf(use.Kinds), outline => outline.Type, Severity.Refusal, mustState: true),
            Stated("min_x", "west edge", Boxes, outline => outline.MinX),
            Stated("min_z", "north edge", Boxes, outline => outline.MinZ),
            Stated("max_x", "east edge", Boxes, outline => outline.MaxX),
            Stated("max_z", "south edge", Boxes, outline => outline.MaxZ),
            Stated("center_x", "centre along x", Centred, outline => outline.CenterX),
            Stated("center_z", "centre along z", Centred, outline => outline.CenterZ),
            Stated("radius", "radius", Wide, outline => outline.Radius),
            Stated("vertices", "points", Pointed, outline => outline.Vertices),
            .. Paired(use, outlines),
            .. points,
            Number("vertices", "points", new NumberIn("points", Least: 3), outline => outline.Type == OutlineKinds.Polygon ? outline.Vertices?.Length : null),
            Number("vertices", "points", new NumberIn("points", Least: 2), outline => outline.Type == OutlineKinds.Polyline ? outline.Vertices?.Length : null),
            Number("radius", "radius", new NumberIn("blocks", Least: 0, Above: true), outline => Wide.Contains(outline.Type) ? outline.Radius : null),
            Number("radius_z", "second radius", new NumberIn("blocks", Least: 0, Above: true), outline => outline.Type == OutlineKinds.Ellipse ? outline.RadiusZ : null),
            Of<TDocument, string?>(use, outlines, "ends", "ends", RequestRules.Unreadable, new WordOf(use.Ends ?? []),
                outline => TakesEnds(outline) ? outline.Ends : null, Severity.Refusal),
            Of<TDocument, string?>(use, outlines, "ends", "ends", RequestRules.Unread, new TextThat("the ends of a `polyline`", _ => false),
                outline => TakesEnds(outline) ? null : outline.Ends, Severity.Complaint),
            Of<TDocument, string?>(use, outlines, "rough", "rough edge on", use.UnknownKind,
                use.Rough is { } rough ? new WordOf(rough) : new TextThat("an outline that takes one here", _ => false),
                outline => outline.Rough is not null && !TakesRough(outline) ? outline.Type : null, Severity.Refusal),
            .. Rough<TDocument>(use.Document, $"{use.Field}.rough", use.UnknownKind, document => outlines(document)
                .Where(at => at.Outline.Rough is not null && TakesRough(at.Outline)).Select(at => Place(at, "rough", at.Outline.Rough!))),
            new FieldRow<TDocument, (double, double)?>(use.Document, $"{use.Field}.rough.cell", "cell", SketchRules.RoughEdgeLoose, Severity.Complaint, new NumberOver("blocks"),
                document => outlines(document).Where(at => use.Loosens && TakesRough(at.Outline)).Select(at => Place(at, "rough.cell", LeastCell(at.Outline))),
                Reason: "blocks come loose from its edge"),
        ];
    }

    /// <summary>The checked fields of a <c>rough</c> edge.</summary>
    /// <param name="document">The document, as a message names it.</param>
    /// <param name="field">The path of the edge in it.</param>
    /// <param name="rule">The rule a faulty field cites.</param>
    /// <param name="edges">Every edge the document states.</param>
    public static IReadOnlyList<FieldRow<TDocument>> Rough<TDocument>(string document, string field, string rule, Func<TDocument, IEnumerable<FieldPlace<StatedRough>>> edges)
    {
        FieldRow<TDocument> Number(string name, NumberIn takes, Func<StatedRough, double?> read) =>
            new FieldRow<TDocument, double?>(document, $"{field}.{name}", name, rule, Severity.Refusal, takes,
                stated => edges(stated).Select(edge => new FieldPlace<double?>($"{edge.Field}.{name}", read(edge.Value), edge.Owner, edge.Subjects)), MustState: true);

        return [Number("cell", new NumberIn("blocks", Least: RoughCellLeast), rough => rough.Cell),
            Number("share", new NumberIn("", Least: 0, Most: RoughShareMost), rough => rough.Share)];
    }

    private static (double Cell, double Least)? LeastCell(StatedOutline outline) =>
        outline is { Rough: { Cell: { } cell, Share: { } share } } && OutlineReader.HalfWidthOf(outline) is { } half ? (cell, share * half / RoughSwingMost) : null;

    private static string? Endless(StatedOutline outline) => new (string Field, IEnumerable<double?> Numbers)[]
    {
        ("min_x", [outline.MinX]), ("min_z", [outline.MinZ]), ("max_x", [outline.MaxX]), ("max_z", [outline.MaxZ]),
        ("center_x", [outline.CenterX]), ("center_z", [outline.CenterZ]), ("radius", [outline.Radius]), ("radius_z", [outline.RadiusZ]), ("turn", [outline.Turn]),
        ("vertices", outline.Vertices?.SelectMany(point => point ?? []).Cast<double?>() ?? []),
        ("controls", outline.Controls?.Values.SelectMany(at => new[] { at?.In, at?.Out }).SelectMany(handle => handle ?? []).Cast<double?>() ?? []),
    }.FirstOrDefault(stated => stated.Numbers.Any(number => number is { } value && !double.IsFinite(value))).Field;

    private static FieldRow<TDocument, TValue> Of<TDocument, TValue>(OutlineUse use, Func<TDocument, IEnumerable<OutlineAt>> outlines,
        string field, string noun, string rule, FieldTakes<TValue> takes, Func<StatedOutline, TValue> read, Severity verdict, bool mustState = false) =>
        new(use.Document, $"{use.Field}.{field}", noun, rule, verdict, takes,
            document => outlines(document).Select(at => Place(at, field, read(at.Outline))), mustState);

    private static FieldPlace<TValue> Place<TValue>(OutlineAt at, string field, TValue value) => new($"{at.Where}.{field}", value, at.Named, at.Subjects);
}
