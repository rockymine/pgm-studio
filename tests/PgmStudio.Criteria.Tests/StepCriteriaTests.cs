using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>A strip 41 columns long and 5 wide: red spawns at x 0, blue's wool stands at x 40, and a shape covers the columns x 10 to 19.</summary>
public sealed class StepCriteriaTests
{
    private static readonly PieceId Shape = new(PieceKinds.Shape, "ramp", 0);

    private static List<Judgement> Judge(Criterion criterion, Func<int, int, int?> height, bool lift = false, Func<int, bool>? bridged = null, int spawnRoom = 1,
        PieceId? shape = null, Func<int, bool>? covers = null, PieceId? around = null)
    {
        var (places, bridges) = (new HashSet<WalkPlace>(), new HashSet<WalkPlace>());
        var (laid, land) = (new Dictionary<Column, CourseSet>(), new Dictionary<Column, CourseSet>());
        for (var x = 0; x <= 40; x++)
            for (var z = 0; z <= 4; z++)
            {
                if (height(x, z) is not { } y) continue;
                (bridged?.Invoke(x) == true ? bridges : places).Add(new WalkPlace(x, z, y));
                (x is >= 10 and < 20 && covers?.Invoke(z) != false ? laid : land)[(x, z)] = CourseSet.Span(0, y - 1);
            }
        var record = new WorldProvenance();
        record.AddStep(new BuildStep(BuildStages.Ground, "lay", shape ?? Shape) { Laid = [new StepPart(null, laid)] });
        if (shape is not null) record.AddStep(new BuildStep(BuildStages.Ground, "lay", around ?? Shape) { Laid = [new StepPart(null, land)] });
        record.AddStep(new BuildStep(BuildStages.GamePieces, "stamp", record.Housed(new PieceId(PieceKinds.Spawn, "0", 0)))
        {
            Laid = [new StepPart(null, Columns.Of(ColumnRect.FromSize(0, 0, spawnRoom, 5)).ToDictionary(cell => new Column(cell.X, cell.Z), _ => CourseSet.Span(9, 9)))],
        });
        var intent = new MapIntent
        {
            Spawns = [new SpawnIntent { Team = "red", Stamp = new PieceId(PieceKinds.Spawn, "0", 0), Point = new Pt(0.5, 10, 2.5) }],
            Wools = [new WoolIntent { Owner = "blue", Color = "blue", Stamp = new PieceId(PieceKinds.WoolRoom, "0", 0), Spawn = new Pt(40.5, height(40, 2)!.Value, 2.5) }],
        };
        var ground = new WalkGround(places, bridges, ColumnRect.FromSize(0, 0, 41, 5),
            Lifts: lift ? places.Where(place => place.X == 19).ToDictionary(place => place.Cell, _ => new[] { new WalkLift(10, 30) }) : null);
        var plate = Columns.Of(ColumnRect.FromSize(10, 0, 10, 5));
        return Failing.Of(new Space(record, Ground: ground, Standing: Standing.Stated(intent),
            Regions: new Dictionary<string, Columns> { [PlayRegions.EntryPlate] = plate }), [criterion]).ToList();
    }

    [Test]
    public async Task A_cliff_across_every_way_is_reported_with_its_height_and_is_no_verdict()
    {
        var step = Judge(StepCriteria.WayStepsWalked, (x, _) => x < 20 ? 10 : 14).Single();

        await Assert.That(step.Criterion.Verdict).IsNull();
        await Assert.That(step.Measured).IsEqualTo(4);
        await Assert.That(step.Where.Select(block => block.Y)).IsEquivalentTo([9, 13]);
    }

    [Test]
    public async Task A_cliff_with_a_stair_beside_it_is_walked_round()
    {
        await Assert.That(Judge(StepCriteria.WayStepsWalked, (x, z) => z == 0 ? Math.Clamp(x - 8, 10, 14) : x < 20 ? 10 : 14)).IsEmpty();
    }

    [Test]
    public async Task A_step_onto_a_bridge_or_off_a_ladder_is_none()
    {
        await Assert.That(Judge(StepCriteria.WayStepsWalked, (x, _) => x < 20 ? 10 : 14, bridged: x => x == 20)).IsEmpty();
        await Assert.That(Judge(StepCriteria.WayStepsWalked, (x, _) => x < 20 ? 10 : 14, lift: true)).IsEmpty();
    }

