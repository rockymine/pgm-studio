using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Render;
using PgmStudio.World;

using PgmStudio.Tests;
namespace PgmStudio.Build.Tests.Render;

/// <summary>A polyline walked block by block over a synthetic surface — the read for a claim about a shape,
/// which a single column cannot answer.</summary>
public sealed class TransectTests
{
    private static Dictionary<Column, int> FlatSurface(int from, int to, int z, int height)
    {
        var surface = new Dictionary<Column, int>();
        for (var x = from; x <= to; x++) surface[(x, z)] = height;
        return surface;
    }

    [Test]
    public async Task A_flat_floor_is_walked_end_to_end_with_zero_events()
    {
        var surface = FlatSurface(0, 9, 0, 5);
        var walked = Transect.Walk(new VoxelWorld(), new WorldProvenance(), surface, columns: null,
            [(0, 0), (9, 0)], every: 1, beside: 0);

        await Assert.That(walked.Stations.Count).IsEqualTo(10);
        await Assert.That(walked.Events.Count).IsEqualTo(0);
        await Assert.That(walked.Climbs).IsEqualTo(0);
        await Assert.That(walked.Falls).IsEqualTo(0);

        var text = Transect.Render(walked, [(0, 0), (9, 0)], every: 1, beside: 0);
        await Assert.That(text).Contains("walked end to end");
    }

    [Test]
    public async Task A_step_of_eight_yields_one_climb_event_with_its_coordinates()
    {
        var surface = FlatSurface(0, 4, 0, 5);
        foreach (var x in Enumerable.Range(5, 5)) surface[(x, 0)] = 13;   // +8 at x=5

        var walked = Transect.Walk(new VoxelWorld(), new WorldProvenance(), surface, columns: null,
            [(0, 0), (9, 0)], every: 1, beside: 0);

        await Assert.That(walked.Climbs).IsEqualTo(1);
        await Assert.That(walked.GreatestDifference).IsEqualTo(8);
        await Assert.That(walked.Events).IsEquivalentTo(["climb +8, 7 blocks at (5, 0)"]);
    }

    [Test]
    public async Task A_step_of_minus_five_yields_a_fall()
    {
        var surface = FlatSurface(0, 4, 0, 5);
        foreach (var x in Enumerable.Range(5, 5)) surface[(x, 0)] = 0;   // -5 at x=5

        var walked = Transect.Walk(new VoxelWorld(), new WorldProvenance(), surface, columns: null,
            [(0, 0), (9, 0)], every: 1, beside: 0);

        await Assert.That(walked.Falls).IsEqualTo(1);
        await Assert.That(walked.Events).IsEquivalentTo(["FALL -5 at (5, 0)"]);
    }

    [Test]
    [Arguments(2)]
    [Arguments(3)]
    public async Task A_step_of_two_or_three_down_yields_a_drop(int height)
    {
        var surface = FlatSurface(0, 4, 0, 5);
        foreach (var x in Enumerable.Range(5, 5)) surface[(x, 0)] = 5 - height;

        var walked = Transect.Walk(new VoxelWorld(), new WorldProvenance(), surface, columns: null,
            [(0, 0), (9, 0)], every: 1, beside: 0);

        await Assert.That(walked.Drops).IsEqualTo(1);
        await Assert.That(walked.Events).IsEquivalentTo([$"drop -{height} at (5, 0)"]);
    }

    [Test]
    public async Task Every_two_halves_the_stations()
    {
        var surface = FlatSurface(0, 9, 0, 5);
        var every1 = Transect.Walk(new VoxelWorld(), new WorldProvenance(), surface, null, [(0, 0), (9, 0)], 1, 0);
        var every2 = Transect.Walk(new VoxelWorld(), new WorldProvenance(), surface, null, [(0, 0), (9, 0)], 2, 0);

        await Assert.That(every1.Stations.Count).IsEqualTo(10);
        await Assert.That(every2.Stations.Count).IsEqualTo(every1.Stations.Count / 2);
    }

    [Test]
    public async Task Beside_lists_an_owner_within_reach_and_not_one_further_off()
    {
        var surface = FlatSurface(0, 5, 0, 5);
        var provenance = new WorldProvenance();
        provenance.Lay(2, 2, 0, 5, new PieceId("house", "near", 0));   // 2 cells off (2,0)
        provenance.Lay(2, 3, 0, 5, new PieceId("house", "far", 0));    // 3 cells off

        var walked = Transect.Walk(new VoxelWorld(), provenance, surface, null, [(0, 0), (5, 0)],
            every: 1, beside: 2);

        await Assert.That(walked.Beside.Select(n => n.Unit)).Contains("near");
        await Assert.That(walked.Beside.Select(n => n.Unit)).DoesNotContain("far");
    }

    [Test]
    public async Task Beside_lists_nothing_when_nobody_asked()
    {
        var surface = FlatSurface(0, 5, 0, 5);
        var provenance = new WorldProvenance();
        provenance.Lay(2, 0, 0, 5, new PieceId("house", "onthenose", 0));

        var walked = Transect.Walk(new VoxelWorld(), provenance, surface, null, [(0, 0), (5, 0)],
            every: 1, beside: 0);

        await Assert.That(walked.Beside.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Ground_cut_open_is_read_where_it_is_left_and_the_table_says_what_a_height_is()
    {
        var record = new WorldProvenance();
        for (var x = 0; x <= 2; x++) record.Lay(x, 0, 0, x == 1 ? 6 : 9);

        var walked = Transect.Walk(new VoxelWorld(), record, FlatSurface(0, 2, 0, 10), null, [(0, 0), (2, 0)], every: 1, beside: 0);

        await Assert.That(walked.Stations.Select(station => station.Ground)).IsEquivalentTo(new int?[] { 10, 7, 10 });
        await Assert.That(Transect.Render(walked, [(0, 0), (2, 0)], 1, 0)).Contains(WorldReadCatalog.Heights);
    }

    [Test]
    public async Task Ground_hung_overhead_is_walked_under_and_named()
    {
        var record = new WorldProvenance();
        var world = new VoxelWorld();
        for (var x = 0; x <= 2; x++)
        {
            record.Lay(x, 0, 0, 9);
            for (var y = 0; y <= 9; y++) world.SetBlock(x, y, 0, Blocks.Stone);
        }
        record.Lay(1, 0, 30, 32, new PieceId("shape", "moon", 0));
        for (var y = 30; y <= 32; y++) world.SetBlock(1, y, 0, Blocks.Stone);

        var walked = Transect.Walk(world, record, FlatSurface(0, 2, 0, 10), null, [(0, 0), (2, 0)], every: 1, beside: 0);

        await Assert.That(walked.Stations.Select(station => station.Surface)).IsEquivalentTo(new int?[] { 10, 10, 10 });
        await Assert.That(walked.Climbs).IsEqualTo(0);
        await Assert.That(walked.Stations[1].Standing).Contains("under shape moon");
    }
}
