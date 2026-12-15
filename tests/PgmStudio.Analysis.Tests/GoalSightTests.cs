using PgmStudio.Minecraft.Movement;
using PgmStudio.Analysis.Playability;
using PgmStudio.Domain;
using PgmStudio.Geom;

namespace PgmStudio.Analysis.Tests;

/// <summary>A goal's reads over hand-made ground: the walk to open sky, the share of the ground round it that
/// sees it, and where on each team's walk it first comes into sight.</summary>
public sealed class GoalSightTests
{
    private const int Floor = 64;
    private static readonly Func<int, int, int, bool> Nothing = (_, _, _) => false;

    private static WalkGround Board(IEnumerable<(int X, int Z)> cells, Func<WalkPlace, bool>? roofed = null)
    {
        var places = cells.Select(cell => new WalkPlace(cell.X, cell.Z, Floor)).ToHashSet();
        var clear = places.Where(place => roofed?.Invoke(place) == true).ToDictionary(place => place, _ => 3);
        return new WalkGround(places, new HashSet<WalkPlace>(), Cells.BoundingBox(places.Select(p => p.Cell).ToHashSet()),
            Clear: clear);
    }

    private static IEnumerable<(int X, int Z)> Strip(int length) =>
        from x in Enumerable.Range(0, length + 1) from z in Enumerable.Range(0, 3) select (x, z);

    private static readonly GoalTarget Monument = new("monument", "east", "blue", BlockCuboid.FromLast(60, 66, 1, 60, 67, 1));
    private static readonly NavPoint Red = new("spawn", "red", "red", 0, 1, Floor);
    private static readonly NavPoint Blue = new("spawn", "blue", "blue", 30, 1, Floor);

    [Test]
    public async Task An_open_goal_is_seen_from_the_start_and_from_all_round()
    {
        var read = GoalSight.Read(Monument, Board(Strip(60)), Nothing, Nothing, [Red, Blue]);
        await Assert.That(read.SkyWalk).IsEqualTo(0);
        await Assert.That(read.SeenFrom).IsEqualTo(1.0);
        var attack = read.Journeys[0];
        await Assert.That(attack.Attacks).IsTrue();
        await Assert.That(attack.SeenAhead).IsEqualTo(0.0);
        await Assert.That(attack.Roofed).IsEqualTo(0.0);
        await Assert.That(read.Journeys[1].Attacks).IsFalse();
    }

    [Test]
    public async Task A_wall_half_way_hides_the_goal_until_the_walk_is_through_it()
    {
        bool Wall(int x, int y, int z) => x == 30;
        var read = GoalSight.Read(Monument, Board(Strip(60)), Wall, Nothing, [Red]);
        var attack = read.Journeys.Single();
        await Assert.That(attack.SeenAround!.Value).IsGreaterThan(0.45).And.IsLessThan(0.55);
        await Assert.That(read.SeenFrom).IsLessThan(1.0);
    }

    [Test]
    public async Task The_stations_of_a_walk_agree_with_its_numbers()
    {
        bool Wall(int x, int y, int z) => x == 30 && z == 0;
        var corner = Enumerable.Range(0, 41).Select(x => (x, 0)).Concat(Enumerable.Range(0, 41).Select(z => (40, z)));
        var goal = Monument with { Box = BlockCuboid.FromLast(40, 66, 40, 40, 67, 40) };
        var read = GoalSight.Read(goal, Board(corner, place => place.X >= 35), Wall, Nothing, [Red with { Z = 0 }]);
        var attack = read.Journeys.Single();
        var stations = attack.Stations;
        await Assert.That(stations[0].Place).IsEqualTo(attack.From);
        await Assert.That(stations[^1].Along).IsEqualTo(1.0);
        await Assert.That(stations.First(station => station.SeenAhead).Along).IsEqualTo(attack.SeenAhead!.Value);
        await Assert.That(stations.First(station => station.SeenAround).Along).IsEqualTo(attack.SeenAround!.Value);
        await Assert.That((double)stations.Count(station => station.Roofed) / stations.Count).IsEqualTo(attack.Roofed);
        await Assert.That(stations.Where(station => station.SeenAhead).All(station => station.SeenAround)).IsTrue();
    }

