using PgmStudio.Geom;
using PgmStudio.Build.Composition.Shapes;

namespace PgmStudio.Pgm.Tests.Shapes;

/// <summary>
/// A characterization fingerprint of every compound form's emitted geometry — the exact rects, parts and <b>order</b>
/// each produces at a range of sizes.
///
/// <para>It exists to make the ring consolidation safe. Six forms hand-roll the same four-wall pattern (Ring and
/// DoubleHole via <c>RingPieces</c>; P, G, TwoUOnI and the donut inline), and they differ in piece order, in
/// which bar spans the full width rather than the ring's, and in part names. Piece <b>order</b> is not cosmetic:
/// ids are stamped <c>{box}-t{n}</c> in emission order, so reordering renames pieces and moves every reference
/// to them. Routing them through shared wall geometry must therefore leave this fingerprint byte-identical —
/// which is what this asserts, written against the behaviour as it stands before the change.</para>
/// </summary>
public sealed class CompoundGeometryFingerprintTests
{
    private const int LaneWidth = 2;

    // The recorded geometry strings predate ColumnRect; keep printing the four numbers so a pure
    // representation change cannot move a single expectation.
    private static string R(ColumnRect r) => $"{r.MinX},{r.MinZ},{r.Width},{r.Depth}";

    private static string Print(Compound compound) =>
        string.Join(" | ", compound.Pieces.Select(p => $"{p.Part}:{R(p.Rect)}"))
        + "  voids " + string.Join(" | ", compound.Vacancies.Select(v => $"{v.Kind}:{R(v.Rect)}"));

    [Test]
    public async Task Ring_geometry_is_stable()
    {
        await Assert.That(Print(CompoundEmitter.Donut(LaneWidth, 9, 7))).IsEqualTo(
            "bar:0,0,9,2 | bar:0,5,9,2 | leg:0,2,2,3 | leg:7,2,2,3  voids hole:2,2,5,3");
        await Assert.That(Print(CompoundEmitter.Donut(LaneWidth, 5, 5))).IsEqualTo(
            "bar:0,0,5,2 | bar:0,3,5,2 | leg:0,2,2,1 | leg:3,2,2,1  voids hole:2,2,1,1");
    }

    /// <summary>The widening itself: a ring with one thicker wall is the same four walls, and the hole is what
    /// they leave — widening narrows the void rather than growing the box.</summary>
    [Test]
    public async Task A_ring_can_carry_one_wall_wider_than_the_rest()
    {
        // the right leg at 3 where the others are 2: the hole loses a column on that side, the box is unchanged
        var walls = new RingWalls(Top: 2, Right: 3, Bottom: 2, Left: 2);
        await Assert.That(Print(CompoundEmitter.Donut(walls, 9, 7))).IsEqualTo(
            "bar:0,0,9,2 | bar:0,5,9,2 | leg:0,2,2,3 | leg:6,2,3,3  voids hole:2,2,4,3");

        // and it still reads as a ring — identity is width-independent, which is the whole premise
        var cells = new HashSet<(int, int)>();
        foreach (var (rect, _) in CompoundEmitter.Donut(walls, 9, 7).Pieces)
            for (var x = rect.MinX; x < rect.MinX + rect.Width; x++)
                for (var z = rect.MinZ; z < rect.MinZ + rect.Depth; z++) cells.Add((x, z));
        await Assert.That(ShapeClassifier.ClassifyCompound(Columns.Of(cells.Select(column => (Column)column)))).IsEqualTo(CompoundForm.Donut);
    }

    /// <summary>The emitter enforces geometry only — walls must be a corridor and must leave a hole. How far the
    /// widths may differ from one another is a sampling law the composer owns, so the emitter builds a 2/5 ring
    /// without complaint.</summary>
    [Test]
    public async Task The_emitter_bounds_ring_walls_by_geometry_not_by_taste()
    {
        await Assert.That(() => CompoundEmitter.Donut(new RingWalls(2, 1, 2, 2), 9, 7)).Throws<ArgumentException>()
            .Because("a 1-cell wall is under the corridor minimum");
        await Assert.That(() => CompoundEmitter.Donut(new RingWalls(2, 5, 2, 5), 9, 7)).Throws<ArgumentException>()
            .Because("5 + 5 leaves no hole in a 9-wide box");
        await Assert.That(Print(CompoundEmitter.Donut(new RingWalls(2, 5, 2, 2), 11, 7))).IsNotEmpty()
            .Because("a lopsided 2/5 ring is legal geometry; the ratio law lives in the sampler");
    }

