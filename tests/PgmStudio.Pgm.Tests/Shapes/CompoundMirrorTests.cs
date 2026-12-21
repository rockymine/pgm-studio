using PgmStudio.Geom;
using PgmStudio.Build.Composition.Shapes;

namespace PgmStudio.Pgm.Tests.Shapes;

/// <summary>
/// The compound-layer emit↔derive mirror (docs/generator/model.md §5): every room-free compound
/// <see cref="CompoundEmitter"/> builds classifies back to itself through <see cref="ShapeClassifier.ClassifyCompound"/>.
/// Each emission must also be one connected mass, tile without overlap, and join along shared edges only — the
/// alignment law (§3), asserted as the absence of a diagonal pinch. The branch family is capped at three arms and
/// reads by arm count regardless of placement (arms at both ends and arms at an end and the middle both read <c>U</c>).
/// </summary>
public sealed class CompoundMirrorTests
{
    private static HashSet<(int, int)> CellsOf(Compound compound)
    {
        var cells = new HashSet<(int, int)>();
        foreach (var (r, _) in compound.Pieces)
            for (var x = r.MinX; x < r.MinX + r.Width; x++)
                for (var z = r.MinZ; z < r.MinZ + r.Depth; z++) cells.Add((x, z));
        return cells;
    }

    private static int Overlaps(Compound compound)
    {
        var seen = new HashSet<(int, int)>(); var n = 0;
        foreach (var (r, _) in compound.Pieces)
            for (var x = r.MinX; x < r.MinX + r.Width; x++)
                for (var z = r.MinZ; z < r.MinZ + r.Depth; z++) if (!seen.Add((x, z))) n++;
        return n;
    }

    private static async Task Wellformed(Compound compound)
    {
        var cells = CellsOf(compound);
        await Assert.That(Overlaps(compound)).IsEqualTo(0);                         // pieces tile without overlap
        await Assert.That(Columns.Of(cells.Select(column => (Column)column)).Components().Count).IsEqualTo(1);                // one connected mass
        await Assert.That(Cells.HasDiagonalPinch(cells)).IsFalse();            // edge-aligned joins only (§3)
    }

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    public async Task SpineArms_classifies_back_with_its_arm_count(int arms)
    {
        foreach (var laneWidth in new[] { 2, 3 })
        {
            var compound = CompoundEmitter.SpineArms(laneWidth, arms);
            await Wellformed(compound);
            var read = ShapeClassifier.ClassifyCompound(Columns.Of(CellsOf(compound).Select(column => (Column)column)));
            await Assert.That(read).IsEqualTo(CompoundForms.SpineWith(arms));
        }
    }

    // arm placement is a knob, not an identity: arms at an end and the middle and arms at both ends both read U;
    // three arms read E. The arm count is the form; where the arms stand is not.
    [Test]
    public async Task SpineArms_reads_by_count_regardless_of_placement()
    {
        const int laneWidth = 2;
        var pi = CompoundEmitter.SpineArms(laneWidth, [0, 4 * laneWidth], 5 * laneWidth);        // arms at both ends
        var f = CompoundEmitter.SpineArms(laneWidth, [0, 2 * laneWidth], 5 * laneWidth);        // an end and the middle
        var e = CompoundEmitter.SpineArms(laneWidth, [0, 2 * laneWidth, 4 * laneWidth], 5 * laneWidth); // three arms
        foreach (var (compound, arms) in new[] { (pi, 2), (f, 2), (e, 3) })
        {
            await Wellformed(compound);
            var read = ShapeClassifier.ClassifyCompound(Columns.Of(CellsOf(compound).Select(column => (Column)column)));
            await Assert.That(read).IsEqualTo(CompoundForms.SpineWith(arms));
        }
    }

    // the atom rectangles are free to differ in size — identity is width-independent, so a U with a fat bar and a
    // long + a short leg (different widths too) still reads U.
    [Test]
    public async Task SpineArms_reads_by_count_under_varied_atom_sizes()
    {
        var f = CompoundEmitter.SpineArms(spineLen: 14, barThickness: 4, arms: [(0, 4, 10), (8, 2, 4)]);
        await Wellformed(f);
        var read = ShapeClassifier.ClassifyCompound(Columns.Of(CellsOf(f).Select(column => (Column)column)));
        await Assert.That(read).IsEqualTo(CompoundForm.U);
    }

    [Test]
    public async Task A_compound_no_spine_carries_has_no_form()
    {
        // a staircase and a plus: void-free, not a rectangle, and no bounding-box edge is a full spine with arms
        foreach (var rows in new[] { new[] { "tt.", ".tt", "..t" }, new[] { ".t.", "ttt", ".t." } })
        {
            var cells = new HashSet<(int, int)>();
            for (var z = 0; z < rows.Length; z++)
                for (var x = 0; x < rows[z].Length; x++)
                    if (rows[z][x] == 't') cells.Add((x, z));
            await Assert.That(ShapeClassifier.ClassifyCompound(Columns.Of(cells.Select(column => (Column)column)))).IsNull();
        }
    }

    [Test]
    public async Task SpineArms_caps_at_three_arms()
    {
        await Assert.That(() => CompoundEmitter.SpineArms(2, 4)).Throws<ArgumentException>();
        await Assert.That(() => CompoundEmitter.SpineArms(2, [0, 2, 4, 6], 8)).Throws<ArgumentException>();
    }

