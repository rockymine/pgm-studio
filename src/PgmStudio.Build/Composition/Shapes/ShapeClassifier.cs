using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition.Shapes;

/// <summary>
/// The canonical shape classifier — one decision tree over the terrain, read <b>width-independently</b> (nothing
/// keys off the absolute width of any piece; uniform scaling and per-piece thickness never change the family).
/// Order, strongest signal first: no form at all where no terrain touches the room → <b>donut</b> (terrain
/// encloses a void) → <b>clamp</b> (the room bridges two opposite bars — removing it disconnects the terrain)
/// → else the open path <b>I/L/Z/scythe</b> off the turn count, with the two-leg branch splitting into <b>U/H</b>.
/// Nothing here is wool-specific: the <b>room</b> is whatever piece the shape caps (a wool room, a spawn
/// room, …).
///
/// <para><b>Every test is width-independent.</b> Turns are reflex corners of the terrain <em>outline</em> (the
/// compound minus the room), so a lane and the same lane widened uniformly turn the same number of times. A
/// <b>fold</b> (scythe) is terrain that doubles back — some row or column crosses it in two runs, the lines
/// through the wrapped bay — read on the terrain itself, so a shifted endpoint or a docked neighbour changes
/// the verdict only by genuinely adding or filling a fold, never by moving the bounding box. A <b>branch</b>
/// (U/H) is two terrain runs meeting a shared bounding-box
/// edge — two legs off a crossbar — so a leg stays one leg however thick it is drawn. A <b>bridge</b> (clamp) is
/// the room being a cut cell: remove it and the terrain falls into two pieces (the wall between two bars).</para>
///
/// <para><b>U vs H.</b> Both are the two-leg branch — legs off a crossbar, the room on the crossbar's
/// opposite side. The split is the crossbar's <em>overhang</em>: <b>U</b> docks the room flush on a bar wider
/// than itself (terrain reaches past the room's footprint on the perpendicular diagonal); <b>H</b> caps the
/// room on a room-run stub its own width, lifting it off the crossbar. One extra piece (the stub) is the
/// whole difference.</para>
/// </summary>
public static class ShapeClassifier
{
    /// <summary>Classify <paramref name="compound"/> by the room it ends in: its ground and room as one set, the
    /// room on its own. A compound with no room has no form here (<see cref="ClassifyCompound"/> reads those).</summary>
    public static (CompoundForm? Family, int Width) Classify(Compound compound)
    {
        if (compound.Room is not { } room) return (null, 0);
        var roomCells = Columns.Of(Columns.Of(room.Rect));
        return Classify(Columns.Of(compound.Rects.Where(piece => piece.Part != CompoundParts.Room)
            .SelectMany(piece => Columns.Of(piece.Rect))).Union(roomCells), roomCells);
    }

    /// <summary>Classify the compound a <paramref name="room"/> caps within <paramref name="filled"/> terrain
    /// (<paramref name="filled"/> includes the room's own columns). The family read is width-independent; the
    /// reported width is the room terrain cross-section (lane convention).</summary>
    public static (CompoundForm? Family, int Width) Classify(Columns filled, Columns room)
    {
        // the terrain part reachable from the room, so unrelated terrain in a multi-shape board can't
        // contaminate the enclosed-void / branch tests.
        var comp = filled.Reached(room);
        var terrain = comp.Except(room);
        var seeds = terrain.Intersect(room.Grown(1));
        if (seeds.IsEmpty) return (null, 0);

        // reported width from the room terrain cross-section (lane convention), orthogonal to the family.
        int width = LaneWidth(terrain, seeds);

        // 1. donut: terrain encloses a void. The strongest signal (a loop can carry a locally thick corner).
        if (comp.Holes().Count > 0) return (CompoundForm.Donut, width);

        // 2. clamp: the room is a cut cell caught between terrain on TWO OR MORE distinct faces: remove it
        //    and the terrain falls into two pieces. Two faces suffice, opposite (the centered clamp) or adjacent
        //    (the corner clamp). One face bridging two stubs is a wool perched on a bar, not clamped (§7), so
        //    two distinct faces are required; a dead-end cap grips one face and a self-connected shape doesn't
        //    split, so neither is a clamp.
        var box = room.Bounds;
        if (Sides.All.Count(side => Touches(terrain, box.Strip(side, 1))) >= 2 && terrain.Components().Count >= 2)
            return (CompoundForm.Clamp, width);

        // 3. the open path: bends of the terrain outline (room excluded) are width-invariant, so a lane and the
        //    same lane widened uniformly read the same. 0 = I, 1 = L; two or more fork into branch (U/H), scythe
        //    or Z.
        int bends = terrain.Bends();
        if (bends == 0) return (CompoundForm.I, width);
        if (bends == 1) return (CompoundForm.L, width);

        // two or more bends and two terrain legs sharing a bounding-box edge the room does NOT sit on = a branch.
        // Split by how the room docks the crossbar: flush against a bar wider than itself (the crossbar reaches
        // past the room toward the legs) is a U; capping its own narrow room-run stub is an H. The room's own
        // edge is excluded from the leg test, otherwise a fold's two path-ends (a scythe) read as a fork. Else a
        // terrain that doubles back is a scythe and a staircase of opposing bends is a Z. The fold is read on the
        // terrain columns, so the verdict only changes when columns actually add or fill a fold.
        if (ParallelArms(comp, terrain, room))
            return (FlushOnBar(terrain, box) ? CompoundForm.U : CompoundForm.H, width);
        return (terrain.HasFold() ? CompoundForm.Scythe : CompoundForm.Z, width);
    }

