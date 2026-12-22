using PgmStudio.Geom.Algorithms;
using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Pgm;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Tests;

/// <summary>
/// <c>EZ8</c> and <c>EZ9</c>: the middle build zone against the front two teams' coasts offer. Each board is drawn
/// one character a column, x along a row and z down the rows: <c>#</c> ground, <c>Z</c> a build zone over the void,
/// <c>.</c> the void. The first team stands at the board's left edge and the second at its right.
/// </summary>
public sealed class BuildZoneFitTests
{
    private static IReadOnlyList<Finding> Fit(params string[] rows)
    {
        var (grid, first, second) = Board(rows);
        return BuildZoneFit.Check(grid, first, second);
    }

    private static ZoneFront.Reading? Read(params string[] rows)
    {
        var (grid, first, second) = Board(rows);
        return BuildZoneFit.Read(grid, first, second);
    }

    private static (ZoneFront.Grid Grid, (double, double)[] First, (double, double)[] Second) Board(string[] rows)
    {
        var floor = new HashSet<(int, int)>();
        var zones = new List<string>();
        for (var z = 0; z < rows.Length; z++)
        {
            for (var x = 0; x < rows[z].Length; x++)
                if (rows[z][x] == '#') floor.Add((x, z));
            for (var x = 0; x < rows[z].Length; x++)
            {
                if (rows[z][x] != 'Z' || (x > 0 && rows[z][x - 1] == 'Z')) continue;
                var end = x;
                while (end + 1 < rows[z].Length && rows[z][end + 1] == 'Z') end++;
                zones.Add($"""<rectangle min="{x},{z}" max="{end + 1},{z + 1}"/>""");
            }
        }
        var doc = Serializer.ToDict(MapParser.ParseXmlString($$"""
            <?xml version="1.0"?>
            <map proto="1.4.0">
              <name>b</name><version>1</version><objective>o</objective>
              <filters><not id="no-void"><void/></not></filters>
              <regions>
                <union id="build-area">{{string.Concat(zones)}}</union>
                <negative id="not-build-area"><region id="build-area"/></negative>
                <apply region="not-build-area" block-place="no-void"/>
              </regions>
            </map>
            """));
        var grid = Editability.Compute(doc, floor, new(0, 0, rows[0].Length, rows.Length));
        var middle = rows.Length / 2.0;
        return (grid.Front, [(1, middle)], [(rows[0].Length - 2, middle)]);
    }

    /// <summary>A board of <paramref name="height"/> rows: two coasts 14 blocks apart on rows 2 to
    /// <paramref name="height"/> less 3, with the zone over the rows <paramref name="zoneRows"/> names.</summary>
    private static string[] Straight(int height, Func<int, bool> zoneRows) =>
        [.. Enumerable.Range(0, height).Select(z =>
            z < 2 || z >= height - 2 ? new string('.', 40)
            : "#############" + (zoneRows(z) ? new string('Z', 14) : new string('.', 14)) + "#############")];

    [Test]
    public async Task A_zone_across_the_whole_front_fits()
        => await Assert.That(Fit(Straight(24, _ => true))).IsEmpty();

    [Test]
    public async Task A_zone_over_the_middle_of_a_straight_front_stops_short_and_leaves_crossings()
    {
        var found = Fit(Straight(24, z => z is >= 9 and <= 14));

        await Assert.That(found.Count(f => f.Rule == EditZoneRules.ZoneShortOfFront)).IsEqualTo(1);
        await Assert.That(found.Single(f => f.Rule == EditZoneRules.ZoneShortOfFront).Message)
            .Contains("z between 9 and 14").And.Contains("7 blocks and 7 blocks short of the front's ends at 2 and 21");
        var crossings = found.Where(f => f.Rule == EditZoneRules.CrossingWithoutZone).ToList();
        await Assert.That(crossings.Count).IsEqualTo(2);
        await Assert.That(crossings[0].Message).Contains("across 14 blocks at z between 2 and 8, over 7 rows");
    }

    [Test]
    public async Task A_zone_short_at_one_end_only_is_not_short_of_the_front()
        => await Assert.That(Fit(Straight(24, z => z <= 18)).Where(f => f.Rule == EditZoneRules.ZoneShortOfFront)).IsEmpty();

    [Test]
    public async Task A_crossing_narrower_than_five_rows_is_not_raised()
        => await Assert.That(Fit(Straight(24, z => z >= 6 && z <= 17))
            .Where(f => f.Rule == EditZoneRules.CrossingWithoutZone)).IsEmpty();

