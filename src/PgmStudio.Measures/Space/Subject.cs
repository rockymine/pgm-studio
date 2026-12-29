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
/// <param name="Word">The piece kind, house use or region name, or null for any.</param>
/// <param name="Part">The part measured, or the team of a region, or null.</param>
/// <param name="Piece">The one piece measured, or null where the word names many.</param>
/// <param name="NotUnder">A piece kind no piece measured stands under, or null.</param>
/// <param name="Number">Which region of the word, or null for each of them.</param>
/// <param name="Without">The piece kinds and house uses left out, or null.</param>
/// <param name="Only">The only piece kinds and house uses asked for, or null.</param>
/// <param name="Face">The one side of its blocks meant, or null for all.</param>
/// <param name="Apart">A kind left out with all joined to it, or null.</param>
/// <param name="Called">The id or recipe name of the pieces meant, or null.</param>
/// <param name="LaidToo">Whether a statement's house has a foot too.</param>
public readonly record struct Subject(SubjectKind Kind, string? Word = null, string? Part = null, PieceId? Piece = null, string? NotUnder = null, int? Number = null,
    IReadOnlyList<string>? Without = null, IReadOnlyList<string>? Only = null, BlockStep? Face = null, string? Apart = null, string? Called = null, bool LaidToo = false)
{
    /// <summary>One piece, or one part of it.</summary>
    public Subject(PieceId piece, string? part = null) : this(SubjectKind.Piece, piece.Kind, part, piece) { }

    /// <summary>The whole map.</summary>
    public static Subject Map => default;

    /// <summary>Every piece of <paramref name="kind"/>, every house of that use, or every piece but the ground where null.</summary>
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

    /// <summary>The subject as a sentence names it, a piece by its <see cref="PieceId.Stated"/> id.</summary>
    public string Stated => Piece?.Stated ?? ToString();

    /// <summary>Whether the subject's word and part name <paramref name="piece"/> of <paramref name="record"/> and the part of it given.</summary>
    public bool Names(WorldProvenance record, PieceId piece, string? part = null) =>
        Kind == SubjectKind.Piece && (Called is not null ? piece.Unit == Called || PieceWord.Of(Called).Meets(PieceWord.Of(piece.ToString())) || record.Listed(piece)?.Recipe == Called
            : Word is null ? Only is not null || !piece.OfTheGround : record.Is(piece, Word)) && Takes(record, piece) && (Part is null || part == Part);

    /// <summary>Whether <paramref name="piece"/> is one of the kinds or uses asked for and none of those left out.</summary>
    public bool Takes(WorldProvenance record, PieceId piece) =>
        Only?.Any(word => record.Is(piece, word)) != false && Without?.Any(word => record.Is(piece, word)) != true;

    /// <summary>The blocks the subject owns, column by column.</summary>
    public IReadOnlyDictionary<Column, CourseSet> BlocksIn(WorldProvenance record)
    {
        var piece = OnePiece();
        if (Part is null)
        {
            var whole = record.WholeOf(piece);
            return whole.Count > 0 || piece.Kind == PieceKinds.House ? whole : record.PlacesOf(piece, StampParts.Drop, StampParts.Inside);
        }
        var part = record.BlocksOf(piece, Part);
        return part.Count > 0 || Part != StampParts.Foot || piece.Kind is not (PieceKinds.Object or PieceKinds.House)
            || !(LaidToo && piece.Kind == PieceKinds.House || record.Steps.Any(step => step.Piece == piece && step.Stage == BuildStages.Populate)) ? part
            : LaidToo && record.BlocksOf(piece).Count == 0 ? record.WholeOf(piece) : LowestCourse(record.BlocksOf(piece));
    }

    /// <summary>The course of a thing stated block by block that is its foot: its lowest.</summary>
    public static int FootCourse(IEnumerable<int> courses) => courses.Min();

    private static IReadOnlyDictionary<Column, CourseSet> LowestCourse(IReadOnlyDictionary<Column, CourseSet> blocks)
    {
        if (blocks.Count == 0) return blocks;
        var lowest = FootCourse(blocks.Values.Select(courses => courses.Lowest));
        return blocks.Where(column => column.Value.Contains(lowest)).ToDictionary(column => column.Key, _ => CourseSet.Span(lowest, lowest));
    }

    /// <summary>The blocks of a column owned by anything outside the subject, given the subject's own blocks.</summary>
    public static CourseSet Others(WorldProvenance record, Column cell, IReadOnlyDictionary<Column, CourseSet> own) =>
        Extent.Held(record, cell.X, cell.Z).Except(own.GetValueOrDefault(cell));

    /// <summary>Every piece that holds a block or is a path, of <paramref name="kind"/> or use where given, in id order.</summary>
    public static IReadOnlyList<PieceId> Pieces(WorldProvenance record, string? kind = null) =>
    [
        .. record.Every.Concat(record.EveryPath).Select(entry => entry.Held.Piece).Distinct().Select(record.WholePieceOf).Distinct()
            .Where(piece => kind is null || record.Is(piece, kind)).OrderBy(piece => piece.ToString()),
    ];

    /// <summary>Every spawn and wool room the record holds a block of, in id order.</summary>
    public static IReadOnlyList<PieceId> Rooms(WorldProvenance record) => [.. Pieces(record).Where(piece => Array.IndexOf(PieceKinds.HouseUses, record.WordOf(piece)) >= 0)];

    /// <summary>Every column holding a block of a piece of <paramref name="kind"/> or use, or of a part named <paramref name="part"/>.</summary>
    public static IReadOnlySet<Column> Columns(WorldProvenance record, string kind, string? part = null) =>
        record.Every.Concat(record.EveryPath).Where(entry => record.Is(record.WholePieceOf(entry.Held.Piece), kind) || (part is not null && StampParts.Within(entry.Held.Part, part)))
            .Select(entry => entry.Cell).ToHashSet();

    /// <summary>Every column holding a block of a piece of one of <paramref name="kinds"/>.</summary>
    public static Columns Columns(WorldProvenance record, IReadOnlyList<string> kinds) => Geom.Columns.Of(kinds.SelectMany(kind => Columns(record, kind)));

    /// <summary>The ground the placed pieces use, given the columns under the pieces of some kinds.</summary>
    public static Columns Dressed(Func<IReadOnlyList<string>, Columns> under) =>
        under([.. PieceKinds.PlacedOnGround.Except(PieceKinds.StandingOnGround)]).Union(under(PieceKinds.StandingOnGround).Grown(WayGround.UsedBeside, Neighbours.Eight));
}
