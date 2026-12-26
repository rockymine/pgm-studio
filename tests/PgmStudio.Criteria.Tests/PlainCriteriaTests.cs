using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>Sizes, heights, slopes and mirror images of built pieces against their limits.</summary>
public sealed class PlainCriteriaTests
{
    private static readonly PieceId Room = new(PieceKinds.WoolRoom, "red", 0);
    private static readonly PieceId Wall = new(PieceKinds.Wall, "w", 0);

    private static async Task Fails(Space space, Criterion criterion, params PieceId[] pieces) =>
        await Assert.That(Failing.Of(space, criterion).Select(fault => fault.Subject.Piece)).IsEquivalentTo(pieces.Select(piece => (PieceId?)piece));

    private static WorldProvenance Field(int top = 9)
    {
        var record = new WorldProvenance();
        record.LayRect(-20, -20, 40, 40, 0, top);
        return record;
    }

    private static Standing Ceiling(int maxHeight) => Standing.Stated(new MapIntent { Build = new BuildIntent { MaxHeight = maxHeight } });

    private static Dictionary<Column, int> Ground(Func<int, int> topAt) =>
        ColumnRect.FromSize(-20, -20, 61, 61).Cells().ToDictionary(cell => new Column(cell.X, cell.Z), cell => topAt(cell.X));

    [Test]
    [Arguments(40, false)]
    [Arguments(41, true)]
    public async Task A_cloud_and_a_marker_lie_over_the_build_ceiling(int floor, bool holds)
    {
        var (cloud, marker) = (new PieceId(PieceKinds.Cloud, "puff", 0), new PieceId(PieceKinds.Marker, "m", 0));
        var record = Field();
        record.LayRect(0, 0, 4, 4, floor, floor + 2, cloud);
        record.LayRect(10, 0, 12, 4, floor, floor + 2, marker);
        var space = new Space(record, Standing: Ceiling(40));

        await Fails(space, HeightCriteria.CloudOverCeiling, holds ? [] : [cloud]);
        await Fails(space, HeightCriteria.MarkerOverCeiling, holds ? [] : [marker]);
    }

    [Test]
    [Arguments(28, false)]
    [Arguments(29, true)]
    [Arguments(39, true)]
    [Arguments(40, false)]
    [Arguments(null, true)]
    public async Task A_stated_build_ceiling_lies_20_to_30_blocks_over_the_mean_ground(int? stated, bool holds)
    {
        var standing = new Standing(new MapIntent { Build = new BuildIntent { MaxHeight = stated } }, new WorldProvenance()) { MeasuredCeiling = 9 + BuildCeiling.OverGround };

        await Assert.That(Failing.Of(new Space(Field(), Standing: standing), HeightCriteria.CeilingNearGround).Count == 0).IsEqualTo(holds);
    }

    [Test]
    [Arguments(14, false)]
    [Arguments(13, true)]
    public async Task An_approach_wall_stands_at_most_four_blocks_over_the_ground_beside_it(int top, bool holds)
    {
        var record = Field();
        record.LayRect(0, 0, 9, 1, 10, top, Wall);

        await Fails(new Space(record), HeightCriteria.WallNotTooHigh, holds ? [] : [Wall]);
    }

    [Test]
    [Arguments(23, false)]
    [Arguments(24, true)]
    public async Task An_approach_wall_under_a_roof_has_fifteen_blocks_of_air(int roof, bool holds)
    {
        var record = Field(top: 5);
        record.LayRect(0, 0, 9, 1, 6, 8, Wall);
        record.LayRect(0, 0, 0, 0, roof, roof + 4, new PieceId(PieceKinds.Object, "roof", 0));

        await Fails(new Space(record), WallCriteria.WallHasAirOver, holds ? [] : [Wall]);
    }

    [Test]
    public async Task A_tree_over_an_approach_wall_is_not_its_roof()
    {
        var record = Field(top: 5);
        record.LayRect(0, 0, 9, 1, 6, 8, Wall);
        record.LayRect(0, 0, 0, 0, 12, 14, new PieceId(PieceKinds.Tree, "oak", 0));

        await Fails(new Space(record), WallCriteria.WallHasAirOver);
    }