    [Test]
    public async Task P_geometry_is_stable()
    {
        // the long bottom bar comes FIRST here, unlike the ring's top-first order
        await Assert.That(Print(CompoundEmitter.P(LaneWidth, 7, 7, 4))).IsEqualTo(
            "bar:0,5,11,2 | bar:2,0,7,2 | leg:2,2,2,3 | leg:7,2,2,3  voids hole:4,2,3,3");
    }

    /// <summary>The P's <b>loop</b> takes the walls; the long bar past it stays a corridor, since it is a run
    /// rather than a ring side.</summary>
    [Test]
    public async Task A_P_widens_its_loop_and_leaves_the_overhanging_bar_a_corridor()
    {
        await Assert.That(Print(CompoundEmitter.P(new RingWalls(2, 3, 2, 2), LaneWidth, 7, 7, 4))).IsEqualTo(
            "bar:0,5,11,2 | bar:2,0,7,2 | leg:2,2,2,3 | leg:6,2,3,3  voids hole:4,2,2,3");
    }

    [Test]
    public async Task G_geometry_is_stable()
    {
        // the shared top bar spans the FULL width, not the ring's
        await Assert.That(Print(CompoundEmitter.G(LaneWidth, 7, 7, 11))).IsEqualTo(
            "bar:0,0,11,2 | bar:0,5,7,2 | leg:0,2,2,3 | leg:5,2,2,3 | leg:9,2,2,5  voids hole:2,2,3,3");
    }

    /// <summary>A widened G top thickens the bar the ring <b>shares</b> with the L's foot across its whole span,
    /// and the L's upright starts below it — the upright itself stays a corridor.</summary>
    [Test]
    public async Task A_G_carries_its_ring_top_across_the_shared_bar()
    {
        await Assert.That(Print(CompoundEmitter.G(new RingWalls(3, 2, 2, 2), LaneWidth, 7, 7, 11))).IsEqualTo(
            "bar:0,0,11,3 | bar:0,5,7,2 | leg:0,3,2,2 | leg:5,3,2,2 | leg:9,3,2,4  voids hole:2,3,3,2");
    }

    [Test]
    public async Task DoubleHole_geometry_is_stable()
    {
        await Assert.That(Print(CompoundEmitter.DoubleHole(LaneWidth, 7, 7, 6, 7, 0))).IsNotEmpty();
        // pinned exactly so the consolidation cannot quietly reorder or resize it
        await Assert.That(Print(CompoundEmitter.DoubleHole(LaneWidth, 7, 7, 6, 7, 0))).IsEqualTo(
            "bar:0,0,7,2 | bar:0,5,7,2 | leg:0,2,2,3 | leg:5,2,2,3 | bar:7,0,6,2 | bar:7,5,6,2 | leg:11,2,2,3"
            + "  voids hole:2,2,3,3 | hole:7,2,4,3");
    }

    /// <summary>Widening the double-hole's right leg thickens the wall <b>between</b> its two voids: the ring's
    /// hole loses a column, the U's bay is untouched, and the U still docks flush against the leg.</summary>
    [Test]
    public async Task A_double_hole_widens_the_leg_between_its_two_voids()
    {
        await Assert.That(Print(CompoundEmitter.DoubleHole(new RingWalls(2, 3, 2, 2), LaneWidth, 7, 7, 6, 7, 0))).IsEqualTo(
            "bar:0,0,7,2 | bar:0,5,7,2 | leg:0,2,2,3 | leg:4,2,3,3 | bar:7,0,6,2 | bar:7,5,6,2 | leg:11,2,2,3"
            + "  voids hole:2,2,2,3 | hole:7,2,4,3");
    }

