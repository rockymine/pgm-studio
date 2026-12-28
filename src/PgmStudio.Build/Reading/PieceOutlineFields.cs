using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>A placement of the dressing and how a message names it.</summary>
/// <param name="Piece">The placement.</param>
/// <param name="Named">Its id and its place in the list, in words.</param>
public sealed record NamedPiece(PlacedPiece Piece, string Named);

/// <summary>The checked fields of the outline a fluid is drawn with.</summary>
public static class PieceOutlineFields
{
    private const string Dressing = "dressing", Field = "pieces[].outline", Shallows = "pieces[].shallows";

    private static readonly string[] Line = [OutlineKinds.Polyline], Areas = [OutlineKinds.Rectangle, OutlineKinds.Polygon, OutlineKinds.Ellipse],
        Flat = [OutlineKinds.Polygon, OutlineKinds.Polyline];

    /// <summary>Every checked field.</summary>
    public static IReadOnlyList<FieldRow<NamedPiece>> Rows { get; } =
    [
        new FieldRow<NamedPiece, object?>(Dressing, Field, "`outline`", DressingRules.UnreadableField, Severity.Refusal, new AnyValue(),
            stated => stated.Piece is FluidPiece ? [new FieldPlace<object?>("outline", OutlineOf(stated.Piece), stated.Named, [stated.Named])] : [], MustState: true),
        TypeOf(Line, piece => piece is FluidPiece { Shape: FluidShape.Channel }),
        TypeOf(Areas, piece => piece is FluidPiece { Shape: not FluidShape.Channel }),
        .. OutlineFields.Rows<NamedPiece>(new OutlineUse(Dressing, Field, [.. Areas, .. Line], DressingRules.UnreadableField, DressingRules.UnreadableField,
            Severity.Refusal, Flat, [LineEndWords.Square, LineEndWords.Round, LineEndWords.Tapered]) { Rough = [.. Areas, .. Line] }, Outlined),
        new FieldRow<NamedPiece, double?>(Dressing, Shallows, "`shallows`", DressingRules.UnreadableField, Severity.Refusal, new NumberIn("blocks", Least: 0),
            stated => ShallowsOf(stated, (fluid, _) => fluid.Shallows)),
        new FieldRow<NamedPiece, string?>(Dressing, Shallows, "`shallows` on a", DressingRules.UnreadableField, Severity.Refusal, new WordOf(["pool"]),
            stated => ShallowsOf<string?>(stated, (_, shape) => shape)),
    ];

    /// <summary>The first refusal of the outline of <paramref name="piece"/>, or null.</summary>
    public static Finding? Fault(PlacedPiece piece, string named) =>
        FieldCheck.Of(Rows, new NamedPiece(piece, named)).FirstOrDefault(finding => finding.Severity == Severity.Refusal);

    /// <summary>What the outlines of the placements of a layout say that is built and does not look as stated.</summary>
    public static IReadOnlyList<Finding> Complaints(string layoutJson)
    {
        try
        {
            return [.. DressingScope.PiecesOf(layoutJson).SelectMany(piece => FieldCheck.Of(Rows, new NamedPiece(piece, $"piece '{piece.Id}'")))
                .Where(finding => finding.Severity == Severity.Complaint)];
        }
        catch (DressingParseException) { return []; }
    }

    private static IEnumerable<FieldPlace<TValue>> ShallowsOf<TValue>(NamedPiece stated, Func<FluidPiece, string, TValue> read) =>
        stated.Piece is FluidPiece { Shallows: not null } fluid
            ? [new FieldPlace<TValue>("shallows", read(fluid, fluid.Shape.ToString().ToLowerInvariant()), stated.Named, [stated.Named])] : [];

    private static FieldRow<NamedPiece, string?> TypeOf(string[] kinds, Func<PlacedPiece, bool> drawn) =>
        new(Dressing, $"{Field}.type", "kind", DressingRules.UnreadableField, Severity.Refusal, new WordOf(kinds), stated =>
            drawn(stated.Piece) ? Outlined(stated).Select(at => new FieldPlace<string?>("outline.type", at.Outline.Type, at.Named, at.Subjects)) : []);

    private static StatedOutline? OutlineOf(PlacedPiece piece) => (piece as FluidPiece)?.Outline;

    private static IEnumerable<OutlineAt> Outlined(NamedPiece stated) =>
        OutlineOf(stated.Piece) is { } outline ? [new OutlineAt(outline, "outline", stated.Named, [stated.Named])] : [];
}
