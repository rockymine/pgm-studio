using PgmStudio.Geom;
using PgmStudio.Build.Composition.Shapes;

namespace PgmStudio.Pgm.Tests.Shapes;

/// <summary>
/// The edge taxonomy (docs/generator/model.md §1.13): a compound's negative spaces classed by wall count —
/// notch (2), bay (3), hole (enclosed) — and every boundary edge classed by the space it faces, Open being the
/// free outward surface. Fixtures pin the read on the compounds and the approach emissions, plus the
/// designation interplay (a clamp's recess is a bay only once the room closes it).
/// </summary>
public sealed class CompoundEdgesTests
{
    private const int LaneWidth = 3;

    private static int Count(EdgeClassification c, string kind) => c.Spaces.Count(s => s.Kind == kind);

    private static async Task AssertSpaces(EdgeClassification c, int notches, int bays, int holes)
    {
        await Assert.That(Count(c, NegativeSpaceKinds.Notch)).IsEqualTo(notches);
        await Assert.That(Count(c, NegativeSpaceKinds.Bay)).IsEqualTo(bays);
        await Assert.That(Count(c, NegativeSpaceKinds.Hole)).IsEqualTo(holes);
    }

    [Test]
    public async Task A_solid_rectangle_is_all_free_surface()
    {
        var c = CompoundEdges.Classify(CompoundEmitter.Rectangle(6 * LaneWidth, 4 * LaneWidth));
        await Assert.That(c.Spaces).IsEmpty();
        await Assert.That(c.Edges.All(e => e.Faces == NegativeSpaceKinds.Open)).IsTrue();
    }

    // the branch family: the arm placement decides which negative spaces the same K yields
    [Test]
    public async Task Spine_arm_placement_decides_notch_vs_bay()
    {
        // T (one middle arm): two wrapped corners
        await AssertSpaces(CompoundEdges.Classify(CompoundEmitter.SpineArms(LaneWidth, 1)), notches: 2, bays: 0, holes: 0);
        // Π (arms at both ends): one recess between the legs
        await AssertSpaces(CompoundEdges.Classify(CompoundEmitter.SpineArms(LaneWidth, [0, 4 * LaneWidth], 5 * LaneWidth)), notches: 0, bays: 1, holes: 0);
        // F (an end arm + a middle arm): a recess between the arms and a wrapped corner beyond the middle one
        await AssertSpaces(CompoundEdges.Classify(CompoundEmitter.SpineArms(LaneWidth, [0, 2 * LaneWidth], 5 * LaneWidth)), notches: 1, bays: 1, holes: 0);
        // E (three arms): two recesses
        await AssertSpaces(CompoundEdges.Classify(CompoundEmitter.SpineArms(LaneWidth, [0, 2 * LaneWidth, 4 * LaneWidth], 5 * LaneWidth)), notches: 0, bays: 2, holes: 0);
    }

    [Test]
    public async Task Holed_compounds_read_their_voids()
    {
        await AssertSpaces(CompoundEdges.Classify(CompoundEmitter.Donut(LaneWidth, 5 * LaneWidth, 5 * LaneWidth)), notches: 0, bays: 0, holes: 1);
        await AssertSpaces(CompoundEdges.Classify(CompoundEmitter.DoubleHole(LaneWidth, 4 * LaneWidth, 5 * LaneWidth, uW: 3 * LaneWidth, uH: 5 * LaneWidth, uz: 0)),
            notches: 0, bays: 0, holes: 2);
        // two loops on a shared baseline: two holes, and the open channel between them is a bay
        await AssertSpaces(CompoundEdges.Classify(CompoundEmitter.TwoU(LaneWidth, 5 * LaneWidth)), notches: 0, bays: 1, holes: 2);
        // P: the loop's hole plus the wrapped corners where the long bar overhangs it
        var p = CompoundEdges.Classify(CompoundEmitter.P(LaneWidth, 4 * LaneWidth, 5 * LaneWidth));
        await Assert.That(Count(p, NegativeSpaceKinds.Hole)).IsEqualTo(1);
        await Assert.That(Count(p, NegativeSpaceKinds.Notch)).IsEqualTo(2);
    }

