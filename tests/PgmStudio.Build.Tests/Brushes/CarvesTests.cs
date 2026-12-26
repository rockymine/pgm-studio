using PgmStudio.Build.Reading;
using PgmStudio.Build.Brushes;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Brushes;

/// <summary>
/// What a carve guarantees of the ground it cuts: a Tunnel's floor runs level between mouths at the ground and
/// keeps its cover overhead, a Chamber's dome stays its cover under the surface, and a Shaft reaches the sky with a
/// ladder up it.
/// </summary>
public sealed class CarvesTests
{
    /// <summary>Ground at 10 with a hill to 30 over x 12–28.</summary>
    private static int? Hill(int x, int z) => x is >= 0 and < 41 && z is >= 0 and < 41 ? (x is >= 12 and <= 28 ? 30 : 10) : null;

    private static HashSet<BlockPlace> Cut(CarveSpec spec, Func<int, int, int?> top) =>
        [.. Carves.Cut(spec, [.. spec.Areas.Select(area => area.Drawn)], new CarveGround(top))];

    private static CarveSpec Tunnel(params MaskArea[] areas) => new() { Op = CarveOp.Tunnel, Areas = [.. areas.Select(area => new CarveArea(area, [0]))], Brush = CarveBrush.Tube };

    private static MaskArea Through => MaskArea.Of(Shape.Line([[0.5, 20.5], [40.5, 20.5]], 2.5));

    private static MaskArea Floored(double first, double last) => MaskArea.Of(Shape.Line([[0.5, 20.5, first], [40.5, 20.5, last]], 2.5));

    [Test]
    public async Task A_tunnel_runs_through_a_hill_on_a_level_floor_from_mouths_at_the_ground()
    {
        var air = Cut(Tunnel(Through), Hill);

        await Assert.That(air.Contains((20, 10, 20))).IsTrue().Because("the floor stands at the ground of its mouths");
        await Assert.That(air.Contains((20, 11, 20))).IsTrue();
        await Assert.That(air.Contains((20, 9, 20))).IsFalse().Because("below the floor stays solid");
        await Assert.That(air.Where(cell => cell.X == 20).Max(cell => cell.Y)).IsLessThan(27).Because("three of cover stay over it");
        await Assert.That(air.Any(cell => cell.Y >= 30)).IsFalse();
    }

    [Test]
    public async Task A_rough_tunnel_is_as_wide_at_each_place_as_its_edge_says()
    {
        var air = Cut(Tunnel(Narrowing(10)) with { Cover = 1 }, (_, _) => 60);

        await Assert.That(Across(air, 10)).IsBetween(12, 14).Because("4 / 0.6 is 6.7 to each side");
        await Assert.That(Across(air, 32)).IsBetween(4, 6).Because("4 / 1.4 is 2.9 to each side");
    }

    [Test]
    public async Task The_boulders_of_a_rough_tunnel_are_as_large_as_its_edge_says()
    {
        var boulders = Tunnel(Narrowing(10)) with { Brush = CarveBrush.Boulder, Cover = 1 };
        var rough = Cut(boulders, (_, _) => 60);
        var even = Cut(boulders with { Areas = [new CarveArea(MaskArea.Of(Narrowing(10).Line!), [0])] }, (_, _) => 60);

        await Assert.That(Across(rough, 10)).IsGreaterThan(Across(even, 10) + 2);
        await Assert.That(Across(rough, 32)).IsLessThan(Across(even, 32) - 1);
    }

    private static MaskArea Narrowing(double floor) =>
        MaskArea.Of(Shape.Line([[0.5, 20.5, floor], [40.5, 20.5, floor]], 4), (x, _) => x < 20 ? 0.6 : 1.4);

    private static int Across(HashSet<BlockPlace> air, int x) => air.Where(block => block.X == x).Select(block => block.Z).Distinct().Count();

    [Test]
    public async Task A_tunnel_without_a_rough_edge_is_as_wide_along_its_whole_run()
    {
        var air = Cut(Tunnel(Floored(10, 10)), (_, _) => 60);
        var widths = Enumerable.Range(3, 34).Select(x => air.Where(block => block.X == x).Select(block => block.Z).Distinct().Count());

        await Assert.That(widths.Distinct().Count()).IsEqualTo(1);
    }