    [Test]
    [Arguments(8, false)]
    [Arguments(9, true)]
    public async Task An_approach_wall_keeps_a_wool_room_ten_blocks_away(int between, bool holds)
    {
        var record = Field();
        record.LayRect(0, 0, 5, 5, 10, 14, Room);
        record.LayRect(6 + between, 0, 6 + between, 5, 10, 12, Wall);

        await Fails(new Space(record), WallCriteria.WallBackFromWoolRoom, holds ? [] : [Wall]);
    }

    [Test]
    [Arguments(7, false)]
    [Arguments(8, true)]
    public async Task A_wool_room_stands_one_block_over_the_ground_beside_it_and_a_finding_suggests_nothing(int beside, bool holds)
    {
        var lower = new WorldProvenance();
        lower.LayRect(-20, -20, 5, 40, 0, 9);
        lower.LayRect(6, -20, 40, 40, 0, beside);
        lower.Lay(ColumnRect.FromSize(0, 0, 6, 6).Cells().Select(cell => new Column(cell.X, cell.Z)), 0, 9, Room, StampParts.HouseFoundation);

        var faults = Failing.Of(new Space(lower), HeightCriteria.WoolRoomLevelWithGround);

        await Assert.That(faults.Count).IsEqualTo(holds ? 0 : 1);
        if (!holds) await Assert.That(faults[0].Raised().Message).EndsWith("No suggestion.");
    }

    [Test]
    public async Task A_wool_room_at_the_rim_of_the_ground_has_no_ground_beside_it_to_stand_over()
    {
        var record = new WorldProvenance();
        record.Lay(ColumnRect.FromSize(0, 0, 6, 6).Cells().Select(cell => new Column(cell.X, cell.Z)), 0, 9, Room, StampParts.HouseFoundation);

        await Fails(new Space(record), HeightCriteria.WoolRoomLevelWithGround);
    }

    [Test]
    [Arguments(3, false)]
    [Arguments(2, true)]
    public async Task A_fluid_two_deep_cuts_a_bank_of_two_blocks_at_most(int bank, bool holds)
    {
        var stream = new PieceId(PieceKinds.Fluid, "beck", 0);
        var record = Field();
        record.LayRect(0, 0, 0, 5, 10, 9 + bank);
        var bed = Enumerable.Range(0, 6).Select(z => new Column(0, z)).ToList();
        record.AddStep(new BuildStep(BuildStages.Fluids, BuildOperations.Change, stream)
        {
            Removed = [new StepPart(null, bed.ToDictionary(cell => cell, _ => CourseSet.Span(8, 9 + bank)))],
            Laid = [new StepPart(null, bed.ToDictionary(cell => cell, _ => CourseSet.Span(8, 9)))],
        });

        await Fails(new Space(record), HeightCriteria.BankNotTooHigh, holds ? [] : [stream]);
    }

    [Test]
    public async Task A_goal_ends_under_the_ceiling_and_keeps_its_stated_air()
    {
        var monument = new PieceId(PieceKinds.Destroyable, "m", 0);
        var world = new VoxelWorld();
        var record = Field();
        foreach (var cell in ColumnRect.FromSize(-20, -20, 61, 61).Cells()) world.SetBlock(cell.X, 9, cell.Z, Blocks.Stone);
        record.LayRect(0, 0, 0, 0, 13, 15, monument, StampParts.Body);
        Space With(int ceiling, int wanted) => new(record, world, Standing: Standing.Stated(new MapIntent
        {
            Build = new BuildIntent { MaxHeight = ceiling }, Destroyables = [new DestroyableIntent { Id = "m", Stamp = monument, Height = new Height.Area(wanted) }],
        }));

        await Assert.That(Failing.Of(With(15, 3), HeightCriteria.GoalUnderCeiling, HeightCriteria.GoalRaisedAsStated)).IsEmpty();
        await Assert.That(Failing.Of(With(14, 3), HeightCriteria.GoalUnderCeiling).Count).IsEqualTo(1);
        await Assert.That(Failing.Of(With(15, 4), HeightCriteria.GoalRaisedAsStated).Count).IsEqualTo(1);
    }

