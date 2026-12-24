using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>A composed board in blocks: the rectangles that raise ground, and where each opens onto more board.</summary>
public sealed class ContactGraph
{
    /// <summary>Reads the rectangles of <paramref name="plan"/> in blocks.</summary>
    public ContactGraph(ComposedBoard plan)
    {
        Fold = new Fold(plan.Symmetry);
        Rects = [.. plan.Rects.Where(rect => PieceRoles.IsGenerating(rect.Role)).Select(rect => rect with { Rect = WoolRoomSeat.Blocks(rect.Rect, rect.Back, plan.Cell) })];
    }

    /// <summary>The board's symmetry about its centre.</summary>
    public Fold Fold { get; }

    /// <summary>The rectangles in blocks, in the board's order, its buffers left out.</summary>
    public IReadOnlyList<BoardRect> Rects { get; }

    /// <summary>The rectangle of that id.</summary>
    public BoardRect this[string id] => Rects.Single(rect => rect.Id == id);

    /// <summary>The rectangles that abut one another, as groups, each in the board's order.</summary>
    public IReadOnlyList<IReadOnlyList<BoardRect>> Islands() =>
        [.. RectLayout.Read([.. Rects.Select(rect => rect.Rect)]).Groups().Select(group => (IReadOnlyList<BoardRect>)[.. group.Select(at => Rects[at])])];

    /// <summary>The stretches of a rectangle's sides that abut other rectangles, in the board's order.</summary>
    public IReadOnlyList<EdgeSpan> Openings(BoardRect rect) =>
        [.. Rects.Select(other => ShapeRelation.SharedEdge(rect.Rect, other.Rect)).OfType<EdgeSpan>()];
}