    [Test]
    public async Task Rectangle_classifies_back()
    {
        foreach (var laneWidth in new[] { 2, 3 })
        {
            var compound = CompoundEmitter.Rectangle(4 * laneWidth, 3 * laneWidth);
            await Wellformed(compound);
            await Assert.That(ShapeClassifier.ClassifyCompound(Columns.Of(CellsOf(compound).Select(column => (Column)column)))).IsEqualTo(CompoundForm.I);
        }
    }

    // one void: a clean ring vs a P (the loop overhangs a longer bar).
    [Test]
    public async Task Ring_and_P_split_on_the_overhang_at_one_void()
    {
        foreach (var laneWidth in new[] { 2, 3 })
        {
            var ring = CompoundEmitter.Donut(laneWidth, 4 * laneWidth, 4 * laneWidth);
            await Wellformed(ring);
            await Assert.That(Columns.Of(CellsOf(ring).Select(column => (Column)column)).Holes().Count).IsEqualTo(1);
            await Assert.That(ShapeClassifier.ClassifyCompound(Columns.Of(CellsOf(ring).Select(column => (Column)column)))).IsEqualTo(CompoundForm.Donut);

            var p = CompoundEmitter.P(laneWidth, 4 * laneWidth, 4 * laneWidth);
            await Wellformed(p);
            await Assert.That(Columns.Of(CellsOf(p).Select(column => (Column)column)).Holes().Count).IsEqualTo(1);
            await Assert.That(ShapeClassifier.ClassifyCompound(Columns.Of(CellsOf(p).Select(column => (Column)column)))).IsEqualTo(CompoundForm.P);
        }
    }

    // two voids: a double-hole (Ring + a docked U — a solid wall between the voids) vs two-U-on-I (an open channel).
    [Test]
    public async Task DoubleHole_and_TwoUOnI_split_on_the_channel_at_two_voids()
    {
        foreach (var laneWidth in new[] { 2, 3 })
        {
            var dh = CompoundEmitter.DoubleHole(laneWidth, 5 * laneWidth, 6 * laneWidth);
            await Wellformed(dh);
            await Assert.That(Columns.Of(CellsOf(dh).Select(column => (Column)column)).Holes().Count).IsEqualTo(2);
            await Assert.That(ShapeClassifier.ClassifyCompound(Columns.Of(CellsOf(dh).Select(column => (Column)column)))).IsEqualTo(CompoundForm.DoubleHole);

            var twin = CompoundEmitter.TwoU(laneWidth, 4 * laneWidth);
            await Wellformed(twin);
            await Assert.That(Columns.Of(CellsOf(twin).Select(column => (Column)column)).Holes().Count).IsEqualTo(2);
            await Assert.That(ShapeClassifier.ClassifyCompound(Columns.Of(CellsOf(twin).Select(column => (Column)column)))).IsEqualTo(CompoundForm.TwoU);
        }
    }

    // a G: a ring + an L — one enclosed void (the ring) plus an open three-walled bay (the L's recess). It reads
    // G, distinct from the plain Ring / P (which have one void and no bay) at the one-void branch.
    [Test]
    public async Task G_reads_one_void_plus_a_bay_distinct_from_ring_and_P()
    {
        foreach (var laneWidth in new[] { 2, 3 })
        {
            var g = CompoundEmitter.G(laneWidth, 4 * laneWidth, 4 * laneWidth, 6 * laneWidth);
            await Wellformed(g);
            await Assert.That(Columns.Of(CellsOf(g).Select(column => (Column)column)).Holes().Count).IsEqualTo(1);   // only the ring is enclosed
            await Assert.That(ShapeClassifier.ClassifyCompound(Columns.Of(CellsOf(g).Select(column => (Column)column)))).IsEqualTo(CompoundForm.G);
        }
    }

    // the double-hole's holes can be equal (a full-height U flush with the ring's bars) or variant (a shorter U
    // that slides along the edge) — both keep two voids apart by the solid ring leg and read DoubleHole.
    [Test]
    public async Task DoubleHole_holes_can_be_equal_or_variant()
    {
        const int laneWidth = 2;
        // equal: a full-height U whose bay matches the ring interior exactly
        var equal = CompoundEmitter.DoubleHole(laneWidth, 4 * laneWidth, 5 * laneWidth, uW: 3 * laneWidth, uH: 5 * laneWidth, uz: 0);
        var holes = equal.Vacancies.Where(v => v.Kind == "hole").Select(v => (v.Rect.Width, v.Rect.Depth)).ToList();
        await Wellformed(equal);
        await Assert.That(holes.Count).IsEqualTo(2);
        await Assert.That(holes[0]).IsEqualTo(holes[1]);                         // the two holes are the same size
        await Assert.That(ShapeClassifier.ClassifyCompound(Columns.Of(CellsOf(equal).Select(column => (Column)column)))).IsEqualTo(CompoundForm.DoubleHole);

        // variant: a shorter U slid down the edge, still two voids apart by the solid leg
        foreach (var uz in new[] { laneWidth, 2 * laneWidth, 3 * laneWidth })
        {
            var dh = CompoundEmitter.DoubleHole(laneWidth, 5 * laneWidth, 8 * laneWidth, uW: 2 * laneWidth, uH: 3 * laneWidth, uz: uz);
            await Wellformed(dh);
            await Assert.That(Columns.Of(CellsOf(dh).Select(column => (Column)column)).Holes().Count).IsEqualTo(2);
            await Assert.That(ShapeClassifier.ClassifyCompound(Columns.Of(CellsOf(dh).Select(column => (Column)column)))).IsEqualTo(CompoundForm.DoubleHole);
        }
    }
}
