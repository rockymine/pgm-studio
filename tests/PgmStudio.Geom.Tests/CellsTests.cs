using PgmStudio.Geom;

namespace PgmStudio.Geom.Tests;

/// <summary>The diagonal pinch and the fewest columns that hold two places of a set apart.</summary>
public sealed class CellsTests
{
    private static Columns Set(params Column[] cells) => Columns.Of(cells);

    private static Columns Rect(int minX, int minZ, int width, int depth) => Columns.Of(ColumnRect.FromSize(minX, minZ, width, depth));

    [Test]
    public async Task HasDiagonalPinch_flags_point_touches_but_not_solid_or_three_quarter_corners()
    {
        // two cells on a diagonal, the other two of the 2×2 window void → a point-to-point pinch
        await Assert.That(Cells.HasDiagonalPinch(Set((0, 0), (1, 1)))).IsTrue();
        await Assert.That(Cells.HasDiagonalPinch(Set((1, 0), (0, 1)))).IsTrue();
        // a ¾-solid inside corner (three of four filled): a third cell bridges the diagonal → clean
        await Assert.That(Cells.HasDiagonalPinch(Set((0, 0), (1, 1), (1, 0)))).IsFalse();
        // solid blocks, bars and an L never pinch
        await Assert.That(Cells.HasDiagonalPinch(Rect(0, 0, 3, 3))).IsFalse();
        await Assert.That(Cells.HasDiagonalPinch(Rect(0, 0, 5, 1))).IsFalse();
        await Assert.That(Cells.HasDiagonalPinch(Set((0, 0), (0, 1), (0, 2), (1, 2), (2, 2)))).IsFalse();
        // a ring encloses a void but its corners are all solid → no pinch
        var ring = Rect(0, 0, 3, 3).Except(Set((1, 1)));
        await Assert.That(Cells.HasDiagonalPinch(ring)).IsFalse();
    }

    // ── the funnel capacity ─────────────────────────────────────────────────────────────────────────────
    // Two rooms seven deep joined by one corridor of the stated width. The ends are each room's far column,
    // not one cell: a cut against a single cell is never more than the four ways out of it, so a single-cell
    // end would answer 4 on every board wider than that and measure nothing.
    private static Columns Dumbbell(int corridorWidth) =>
        Rect(0, 0, 4, 7).Union(Rect(10, 0, 4, 7)).Union(Rect(4, 0, 6, corridorWidth));

    private static Columns Line(int x) => Rect(x, 0, 1, 7);

    /// <summary><b>The cut is the corridor, and its count is how many come through at once.</b> That count is
    /// what a "chokepoint" label loses: one cell admits a different number of players than five, and five is
    /// past what any cut against a single cell could ever report.</summary>
    [Test]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    [Arguments(5)]
    public async Task The_minimum_vertex_cut_counts_the_corridor_it_holds(int corridorWidth)
    {
        var cut = Cells.MinVertexCut(Line(0), Line(13), Dumbbell(corridorWidth));

        await Assert.That(cut).IsNotNull();
        await Assert.That(cut!.Count).IsEqualTo(corridorWidth);
    }

    /// <summary>Two ways round means holding both: a cut is the cheapest way to separate the ends, not the
    /// narrowest single place on the board.</summary>
    [Test]
    public async Task Two_corridors_are_both_held()
    {
        var cells = Rect(0, 0, 4, 9).Union(Rect(10, 0, 4, 9)).Union(Rect(4, 0, 6, 1)).Union(Rect(4, 6, 6, 3));
        var (left, right) = (Rect(0, 0, 1, 9), Rect(13, 0, 1, 9));

        await Assert.That(Cells.MinVertexCut(left, right, cells)!.Count).IsEqualTo(4);
    }

    /// <summary>Ends that touch cannot be separated by holding ground between them, because there is none —
    /// which is a different answer from "nothing needs holding" and is reported as one.</summary>
    [Test]
    public async Task Ends_that_touch_have_no_cut()
    {
        var ground = Rect(0, 0, 4, 4);

        await Assert.That(Cells.MinVertexCut(Set((0, 0)), Set((1, 0)), ground)).IsNull();
        await Assert.That(Cells.MinVertexCut(Set((0, 0)), Set((0, 0)), ground)).IsNull();
    }

    /// <summary>And ends already apart need nothing held: an empty cut, not a missing one.</summary>
    [Test]
    public async Task Ends_already_apart_need_nothing_held()
    {
        var cells = Rect(0, 0, 3, 3).Union(Rect(9, 0, 3, 3));

        var cut = Cells.MinVertexCut(Set((0, 0)), Set((11, 2)), cells);

        await Assert.That(cut).IsNotNull();
        await Assert.That(cut!.IsEmpty).IsTrue();
    }
}