    [Test]
    public async Task Approach_emissions_read_their_features()
    {
        // L: one wrapped corner; Z: one per opposing bend
        await AssertSpaces(CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.L, 15, 18, LaneWidth)), notches: 1, bays: 0, holes: 0);
        await AssertSpaces(CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.Z, 15, 21, LaneWidth)), notches: 2, bays: 0, holes: 0);
        // scythe: the fold's bay + the corner behind the entry tail
        await AssertSpaces(CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.Scythe, 18, 15, LaneWidth)), notches: 1, bays: 1, holes: 0);
        // U: the recess between the legs; the room on the bar wraps a corner each side
        await AssertSpaces(CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.U, 15, 18, LaneWidth)), notches: 2, bays: 1, holes: 0);
        // donut: the enclosed ring void (the stub and room wrap corners, never a bay)
        var donut = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.Donut, 18, 15, LaneWidth));
        await Assert.That(Count(donut, NegativeSpaceKinds.Hole)).IsEqualTo(1);
        await Assert.That(Count(donut, NegativeSpaceKinds.Bay)).IsEqualTo(0);
    }

    // the designation interplay: the same two bars read a bay with the room sealing the recess and a mere
    // notch-free corridor gap without it — the negative-space class can be a property of the designation
    [Test]
    public async Task Clamp_recess_is_a_bay_only_with_the_room()
    {
        var emission = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.Clamp, 12, 15, LaneWidth));
        await Assert.That(Count(emission, NegativeSpaceKinds.Bay)).IsEqualTo(1);

        var compoundOnly = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.Clamp, 12, 15, LaneWidth).WithoutRoom());
        await Assert.That(Count(compoundOnly, NegativeSpaceKinds.Bay)).IsEqualTo(0);
        await Assert.That(Count(compoundOnly, NegativeSpaceKinds.Notch)).IsEqualTo(1);
    }

    // a straight lane: the box remainder beside it (a published emit-time vacancy) lies outside the shape's
    // own bounding box — the shape-relative read sees no negative space there at all, only free surface
    [Test]
    public async Task A_straight_lane_has_no_negative_space()
    {
        var c = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.I, 9, 15, LaneWidth));
        await Assert.That(c.Spaces).IsEmpty();
        await Assert.That(c.Edges.All(e => e.Faces == NegativeSpaceKinds.Open)).IsTrue();
    }

    // the room seals its own wall: room-owned boundary runs carry OnRoom, split from colinear terrain
    // runs, and their summed length is exactly the room's exposed perimeter (its outline minus terrain seams)
    [Test]
    public async Task Room_runs_split_from_terrain_and_cover_the_rooms_exposed_wall()
    {
        // I 9x15 cw3: the room caps the lane — each side line splits into a free lane interval and a sealed
        // room interval, and the room's exposed wall is 3 of its 10-perimeter shared with the lane
        var i = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.I, 9, 15, LaneWidth));
        await Assert.That(i.Edges.Contains(new ClassifiedEdge(3, 0, 3, 13, NegativeSpaceKinds.Open, 13))).IsTrue();
        await Assert.That(i.Edges.Contains(new ClassifiedEdge(3, 13, 3, 15, NegativeSpaceKinds.Open, 2, OnRoom: true))).IsTrue();
        await Assert.That(i.Edges.Where(e => e.OnRoom).Sum(e => e.Length)).IsEqualTo(7);

        // L 15x18 cw3: the room caps the band's far end — sealed right/bottom walls, and its top wall faces
        // the notch (owner and faced space are independent axes)
        var l = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.L, 15, 18, LaneWidth));
        await Assert.That(l.Edges.Where(e => e.OnRoom).Sum(e => e.Length)).IsEqualTo(7);
        await Assert.That(l.Edges.Any(e => e.OnRoom && e.Faces == NegativeSpaceKinds.Notch)).IsTrue();

        // clamp 12x15 cw3: the wool is clamped between the legs, its bottom wall facing the bay (the mouth
        // side) — a room wall on the bay
        var clamp = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.Clamp, 12, 15, LaneWidth));
        await Assert.That(clamp.Edges.Any(e => e.OnRoom && e.Faces == NegativeSpaceKinds.Bay)).IsTrue();
        await Assert.That(clamp.Edges.Where(e => e.OnRoom).Sum(e => e.Length)).IsEqualTo(12);
    }

    [Test]
    public async Task Compounds_with_no_room_have_no_room_runs()
    {
        var compound = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.U, 15, 18, LaneWidth).WithoutRoom());
        await Assert.That(compound.Edges.Any(e => e.OnRoom)).IsFalse();
    }

    // the parts layer: a non-rectangular space slab-decomposes into rectangles, each classed by its OWN compound
    // walls. The uneven branch (a long and a short arm) wraps one six-edge bay that is itself a U — the bar
    // spanning the mouth under the short arm reads notch-grade (the arm's tip is reachable through it), the
    // part between the arms stays a bay, the corner beyond the short arm a notch
    [Test]
    public async Task Uneven_branch_bay_decomposes_into_mouth_bar_plus_bay_and_notch_legs()
    {
        var f = CompoundEdges.Classify(CompoundEmitter.SpineArms(spineLen: 21, barThickness: 6, arms: [(0, 3, 18), (9, 6, 9)]));
        var bay = f.Spaces.Single(s => s.Kind == NegativeSpaceKinds.Bay);
        await Assert.That(bay.Parts.Count).IsEqualTo(3);

        static bool RectEq(ColumnRect a, ColumnRect b) => a == b;
        // the mouth bar: full width under the short arm, bordering its tip — notch-grade, not bay
        await Assert.That(bay.Parts.Any(p => RectEq(p.Rect, ColumnRect.FromSize(3, 15, 18, 9)) && p.Kind == NegativeSpaceKinds.Notch)).IsTrue();
        // the part between the arms — a true bay part
        await Assert.That(bay.Parts.Any(p => RectEq(p.Rect, ColumnRect.FromSize(3, 6, 6, 9)) && p.Kind == NegativeSpaceKinds.Bay)).IsTrue();
        // the corner beyond the short arm — a notch part
        await Assert.That(bay.Parts.Any(p => RectEq(p.Rect, ColumnRect.FromSize(15, 6, 6, 9)) && p.Kind == NegativeSpaceKinds.Notch)).IsTrue();
    }

    // the void is a compound too: a decomposed space carries its own compound identity
    [Test]
    public async Task Spaces_read_their_own_compound_form()
    {
        var f = CompoundEdges.Classify(CompoundEmitter.SpineArms(spineLen: 21, barThickness: 6, arms: [(0, 3, 18), (9, 6, 9)]));
        var bay = f.Spaces.Single(s => s.Kind == NegativeSpaceKinds.Bay);
        await Assert.That(bay.Form).IsEqualTo(CompoundForm.U);

        var ring = CompoundEdges.Classify(CompoundEmitter.Donut(LaneWidth, 5 * LaneWidth, 5 * LaneWidth));
        await Assert.That(ring.Spaces.Single().Form).IsEqualTo(CompoundForm.I);
    }

    // the nesting case: a degenerate E (equal long outer arms, a shorter middle arm) wraps one bay whose
    // decomposition is three bay-grade parts — the mouth-front part covering the two parts behind it
    [Test]
    public async Task Degenerate_E_bay_decomposes_into_a_front_bay_covering_two_parts()
    {
        var e = CompoundEdges.Classify(CompoundEmitter.SpineArms(spineLen: 15, barThickness: 3, arms: [(0, 3, 12), (6, 3, 6), (12, 3, 12)]));
        var bay = e.Spaces.Single(s => s.Kind == NegativeSpaceKinds.Bay);
        await Assert.That(bay.Parts.Count).IsEqualTo(3);
        await Assert.That(bay.Parts.All(p => p.Kind == NegativeSpaceKinds.Bay)).IsTrue();
        // the front part spans the mouth, covering both parts behind the short middle arm
        await Assert.That(bay.Parts.Any(p => p.Rect == ColumnRect.FromSize(3, 9, 9, 6))).IsTrue();
        await Assert.That(bay.Form).IsEqualTo(CompoundForm.U);
    }

    // the clearance layer: the room inflated by the corridor minimum guards terrain edges near the room
    // (splitting them from the free remainder of their line) and splits the adjacent space's parts
    [Test]
    public async Task Room_clearance_guards_nearby_edges_and_splits_the_space()
    {
        var l = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.L, 15, 18, LaneWidth), CompoundEdges.DefaultClearanceCells);

        // the band-top line: free terrain up to the margin, then a guarded interval before the room
        await Assert.That(l.Edges.Contains(new ClassifiedEdge(3, 15, 11, 15, NegativeSpaceKinds.Notch, 8))).IsTrue();
        await Assert.That(l.Edges.Contains(new ClassifiedEdge(11, 15, 13, 15, NegativeSpaceKinds.Notch, 2, Guarded: true))).IsTrue();
        // the bottom line: free, guarded, then the sealed room wall
        await Assert.That(l.Edges.Contains(new ClassifiedEdge(0, 18, 11, 18, NegativeSpaceKinds.Open, 11))).IsTrue();
        await Assert.That(l.Edges.Contains(new ClassifiedEdge(11, 18, 13, 18, NegativeSpaceKinds.Open, 2, Guarded: true))).IsTrue();

        // the notch splits against the margin: a guarded corner at the room, free remainders elsewhere
        var notch = l.Spaces.Single(s => s.Kind == NegativeSpaceKinds.Notch);
        await Assert.That(notch.Parts.Any(p => p.Guarded && p.Rect == ColumnRect.FromSize(11, 13, 4, 2))).IsTrue();
        await Assert.That(notch.Parts.Count(p => !p.Guarded)).IsEqualTo(2);

        // without the clearance overload nothing is guarded
        var plain = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.L, 15, 18, LaneWidth));
        await Assert.That(plain.Edges.Any(e => e.Guarded)).IsFalse();
        await Assert.That(plain.Spaces.SelectMany(s => s.Parts).Any(p => p.Guarded)).IsFalse();
    }

    // every non-enclosed space knows its mouths — interval + width class, one per open direction: bay one,
    // notch two, hole none (the derive-side twin of the published vacancy's EdgeSpan mouth, uniform)
    [Test]
    public async Task Spaces_know_their_mouths()
    {
        var scythe = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.Scythe, 18, 15, LaneWidth));
        var bay = scythe.Spaces.Single(s => s.Kind == NegativeSpaceKinds.Bay);
        await Assert.That(bay.Mouths.Count).IsEqualTo(1);
        await Assert.That(bay.Mouths[0]).IsEqualTo(new EdgeSpan(Side.North, new Span(6, 9)));

        var l = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.L, 15, 18, LaneWidth));
        var notch = l.Spaces.Single(s => s.Kind == NegativeSpaceKinds.Notch);
        await Assert.That(notch.Mouths.Count).IsEqualTo(2);
        await Assert.That(notch.Mouths.Any(m => m.Side == Side.North)).IsTrue();
        await Assert.That(notch.Mouths.Any(m => m.Side == Side.East)).IsTrue();

        var ring = CompoundEdges.Classify(CompoundEmitter.Donut(LaneWidth, 5 * LaneWidth, 5 * LaneWidth));
        await Assert.That(ring.Spaces.Single().Mouths).IsEmpty();
    }

    // the wall parts: which pieces wall a space, by part/mark name — the derive-side twin of the published
    // vacancy's Walls, present whenever the input carried parts
    [Test]
    public async Task Spaces_know_their_wall_parts()
    {
        var scythe = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.Scythe, 18, 15, LaneWidth));
        var bay = scythe.Spaces.Single(s => s.Kind == NegativeSpaceKinds.Bay);
        await Assert.That(bay.Walls.Contains(CompoundParts.RoomRun)).IsTrue();

        var u = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.U, 15, 18, LaneWidth));
        var uBay = u.Spaces.Single(s => s.Kind == NegativeSpaceKinds.Bay);
        await Assert.That(uBay.Walls.Contains(CompoundParts.Entry)).IsTrue();
        await Assert.That(uBay.Walls.Any(s => s is CompoundParts.Room or CompoundParts.RoomRun)).IsFalse();

        var clamp = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.Clamp, 12, 15, LaneWidth));
        await Assert.That(clamp.Spaces.Single(s => s.Kind == NegativeSpaceKinds.Bay).Walls
            .Contains(CompoundParts.Room)).IsTrue();

        // a part-free input (raw rects) carries no wall parts
        var raw = CompoundEdges.Classify([ColumnRect.FromSize(0, 0, 3, 9), ColumnRect.FromSize(0, 9, 9, 3)]);
        await Assert.That(raw.Spaces.All(s => s.Walls.Count == 0)).IsTrue();
    }

    // the front flag: parts touching a mouth are the covering layer; covered parts are not front
    [Test]
    public async Task Front_marks_the_mouth_touching_parts()
    {
        var e = CompoundEdges.Classify(CompoundEmitter.SpineArms(spineLen: 15, barThickness: 3, arms: [(0, 3, 12), (6, 3, 6), (12, 3, 12)]));
        var bay = e.Spaces.Single(s => s.Kind == NegativeSpaceKinds.Bay);
        await Assert.That(bay.Parts.Single(p => p.Front).Rect == ColumnRect.FromSize(3, 9, 9, 6)).IsTrue();
        await Assert.That(bay.Parts.Count(p => !p.Front)).IsEqualTo(2);

        // a single-part space is its own front
        var l = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.L, 15, 18, LaneWidth));
        await Assert.That(l.Spaces.Single(s => s.Kind == NegativeSpaceKinds.Notch).Parts.Single().Front).IsTrue();
    }

    [Test]
    public async Task Width_class_tapers_to_the_nearest_rung_ties_small()
    {
        await Assert.That(CompoundEdges.LaneWidthOn(2)).IsEqualTo(2);
        await Assert.That(CompoundEdges.LaneWidthOn(3)).IsEqualTo(2);   // tie 2/4 → the smaller rung
        await Assert.That(CompoundEdges.LaneWidthOn(5)).IsEqualTo(4);   // tie 4/6 → the smaller rung
        await Assert.That(CompoundEdges.LaneWidthOn(9)).IsEqualTo(6);
        await Assert.That(CompoundEdges.LaneWidthOn(18)).IsEqualTo(6);  // saturates at multi-access
    }

    [Test]
    public async Task Rectangular_spaces_are_their_own_single_part()
    {
        var u = CompoundEdges.Classify(ShapeEmitter.Emit(CompoundForm.U, 15, 18, LaneWidth));
        var bay = u.Spaces.Single(s => s.Kind == NegativeSpaceKinds.Bay);
        await Assert.That(bay.Parts.Count).IsEqualTo(1);
        await Assert.That(bay.Parts[0].Kind).IsEqualTo(NegativeSpaceKinds.Bay);

        var ring = CompoundEdges.Classify(CompoundEmitter.Donut(LaneWidth, 5 * LaneWidth, 5 * LaneWidth));
        var hole = ring.Spaces.Single(s => s.Kind == NegativeSpaceKinds.Hole);
        await Assert.That(hole.Parts.Count).IsEqualTo(1);
        await Assert.That(hole.Parts[0].Kind).IsEqualTo(NegativeSpaceKinds.Hole);
    }

    // every filled↔empty seam is covered by exactly one classified run: the run lengths sum to the perimeter
    [Test]
    [Arguments(CompoundForm.L, 15, 18)]
    [Arguments(CompoundForm.Scythe, 18, 15)]
    [Arguments(CompoundForm.U, 15, 18)]
    [Arguments(CompoundForm.Donut, 18, 15)]
    public async Task Classified_runs_cover_the_whole_boundary(CompoundForm family, int w, int h)
    {
        var emit = ShapeEmitter.Emit(family, w, h, LaneWidth);
        var cells = new HashSet<(int, int)>();
        foreach (var r in emit.Pieces.Select(p => p.Rect))
            for (var x = r.MinX; x < r.MinX + r.Width; x++)
                for (var z = r.MinZ; z < r.MinZ + r.Depth; z++) cells.Add((x, z));
        var perimeter = cells.Sum(c => ((PgmStudio.Geom.Column)c).Beside().Count(n => !cells.Contains(n)));

        var read = CompoundEdges.Classify(emit);
        await Assert.That(read.Edges.Sum(e => e.Length)).IsEqualTo(perimeter);
        await Assert.That(read.Edges.All(e => e.Length > 0)).IsTrue();
    }
}
