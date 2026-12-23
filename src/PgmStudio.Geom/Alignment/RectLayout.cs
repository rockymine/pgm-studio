namespace PgmStudio.Geom;

/// <summary>Where two rectangles of a layout abut: their indices and the stretch of the first one's side they share.</summary>
/// <param name="A">The index of the first rectangle.</param>
/// <param name="B">The index of the second rectangle.</param>
/// <param name="Shared">The stretch of the first rectangle's side the second abuts.</param>
public readonly record struct RectJoint(int A, int B, EdgeSpan Shared);

/// <summary>Rectangles laid beside each other and the joints where they abut, read off the rectangles alone.</summary>
/// <param name="Rects">The rectangles, in the order given.</param>
/// <param name="Joints">One joint per abutting pair, the lower index first.</param>
public sealed record RectLayout(IReadOnlyList<ColumnRect> Rects, IReadOnlyList<RectJoint> Joints)
{
    /// <summary>The layout of <paramref name="rects"/>, one joint per pair that abuts along an edge.</summary>
    public static RectLayout Read(IReadOnlyList<ColumnRect> rects)
    {
        var joints = new List<RectJoint>();
        for (var first = 0; first < rects.Count; first++)
            for (var second = first + 1; second < rects.Count; second++)
                if (ShapeRelation.SharedEdge(rects[first], rects[second]) is { } shared)
                    joints.Add(new RectJoint(first, second, shared));
        return new RectLayout(rects, joints);
    }

    /// <summary>The rectangle <paramref name="depth"/> deep on a stretch counted from the low end of a side, that many rows <paramref name="inside"/>.</summary>
    public static ColumnRect Lay(ColumnRect host, EdgeSpan stretch, int depth, int inside = 0) =>
        Frame.OfSide(host, stretch.Side).ToMap(ColumnRect.FromSize(stretch.Span.Min, -inside, stretch.Span.Length, depth));

    /// <summary>The rectangles that joints link, as groups of indices, each in order and the groups by their first.</summary>
    public IReadOnlyList<IReadOnlyList<int>> Groups()
    {
        var groupOf = Enumerable.Range(0, Rects.Count).ToArray();
        foreach (var joint in Joints)
        {
            var (kept, joined) = (Math.Min(groupOf[joint.A], groupOf[joint.B]), Math.Max(groupOf[joint.A], groupOf[joint.B]));
            for (var at = 0; at < groupOf.Length; at++)
                if (groupOf[at] == joined) groupOf[at] = kept;
        }
        return [.. Enumerable.Range(0, Rects.Count).GroupBy(at => groupOf[at]).Select(group => (IReadOnlyList<int>)[.. group])];
    }

    /// <summary>The joints that touch the rectangle at <paramref name="index"/>.</summary>
    public IReadOnlyList<RectJoint> JointsOf(int index) =>
        Joints.Where(joint => joint.A == index || joint.B == index).ToList();

    /// <summary>Whether the joint's stretch is the whole side of one of its two rectangles.</summary>
    public bool Whole(RectJoint joint) =>
        joint.Shared.Span == Rects[joint.A].Along(joint.Shared.Side)
        || joint.Shared.Span == Rects[joint.B].Along(joint.Shared.Side);
}