    [Test]
    public async Task The_judged_way_places_the_fewest_blocks_and_takes_the_ramp_where_the_shortest_builds_up_a_cliff()
    {
        int Height(int x, int z) => z <= 2 ? (x <= 30 ? Floor : Floor + 6)
            : z >= 10 ? Floor + Math.Clamp(x - 25, 0, 6)
            : x <= 2 ? Floor : Floor + 6;
        var cells = from x in Enumerable.Range(0, 61) from z in Enumerable.Range(0, 13)
                    where z <= 2 || z >= 10 || x <= 2 || x >= 58 select (x, z);
        var places = cells.Select(cell => new WalkPlace(cell.x, cell.z, Height(cell.x, cell.z))).ToHashSet();
        var ground = new WalkGround(places, new HashSet<WalkPlace>(),
            Cells.BoundingBox(places.Select(p => p.Cell).ToHashSet()), Clear: new Dictionary<WalkPlace, int>());
        var goal = Monument with { Box = BlockCuboid.FromLast(60, Floor + 8, 1, 60, Floor + 9, 1) };

        static int Steepest(GoalJourney journey) =>
            journey.Stations.Zip(journey.Stations.Skip(1), (one, next) => next.Place.Y - one.Place.Y).Max();
        var shortest = GoalSight.Read(goal, ground, Nothing, Nothing, [Red], WalkAim.Travel).Journeys.Single();
        var fewest = GoalSight.Read(goal, ground, Nothing, Nothing, [Red]).Journeys.Single();
        await Assert.That(Steepest(shortest)).IsEqualTo(6);
        await Assert.That(Steepest(fewest)).IsLessThanOrEqualTo(Step.MaxWalk);
        await Assert.That(fewest.Length).IsGreaterThan(shortest.Length);
    }

    [Test]
    public async Task A_roof_over_the_goal_end_is_walked_out_of_and_counted()
    {
        var read = GoalSight.Read(Monument, Board(Strip(60), place => place.X >= 40), Nothing, Nothing, [Red]);
        await Assert.That(read.SkyWalk).IsEqualTo(20);
        await Assert.That(read.SkyWay![0].Place).IsEqualTo(read.Seat!.Value);
        await Assert.That(read.SkyWay[^1].Roofed).IsFalse();
        await Assert.That(read.SkyWay.Take(read.SkyWay.Count - 1).All(station => station.Roofed)).IsTrue();
        await Assert.That(read.SkyWay.Count - 1).IsEqualTo(20);
        var attack = read.Journeys.Single();
        await Assert.That(attack.SkySwitches).IsEqualTo(1);
        await Assert.That(attack.Roofed).IsGreaterThan(0.3).And.IsLessThan(0.4);
    }

    [Test]
    public async Task A_goal_off_to_the_side_is_seen_turning_round_before_it_is_seen_ahead()
    {
        var corner = Enumerable.Range(0, 41).Select(x => (x, 0)).Concat(Enumerable.Range(0, 41).Select(z => (40, z)));
        var goal = Monument with { Box = BlockCuboid.FromLast(40, 66, 40, 40, 67, 40) };
        var read = GoalSight.Read(goal, Board(corner), Nothing, Nothing, [Red with { Z = 0 }]);
        var attack = read.Journeys.Single();
        await Assert.That(attack.SeenAround).IsEqualTo(0.0);
        await Assert.That(attack.SeenAhead!.Value).IsGreaterThan(0.4);
    }

    [Test]
    public async Task No_ground_by_the_goal_reads_nothing()
    {
        var far = Monument with { Box = BlockCuboid.FromLast(200, 66, 1, 200, 67, 1) };
        var read = GoalSight.Read(far, Board(Strip(60)), Nothing, Nothing, [Red]);
        await Assert.That(read.Seat).IsNull();
        await Assert.That(read.Journeys).IsEmpty();
    }

