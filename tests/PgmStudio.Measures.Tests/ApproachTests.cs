using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

/// <summary>The walks of two teams to one monument of the blue team, over ground whose standing course is 64.</summary>
public sealed class ApproachTests
{
    private const int Floor = 64;
    private static readonly PieceId Monument = new(PieceKinds.Destroyable, "east", 0);

    private static (Space Space, Sought Sought) Board(IEnumerable<Column> cells, Column goal, Func<Column, bool>? roofed = null, IEnumerable<BlockPlace>? walls = null, Func<Column, int>? height = null)
    {
        var world = new VoxelWorld();
        foreach (var (x, y, z) in walls ?? []) world.SetBlock(x, y, z, Blocks.Stone);
        var places = cells.Select(cell => new WalkPlace(cell.X, cell.Z, height?.Invoke(cell) ?? Floor)).ToHashSet();
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.Around(places.Select(place => (Column)place.Cell)),
            Clear: places.Where(place => roofed?.Invoke(place.Cell) == true).ToDictionary(place => place, _ => 3));
        var over = (height?.Invoke(goal) ?? Floor) + 2;
        var record = new WorldProvenance();
        record.Lay([goal], over, over + 1, Monument, StampParts.Body);
        var intent = new MapIntent
        {
            Spawns =
            [
                new SpawnIntent { Team = "red", X = 0.5, Z = 0.5, Height = new Height.Absolute(Floor), Stamp = new PieceId(PieceKinds.Spawn, "red", 0) },
                new SpawnIntent { Team = "blue", X = 30.5, Z = 0.5, Height = new Height.Absolute(Floor), Stamp = new PieceId(PieceKinds.Spawn, "blue", 0) },
            ],
            Destroyables = [new DestroyableIntent { Owner = "blue", Stamp = Monument }],
        };
        var space = new Space(record, world, ground, Standing: Standing.Stated(intent));
        return (space, Lookout.Of(space, new Subject(Monument, StampParts.Body))!);
    }

    private static IEnumerable<Column> Strip => new ColumnRect(0, 0, 61, 3).Cells().Select(cell => (Column)cell);

    private static IEnumerable<Column> Corner => new ColumnRect(0, 0, 41, 1).Cells().Concat(new ColumnRect(40, 1, 41, 41).Cells()).Select(cell => (Column)cell);

    private static IEnumerable<BlockPlace> Wall(int x) => new ColumnRect(x, -3, x + 1, 6).Box(Floor, Floor + 10).Blocks();

    private static Approach Walk((Space Space, Sought Sought) board, string team = "red", WalkAim aim = WalkAim.Reach) =>
        Lookout.Walked(board.Space, board.Sought, board.Space.Placed.Where(place => place.Word == PieceKinds.Spawn && place.Team == team), aim).Single();

    private static WayStations Met((Space Space, Sought Sought) board, Approach walk) => WayStations.Of(board.Space, board.Sought, walk.Places);

    [Test]
    public async Task An_open_goal_is_seen_from_the_start_and_only_the_other_team_approaches_it()
    {
        var board = Board(Strip, (60, 1));
        var walk = Walk(board);
        await Assert.That((walk.SeenAhead, walk.SeenAround)).IsEqualTo((0.0, 0.0));
        await Assert.That(walk.Length).IsBetween(58, 61);
        await Assert.That(Walk(board, "blue").Places[0].X).IsEqualTo(30);
        await Assert.That(Lookout.Approaches(board.Space, new Subject(Monument, StampParts.Body), PieceKinds.Spawn).Select(approach => approach.From.Team)).IsEquivalentTo(["red"]);
    }

    [Test]
    public async Task A_wall_half_way_hides_the_goal_until_the_walk_is_through_it()
    {
        var walk = Walk(Board(Strip, (60, 1), walls: Wall(30)));
        await Assert.That(walk.SeenAround!.Value).IsBetween(0.45, 0.55);
        await Assert.That(walk.Hiders).IsNotEmpty();
        await Assert.That(walk.Hiders.All(block => block.X == 30)).IsTrue();
    }

    [Test]
    public async Task A_goal_off_to_the_side_is_seen_turning_round_before_it_is_seen_ahead()
    {
        var walk = Walk(Board(Corner, (40, 40)));
        await Assert.That(walk.SeenAround).IsEqualTo(0.0);
        await Assert.That(walk.SeenAhead!.Value).IsGreaterThan(0.4);
    }

    [Test]
    public async Task The_stations_of_a_walk_agree_with_its_numbers()
    {
        var board = Board(Corner, (40, 40), roofed: cell => cell.X >= 35, walls: [(30, Floor + 1, 0), (30, Floor + 2, 0)]);
        var walk = Walk(board);
        var stations = Met(board, walk).Each;
        await Assert.That(stations.Select(station => station.Glance.Place).SequenceEqual(walk.Places)).IsTrue();
        await Assert.That(stations[^1].Glance.Along).IsEqualTo(1.0);
        await Assert.That(stations.First(station => station.Glance.Ahead).Glance.Along).IsEqualTo(walk.SeenAhead!.Value);
        await Assert.That(stations.First(station => station.Glance.Blocker is null).Glance.Along).IsEqualTo(walk.SeenAround!.Value);
        await Assert.That(stations.Where(station => station.Glance.Ahead).All(station => station.Glance.Blocker is null)).IsTrue();
        await Assert.That(stations.All(station => station.Roofed == station.Glance.Place.X >= 35)).IsTrue();
    }

    [Test]
    public async Task A_roof_over_the_goal_end_is_counted_and_passed_under_once()
    {
        var board = Board(Strip, (60, 1), roofed: cell => cell.X >= 40);
        var met = Met(board, Walk(board));
        await Assert.That(met.SkySwitches).IsEqualTo(1);
        await Assert.That(met.Roofed).IsBetween(0.3, 0.4);
        await Assert.That(board.Sought.Outlook.SkyWalk).IsEqualTo(20);
    }

    [Test]
    public async Task A_way_through_a_corridor_is_more_crowded_than_one_across_open_ground()
    {
        var open = Board(Strip, (60, 1));
        var walled = Board(Strip, (60, 1), walls: new ColumnRect(6, 4, 35, 5).Box(Floor, Floor + 5).Blocks());
        await Assert.That(Met(open, Walk(open)).Crowded).IsEqualTo(0.0);
        var met = Met(walled, Walk(walled));
        await Assert.That(met.Crowded).IsGreaterThan(0.02);
        await Assert.That(met.MostCrowded.Glance.Place.X).IsBetween(6, 34);
    }

    [Test]
    public async Task The_walk_placing_fewest_blocks_takes_the_ramp_where_the_shortest_builds_up_a_cliff()
    {
        int Height(Column cell) => cell.Z <= 2 ? (cell.X <= 30 ? Floor : Floor + 6) : cell.Z >= 10 ? Floor + Math.Clamp(cell.X - 25, 0, 6) : cell.X <= 2 ? Floor : Floor + 6;
        var cells = new ColumnRect(0, 0, 61, 13).Cells().Select(cell => (Column)cell).Where(cell => cell.Z is <= 2 or >= 10 || cell.X is <= 2 or >= 58);
        var board = Board(cells, (60, 1), height: Height);
        var (shortest, fewest) = (Walk(board, aim: WalkAim.Travel), Walk(board));
        static int Steepest(Approach walk) => walk.Places.Zip(walk.Places.Skip(1), (one, next) => next.Y - one.Y).Max();
        await Assert.That(Steepest(shortest)).IsEqualTo(6);
        await Assert.That(Steepest(fewest)).IsLessThanOrEqualTo(Step.MaxWalk);
        await Assert.That(fewest.Length).IsGreaterThan(shortest.Length);
    }
}