    [Test]
    [Arguments(19, 0)]
    [Arguments(20, 0)]
    [Arguments(16, 1)]
    public async Task A_ramp_arrives_where_the_ground_past_its_top_is_within_a_block(int past, int faults)
    {
        await Assert.That(Judge(StepCriteria.FlightArrives, (x, _) => x < 10 ? 10 : x < 20 ? x : past).Count).IsEqualTo(faults);
    }

    [Test]
    public async Task A_level_shape_has_no_ends()
    {
        await Assert.That(Judge(StepCriteria.FlightArrives, (x, _) => x is >= 10 and < 20 ? 15 : 10)).IsEmpty();
    }

    [Test]
    public async Task An_entry_plate_names_the_highest_step_beside_it_and_a_plate_over_the_void_its_ground()
    {
        await Assert.That(Judge(StepCriteria.EntryPlateLevel, (_, _) => 10)).IsEmpty();
        await Assert.That(Judge(StepCriteria.EntryPlateLevel, (x, _) => x < 10 ? 12 : x < 20 ? 10 : 15).Single().Measured).IsEqualTo(5);
        await Assert.That(Judge(StepCriteria.EntryPlateLevel, (x, _) => x is >= 10 and < 20 ? null : 10).Single().Says).IsEqualTo("no ground");
    }

    /// <summary>The share of higher sides each complaint measures for an object's floor over x 10 to 19, z 1 to 3, in ground at y 10.</summary>
    private static List<double?> Sunk(int floor, Func<int, int, int>? ground = null, PieceId? around = null) =>
        [.. Judge(StepCriteria.FloorNotSunk, (x, z) => x is >= 10 and < 20 && z is > 0 and < 4 ? floor : ground?.Invoke(x, z) ?? 10,
            shape: new PieceId(PieceKinds.Object, "keep", 0), covers: z => z is > 0 and < 4, around: around).Select(fault => fault.Measured)];

    [Test]
    [Arguments(9, 1)]
    [Arguments(10, 0)]
    [Arguments(11, 0)]
    public async Task A_floor_with_higher_ground_all_round_is_named_and_a_level_or_raised_one_is_not(int floor, int faults) =>
        await Assert.That(Sunk(floor).Count).IsEqualTo(faults);

    [Test]
    [Arguments(15, 0)]
    [Arguments(17, 1)]
    public async Task A_floor_on_a_slope_is_named_where_more_than_half_of_its_sides_are_higher(int level, int faults) =>
        await Assert.That(Sunk(10, (x, _) => x < level && x > 0 ? 11 : 10).Count).IsEqualTo(faults);

    [Test]
    public async Task A_painted_road_beside_a_floor_counts_as_ground() =>
        await Assert.That(Sunk(9, around: new PieceId(PieceKinds.Stroke, "road", 0))).IsEquivalentTo([(double?)1]);

    [Test]
    public async Task A_side_two_blocks_higher_is_no_step_and_is_left_out() =>
        await Assert.That(Sunk(10, (_, z) => z == 0 ? 12 : 10)).IsEmpty();

    [Test]
    public async Task A_sunk_floor_no_way_crosses_is_not_named() =>
        await Assert.That(Judge(StepCriteria.FloorNotSunk, (x, z) => x is >= 10 and < 20 && z == 0 ? 9 : 10,
            shape: new PieceId(PieceKinds.Object, "keep", 0), covers: z => z == 0)).IsEmpty();

    [Test]
    [Arguments(11, 0)]
    [Arguments(12, 2)]
    [Arguments(7, 3)]
    public async Task A_spawn_whose_every_way_out_steps_too_far_names_the_lowest_step(int door, int step)
    {
        var faults = Judge(StepCriteria.SpawnExitWalked, (x, z) => x < 10 ? 10 : z == 0 ? door : 20, spawnRoom: 10);

        await Assert.That(faults.Select(fault => fault.Measured)).IsEquivalentTo(step == 0 ? Array.Empty<double?>() : [step]);
    }