    [Test]
    [Arguments(Blocks.DeadBush, true)]
    [Arguments(Blocks.SnowLayer, true)]
    [Arguments(Blocks.Chest, true)]
    [Arguments(Blocks.Log, false)]
    [Arguments(Blocks.StationaryWater, false)]
    [Arguments(Blocks.Vine, false)]
    [Arguments(Blocks.Ladder, false)]
    public async Task Ground_cover_and_a_chest_under_a_goal_count_as_air(int standing, bool holds)
    {
        var monument = new PieceId(PieceKinds.Destroyable, "m", 0);
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        world.SetBlock(0, 9, 0, Blocks.Stone);
        world.SetBlock(0, 10, 0, standing);
        record.LayRect(0, 0, 0, 0, 13, 15, monument, StampParts.Body);
        var stated = Standing.Stated(new MapIntent { Destroyables = [new DestroyableIntent { Id = "m", Stamp = monument, Height = new Height.Area(3) }] });

        await Assert.That(Failing.Of(new Space(record, world, Standing: stated), HeightCriteria.GoalRaisedAsStated).Count == 0).IsEqualTo(holds);
    }

    [Test]
    [Arguments(5, true)]
    [Arguments(6, false)]
    public async Task The_air_under_a_goal_over_the_void_counts_the_lowest_course(int wanted, bool holds)
    {
        var monument = new PieceId(PieceKinds.Destroyable, "m", 0);
        var record = new WorldProvenance();
        record.LayRect(0, 0, 0, 0, 5, 7, monument, StampParts.Body);
        var stated = Standing.Stated(new MapIntent { Destroyables = [new DestroyableIntent { Id = "m", Stamp = monument, Height = new Height.Area(wanted) }] });

        await Assert.That(Failing.Of(new Space(record, new VoxelWorld(), Standing: stated), HeightCriteria.GoalRaisedAsStated).Count == 0).IsEqualTo(holds);
    }

    [Test]
    [Arguments(1, true)]
    [Arguments(2, false)]
    public async Task A_boulder_is_placed_on_ground_of_forty_five_degrees_at_most(int rise, bool holds)
    {
        var site = new StatedRect(LayoutRoles.BoulderSite, ColumnRect.FromSize(0, 0, 1, 1), Name: "rock");
        var space = new Space(new WorldProvenance(), Surface: Ground(x => 60 + x * rise), Layout: new StatedLayout([site]));

        var faults = Failing.Of(space, SlopeCriteria.BoulderOffSteepGround);

        await Assert.That(faults.Count).IsEqualTo(holds ? 0 : 1);
        if (!holds) await Assert.That(faults[0].Raised(stands: false).Severity).IsEqualTo(Severity.Decline);
    }

    [Test]
    [Arguments(4, false)]
    [Arguments(5, true)]
    public async Task A_house_is_stated_five_blocks_across_at_least(int across, bool holds)
    {
        var plan = new StatedRect(LayoutRoles.HousePlan, ColumnRect.FromSize(0, 0, 9, across), Name: "mill");

        await Assert.That(Failing.Of(new Space(new WorldProvenance(), Layout: new StatedLayout([plan])), SizeCriteria.HouseWideEnough).Count).IsEqualTo(holds ? 0 : 1);
    }

