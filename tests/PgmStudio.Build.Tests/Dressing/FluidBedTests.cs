using PgmStudio.Build.Brushes;
using PgmStudio.Build.Dressing;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Dressing;

/// <summary>The channel bed a fluid is cut into and the shore beside it.</summary>
public sealed class FluidBedTests
{
    private static readonly double[][] Straight = [[4, 20], [36, 20]];

    [Test]
    public async Task A_channel_bed_is_a_bowl_deepest_on_the_centerline()
    {
        // The whole reason water needs its own carve rather than the path's flat repaint: the fill has to sit
        // in a U, so the deepest cut is on the line the author drew and it rises to a single block at the shore.
        var cells = FluidBed.Cells([[4, 20.5], [36, 20.5]], radius: 4, depth: 4, ChannelForm.Canal, edge: 0, seed: 5).ToList();
        await Assert.That(cells).IsNotEmpty();

        // Somewhere along the run, the centerline is cut to the full depth and the band's outermost cells to one.
        var onLine = cells.Where(cell => cell.Z == 20).ToList();
        await Assert.That(onLine.Max(cell => cell.Depth)).IsEqualTo(4);
        await Assert.That(cells.Min(cell => cell.Depth)).IsEqualTo(1);

        // At a fixed x the bed only ever shallows towards either bank — a bowl, never a wall.
        foreach (var column in cells.GroupBy(cell => cell.X))
        {
            var ordered = column.OrderBy(cell => cell.Z).ToList();
            var peak = ordered.Select(cell => cell.Depth).ToList().IndexOf(ordered.Max(cell => cell.Depth));
            for (var i = 1; i <= peak; i++) await Assert.That(ordered[i].Depth).IsGreaterThanOrEqualTo(ordered[i - 1].Depth);
            for (var i = peak + 1; i < ordered.Count; i++) await Assert.That(ordered[i].Depth).IsLessThanOrEqualTo(ordered[i - 1].Depth);
        }
    }

    [Test]
    public async Task A_deeper_channel_cuts_a_deeper_centerline()
    {
        int Centre(double depth)
            => FluidBed.Cells(Straight, radius: 3, depth, ChannelForm.Canal, edge: 0, seed: 5).Where(cell => cell.Z == 20).Max(cell => cell.Depth);

        await Assert.That(Centre(6)).IsGreaterThan(Centre(2));
    }

    [Test]
    public async Task A_stream_beads_along_its_arc_where_a_canal_holds_one_width()
    {
        // A stream is not one taper end-to-end, it beads —
        // its width pinches to half the radius and swells back on a fixed beat down the run, and never exceeds
        // the nominal width. A canal holds one width the whole way. The half-width per column across the run is
        // what shows it, on the interior columns so an end-cap disc doesn't read as a pinch.
        List<int> HalfWidths(ChannelForm form) => [.. FluidBed.Cells(Straight, radius: 5, depth: 4, form, edge: 0, seed: 5)
            .Where(cell => cell.X is >= 10 and <= 30).GroupBy(cell => cell.X).OrderBy(group => group.Key)
            .Select(group => group.Max(cell => Math.Abs(cell.Z - 20)))];

        var canal = HalfWidths(ChannelForm.Canal);
        var stream = HalfWidths(ChannelForm.Stream);

        await Assert.That(canal.Max() - canal.Min()).IsLessThanOrEqualTo(1);          // one width the whole way
        await Assert.That(stream.Max() - stream.Min()).IsGreaterThanOrEqualTo(2);     // pinches and swells
        await Assert.That(stream.Max()).IsLessThanOrEqualTo(5);                       // never past the nominal
    }

    [Test]
    public async Task A_stream_runs_shallower_than_a_canal_of_the_same_depth()
    {
        // The other half of a stream: it runs shallow throughout, a whole length of riffle.
        int Deepest(ChannelForm form)
            => FluidBed.Cells(Straight, radius: 5, depth: 6, form, edge: 0, seed: 5).Max(cell => cell.Depth);
        await Assert.That(Deepest(ChannelForm.Stream)).IsLessThan(Deepest(ChannelForm.Canal));
    }

    [Test]
    public async Task The_same_channel_carves_the_same_bed()
    {
        var one = FluidBed.Cells(Straight, radius: 3, depth: 3, ChannelForm.Natural, edge: 0.8, seed: 5).ToList();
        var two = FluidBed.Cells(Straight, radius: 3, depth: 3, ChannelForm.Natural, edge: 0.8, seed: 5).ToList();
        await Assert.That(one).IsEquivalentTo(two);
    }