    /// <summary>Land 13 wide with a room at x 0 to 4 whose door at x 4 leads east; the land is at 10 until <paramref name="height"/> says other.</summary>
    private static IReadOnlyList<Judgement> Doors(Criterion criterion, Func<int, int, int?> height, int clear = int.MaxValue)
    {
        var record = Room();
        var places = new HashSet<WalkPlace> { new(4, 2, 10) };
        for (var x = 4; x <= 40; x++)
            for (var z = -4; z <= 8; z++)
                if ((x > 4 || z is < 0 or > 4) && height(x - 4, z) is { } y) places.Add(new WalkPlace(x, z, y));
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), new ColumnRect(0, -4, 41, 9), Clear: places.ToDictionary(place => place, _ => clear));
        return [.. Failing.Of(new Space(record, Ground: ground), [criterion])];
    }

    private static WorldProvenance Room()
    {
        var room = new PieceId(PieceKinds.WoolRoom, "wool", 0);
        var record = new WorldProvenance();
        record.LayRect(0, 0, 4, 4, 13, 13, room, StampParts.HouseRing[0]);
        record.LayRect(0, 0, 4, 0, 10, 12, room, StampParts.HouseRing[0]);
        record.LayRect(0, 4, 4, 4, 10, 12, room, StampParts.HouseRing[0]);
        record.LayRect(0, 1, 0, 3, 10, 12, room, StampParts.HouseRing[0]);
        record.LayRect(4, 1, 4, 3, 10, 12, room, StampParts.HouseRing[0]);
        record.Clear([(4, 2)], 10, 12, room, StampParts.HouseDoor);
        return record;
    }

    private static async Task Measured(IReadOnlyList<Judgement> faults, int named) =>
        await Assert.That(faults.Select(fault => fault.Measured)).IsEquivalentTo(named == 0 ? Array.Empty<double?>() : [named]);

    [Test]
    [Arguments(2, 4, 4)]
    [Arguments(10, 2, 2)]
    [Arguments(11, 4, 0)]
    [Arguments(5, 1, 0)]
    public async Task A_wall_across_the_way_within_ten_blocks_of_a_door_is_named(int at, int high, int named) =>
        await Measured(Doors(StepCriteria.DoorOffWall, (ahead, _) => ahead < at ? 10 : 10 + high), named);

    [Test]
    public async Task A_wall_a_player_cannot_climb_under_a_roof_is_named_by_its_lowest_step() =>
        await Measured(Doors(StepCriteria.DoorOffWall, (ahead, z) => ahead < 2 ? 10 : z == 2 ? 16 : 17, clear: 3), 6);

    [Test]
    public async Task A_wall_with_a_way_past_it_a_drop_and_the_void_are_no_wall()
    {
        await Measured(Doors(StepCriteria.DoorOffWall, (ahead, z) => ahead is > 3 and < 6 && z < 8 ? 14 : 10), 0);
        await Measured(Doors(StepCriteria.DoorOffWall, (ahead, _) => ahead < 4 ? 10 : 2), 0);
        await Measured(Doors(StepCriteria.DoorOffWall, (ahead, _) => ahead < 4 ? 10 : null), 0);
    }

    [Test]
    [Arguments(1, 0)]
    [Arguments(3, 2)]
    [Arguments(4, null)]
    public async Task A_stair_starts_after_three_level_blocks(int first, int? level) =>
        await Assert.That(Doors(StepCriteria.DoorLevel, (ahead, _) => ahead < first ? 10 : 11 + ahead - first).Select(fault => fault.Measured))
            .IsEquivalentTo(level is { } blocks ? [blocks] : Array.Empty<double?>());

    [Test]
    public async Task A_stair_right_at_a_door_is_told_with_the_side_and_both_heights() =>
        await Assert.That(Doors(StepCriteria.DoorLevel, (ahead, _) => ahead < 2 ? 10 : 11).Single().Says)
            .StartsWith("1 level block lies between its east door and a step up, where the ground outside is higher, y 10 over y 9");

    [Test]
    public async Task The_strip_before_a_door_is_told_with_its_door_and_its_reach()
    {
        var strip = Columns.Of([ColumnRect.FromLast(5, 0, 14, 4)]);
        await Assert.That(RoomFloor.ApproachAt(Room(), strip, new Column(5, 0))).IsEqualTo("the strip before the east door of house:woolRoom:wool#0 reaches 10 blocks out");
        await Assert.That(RoomFloor.ApproachAt(Room(), strip, new Column(15, 2))).IsNull();
    }
}