    [Test]
    public async Task A_shape_without_a_copy_at_its_image_is_reported()
    {
        var (alone, own, first, second) = (new PieceId(PieceKinds.Shape, "alone", 0), new PieceId(PieceKinds.Shape, "own", 0),
            new PieceId(PieceKinds.Shape, "pair", 0), new PieceId(PieceKinds.Shape, "pair", 1));
        var record = new WorldProvenance();
        record.LayRect(10, 0, 14, 4, 0, 9, alone);
        record.LayRect(-3, 10, 2, 14, 0, 9, own);
        record.LayRect(10, 20, 14, 24, 0, 9, first);
        record.LayRect(-15, 20, -11, 24, 0, 9, second);
        record.LayRect(10, 30, 14, 34, 0, 9, new PieceId(PieceKinds.Shape, "drawn over", 0));
        record.LayRect(-15, 30, -11, 34, 0, 9, new PieceId(PieceKinds.Shape, "on top", 0));

        var faults = Failing.Of(new Space(record, Mirror: new Fold(FoldMode.MirrorX)), SymmetryCriteria.ShapeMirrored);

        await Assert.That(faults.Select(fault => fault.Subject.Piece)).IsEquivalentTo([(PieceId?)alone]);
        await Assert.That(faults[0].Raised().Severity).IsNull();
        await Assert.That(Failing.Of(new Space(record), SymmetryCriteria.ShapeMirrored)).IsEmpty();
    }

    [Test]
    public async Task A_piece_on_the_bottom_of_the_world_without_ground_under_any_column_fails()
    {
        var (lost, landed) = (new PieceId(PieceKinds.Object, "lost", 0), new PieceId(PieceKinds.Object, "landed", 0));
        var record = new WorldProvenance();
        record.LayRect(60, 0, 64, 4, 0, 5, lost);
        record.LayRect(38, 0, 44, 4, 0, 5, landed);

        await Fails(new Space(record, Surface: Ground(_ => 9)), PieceCriteria.PieceOnGround, lost);
    }

    [Test]
    public async Task A_road_ends_at_a_house_a_road_a_cave_mouth_or_the_void()
    {
        var (good, joins, bad) = (new PieceId(PieceKinds.Stroke, "good", 0), new PieceId(PieceKinds.Stroke, "joins", 0), new PieceId(PieceKinds.Stroke, "bad", 0));
        var record = Field(top: 8);
        record.LayRect(0, 0, 4, 4, 9, 12, new PieceId(PieceKinds.House, "h", 0));
        record.LayRect(-10, 0, -10, 0, 9, 12, Wall);
        foreach (var (carve, cell, floor, top) in new[] { ("mouth", (0, 20), 4, 8), ("tunnel", (10, 20), 2, 4) })
            record.AddStep(new BuildStep(BuildStages.Caves, BuildOperations.Change, new PieceId(PieceKinds.Carve, carve, 0))
                { Removed = [new StepPart(null, new Dictionary<Column, CourseSet> { [cell] = CourseSet.Span(floor, top) })] });
        record.Road(good, [(2, 2), (12, 1), (40, 5)], 8);
        record.Road(joins, [(0, 20), (12, 0)], 8);
        record.Road(bad, [(10, 20), (-10, 0)], 8);

        var faults = Failing.Of(new Space(record, new VoxelWorld(), Surface: Ground(_ => 9)), PathCriteria.RoadEndsAtPlace);

        await Assert.That(faults.Select(fault => fault.Subject.Piece)).IsEquivalentTo([(PieceId?)bad]);
        await Assert.That(faults[0].Where.Select(block => (block.X, block.Z))).IsEquivalentTo([(10, 20), (-10, 0)]);
    }

    /// <summary>The paving at an end touches a place side to side, and short of one the nearest is named.</summary>
    [Test]
    [Arguments(PieceKinds.ControlPoint, StampParts.Pad, 3, 0, 0)]
    [Arguments(PieceKinds.ControlPoint, StampParts.Pad, 3, 3, 1)]
    [Arguments(PieceKinds.ControlPoint, StampParts.Pad, 4, 0, 1)]
    [Arguments(PieceKinds.ControlPoint, StampParts.Pad, 6, 0, 3)]
    [Arguments(PieceKinds.Object, StampParts.Door, 3, 0, 0)]
    [Arguments(PieceKinds.Object, "wall", 3, 0, 20)]
    public async Task The_paving_of_a_road_touches_a_pad_or_the_door_of_a_recipe(string kind, string part, int x, int z, int gap)
    {
        var (road, place) = (new PieceId(PieceKinds.Stroke, "road", 0), new PieceId(kind, "p", 0));
        var record = Field(top: 8);
        record.LayRect(-2, -2, 2, 2, 8, 9, place, part);
        record.Road(road, [(40, 5), (x, z)], 8);

        var faults = Failing.Of(new Space(record, new VoxelWorld(), Surface: Ground(_ => 9)), PathCriteria.RoadEndsAtPlace);

        await Assert.That(faults.Select(fault => fault.Measured)).IsEquivalentTo(gap == 0 ? new double?[0] : [gap]);
        if (gap > 0 && kind == PieceKinds.ControlPoint)
            await Assert.That(faults[0].Raised().Message).Contains($"short of {place.Stated} at (2, ").And.Contains("a road ends at house, spawn");
    }

