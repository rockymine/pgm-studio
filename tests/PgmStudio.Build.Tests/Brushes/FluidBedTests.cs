using PgmStudio.Build.Brushes;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Dressing;

/// <summary>The channel bed a fluid is cut into and the shore beside it.</summary>
public sealed class FluidBedTests
{
    private static readonly double[][] Straight = [[4, 20], [36, 20]];

    [Test]
    public async Task A_channel_bed_is_a_bowl_deepest_on_the_centreline()
    {
        // The whole reason water needs its own carve rather than the path's flat repaint: the fill has to sit
        // in a U, so the deepest cut is on the line the author drew and it rises to a single block at the shore.
        var cells = FluidBed.Cells([[4, 20.5], [36, 20.5]], radius: 4, depth: 4, ChannelForm.Canal, edge: 0, seed: 5).ToList();
        await Assert.That(cells).IsNotEmpty();

        // Somewhere along the run, the centreline is cut to the full depth and the band's outermost cells to one.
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
    public async Task A_deeper_channel_cuts_a_deeper_centreline()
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
    public async Task A_round_ended_channel_carves_round_its_ends()
    {
        var square = FluidBed.Cells([[4, 20.5], [36, 20.5]], radius: 3, depth: 2, ChannelForm.Canal, edge: 0, seed: 5).ToList();
        var round = FluidBed.Cells([[4, 20.5], [36, 20.5]], radius: 3, depth: 2, ChannelForm.Canal, edge: 0, seed: 5,
            ends: PgmStudio.Geom.LineEnds.Round).ToList();

        await Assert.That(square.Min(cell => cell.X)).IsEqualTo(4);
        await Assert.That(round.Min(cell => cell.X)).IsEqualTo(1);
        await Assert.That(round.Max(cell => cell.X)).IsEqualTo(38);
    }
}
