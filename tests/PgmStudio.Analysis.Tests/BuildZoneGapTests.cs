using PgmStudio.Analysis.Playability;
using PgmStudio.Pgm;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Tests;

/// <summary>
/// <c>EZ2</c>: void between a coast and a build zone that nobody may build across. Each board is drawn one
/// character a column, x along a row and z down the rows: <c>#</c> a column with a block at y=0, <c>o</c> one
/// with a block above y=0 and none at y=0, <c>Z</c> a build zone over the void, <c>.</c> the void.
/// </summary>
public sealed class BuildZoneGapTests
{
    private static IReadOnlyList<Finding> Gaps(params string[] rows)
    {
        var floor = new HashSet<(int, int)>();
        var occupied = new HashSet<(int X, int Z)>();
        var zones = new List<string>();
        for (var z = 0; z < rows.Length; z++)
        {
            for (var x = 0; x < rows[z].Length; x++)
            {
                if (rows[z][x] == '#') floor.Add((x, z));
                if (rows[z][x] is '#' or 'o') occupied.Add((x, z));
            }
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
        var grid = Editability.Compute(doc, floor, (0, 0, rows[0].Length, rows.Length));
        return BuildZoneGap.Check(grid, occupied);
    }

    [Test]
    public async Task A_coast_pulled_back_from_the_zone_is_a_gap()
    {
        var gaps = Gaps(
            "........................",
            "........................",
            "..#########...ZZZZZ#####",
            "..#########...ZZZZZ#####",
            "..#########...ZZZZZ#####",
            "..#########...ZZZZZ#####",
            "..#########...ZZZZZ#####",
            "..#########...ZZZZZ#####",
            "..#########...ZZZZZ#####",
            "........................",
            "........................");

        await Assert.That(gaps.Count).IsEqualTo(1);
        await Assert.That(gaps[0].Rule).IsEqualTo(EditZoneRules.BuildZoneGap);
        await Assert.That(gaps[0].Message).Contains("at x between 11 and 13, z between 2 and 8")
            .And.Contains("up to 3 blocks wide across 21 columns");
    }

    [Test]
    public async Task A_coast_that_meets_the_zone_leaves_no_gap()
        => await Assert.That(Gaps(
            "........................",
            "..############ZZZZZ#####",
            "..############ZZZZZ#####",
            "..############ZZZZZ#####",
            "........................")).IsEmpty();

    [Test]
    public async Task A_strip_with_ground_standing_over_every_column_is_left_to_the_missing_floor()
        => await Assert.That(Gaps(
            "........................",
            "........................",
            "..#########oooZZZZZ#####",
            "..#########oooZZZZZ#####",
            "..#########oooZZZZZ#####",
            "..#########oooZZZZZ#####",
            "..#########oooZZZZZ#####",
            "..#########oooZZZZZ#####",
            "..#########oooZZZZZ#####",
            "........................",
            "........................")).IsEmpty();

    [Test]
    public async Task An_enclosed_rectangular_hole_five_on_its_short_side_is_a_bay()
        => await Assert.That(Gaps(
            "........................",
            "..############ZZZZZ#####",
            "..############ZZZZZ#####",
            "..#######.....ZZZZZ#####",
            "..#######.....ZZZZZ#####",
            "..#######.....ZZZZZ#####",
            "..#######.....ZZZZZ#####",
            "..#######.....ZZZZZ#####",
            "..#######.....ZZZZZ#####",
            "..#######.....ZZZZZ#####",
            "..############ZZZZZ#####",
            "........................")).IsEmpty();

    [Test]
    public async Task An_enclosed_irregular_hole_under_eight_is_a_gap()
    {
        var gaps = Gaps(
            "........................",
            "..############ZZZZZ#####",
            "..##########..ZZZZZ#####",
            "..##########..ZZZZZ#####",
            "..##########..ZZZZZ#####",
            "..#####.......ZZZZZ#####",
            "..#####.......ZZZZZ#####",
            "..#####.......ZZZZZ#####",
            "..#####.......ZZZZZ#####",
            "..############ZZZZZ#####",
            "........................");

        await Assert.That(gaps.Count).IsEqualTo(1);
        await Assert.That(gaps[0].Message).Contains("at x between 7 and 13, z between 2 and 8");
    }

    [Test]
    public async Task An_enclosed_hole_eight_on_its_short_side_is_a_bay()
        => await Assert.That(Gaps(
            "........................",
            "..############ZZZZZ#####",
            "..#########...ZZZZZ#####",
            "..#########...ZZZZZ#####",
            "..#########...ZZZZZ#####",
            "..####........ZZZZZ#####",
            "..####........ZZZZZ#####",
            "..####........ZZZZZ#####",
            "..####........ZZZZZ#####",
            "..####........ZZZZZ#####",
            "..############ZZZZZ#####",
            "........................")).IsEmpty();

    [Test]
    public async Task A_slit_one_block_wide_closed_by_land_at_both_ends_is_a_gap()
    {
        var gaps = Gaps(
            "........................",
            "..############ZZZZZ#####",
            "..###########.ZZZZZ#####",
            "..###########.ZZZZZ#####",
            "..###########.ZZZZZ#####",
            "..###########.ZZZZZ#####",
            "..###########.ZZZZZ#####",
            "..###########.ZZZZZ#####",
            "..###########.ZZZZZ#####",
            "..###########.ZZZZZ#####",
            "..############ZZZZZ#####",
            "........................");

        await Assert.That(gaps.Count).IsEqualTo(1);
        await Assert.That(gaps[0].Message).Contains("at x between 13 and 13, z between 2 and 9")
            .And.Contains("up to 1 block wide across 8 columns");
    }

    [Test]
    public async Task A_small_patch_open_to_the_void_at_the_end_of_the_zone_is_its_corner()
        => await Assert.That(Gaps(
            "........................",
            "..############ZZZZZ#####",
            "..############ZZZZZ#####",
            "..############ZZZZZ#####",
            "..############ZZZZZ#####",
            "..############ZZZZZ#####",
            "..##########..ZZZZZ#####",
            "..##########..ZZZZZ#####",
            "..##########..ZZZZZ#####",
            "........................",
            "........................")).IsEmpty();

    [Test]
    public async Task A_zone_standing_up_to_four_past_the_flank_of_the_land_at_the_rim_is_its_corner()
        => await Assert.That(Gaps(
            "........................",
            "..############ZZZZZ#####",
            "..############ZZZZZ#####",
            "..############ZZZZZ#####",
            "..############ZZZZZ#####",
            "..####........ZZZZZ#####",
            "..####........ZZZZZ#####",
            "..####........ZZZZZ#####",
            "..####........ZZZZZ#####",
            "........................",
            "........................")).IsEmpty();

    [Test]
    public async Task A_zone_standing_five_past_the_flank_of_the_land_at_the_rim_is_a_gap()
    {
        var gaps = Gaps(
            "........................",
            "..############ZZZZZ#####",
            "..############ZZZZZ#####",
            "..############ZZZZZ#####",
            "..####........ZZZZZ#####",
            "..####........ZZZZZ#####",
            "..####........ZZZZZ#####",
            "..####........ZZZZZ#####",
            "..####........ZZZZZ#####",
            "........................",
            "........................");

        await Assert.That(gaps.Count).IsEqualTo(1);
        await Assert.That(gaps[0].Message).Contains("at x between 6 and 13, z between 4 and 8");
    }

    [Test]
    public async Task A_patch_one_row_deep_is_one_block_wide_whatever_its_length()
    {
        var gaps = Gaps(
            "........................",
            "..############ZZZZZ#####",
            "..############ZZZZZ#####",
            "..######......ZZZZZ#####",
            "..############ZZZZZ#####",
            "........................");

        await Assert.That(gaps.Count).IsEqualTo(1);
        await Assert.That(gaps[0].Message).Contains("at x between 8 and 13, z between 3 and 3")
            .And.Contains("up to 1 block wide across 6 columns");
    }

    [Test]
    public async Task Void_wider_than_the_reach_is_a_crossing_and_not_a_strip()
    {
        // The zone's first column is eleven steps out from the coast, one past the reach.
        await Assert.That(Gaps(
            "..............................",
            "..#####..........ZZZZZ#####...",
            "..#####..........ZZZZZ#####...",
            "..#####..........ZZZZZ#####...",
            "..#####..........ZZZZZ#####...",
            "..#####..........ZZZZZ#####...",
            "..#####..........ZZZZZ#####...",
            "..............................")).IsEmpty();
        // Ten steps out is still in reach.
        await Assert.That(Gaps(
            "..............................",
            "..#####.........ZZZZZ#####....",
            "..#####.........ZZZZZ#####....",
            "..#####.........ZZZZZ#####....",
            "..#####.........ZZZZZ#####....",
            "..#####.........ZZZZZ#####....",
            "..#####.........ZZZZZ#####....",
            "..............................")).IsNotEmpty();
    }
}