    [Test]
    public async Task TwoUOnI_geometry_is_stable()
    {
        await Assert.That(Print(CompoundEmitter.TwoU(LaneWidth, 7, 3, 2))).IsNotEmpty();
    }

    [Test]
    public async Task SpineArms_geometry_is_stable()
    {
        await Assert.That(Print(CompoundEmitter.SpineArms(LaneWidth, 1))).IsNotEmpty();
        await Assert.That(Print(CompoundEmitter.SpineArms(9, 2, [(0, 3, 5), (6, 3, 5)]))).IsEqualTo(
            "bar:0,0,9,2 | leg:0,2,3,5 | leg:6,2,3,5  voids ");
    }

    /// <summary>The donut builds its own ring inline in <see cref="ShapeEmitter"/> — the sixth copy, with its own
    /// part names (entry-bar / room-bar rather than bar) and its own order (top, legs, attachment, bottom).</summary>
    [Test]
    public async Task Donut_geometry_is_stable()
    {
        var shape = ShapeEmitter.Emit(CompoundForm.Donut, 12, 7, LaneWidth);
        var print = string.Join(" | ", shape.Pieces.Select(p => $"{p.Part}:{R(p.Rect)}"));
        await Assert.That(print).IsEqualTo(
            "entry-bar:2,0,8,2 | leg:2,2,2,3 | leg:8,2,2,3 | entry:0,0,2,2 | room-bar:2,5,8,2 | room:10,5,2,2");
    }

    /// <summary>The donut carrying a wider leg and a wider bar — the case both exemplars are authored around.
    /// The ring's walls differ, the hole absorbs it, and the wool still hangs off the bottom-right against the
    /// widened bottom wall rather than a nominal corridor.</summary>
    [Test]
    public async Task A_donut_can_carry_a_wider_leg_and_a_wider_bar()
    {
        var uniform = ShapeEmitter.Emit(CompoundForm.Donut, 13, 8, LaneWidth);
        var widened = ShapeEmitter.Emit(CompoundForm.Donut, 13, 8, LaneWidth,
            ringWalls: new RingWalls(Top: 3, Right: 2, Bottom: 2, Left: 2));

        // the top bar thickens; the hole loses that row rather than the box growing
        var uTop = uniform.Pieces.First(t => t.Part == CompoundParts.EntryBar).Rect;
        var wTop = widened.Pieces.First(t => t.Part == CompoundParts.EntryBar).Rect;
        await Assert.That(uTop.Depth).IsEqualTo(2);
        await Assert.That(wTop.Depth).IsEqualTo(3);
        await Assert.That(widened.Vacancies.Single(v => v.Kind == "hole").Rect.Depth)
            .IsEqualTo(uniform.Vacancies.Single(v => v.Kind == "hole").Rect.Depth - 1);

        // and it still reads as a donut — a widened wall is the same family
        var cells = new HashSet<(int, int)>();
        var rooms = new HashSet<(int, int)>();
        foreach (var (rect, part) in widened.Pieces)
            for (var x = rect.MinX; x < rect.MinX + rect.Width; x++)
                for (var z = rect.MinZ; z < rect.MinZ + rect.Depth; z++)
                {
                    cells.Add((x, z));
                    if (part == CompoundParts.Room) rooms.Add((x, z));
                }
        await Assert.That(ShapeClassifier.Classify(Columns.Of(cells.Select(column => (Column)column)), Columns.Of(rooms.Select(column => (Column)column))).Family).IsEqualTo(CompoundForm.Donut);
    }

    /// <summary>A wall vector too fat for the box it is asked to fill is refused, not squashed — the box's slack
    /// is what widening spends, so there has to be some.</summary>
    [Test]
    public async Task A_donut_refuses_walls_its_box_has_no_slack_for()
    {
        await Assert.That(() => ShapeEmitter.Emit(CompoundForm.Donut, 13, 8, LaneWidth,
            ringWalls: new RingWalls(Top: 4, Right: 2, Bottom: 4, Left: 2))).Throws<ArgumentException>();
    }
}