    [Test]
    public async Task The_beach_lies_just_outside_the_fluid_never_on_it()
    {
        // The shore rides just past the water edge — none of its cells are ones the bed carves — so where a
        // channel's width pinches or swells the beach rides in and out with it (one shore law, the water drives).
        var water = FluidBed.Cells(Straight, radius: 4, depth: 3, ChannelForm.Stream, edge: 0.8, seed: 5)
            .Select(cell => (cell.X, cell.Z)).ToHashSet();
        var shore = FluidBed.ShoreCells(Straight, radius: 4, ChannelForm.Stream, shoreWidth: 3, edge: 0.8, wander: true, seed: 5).ToList();

        await Assert.That(shore).IsNotEmpty();
        await Assert.That(shore.Any(cell => water.Contains(cell))).IsFalse();
    }

    [Test]
    public async Task The_beach_wraps_the_fluid_symmetrically_rather_than_drifting_onto_one_bank()
    {
        // The fix for a beach that read as a shifted gravel path: the width is parameterised along the arc, so at
        // each x down a straight run both banks carry the same beach — the outer beach edge is as far above the
        // water as below it. A per-cell spatial field would open one bank and close the other.
        var shore = FluidBed.ShoreCells(Straight, radius: 4, ChannelForm.Canal, shoreWidth: 3, edge: 0, wander: true, seed: 5).ToList();
        var lopsided = 0;
        foreach (var column in shore.GroupBy(cell => cell.X))
        {
            var above = column.Where(cell => cell.Z > 20).Select(cell => cell.Z - 20).DefaultIfEmpty(0).Max();
            var below = column.Where(cell => cell.Z < 20).Select(cell => 20 - cell.Z).DefaultIfEmpty(0).Max();
            if (Math.Abs(above - below) > 1) lopsided++;
        }
        await Assert.That(lopsided).IsEqualTo(0);
    }

    [Test]
    public async Task An_even_beach_holds_one_width_on_both_banks_the_whole_way()
    {
        // Wander off: the beach is a clean band of the full width hugging the water on both banks — every column
        // the water crosses carries the same beach above and below, with no drop-outs.
        var even = FluidBed.ShoreCells(Straight, radius: 4, ChannelForm.Canal, shoreWidth: 3, edge: 0, wander: false, seed: 5).ToList();
        foreach (var column in even.Where(cell => cell.X is >= 12 and <= 28).GroupBy(cell => cell.X))
        {
            var above = column.Count(cell => cell.Z > 20);
            var below = column.Count(cell => cell.Z < 20);
            await Assert.That(above).IsEqualTo(below);   // the same even beach on each bank
            await Assert.That(above).IsGreaterThan(0);   // and it never drops out
        }
    }

    [Test]
    public async Task No_beach_width_is_no_beach()
    {
        await Assert.That(FluidBed.ShoreCells(Straight, radius: 4, ChannelForm.Natural, shoreWidth: 0, edge: 0.8, wander: true, seed: 5)).IsEmpty();
    }

    [Test]
    public async Task A_round_ended_channel_carves_round_its_ends_and_its_shore_follows()
    {
        var square = FluidBed.Cells([[4, 20.5], [36, 20.5]], radius: 3, depth: 2, ChannelForm.Canal, edge: 0, seed: 5).ToList();
        var round = FluidBed.Cells([[4, 20.5], [36, 20.5]], radius: 3, depth: 2, ChannelForm.Canal, edge: 0, seed: 5,
            ends: PgmStudio.Geom.Algorithms.LineEnds.Round).ToList();
        var shore = FluidBed.ShoreCells([[4, 20.5], [36, 20.5]], radius: 3, ChannelForm.Canal, shoreWidth: 2, edge: 0,
            wander: false, seed: 5, ends: PgmStudio.Geom.Algorithms.LineEnds.Round).ToList();

        await Assert.That(square.Min(cell => cell.X)).IsEqualTo(4);
        await Assert.That(round.Min(cell => cell.X)).IsEqualTo(1);
        await Assert.That(round.Max(cell => cell.X)).IsEqualTo(38);
        await Assert.That(shore.Any(cell => cell.X < 1)).IsTrue();
        await Assert.That(shore.Intersect(round.Select(cell => new Column(cell.X, cell.Z)))).IsEmpty();
    }
}
