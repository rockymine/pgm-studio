using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>What a subject is.</summary>
public enum SubjectKind
{
    /// <summary>The whole map.</summary>
    Map,

    /// <summary>A piece of the build, or one of its parts.</summary>
    Piece,

    /// <summary>A named place of the map that is no piece of the build.</summary>
    Region,
}

/// <summary>What a measure is taken of: a piece or one of its parts, a region, or the map.</summary>
/// <param name="Kind">What the subject is.</param>
/// <param name="Word">The piece kind or region name, or null for any.</param>
/// <param name="Part">The part measured, or the team of a region, or null.</param>
/// <param name="Piece">The one piece measured, or null where the word names many.</param>
/// <param name="NotUnder">A piece kind no piece measured stands under, or null.</param>
/// <param name="Number">Which region of the word, or null for each of them.</param>
/// <param name="Without">The piece kinds left out of the whole map, or null.</param>
/// <param name="Only">The only piece kinds asked for, or null.</param>
/// <param name="Face">The one side of its blocks meant, or null for all.</param>
public readonly record struct Subject(SubjectKind Kind, string? Word = null, string? Part = null, PieceId? Piece = null, string? NotUnder = null, int? Number = null,
    IReadOnlyList<string>? Without = null, IReadOnlyList<string>? Only = null, BlockStep? Face = null)
{
    /// <summary>One piece, or one part of it.</summary>
    public Subject(PieceId piece, string? part = null) : this(SubjectKind.Piece, piece.Kind, part, piece) { }

    /// <summary>The whole map.</summary>
    public static Subject Map => default;

    /// <summary>Every piece of <paramref name="kind"/>, or every one but the ground where null.</summary>
    public static Subject Each(string? kind, string? part = null) => new(SubjectKind.Piece, kind, part);

    /// <summary>Every piece of one of <paramref name="kinds"/>.</summary>
    public static Subject EachOf(IReadOnlyList<string> kinds, string? part = null) => new(SubjectKind.Piece, Part: part, Only: kinds);

    /// <summary>The region called <paramref name="name"/>.</summary>
    public static Subject Region(string name) => new(SubjectKind.Region, name);

    /// <summary>The whole of <paramref name="piece"/> as a subject.</summary>
    public static implicit operator Subject(PieceId piece) => new(piece);

    /// <summary>The one piece measured; throws where the subject is none.</summary>
    public PieceId OnePiece() => Piece ?? throw new InvalidOperationException($"'{this}' is not one piece.");

    /// <summary>The piece's id, else the word with a region's number and team, else "map".</summary>
    public override string ToString() => Piece?.ToString()
        ?? (Kind == SubjectKind.Region ? Word + (Number is { } number ? $" {number}" : "") + (Part is { } team ? $" of {team}" : "") : Word ?? "map");

    /// <summary>Whether the subject's word and part name <paramref name="piece"/> and the part of it given.</summary>
    public bool Names(PieceId piece, string? part = null) =>
        Kind == SubjectKind.Piece && (Word is null ? Only?.Contains(piece.Kind) ?? !piece.OfTheGround : piece.Kind == Word) && (Part is null || part == Part);

    /// <summary>The blocks the subject owns, column by column.</summary>
    public IReadOnlyDictionary<Column, CourseSet> BlocksIn(WorldProvenance record) => Part is null ? record.WholeOf(OnePiece()) : record.BlocksOf(OnePiece(), Part);

    /// <summary>The blocks of a column owned by anything outside the subject, given the subject's own blocks.</summary>
    public static CourseSet Others(WorldProvenance record, Column cell, IReadOnlyDictionary<Column, CourseSet> own) =>
        Extent.Held(record, cell.X, cell.Z).Except(own.GetValueOrDefault(cell));

    /// <summary>Every piece the record holds a block of, of <paramref name="kind"/> where given, in id order.</summary>
    public static IReadOnlyList<PieceId> Pieces(WorldProvenance record, string? kind = null) =>
    [
        .. record.Every.Select(entry => entry.Held.Piece).Distinct().Select(record.WholePieceOf).Distinct()
            .Where(piece => kind is null || piece.Kind == kind).OrderBy(piece => piece.ToString()),
    ];

    /// <summary>Every spawn and wool room the record holds a block of, in id order.</summary>
    public static IReadOnlyList<PieceId> Rooms(WorldProvenance record) => [.. Pieces(record).Where(piece => Array.IndexOf(PieceKinds.Rooms, piece.Kind) >= 0)];

    /// <summary>Every column holding a block of a piece of <paramref name="kind"/>, or of a part named <paramref name="part"/>.</summary>
    public static IReadOnlySet<Column> Columns(WorldProvenance record, string kind, string? part = null) =>
        record.Every.Where(entry => record.WholePieceOf(entry.Held.Piece).Kind == kind || (part is not null && StampParts.Within(entry.Held.Part, part)))
            .Select(entry => entry.Cell).ToHashSet();
}
