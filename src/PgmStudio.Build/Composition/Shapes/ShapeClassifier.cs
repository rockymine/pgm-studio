using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition.Shapes;

/// <summary>The open (room-free) read of a corridor by rectilinear topology: <see cref="I"/> straight,
/// <see cref="L"/> one bend, <see cref="Z"/> two bends, <see cref="Complex"/> ≥3 bends; <see cref="Plaza"/> a
/// chunk right at the room, <see cref="None"/> no terrain corridor.</summary>
public enum LaneRead { I, L, Z, Complex, Plaza, None }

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
///
/// <para><b>Open read.</b> <c>ClassifyOpen</c> is the room-free variant — the same reflex-corner read
/// on the thin corridor the room caps, self-delimited at any hub/plaza, returning a <see cref="LaneRead"/>.</para>
/// </summary>
public static class ShapeClassifier
{
    /// <summary>Classify <paramref name="compound"/> by the room it ends in: its ground and room as one set, the
    /// room on its own. A compound with no room has no form here (<see cref="ClassifyCompound"/> reads those).</summary>
    public static (CompoundForm? Family, int Width) Classify(Compound compound)
    {
        if (compound.Room is not { } room) return (null, 0);
        var roomCells = Columns.Of(Columns.Of(room.Rect));
        return Classify(Columns.Of(compound.Pieces.Where(piece => piece.Part != CompoundParts.Room)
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
        var faces = new[]
        {
            new ColumnRect(box.MinX, box.MinZ - 1, box.MaxX, box.MinZ),
            new ColumnRect(box.MinX, box.MaxZ, box.MaxX, box.MaxZ + 1),
            new ColumnRect(box.MinX - 1, box.MinZ, box.MinX, box.MaxZ),
            new ColumnRect(box.MaxX, box.MinZ, box.MaxX + 1, box.MaxZ),
        };
        if (faces.Count(face => Touches(terrain, face)) >= 2 && terrain.Components().Count >= 2)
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

    /// <summary>Classify the open corridor a <paramref name="room"/> caps within a single unit's
    /// <paramref name="filled"/> terrain. The lane width <c>W</c> is the first cross-section; a cell is a
    /// JUNCTION if it sits in a filled <c>(W+1)×(W+1)</c> block (wider than the corridor); the non-junction
    /// terrain reached from the room is the corridor, and its bends are the read. The width answered is the
    /// narrowest cross-section as measured; the trace takes it clamped to the lane widths the vocabulary has.</summary>
    public static (LaneRead Read, int Width) ClassifyOpen(Columns filled, Columns room)
    {
        var seeds = filled.Except(room).Intersect(room.Grown(1));
        if (seeds.IsEmpty) return (LaneRead.None, 0);

        var across = seeds.Min(filled.WidthAt);
        var traced = LaneWidth(filled, seeds);
        var lane = filled.Except(room).Except(filled.Squares(traced + 1)).Reached(seeds);
        if (lane.IsEmpty) return (LaneRead.Plaza, across);

        int bends = lane.Bends();
        return (bends == 0 ? LaneRead.I : bends == 1 ? LaneRead.L : bends == 2 ? LaneRead.Z : LaneRead.Complex, across);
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
            return ChannelBetween(cells, voids[0].Bounds, voids[1].Bounds) ? CompoundForm.TwoU : CompoundForm.DoubleHole;
        if (voids.Count == 1)
            // a ring + an L reads as one enclosed void plus a three-walled bay (the L's open recess); a plain ring
            // or a P (loop on a longer bar, its concavities two-walled notches) has no bay
            return HasBay(cells) ? CompoundForm.G : cells.Bends() > 4 ? CompoundForm.P : CompoundForm.Donut;
        if (voids.Count != 0) throw new ArgumentException($"no compound form has {voids.Count} voids.");

        var bounds = cells.Bounds;
        if (cells.Count == (long)bounds.Width * bounds.Depth) return CompoundForm.I;
        var arms = ArmCount(cells);
        return arms == 0 ? null : CompoundForms.SpineWith(arms);
    }

    // true when the compound's bounding-box complement holds a BAY: a connected empty region walled on exactly three
    // of the four axis directions (the fourth open to the bounding-box edge). The G's L-recess is one; a ring has
    // none (its only empty region is the 4-walled enclosed hole), and a P's concavities beside the loop are
    // 2-walled notches. Runs only in the one-void branch, so the enclosed hole (walled 4) never counts.
    private static bool HasBay(Columns shape)
    {
        var empty = Columns.Where(shape.Bounds, column => !shape.Contains(column));
        return empty.Components().Any(part => Column.Steps(Neighbours.Four)
            .Count(step => part.Any(column => shape.Contains(column.X + step.Dx, column.Z + step.Dz))) == 3);
    }

    // two voids kept apart by an OPEN channel (two-U-on-I) rather than a solid wall (double-hole): the band
    // strictly between them, over their overlapping cross-range, holds a column the compound does not. The voids
    // sit side by side (separated on one axis); the wall between a ring and a docked-U bay is solid, the channel
    // between twin loops is open.
    private static bool ChannelBetween(Columns cells, ColumnRect a, ColumnRect b)
    {
        ColumnRect band;
        if (a.MaxX <= b.MinX || b.MaxX <= a.MinX)
            band = new ColumnRect(Math.Min(a.MaxX, b.MaxX), Math.Max(a.MinZ, b.MinZ), Math.Max(a.MinX, b.MinX), Math.Min(a.MaxZ, b.MaxZ));
        else if (a.MaxZ <= b.MinZ || b.MaxZ <= a.MinZ)
            band = new ColumnRect(Math.Max(a.MinX, b.MinX), Math.Min(a.MaxZ, b.MaxZ), Math.Min(a.MaxX, b.MaxX), Math.Max(a.MinZ, b.MinZ));
        else return false;
        return !band.IsEmpty && !Columns.Of(band).Except(cells).IsEmpty;
    }

    // the arm count of a spine-with-arms: strip the spine (a contiguous full-span band against one side of the
    // bounding box) and count the runs left hanging off it. All four sides are tried and the BRANCHIEST read
    // wins: a compound can arrive in any orientation (a negative space's U carries its bar at the bottom), and a
    // full-height end arm can masquerade as a side spine, whose strip merges the true arms into one run; the
    // true spine's strip always separates every arm, so it yields the maximum. Emitted canonical compounds keep
    // their top-spine read (it is the maximal one).
    private static int ArmCount(Columns cells)
    {
        var bounds = cells.Bounds;
        bool Full(ColumnRect line) => Columns.Of(line).Except(cells).IsEmpty;
        int Parts(ColumnRect rest) => cells.Intersect(Columns.Of(rest)).Components().Count;

        var best = 0;
        int top = bounds.MinZ; while (top < bounds.MaxZ && Full(new ColumnRect(bounds.MinX, top, bounds.MaxX, top + 1))) top++;
        if (top > bounds.MinZ) best = Math.Max(best, Parts(bounds with { MinZ = top }));
        int left = bounds.MinX; while (left < bounds.MaxX && Full(new ColumnRect(left, bounds.MinZ, left + 1, bounds.MaxZ))) left++;
        if (left > bounds.MinX) best = Math.Max(best, Parts(bounds with { MinX = left }));
        int bottom = bounds.MaxZ; while (bottom > bounds.MinZ && Full(new ColumnRect(bounds.MinX, bottom - 1, bounds.MaxX, bottom))) bottom--;
        if (bottom < bounds.MaxZ) best = Math.Max(best, Parts(bounds with { MaxZ = bottom }));
        int right = bounds.MaxX; while (right > bounds.MinX && Full(new ColumnRect(right - 1, bounds.MinZ, right, bounds.MaxZ))) right--;
        if (right < bounds.MaxX) best = Math.Max(best, Parts(bounds with { MaxX = right }));
        return best;
    }

    /// <summary>The lower-case string name of a <see cref="LaneRead"/> (<c>I</c>/<c>L</c>/<c>Z</c>/
    /// <c>complex</c>/<c>plaza</c>/<c>none</c>), the board deriver's wool-lane measurable.</summary>
    public static string LaneName(LaneRead read) => read switch
    {
        LaneRead.I => "I",
        LaneRead.L => "L",
        LaneRead.Z => "Z",
        LaneRead.Complex => "complex",
        LaneRead.Plaza => "plaza",
        _ => "none",
    };

    private static bool Touches(Columns terrain, ColumnRect strip) => Columns.Of(strip).Overlaps(terrain);

    // U vs H: does the room dock flush against a bar WIDER than itself (the crossbar reaching past the room
    // toward the legs, a U), or cap its own narrow stub the width of the room (an H)? For each side the
    // room attaches to, the bar is flush if terrain continues perpendicular just past the room's footprint
    // (the diagonal-adjacent cell): a crossbar overhangs the room, a stub does not. Width-independent.
    private static bool FlushOnBar(Columns terrain, ColumnRect room)
    {
        int left = room.MinX - 1, right = room.MaxX, above = room.MinZ - 1, below = room.MaxZ;
        bool Overhang(int x, int z1, int z2) => terrain.Contains(x, z1) || terrain.Contains(x, z2);
        bool OverhangRow(int z, int x1, int x2) => terrain.Contains(x1, z) || terrain.Contains(x2, z);
        if (Touches(terrain, new ColumnRect(left, room.MinZ, left + 1, room.MaxZ)) && Overhang(left, above, below)) return true;
        if (Touches(terrain, new ColumnRect(right, room.MinZ, right + 1, room.MaxZ)) && Overhang(right, above, below)) return true;
        if (Touches(terrain, new ColumnRect(room.MinX, above, room.MaxX, above + 1)) && OverhangRow(above, left, right)) return true;
        if (Touches(terrain, new ColumnRect(room.MinX, below, room.MaxX, below + 1)) && OverhangRow(below, left, right)) return true;
        return false;
    }

    // A branch: two separate terrain runs pressed against one edge of the bounding box, two legs meeting a
    // shared hub side. Width-independent. An edge the ROOM sits on is skipped: a folded path (scythe) ends
    // both its runs on the room's edge and must not read as a fork.
    private static bool ParallelArms(Columns comp, Columns terrain, Columns room)
    {
        var bounds = comp.Bounds;
        ColumnRect[] edges =
        [
            bounds with { MaxZ = bounds.MinZ + 1 },
            bounds with { MinZ = bounds.MaxZ - 1 },
            bounds with { MaxX = bounds.MinX + 1 },
            bounds with { MinX = bounds.MaxX - 1 },
        ];
        return edges.Any(edge => !Touches(room, edge) && terrain.RunsAlong(edge) >= 2);
    }
}