    [Test]
    public async Task A_zone_on_the_mid_islands_edges_fits_a_wider_front()
    {
        // Coasts 45 blocks apart, too far to offer a crossing; the zone ends on the mid island's edges.
        string Row(int z) => z < 2 || z >= 26 ? new string('.', 65)
            : "##########" + (z is >= 9 and <= 18
                ? new string('Z', 20) + "#####" + new string('Z', 20)
                : new string('.', 45)) + "##########";
        var aligned = Fit([.. Enumerable.Range(0, 28).Select(Row)]);

        await Assert.That(aligned).IsEmpty();
    }

    [Test]
    public async Task Halves_joined_over_half_the_front_need_no_zone()
    {
        string Row(int z) => z < 2 || z >= 22 ? new string('.', 40)
            : z is >= 5 and <= 18 ? new string('#', 40)
            : "#############" + (z == 3 ? new string('Z', 14) : new string('.', 14)) + "#############";

        await Assert.That(Fit([.. Enumerable.Range(0, 24).Select(Row)])).IsEmpty();
    }

    [Test]
    public async Task A_thin_bridge_does_not_join_the_halves()
    {
        string Row(int z) => z < 2 || z >= 22 ? new string('.', 40)
            : z is >= 11 and <= 13 ? new string('#', 40)
            : "#############" + (z is >= 9 and <= 15 ? new string('Z', 14) : new string('.', 14)) + "#############";

        var found = Fit([.. Enumerable.Range(0, 24).Select(Row)]);

        await Assert.That(found.Any(f => f.Rule == EditZoneRules.ZoneShortOfFront)).IsTrue();
        await Assert.That(found.Any(f => f.Rule == EditZoneRules.CrossingWithoutZone)).IsTrue();
    }

    [Test]
    public async Task A_zone_short_of_a_straight_front_reads_its_insets_and_share()
    {
        var reading = Read(Straight(24, z => z is >= 9 and <= 14))!;

        await Assert.That(reading.Axis).IsEqualTo("z");
        await Assert.That(reading.Front).IsEqualTo(new Span(2, 22));
        await Assert.That(reading.Zone).IsEqualTo(new Span(9, 15));
        await Assert.That(reading.Ends).IsEqualTo(new Alignment(7, 7));
        await Assert.That(reading.Share).IsEqualTo(0.3);
        await Assert.That(reading.Halves).IsEqualTo(new Alignment(0, 0));
    }

    [Test]
    public async Task Halves_set_off_from_each_other_read_their_shift()
    {
        // The left coast runs rows 2 to 19, the right one rows 6 to 23; the zone spans both.
        string Row(int z) => z < 2 || z >= 24 ? new string('.', 40)
            : (z <= 19 ? new string('#', 13) : new string('.', 13)) + new string('Z', 14)
              + (z >= 6 ? new string('#', 13) : new string('.', 13));
        var reading = Read([.. Enumerable.Range(0, 26).Select(Row)])!;

        await Assert.That(reading.LowHalf).IsEqualTo(new Span(2, 20));
        await Assert.That(reading.HighHalf).IsEqualTo(new Span(6, 24));
        await Assert.That(reading.Halves).IsEqualTo(new Alignment(4, 4));
        await Assert.That(reading.Front).IsEqualTo(new Span(6, 20));
        await Assert.That(reading.Ends).IsEqualTo(new Alignment(-4, -4));
    }

    [Test]
    public async Task A_zone_on_the_mid_islands_edges_reads_them_flush()
    {
        string Row(int z) => z < 2 || z >= 26 ? new string('.', 65)
            : "##########" + (z is >= 9 and <= 18
                ? new string('Z', 20) + "#####" + new string('Z', 20)
                : new string('.', 45)) + "##########";
        var reading = Read([.. Enumerable.Range(0, 28).Select(Row)])!;

        await Assert.That(reading.Island).IsEqualTo(new Span(9, 19));
        await Assert.That(reading.IslandEnds).IsEqualTo(new Alignment(0, 0));
    }

    [Test]
    public async Task A_shoulder_set_back_from_the_coast_is_not_part_of_its_half()
    {
        // Both coasts face the zone over rows 6 to 17; the left half's land also runs on, five blocks further
        // back, over rows 2 to 5.
        string Row(int z) => z < 2 || z >= 20 ? new string('.', 40)
            : (z <= 5 ? new string('#', 8) + new string('.', 5) : z <= 17 ? new string('#', 13) : new string('.', 13))
              + (z >= 6 && z <= 17 ? new string('Z', 14) : new string('.', 14))
              + (z >= 6 && z <= 17 ? new string('#', 13) : new string('.', 13));
        var reading = Read([.. Enumerable.Range(0, 22).Select(Row)])!;

        await Assert.That(reading.LowHalf).IsEqualTo(new Span(6, 18));
        await Assert.That(reading.Halves).IsEqualTo(new Alignment(0, 0));
    }
}
