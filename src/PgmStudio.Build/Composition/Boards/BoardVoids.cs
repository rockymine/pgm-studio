using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition;

/// <summary>Names the void a composed board encloses: a buffer over every hole its rectangles stand round.</summary>
public static class BoardVoids
{
    /// <summary>The board with a buffer over every enclosed void and its markers named, or itself where it encloses none.</summary>
    public static ComposedBoard Declare(ComposedBoard plan)
    {
        var rects = plan.Rects.Select(rect => rect.Rect).ToList();
        var ground = rects.Select(Bounds).ToList();
        var buffers = RectLayout.Read(rects).Groups()
            .SelectMany(group => RectilinearUnion.EnclosedVoids([.. group.Select(at => ground[at])], ground))
            .Select((hole, at) => new BoardRect($"void-{at + 1}", PieceRoles.Buffer, new ColumnRect(hole.MinX, hole.MinZ, hole.MaxX, hole.MaxZ)))
            .ToList();
        return buffers.Count == 0 ? plan : plan.WithBuffers(buffers);
    }

    private static (int MinX, int MinZ, int MaxX, int MaxZ) Bounds(ColumnRect rect) => (rect.MinX, rect.MinZ, rect.MaxX, rect.MaxZ);
}