    [Test]
    public async Task Where_its_roof_would_be_thinner_than_its_cover_a_tunnel_is_cut_open_to_the_sky()
    {
        var shallow = Cut(Tunnel(Floored(10, 10)) with { Mouth = 0 }, (x, z) => 13);

        await Assert.That(shallow.Contains((20, 10, 20)) && shallow.Contains((20, 12, 20))).IsTrue()
            .Because("ground three over the floor is too thin to roof it, so the run is a trench to the surface");
        await Assert.That(shallow.Any(cell => cell.Y >= 13)).IsFalse();
    }

    [Test]
    public async Task A_tunnel_into_a_gently_rising_hill_is_never_shut_between_its_mouth_and_its_roof()
    {
        int? Ramp(int x, int z) => x is >= 0 and < 41 ? 10 + Math.Min(Math.Min(x, 40 - x), 20) : null;
        var air = Cut(Tunnel(Through), Ramp);
        bool Open(int x, int y) => y >= Ramp(x, 20) || air.Contains((x, y, 20));

        for (var x = 1; x < 40; x++)
            await Assert.That((x, Open(x, 10) && Open(x, 11))).IsEqualTo((x, true))
                .Because("two blocks of headroom run the whole way, a cutting where the hill is low and a tube where it is high");
        await Assert.That(air.Where(cell => cell.X == 20).Max(cell => cell.Y)).IsLessThan(27).Because("the high middle keeps its cover");
    }

    [Test]
    public async Task A_tunnel_point_may_state_its_floor_and_the_rest_runs_straight_between()
    {
        var spec = Tunnel(Floored(4.0, 16.0)) with { Mouth = 0 };
        var air = Cut(spec, (x, z) => 60);

        await Assert.That(air.Where(cell => cell.X == 0).Min(cell => cell.Y)).IsEqualTo(4);
        await Assert.That(air.Where(cell => cell.X == 20).Min(cell => cell.Y)).IsEqualTo(10).Because("halfway from 4 to 16");
        await Assert.That(air.Where(cell => cell.X == 40).Min(cell => cell.Y)).IsEqualTo(16);
    }

    [Test]
    public async Task A_chamber_is_a_dome_its_height_over_its_floor_and_its_cover_under_the_ground()
    {
        var chamber = new CarveSpec { Op = CarveOp.Chamber, Areas = [new CarveArea(MaskArea.Of(Shape.Ellipse(20.5, 20.5, 6, 6)), [0])] };
        var air = Cut(chamber, (x, z) => 30);

        await Assert.That(air.Where(cell => (cell.X, cell.Z) == (20, 20)).Select(cell => cell.Y).Order())
            .IsEquivalentTo(new[] { 21, 22, 23, 24, 25, 26 }).Because("a floor at 30 less six and three of cover");
        await Assert.That(air.Where(cell => (cell.X, cell.Z) == (25, 20)).Count()).IsLessThan(6).Because("the dome falls toward its rim");
    }

    [Test]
    public async Task A_rough_chamber_is_cut_past_its_drawn_outline_and_inside_it()
    {
        HashSet<BlockPlace> Hall(double share) => Cut(new CarveSpec
        {
            Op = CarveOp.Chamber, Floor = 10,
            Areas = [new CarveArea(MaskArea.Of(Shape.Ellipse(20.5, 20.5, 9, 9), (x, z) => new Roughness(share, 5, 3).Moved(1, x, z, 3)), [0])],
        }, (x, z) => 30);
        var (straight, rough) = (Hall(0), Hall(0.4));

        await Assert.That(rough.Except(straight).Count(cell => Math.Sqrt(Math.Pow(cell.X - 20, 2) + Math.Pow(cell.Z - 20, 2)) > 9)).IsGreaterThan(5);
        await Assert.That(straight.Except(rough).Count()).IsGreaterThan(5);
        await Assert.That(rough.Max(cell => cell.Y)).IsLessThan(27).Because("three of cover stay under the ground");
    }

    [Test]
    public async Task A_shaft_reaches_the_sky_and_carries_a_ladder_up_its_south_wall()
    {
        var area = MaskArea.Of(Shape.Ellipse(20.5, 20.5, 2, 3));
        var shaft = new CarveSpec { Op = CarveOp.Shaft, Areas = [new CarveArea(area, [0])], Floor = 12 };
        var air = Cut(shaft, (x, z) => 30);
        var ladder = Carves.Ladder(shaft, area, new CarveGround((x, z) => 30)).ToList();

        await Assert.That(air.Where(cell => (cell.X, cell.Z) == (20, 20)).Max(cell => cell.Y)).IsEqualTo(29);
        await Assert.That(ladder.Select(block => block.Y)).IsEquivalentTo(Enumerable.Range(12, 18));
        await Assert.That(ladder.Select(block => (block.X, block.Z)).Distinct().Count()).IsEqualTo(1);
        await Assert.That(ladder.All(air.Contains)).IsTrue();
        await Assert.That(air.Contains((ladder[0].X, 12, ladder[0].Z + 1))).IsFalse().Because("the wall it hangs on stays");
    }

