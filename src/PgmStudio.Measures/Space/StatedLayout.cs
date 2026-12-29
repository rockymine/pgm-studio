using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>A rectangle of a layout.</summary>
/// <param name="Role">What it is in the layout, a <see cref="LayoutRoles"/> word.</param>
/// <param name="Rect">The columns it covers.</param>
/// <param name="AlongX">Whether its ridge runs along x.</param>
/// <param name="Name">The id of the piece it belongs to, or null.</param>
/// <param name="Foot">How far it starts over the ground or floor, in blocks.</param>
/// <param name="Top">How far it ends over the ground or floor, in blocks.</param>
/// <param name="At">Its middle, where that is no middle of whole columns, or null.</param>
/// <param name="Covers">The columns it covers, where they are no whole rectangle, or null.</param>
public sealed record StatedRect(string Role, ColumnRect Rect, bool AlongX = false, string? Name = null, double Foot = 0, double Top = 0,
    (double X, double Z)? At = null, Columns? Covers = null)
{
    /// <summary>Its middle over the plan.</summary>
    public (double X, double Z) Middle => At ?? (Rect.CentreX, Rect.CentreZ);

    /// <summary>How many columns it covers.</summary>
    public int Covered => Covers?.Count ?? Rect.Width * Rect.Depth;

    /// <summary>Its height, in blocks.</summary>
    public double Height => Top - Foot;
}

/// <summary>The ground of one layer.</summary>
/// <param name="Name">The layer's id.</param>
/// <param name="Lowest">Its lowest course in each of its columns.</param>
/// <param name="OfAPiece">Whether a piece other than the ground was laid under it.</param>
public sealed record StatedLayer(string Name, IReadOnlyDictionary<Column, int> Lowest, bool OfAPiece = false);

/// <summary>An underground section, one image of it.</summary>
/// <param name="Id">Its id, which every image shares.</param>
/// <param name="Hall">The courses between its lowest floor and its roof.</param>
/// <param name="Ring">The columns of its bedrock ring.</param>
/// <param name="Fill">The columns of ground between the ring and the hall.</param>
/// <param name="Slab">The course of the roof's slab in each column under it.</param>
public sealed record StatedEnclosure(string Id, CourseSet Hall, IReadOnlyCollection<Column> Ring, IReadOnlyCollection<Column> Fill,
    IReadOnlyDictionary<Column, int> Slab);

/// <summary>A piece with every block its recipe states.</summary>
/// <param name="Piece">The piece.</param>
/// <param name="Blocks">Every block, landed or not.</param>
/// <param name="Spared">Kinds whose hold is no loss; null loses differing blocks only.</param>
public sealed record StatedPiece(PieceId Piece, IReadOnlyList<LaidBlock> Blocks, IReadOnlyList<string>? Spared = null);

/// <summary>A distance a map's own line keeps a piece at.</summary>
/// <param name="Piece">The piece.</param>
/// <param name="Name">The line's id.</param>
/// <param name="Against">What it is measured to.</param>
/// <param name="Least">The fewest blocks.</param>
public sealed record StatedDistance(PieceId Piece, string Name, Other Against, int Least, bool Declines = true);

/// <summary>What a line of the map lets a piece lose of a part.</summary>
/// <param name="Piece">The piece asked.</param>
/// <param name="Name">What the line is called.</param>
/// <param name="Part">The part asked, or null for all of it.</param>
/// <param name="ToGround">Whether the ground takes it, else another piece.</param>
/// <param name="Most">The share it may lose.</param>
/// <param name="Declines">Whether it is refused past that.</param>
public sealed record StatedLoss(PieceId Piece, string Name, string? Part, bool ToGround, double Most, bool Declines);

/// <summary>What a map states before a block is laid: rectangles laid against each other, the ground with its underground sections, and pieces block by block.</summary>
/// <param name="Rects">The rectangles, numbered in this order.</param>
/// <param name="Layers">The ground, layer by layer, or null where it is not known.</param>
/// <param name="Enclosures">The underground sections, or null where they are not known.</param>
/// <param name="Pieces">The pieces known block by block, or null where none is.</param>
/// <param name="Dressed">The ground the placed pieces use, or null.</param>
/// <param name="Lifted">Criteria a line of the map lifts from a piece, or null.</param>
/// <param name="Distances">The distances of the map's own lines, or null.</param>
public sealed record StatedLayout(IReadOnlyList<StatedRect> Rects, IReadOnlyList<StatedLayer>? Layers = null, IReadOnlyList<StatedEnclosure>? Enclosures = null,
    IReadOnlyList<StatedPiece>? Pieces = null, Columns? Dressed = null,
    IReadOnlySet<(PieceId Piece, string Criterion)>? Lifted = null,
    IReadOnlyList<StatedDistance>? Distances = null, IReadOnlyList<StatedLoss>? Losses = null)
{
    /// <summary>What the map's lines state of the rules, or null.</summary>
    public IReadOnlyList<StatedRule>? Rules { get; init; }

    /// <summary>The pieces laid on a stated course, which need no ground under them.</summary>
    public IReadOnlySet<PieceId>? Aloft { get; init; }

    /// <summary>The rectangles stated as <paramref name="role"/>, as subjects.</summary>
    public IEnumerable<Subject> Named(string role) => Every.Where(subject => At(subject).Role == role);

    /// <summary>The rectangle <paramref name="subject"/> is.</summary>
    public StatedRect At(Subject subject) => Rects[subject.Number!.Value];

    /// <summary>The rectangles that are <paramref name="role"/> to <paramref name="subject"/>: later ones of its role, or those of its name.</summary>
    public IEnumerable<Subject> Others(Subject subject, string role) =>
        role == At(subject).Role ? Named(role).Where(other => other.Number > subject.Number)
            : Named(role).Where(other => other.Part == subject.Part);

    /// <summary>The side of <paramref name="subject"/> that <paramref name="other"/> abuts, where the whole side of one of them is shared, or null.</summary>
    public Side? WholeSide(Subject subject, Subject other)
    {
        var layout = RectLayout.Read([At(subject).Rect, At(other).Rect]);
        return layout.Joints is [var joint] && layout.Whole(joint) ? joint.Shared.Side : null;
    }

    private IEnumerable<Subject> Every => Rects.Select((rect, index) => Subject.Region(rect.Role) with { Number = index, Part = rect.Name });
}