    /// <summary>A road ends at the ground of a room without a building, and at the walls of one that has them.</summary>
    [Test]
    [Arguments(5, false, 0)]
    [Arguments(6, false, 1)]
    [Arguments(5, true, 2)]
    public async Task A_road_ends_at_the_ground_of_an_open_room_and_at_the_walls_of_a_built_one(int from, bool walled, int gap)
    {
        var spawn = new SpawnIntent { Team = "red", Point = new Pt(0.5, 10, 0.5), Protection = [(Rectangle)ColumnRect.FromSize(-4, -4, 9, 9)] };
        var intent = new MapIntent { Spawns = [spawn] }.Played();
        var room = intent.Spawns[0].Stamp.For(PieceKinds.House);
        var (road, pad) = (new PieceId(PieceKinds.Stroke, "road", 0), new PieceId(PieceKinds.SpawnPoint, room.Unit, room.Image));
        var record = Field(top: 8);
        record.List(new Piece(room, new Placement(new Frame(new Column(0, 0)), Height.OnGround), Use: PieceKinds.Spawn));
        record.List(new Piece(pad, new Placement(new Frame(new Column(0, 0)), Height.OnGround), room));
        record.LayRect(-1, -1, 1, 1, 9, 9, pad, StampParts.Pad);
        if (walled) record.LayRect(-2, -2, 2, 2, 9, 12, room, StampParts.House);
        record.Road(road, [(40, 0), (from, 0)], 8);

        var ends = EndsOfLine.Of(new Space(record, new VoxelWorld(), Standing: new Standing(intent, record), Surface: Ground(_ => 9)), new Subject(road), PathCriteria.RoadEndsAtPlace.Against!)!;

        await Assert.That(ends.Where(end => end.Place == room.Stated).Select(end => end.Gap)).Contains(gap);
    }

    /// <summary>A road meets another by its band, and runs short of the void one column before the edge.</summary>
    [Test]
    [Arguments(14, 40, true)]
    [Arguments(15, 40, false)]
    [Arguments(14, 39, false)]
    public async Task A_road_meets_the_band_of_another_and_the_edge_of_the_land(int from, int to, bool holds)
    {
        var (road, other) = (new PieceId(PieceKinds.Stroke, "road", 0), new PieceId(PieceKinds.Stroke, "other", 0));
        var record = Field(top: 8);
        record.Stroke(other, [(12, -20), (12, 40)]);
        record.LayRect(11, -20, 13, 40, 8, 8, other, StampParts.Paving);
        record.Stroke(road, [(from, 5), (to, 5)]);
        record.LayRect(from, 4, to, 6, 8, 8, road, StampParts.Paving);

        await Fails(new Space(record, new VoxelWorld(), Surface: Ground(_ => 9)), PathCriteria.RoadEndsAtPlace, holds ? [] : [road]);
    }

    [Test]
    [Arguments(6, true)]
    [Arguments(5, true)]
    [Arguments(4, false)]
    public async Task A_road_meets_another_by_half_its_width_and_not_by_a_corner(int lastRow, bool holds)
    {
        var (road, other) = (new PieceId(PieceKinds.Stroke, "road", 0), new PieceId(PieceKinds.Stroke, "other", 0));
        var record = Field(top: 8);
        record.Stroke(other, [(12, -40), (12, lastRow)]);
        record.LayRect(11, -40, 13, lastRow, 8, 8, other, StampParts.Paving);
        record.Stroke(road, [(14, 5), (40, 5)]);
        record.LayRect(14, 4, 40, 6, 8, 8, road, StampParts.Paving);

        var ends = EndsOfLine.Of(new Space(record, new VoxelWorld(), Surface: Ground(_ => 9)), new Subject(road), PathCriteria.RoadEndsAtPlace.Against!)!;

        await Assert.That(ends[0].Gap == 0).IsEqualTo(holds);
    }

