using PgmStudio.Geom;
using PgmStudio.Pgm.Shapes;

namespace PgmStudio.Pgm.Compose;

/// <summary>A joint of the layout: two boxes, the stretch they share on the first box's frame, and the lane width given across it.</summary>
public sealed record BoxJoint(string BoxA, string BoxB, EdgeSpan Shared, int? Width = null);

/// <summary>
/// The <b>constraint graph</b> a partition is: typed <see cref="Box"/>es (each an allocated
/// <see cref="Box.Rect"/> footprint + its <see cref="Box.LandTargetCells"/> land half of the two-currency
/// budget) and the <see cref="BoxJoint"/>s between them. This is what sampling produces once composition is
/// partition-first — boxes allocated, then filled — replacing the imperative sample-then-place shape record.
///
/// <para><b>Boxes may overlap</b>: the partition allocates budgets and constraints, not exclusive area (the
/// real invariant is piece-disjointness + image clearance, enforced downstream). A joint is only emitted where
/// two box footprints <em>abut</em> along a genuine edge interval; interpenetrating footprints simply carry no
/// joint. <see cref="Of"/> is the <b>derive-side mirror</b>: it reads the partition implied by a team unit
/// (the emit side the allocator will produce), so an allocator's partition round-trips through it.</para>
/// </summary>
public sealed record BoxLayout(IReadOnlyList<Box> Boxes, IReadOnlyList<BoxJoint> Joints)
{
    /// <summary>The box with <paramref name="id"/>, or null.</summary>
    public Box? ById(string id) => Boxes.FirstOrDefault(b => b.Id == id);

    /// <summary>Every hard invariant of a well-formed partition: non-degenerate boxes, unique ids, the land
    /// currency never exceeds a box's footprint, and every joint references two distinct real boxes along an
    /// edge interval the two footprints actually share. Overlap between footprints is <b>not</b> a violation —
    /// only a joint asserting a contact that is not there is.</summary>
    public bool Valid()
    {
        if (Boxes.Any(b => b.Rect.Width <= 0 || b.Rect.Depth <= 0)) return false;
        if (Boxes.Select(b => b.Id).Distinct().Count() != Boxes.Count) return false;
        if (Boxes.Any(b => b.LandTargetCells < 0 || b.LandTargetCells > b.Rect.Width * b.Rect.Depth)) return false;
        foreach (var j in Joints)
        {
            if (j.BoxA == j.BoxB) return false;
            var a = ById(j.BoxA);
            var b = ById(j.BoxB);
            if (a is null || b is null) return false;
            if (ShapeRelation.SharedEdge(a.Rect, b.Rect)?.LocalTo(a.Rect) is not { } shared || shared != j.Shared) return false;
        }
        return true;
    }

    /// <summary>The joints incident on the box with <paramref name="id"/>.</summary>
    public IReadOnlyList<BoxJoint> JointsOf(string id) =>
        Joints.Where(j => j.BoxA == id || j.BoxB == id).ToList();

    /// <summary>Read the partition implied by a team <paramref name="unit"/> — the derive-side mirror of what a
    /// partition-first allocator emits. Pieces group by their <see cref="BoxRef"/> into wool
    /// and spawn boxes; the structural pieces the grower authors directly (the hub, the frontline, the third
    /// wool lane) group by id into their plain boxes. Each box's footprint is its pieces' bounding envelope and
    /// its land the cells they cover; joints are the abutments between the footprints.</summary>
    public static BoxLayout Of(TeamUnit unit)
    {
        var order = new List<string>();
        var groups = new Dictionary<string, (BoxKind Kind, List<ColumnRect> Rects)>();
        foreach (var p in unit.Pieces)
        {
            var (id, kind) = KeyOf(p);
            if (!groups.TryGetValue(id, out var g)) { g = (kind, new List<ColumnRect>()); groups[id] = g; order.Add(id); }
            g.Rects.Add(p.Rect);
        }

        var boxes = order.Select(id => new Box(id, groups[id].Kind, Bbox(groups[id].Rects), Land(groups[id].Rects))).ToList();
        var joints = new List<BoxJoint>();
        for (var i = 0; i < boxes.Count; i++)
            for (var j = i + 1; j < boxes.Count; j++)
                if (ShapeRelation.SharedEdge(boxes[i].Rect, boxes[j].Rect)?.LocalTo(boxes[i].Rect) is { } shared)
                    joints.Add(new BoxJoint(boxes[i].Id, boxes[j].Id, shared));
        return new BoxLayout(boxes, joints);
    }

    /// <summary>The box a unit <paramref name="piece"/> fills — the single grouping key, so anything that
    /// re-groups a unit's pieces (the partition mirror, the plan-box annotation) partitions them identically.</summary>
    public static (string Id, BoxKind Kind) KeyOf(UnitPiece piece) => (piece.Box.Id, piece.Box.Kind);

    private static ColumnRect Bbox(IReadOnlyList<ColumnRect> rects)
    {
        var minX = rects.Min(r => r.MinX);
        var minZ = rects.Min(r => r.MinZ);
        var maxX = rects.Max(r => r.MinX + r.Width);
        var maxZ = rects.Max(r => r.MinZ + r.Depth);
        return ColumnRect.FromSize(minX, minZ, maxX - minX, maxZ - minZ);
    }

    private static int Land(IReadOnlyList<ColumnRect> rects) => rects.Sum(r => r.Width * r.Depth);
}