    /// <summary>The lane width a compound is read at: the narrowest of <paramref name="seeds"/>' widths across
    /// <paramref name="terrain"/>, clamped to [2, 6], the range of lane widths the vocabulary has.</summary>
    public static int LaneWidth(Columns terrain, Columns seeds) =>
        Math.Clamp(seeds.Min(terrain.WidthAt), 2, 6);

    /// <summary>Read a <b>room-free compound</b> (a <see cref="Compound"/>'s cells) back to its
    /// <see cref="CompoundForm"/>: the derive side of the compound mirror, by topology alone (§4 axes: void · branch ·
    /// bends), no room. Void count is the strongest signal. <b>Two voids</b> split on whether an <em>open
    /// channel</em> comes between them (two-U-on-I) or a solid wall does (double-hole); <b>one void</b> on whether
    /// an outer concavity, the loop overhanging its longer bar, adds bends past the four a rectangular void
    /// contributes (P) or not (a clean ring). Void-free compounds are the solid <see cref="CompoundForm.I"/>
    /// or a spine with arms: <see cref="CompoundForm.L"/>, <see cref="CompoundForm.U"/> or <see cref="CompoundForm.E"/>
    /// by the number of runs hanging off it, or null where no spine carries an arm (an S, a plus). Width-independent,
    /// like the classifier of compounds ending in a room.</summary>
    public static CompoundForm? ClassifyCompound(Columns cells)
    {
        if (cells.IsEmpty) throw new ArgumentException("cannot classify an empty compound.");
        var voids = cells.Holes();

        if (voids.Count == 2)
            return voids[0].Bounds.Between(voids[1].Bounds) is { } band && !Columns.Of(band).Except(cells).IsEmpty ? CompoundForm.TwoU : CompoundForm.DoubleHole;
        if (voids.Count == 1)
            // a ring + an L reads as one enclosed void plus a three-walled bay (the L's open recess); a plain ring
            // or a P (loop on a longer bar, its concavities two-walled notches) has no bay
            return NegativeSpace.Of(cells).Any(space => space.Walls == 3) ? CompoundForm.G : cells.Bends() > 4 ? CompoundForm.P : CompoundForm.Donut;
        if (voids.Count != 0) throw new ArgumentException($"no compound form has {voids.Count} voids.");

        var bounds = cells.Bounds;
        if (cells.Count == (long)bounds.Width * bounds.Depth) return CompoundForm.I;
        var arms = ArmCount(cells);
        return arms == 0 ? null : CompoundForms.SpineWith(arms);
    }

    // the arm count of a spine-with-arms: strip the spine (a contiguous full-span band against one side of the
    // bounding box) and count the runs left hanging off it. All four sides are tried and the BRANCHIEST read
    // wins: a compound can arrive in any orientation (a negative space's U carries its bar at the bottom), and a
    // full-height end arm can masquerade as a side spine, whose strip merges the true arms into one run; the
    // true spine's strip always separates every arm, so it yields the maximum. Emitted canonical compounds keep
    // their top-spine read (it is the maximal one).
    private static int ArmCount(Columns cells)
    {
        bool Full(ColumnRect line) => Columns.Of(line).Except(cells).IsEmpty;
        int Arms(Side spine)
        {
            var rest = cells.Bounds;
            while (!rest.IsEmpty && Full(rest.Strip(spine, -1))) rest = rest.Grown(spine, -1);
            return rest == cells.Bounds ? 0 : cells.Intersect(Columns.Of(rest)).Components().Count;
        }
        return Sides.All.Max(Arms);
    }

    private static bool Touches(Columns terrain, ColumnRect strip) => Columns.Of(strip).Overlaps(terrain);

    // U vs H: does the room dock flush against a bar WIDER than itself (the crossbar reaching past the room
    // toward the legs, a U), or cap its own narrow stub the width of the room (an H)? For each side the
    // room attaches to, the bar is flush if terrain continues perpendicular just past the room's footprint
    // (the diagonal-adjacent cell): a crossbar overhangs the room, a stub does not. Width-independent.
    private static bool FlushOnBar(Columns terrain, ColumnRect room) => Sides.All.Any(side =>
        Touches(terrain, room.Strip(side, 1))
        && Sides.All.Any(end => end.AlongX() != side.AlongX() && Touches(terrain, room.Strip(side, 1).Strip(end, 1))));

    // A branch: two separate terrain runs pressed against one edge of the bounding box, two legs meeting a
    // shared hub side. Width-independent. An edge the ROOM sits on is skipped: a folded path (scythe) ends
    // both its runs on the room's edge and must not read as a fork.
    private static bool ParallelArms(Columns comp, Columns terrain, Columns room) => Sides.All
        .Select(side => comp.Bounds.Strip(side, -1))
        .Any(edge => !Touches(room, edge) && terrain.RunsAlong(edge) >= 2);
}