    [Test]
    [Arguments(41, true)]
    [Arguments(60, false)]
    public async Task The_void_ends_a_road_where_a_build_zone_begins_and_nowhere_else(int zoneFrom, bool holds)
    {
        var road = new PieceId(PieceKinds.Stroke, "road", 0);
        var record = Field(top: 8);
        record.Stroke(road, [(20, 5), (40, 5)]);
        record.LayRect(20, 4, 40, 6, 8, 8, road, StampParts.Paving);
        var intent = new MapIntent { Build = new BuildIntent { Mode = BuildModes.Void, Areas = [PieceArea.Rectangle(zoneFrom, 0, zoneFrom + 10, 10)] } };

        var ends = EndsOfLine.Of(new Space(record, new VoxelWorld(), Standing: new Standing(intent, record), Surface: Ground(_ => 9)), new Subject(road), PathCriteria.RoadEndsAtPlace.Against!)!;

        await Assert.That(ends.Any(end => end.Gap == 0)).IsEqualTo(holds);
    }

    [Test]
    public async Task A_sliver_of_a_road_at_its_end_is_held_to_the_width_of_the_whole_road()
    {
        var (road, other) = (new PieceId(PieceKinds.Stroke, "road", 0), new PieceId(PieceKinds.Stroke, "other", 0));
        var record = Field(top: 8);
        record.Stroke(other, [(12, -40), (12, 5)]);
        record.LayRect(11, -40, 13, 5, 8, 8, other, StampParts.Paving);
        record.Stroke(road, [(14, 5), (40, 5)]);
        record.LayRect(18, 3, 40, 7, 8, 8, road, StampParts.Paving);
        record.LayRect(14, 5, 17, 5, 8, 8, road, StampParts.Paving);

        var ends = EndsOfLine.Of(new Space(record, new VoxelWorld(), Surface: Ground(_ => 9)), new Subject(road), PathCriteria.RoadEndsAtPlace.Against!)!;

        await Assert.That(ends[0].Gap > 0).IsTrue();
    }

    [Test]
    [Arguments(PieceKinds.House)]
    [Arguments(PieceKinds.Spawn)]
    [Arguments(PieceKinds.WoolRoom)]
    public async Task A_house_of_any_use_near_a_goal_is_reported(string stated)
    {
        var record = Field();
        record.LayRect(20, 20, 24, 24, 10, 14, new PieceId(stated, "mill", 0));
        var goals = new[] { PlayRegions.GoalNoSeal, PlayRegions.GoalMarkerNoSeal }.ToDictionary(region => region, _ => Columns.Of([new Column(28, 22)]));

        var faults = Failing.Of(new Space(record, Regions: goals), ClearanceCriteria.All);

        await Assert.That(faults.Select(fault => fault.Criterion)).IsEquivalentTo([ClearanceCriteria.HouseOffGoal, ClearanceCriteria.HouseOffGoalMarker]);
    }

    [Test]
    public async Task A_house_near_a_goal_is_reported()
    {
        var house = new PieceId(PieceKinds.House, "mill", 0);
        var record = Field();
        record.LayRect(20, 20, 24, 24, 10, 14, house);
        var goal = new Dictionary<string, Columns> { [PlayRegions.GoalNoSeal] = Columns.Of([new Column(28, 22)]) };

        var faults = Failing.Of(new Space(record, Regions: goal), ClearanceCriteria.All);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject.Piece))).IsEquivalentTo([(ClearanceCriteria.HouseOffGoal, (PieceId?)house)]);
        await Assert.That(faults.All(fault => fault.Raised().Severity is null)).IsTrue();
    }
}