    private static int FloorAt(HashSet<BlockPlace> air, int x) => air.Where(cell => cell.X == x).Min(cell => cell.Y);

    [Test]
    public async Task A_tunnel_floor_climbs_no_more_than_its_max_climb()
    {
        var spec = Tunnel(Floored(4.0, 34.0)) with { Mouth = 0, MaxClimb = 0.45 };
        var air = Cut(spec, (x, z) => 80);

        for (var x = 0; x + 10 <= 40; x += 10)
            await Assert.That(Math.Abs(FloorAt(air, x + 10) - FloorAt(air, x))).IsLessThanOrEqualTo(5)
                .Because("ten blocks of run climb at most 4.5, and the rounding one more");
    }

    [Test]
    public async Task Level_mouths_hold_each_end_at_its_own_floor()
    {
        var spec = Tunnel(Floored(4.0, 16.0)) with { Mouth = 6, LevelMouths = true };
        var air = Cut(spec, (x, z) => 60);

        for (var x = 0; x < 6; x++) await Assert.That((x, FloorAt(air, x))).IsEqualTo((x, 4));
        for (var x = 35; x <= 40; x++) await Assert.That((x, FloorAt(air, x))).IsEqualTo((x, 16));
        await Assert.That(FloorAt(air, 20)).IsGreaterThan(4).And.IsLessThan(16);
    }

    [Test]
    public async Task An_undulating_floor_rises_and_falls_between_level_ends()
    {
        var spec = Tunnel(Floored(10.0, 10.0)) with { Mouth = 0, Undulation = 1.5 };
        var air = Cut(spec, (x, z) => 60);
        var floors = Enumerable.Range(12, 17).Select(x => FloorAt(air, x)).ToList();

        await Assert.That(FloorAt(air, 0)).IsEqualTo(10);
        await Assert.That(floors.Max() - floors.Min()).IsGreaterThanOrEqualTo(1);
    }

    [Test]
    public async Task A_tunnel_stating_none_of_the_new_fields_cuts_as_it_did()
    {
        var plain = Cut(Tunnel(Through), Hill);
        var stated = Cut(Tunnel(Through) with { Undulation = 0, LevelMouths = false }, Hill);

        await Assert.That(stated.SetEquals(plain)).IsTrue();
    }

    [Test]
    public async Task A_tunnel_stating_no_brush_is_cut_with_boulders()
    {
        await Assert.That(new CarveSpec { Op = CarveOp.Tunnel }.Brush).IsEqualTo(CarveBrush.Boulder);
    }

    [Test]
    public async Task A_boulder_tunnel_runs_through_a_hill_with_headroom_and_keeps_its_cover()
    {
        var spec = Tunnel(Through) with { Brush = CarveBrush.Boulder };
        var air = Cut(spec, Hill);

        for (var x = 12; x <= 28; x++)
            await Assert.That((x, air.Contains((x, 10, 20)) && air.Contains((x, 11, 20)))).IsEqualTo((x, true))
                .Because("two blocks of headroom run over the floor through the whole hill");
        await Assert.That(air.Where(cell => cell.X == 20).Max(cell => cell.Y)).IsLessThan(27).Because("three of cover stay over it");
        await Assert.That(air.Any(cell => cell.Y < 10)).IsFalse().Because("nothing is cut under the floor");
    }

    [Test]
    public async Task A_boulder_tunnel_is_lumpier_than_a_tube()
    {
        var tube = Cut(Tunnel(Through), Hill);
        var boulder = Cut(Tunnel(Through) with { Brush = CarveBrush.Boulder }, Hill);
        int Roof(HashSet<BlockPlace> air, int x) => air.Where(cell => cell.X == x && cell.Z == 20).Max(cell => cell.Y);

        await Assert.That(boulder.SetEquals(tube)).IsFalse();
        await Assert.That(Enumerable.Range(14, 13).Select(x => Roof(boulder, x)).Distinct().Count()).IsGreaterThan(1)
            .Because("the boulders' roofs are not one line");
    }
}