    [Test]
    public async Task A_goal_roofed_by_a_thing_is_named_and_one_roofed_by_ground_is_not()
    {
        var ground = Board(Strip(60), place => place.X >= 30);
        var read = GoalSight.Read(Monument, ground, Nothing, Nothing, [Red]);
        var under = GoalSight.Check(read, ground, Hall, (_, _, _) => "the thing on layer 'hut'")
            .Where(finding => finding.Rule == ObjectiveRules.GoalUnderAThing).ToList();
        await Assert.That(under).Count().IsEqualTo(1);
        await Assert.That(under[0].Message).Contains("the thing on layer 'hut'");
        await Assert.That(GoalSight.Check(read, ground, Hall, (_, _, _) => null)
            .Select(finding => finding.Rule)).DoesNotContain(ObjectiveRules.GoalUnderAThing);
    }

    private static string? Hall(int x, int y, int z) => x >= 30 ? "enclose hall (hall roof)" : null;

    [Test]
    public async Task A_goal_deep_under_a_roof_is_buried_and_names_the_step_that_roofed_it()
    {
        var ground = Board(Strip(60), place => place.X >= 30);
        var read = GoalSight.Read(Monument, ground, Nothing, Nothing, [Red]);
        var buried = GoalSight.Check(read, ground, Hall).Single(finding => finding.Rule == ObjectiveRules.GoalBuried);
        await Assert.That(buried.Message).Contains("enclose hall (hall roof)");
        await Assert.That(buried.Measured!.Value).IsEqualTo(30.0);
    }

    [Test]
    public async Task A_goal_walled_off_from_most_of_its_ground_is_hidden_and_found_late()
    {
        bool Wall(int x, int y, int z) => x == 57;
        var read = GoalSight.Read(Monument, Board(Strip(60)), Wall, Nothing, [Red]);
        var rules = GoalSight.Check(read, Board(Strip(60)), Hall).Select(finding => finding.Rule).ToList();
        await Assert.That(rules).Contains(ObjectiveRules.GoalHidden);
        await Assert.That(rules).Contains(ObjectiveRules.GoalFoundLate);
        await Assert.That(rules).DoesNotContain(ObjectiveRules.GoalBuried);
    }

    [Test]
    public async Task A_walled_off_wool_room_is_hidden_and_found_late_as_a_monument_is()
    {
        bool Wall(int x, int y, int z) => x == 57;
        var room = new GoalTarget("wool room", "blue-wool", "blue", BlockCuboid.FromLast(58, Floor, 0, 60, Floor + 2, 2));
        var read = GoalSight.Read(room, Board(Strip(60)), Wall, Nothing, [Red]);
        var rules = GoalSight.Check(read, Board(Strip(60)), Hall).Select(finding => finding.Rule).ToList();
        await Assert.That(rules).Contains(ObjectiveRules.GoalHidden);
        await Assert.That(rules).Contains(ObjectiveRules.GoalFoundLate);
    }

    [Test]
    public async Task An_open_goal_raises_nothing()
    {
        var read = GoalSight.Read(Monument, Board(Strip(60)), Nothing, Nothing, [Red, Blue]);
        await Assert.That(GoalSight.Check(read, Board(Strip(60)), Hall)).IsEmpty();
    }

    [Test]
    public async Task The_text_names_every_number_and_the_step_that_roofs_the_goal()
    {
        var ground = Board(Strip(60), place => place.X >= 30);
        var read = GoalSight.Read(Monument, ground, Nothing, Nothing, [Red, Blue]);
        var text = string.Join('\n', GoalSight.Describe(read, ground, Hall));
        await Assert.That(text).Contains("open sky: 30 blocks away; roofed at (59, 67, 1) by enclose hall (hall roof)");
        await Assert.That(text).Contains("locations within 48 blocks");
        await Assert.That(text).Contains("team 'red' attacks");
        await Assert.That(text).Contains("team 'blue' defends");
        await Assert.That(text).Contains("ways in within 4 blocks of the box: 1, 3 wide at (55, 64, 1)");
    }
}
