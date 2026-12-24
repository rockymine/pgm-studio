using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>Names the void a composed board encloses: a buffer over every hole its rectangles stand round.</summary>
public static class BoardVoids
{
    /// <summary>The board with a buffer over every enclosed void and its markers named, or itself where it encloses none.</summary>
    public static ComposedBoard Declare(ComposedBoard plan)
    {
        var rects = plan.Rects.Select(rect => rect.Rect).ToList();
        var buffers = RectLayout.Read(rects).Groups()
            .SelectMany(group => RectilinearUnion.EnclosedVoids([.. group.Select(at => rects[at])], rects))
            .Select((hole, at) => new BoardRect($"void-{at + 1}", PieceRoles.Buffer, hole))
            .ToList();
        return buffers.Count == 0 ? plan : plan.WithBuffers(buffers);
    }
}
