using PgmStudio.Minecraft.Movement;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Builder;
using PgmStudio.Analysis.Playability;
using PgmStudio.Analysis.Scan;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Pgm;
using PgmStudio.Vocabulary;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;
using PgmStudio.World;
using PgmStudio.Tests;

/// <summary>
/// The ground a built board is walked over is the world the export writes: what stands in it is what a player
/// meets, and what a player may bridge is what the map document grants.
/// </summary>
public sealed class BuiltWalkTests
{
    /// <summary>One plate, x −60..60 and z −20..20, cut across at x 0 by a channel of lava wider than a jump
    /// and running past both of its edges.</summary>
    private const string LavaAcross =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-60,"min_z":-20,"max_x":60,"max_z":20,"height":8}],
         "groups":[]} }],
         "dressing":{"recipes":{},"pieces":[
          {"kind":"fluid","id":"moat","fluid":"lava","outline":{"type":"polyline","vertices":[[0,-30],[0,30]],"radius":3},"depth":2}]}}
        """;

    /// <summary>The same plate with water on it: a pool over x and z −10..10, and a hollow dug to a floor at y4
    /// over x 26..40 and z −6..6 with a basin's ring drawn loose round it, over x 20..46, filled to y6.</summary>
    private const string Waters =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-60,"min_z":-20,"max_x":60,"max_z":20,"height":8},
          {"id":"dig","type":"rectangle","operation":"subtract","min_x":26,"min_z":-6,"max_x":40,"max_z":6},
          {"id":"floor","type":"rectangle","operation":"add","override":true,"min_x":26,"min_z":-6,"max_x":40,"max_z":6,"height":4}],
         "groups":[{"id":"g","name":"Plate","mirrors":false,"shapeIds":["a","dig","floor"]}]} }],
         "dressing":{"recipes":{},"pieces":[
          {"kind":"fluid","id":"mere","shape":"pool","outline":{"type":"polygon","vertices":[[-10,-10],[10,-10],[10,10],[-10,10]]},"shallows":3,"depth":2},
          {"kind":"fluid","id":"wash","shape":"basin","level":6,"outline":{"type":"polygon","vertices":[[20,-10],[46,-10],[46,10],[20,10]]}}]}}
        """;

    /// <summary>One plate, x −60..60 and z −20..20, and nothing on it.</summary>
    private const string Plate =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-60,"min_z":-20,"max_x":60,"max_z":20,"height":8}],
         "groups":[]} }]}
        """;

    private static MapIntent Intent() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns = [new SpawnIntent { Team = "red", X = -40, Z = 0, Height = new Height.Absolute(9), Turn = 0 }],
        Wools = [new WoolIntent { Owner = "blue", Color = "blue", Spawn = WoolSpawnIntent.At(new Pt(40, 9, 0)) }],
    };

    private static Dict Doc() => new() { ["name"] = "m", ["version"] = "1.0.0" };

    private static Dict Xz(double x, double z) => new() { ["x"] = x, ["z"] = z };

    /// <summary>A rule over the channel that forbids placing a block in it — a moat the author means to hold.</summary>
    private static void NoPlacingInTheMoat(Dict doc)
    {
        var regions = doc.GetValueOrDefault("regions") as Dict ?? [];
        regions["moat"] = new Dict
        {
            ["type"] = "rectangle", ["min"] = Xz(-4, -20), ["max"] = Xz(5, 21),
            ["bounds_2d"] = new Dict { ["min"] = Xz(-4, -20), ["max"] = Xz(5, 21) },
        };
        doc["regions"] = regions;
        var rules = doc.GetValueOrDefault("apply_rules") as List<object?> ?? [];
        rules.Insert(0, new Dict { ["region"] = "moat", ["block_place"] = "never" });
        doc["apply_rules"] = rules;
    }

    /// <summary>The plate's terrain runs unbroken under the channel, so a walk over the rasterized columns
    /// crosses it dry. The world holds lava there, and where nobody may place a block in it nobody crosses.</summary>
    [Test]
    public async Task A_channel_of_lava_nobody_may_build_in_cuts_the_walk_the_terrain_alone_would_cross()
    {
        var intent = Intent();
        var built = BuiltWorlds.Of(LavaAcross, intent);
        var doc = Doc();
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        NoPlacingInTheMoat(doc);

        var terrain = built.Columns!.Select(column => (column.X, column.Z, column.YFloor, column.YTop));
        await Assert.That(Traversability.Check(doc, RegionFootprint.ReaderOf(doc), WalkGround.OfBuilt(terrain, [], BridgeableColumns.Zones(built.World, doc).BridgeableCells())).Connected).IsTrue()
            .Because("the terrain alone runs dry under the channel");

        var walked = Traversability.Check(doc, RegionFootprint.ReaderOf(doc), BuiltWalk.Ground(built, doc));
        await Assert.That(walked.HaveLayers).IsTrue();
        await Assert.That(walked.Connected).IsFalse();

        var result = MapExport.BuildAndWrite(Doc(), LavaAcross, intent, decorate: NoPlacingInTheMoat);
        await Assert.That(result.Refusal?.Error).IsEqualTo("refused by everything reached");
    }

    /// <summary>A block placed into lava replaces it, and on ground at y=0 nothing forbids placing one, so the
    /// same channel on a board with no rule over it is crossed a block a column.</summary>
    [Test]
    public async Task Lava_over_ground_a_player_may_build_on_is_bridged()
    {
        var intent = Intent();
        var built = BuiltWorlds.Of(LavaAcross, intent);
        var doc = Doc();
        IntentGenerator.Apply(doc, built.Intent, built.Standing);

        var ground = BuiltWalk.Ground(built, doc);
        await Assert.That(Traversability.Check(doc, RegionFootprint.ReaderOf(doc), ground).Connected).IsTrue();
        await Assert.That(ground.Ground.Any(place => place.X == 0 && place.Z == 0)).IsFalse()
            .Because("nobody stands in lava");
        await Assert.That(ground.Bridgeable.Any(place => place.X == 0 && place.Z == 0)).IsTrue();
    }

    /// <summary>The built-in wool room fills its doorway with stained glass panes, and the build keeps the blocks
    /// it filled, which the room's block rule lets a player break.</summary>
    [Test]
    public async Task A_wool_rooms_door_blocks_are_kept_on_the_built_world()
    {
        var built = BuiltWorlds.Of(Plate, Intent());

        var doors = built.Provenance.PiecesLaying(StampParts.HouseDoor).Where(piece => piece.Use == PieceKinds.WoolRoom)
            .SelectMany(room => RoomFloor.DoorFill(built.World, built.Provenance, new Subject(room.Id))).ToList();
        await Assert.That(doors.Count).IsGreaterThan(0);
        await Assert.That(doors.All(block => block.Id == Blocks.StainedGlassPane))
            .IsTrue().Because("the built-in wool room fills its doorway with panes");
    }

    /// <summary>A spawn's doorway stands open and a wool room's is filled; the record names both.</summary>
    [Test]
    public async Task Each_doorway_is_read_as_the_house_was_cut_and_opens_outward()
    {
        var built = BuiltWorlds.Of(Plate, Intent());
        var rooms = built.Provenance.PiecesLaying("house/wall").Where(piece => piece.Use is not null).ToList();
        await Assert.That(rooms.Select(room => room.Use).Distinct().Count()).IsEqualTo(2);

        foreach (var room in rooms)
        {
            var doors = RoomFloor.Doors(built.Provenance, new Subject(room.Id));
            var walls = Columns.Of(built.Provenance.PlacesOf(room.Id, StampParts.HouseRing).Keys.Select(cell => (Column)cell)).Bounds;
            await Assert.That(doors.Count).IsGreaterThan(0).Because($"{room.Id}");
            await Assert.That(doors.All(door => walls.Contains(door.Door.Cell) && !walls.Contains(door.Out))).IsTrue();
            await Assert.That(doors.All(door => built.World.GetBlock(door.Door.X, door.Door.Y - 1, door.Door.Z).Id != Blocks.Air)).IsTrue();
        }
    }

    /// <summary>A room sealed under a roof with nothing over it to climb onto, its doorway three panes high: the
    /// door is the only way in, so the walk reaches the wool through it where the map lets a player break blocks
    /// in the door's columns, and with the panes read as wall, or breaking denied there, the wool is cut
    /// off.</summary>
    [Test]
    public async Task The_walk_reaches_a_wool_through_the_panes_of_its_door()
    {
        var world = new VoxelWorld();
        for (var x = -20; x <= 20; x++)
            for (var z = -10; z <= 10; z++)
            {
                world.SetBlock(x, 0, z, Blocks.Bedrock);
                for (var y = 1; y <= 7; y++) world.SetBlock(x, y, z, Blocks.Stone);
                var inRoom = x is >= 5 and <= 11 && z is >= -3 and <= 3;
                var wall = inRoom && (x is 5 or 11 || z is -3 or 3);
                if (wall) for (var y = 8; y <= 12; y++) world.SetBlock(x, y, z, Blocks.Bedrock);
                // A ceiling over the whole board at the room's roof, so no wall is climbed over.
                world.SetBlock(x, 13, z, Blocks.Bedrock);
            }
        var record = new WorldProvenance();
        var room = new Piece(new PieceId(PieceKinds.House, "blue", 0), new Placement(new Frame((8, 0)), new Height.Absolute(8)), Use: PieceKinds.WoolRoom);
        record.List(room);
        record.LayRect(5, -1, 5, 1, 8, 10, room.Id, StampParts.HouseDoor);
        for (var z = -1; z <= 1; z++)
            for (var y = 8; y <= 10; y++)
                world.SetBlock(5, y, z, Blocks.StainedGlassPane, 14);
        var intent = new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
            Spawns = [new SpawnIntent { Team = "red", X = -15, Z = 0, Height = new Height.Absolute(8), Turn = 0 }],
            Wools = [new WoolIntent { Owner = "blue", Color = "blue", Spawn = WoolSpawnIntent.At(new Pt(8, 8, 0)) }],
        };
        var doc = Doc();
        IntentGenerator.Apply(doc, intent);
        var built = new BuiltWorld(world, -15, 8, 0, Standing.Stated(intent), record, RoomShells.BuiltIn);

        await Assert.That(Traversability.Check(doc, RegionFootprint.ReaderOf(doc), BuiltWalk.Ground(built, doc)).Connected).IsTrue();
        await Assert.That(Traversability.Check(doc, RegionFootprint.ReaderOf(doc), BuiltWalk.Ground(built with { Provenance = new WorldProvenance() }, doc)).Connected)
            .IsFalse().Because("with its door read as wall the room is sealed");

        NoBreakingIn(doc, 5, -1, 5, 1);
        await Assert.That(Traversability.Check(doc, RegionFootprint.ReaderOf(doc), BuiltWalk.Ground(built, doc)).Connected).IsFalse()
            .Because("a door nobody may break is a wall");
    }

    /// <summary>A staggered room: a wool room sealed under a roof whose only wall facing the attackers is the
    /// blue team's monument, end stone three high across a doorway three wide. Stated as a seal, the
    /// attackers break it to reach the wool, so the walk passes its blocks; the same monument not stated as one,
    /// and the same end stone stated as no destroyable, leave the room sealed.</summary>
    [Test]
    public async Task The_walk_reaches_a_wool_through_the_monument_that_walls_its_room()
    {
        var world = new VoxelWorld();
        for (var x = -20; x <= 20; x++)
            for (var z = -10; z <= 10; z++)
            {
                world.SetBlock(x, 0, z, Blocks.Bedrock);
                for (var y = 1; y <= 7; y++) world.SetBlock(x, y, z, Blocks.Stone);
                var inRoom = x is >= 5 and <= 11 && z is >= -3 and <= 3;
                var wall = inRoom && (x is 5 or 11 || z is -3 or 3);
                if (wall) for (var y = 8; y <= 12; y++) world.SetBlock(x, y, z, Blocks.Bedrock);
                world.SetBlock(x, 13, z, Blocks.Bedrock);
            }
        var monument = BlockCuboid.FromLast(5, 8, -1, 5, 10, 1);
        for (var z = monument.MinZ; z < monument.MaxZ; z++)
            for (var y = monument.MinY; y < monument.MaxY; y++)
                world.SetBlock(5, y, z, Blocks.EndStone);
        MapIntent Intent(List<DestroyableIntent> destroyables) => new()
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
            Spawns = [new SpawnIntent { Team = "red", X = -15, Z = 0, Height = new Height.Absolute(8), Turn = 0 }],
            Wools = [new WoolIntent { Owner = "blue", Color = "blue", Spawn = WoolSpawnIntent.At(new Pt(8, 8, 0)) }],
            Destroyables = destroyables,
        };
        var vault = new DestroyableIntent { Owner = "blue", Name = "Vault", Anchor = new Pt(5, 8, 0), Box = monument, Seal = true };
        var staggered = Intent([vault]);
        var doc = Doc();
        IntentGenerator.Apply(doc, staggered);
        var built = new BuiltWorld(world, -15, 8, 0, Standing.Stated(staggered), new WorldProvenance(), RoomShells.BuiltIn);

        await Assert.That(Traversability.Check(doc, RegionFootprint.ReaderOf(doc), BuiltWalk.Ground(built, doc)).Connected).IsTrue()
            .Because("breaking the monument opens the room");
        await Assert.That(ToWool(built, doc).Cost?.Blocks).IsEqualTo(0);

        var closedIntent = Intent([vault with { Seal = false }]);
        var closedDoc = Doc();
        IntentGenerator.Apply(closedDoc, closedIntent);
        var closedRoom = built with { Standing = Standing.Stated(closedIntent) };
        await Assert.That(Traversability.Check(closedDoc, RegionFootprint.ReaderOf(closedDoc), BuiltWalk.Ground(closedRoom, closedDoc)).Connected).IsFalse()
            .Because("a monument that is no seal is a wall");
        await Assert.That(ToWool(closedRoom, closedDoc).Cause).IsEqualTo(WalkCauses.NoGround);

        var sealedIntent = Intent([]);
        var sealedDoc = Doc();
        IntentGenerator.Apply(sealedDoc, sealedIntent);
        var sealedRoom = built with { Standing = Standing.Stated(sealedIntent) };
        await Assert.That(Traversability.Check(sealedDoc, RegionFootprint.ReaderOf(sealedDoc), BuiltWalk.Ground(sealedRoom, sealedDoc)).Connected).IsFalse()
            .Because("end stone that is no destroyable is a wall");
    }

    private static TeamWay ToWool(BuiltWorld built, Dict doc) =>
        TeamWays.All(MapWalk.Built(built, doc).Space!, MeasureWay.FewestBlocksWalk).Single(way => way.Word == PieceKinds.WoolRoom);

    /// <summary>A rule over the blocks x0..x1, z0..z1 that forbids breaking anything in them.</summary>
    private static void NoBreakingIn(Dict doc, int x0, int z0, int x1, int z1)
    {
        var regions = doc.GetValueOrDefault("regions") as Dict ?? [];
        regions["sealed"] = new Dict
        {
            ["type"] = "rectangle", ["min"] = Xz(x0, z0), ["max"] = Xz(x1 + 1, z1 + 1),
            ["bounds_2d"] = new Dict { ["min"] = Xz(x0, z0), ["max"] = Xz(x1 + 1, z1 + 1) },
        };
        doc["regions"] = regions;
        var rules = doc.GetValueOrDefault("apply_rules") as List<object?> ?? [];
        rules.Insert(0, new Dict { ["region"] = "sealed", ["block_break"] = "never" });
        doc["apply_rules"] = rules;
    }

    /// <summary>What a player swims is the water the world holds: a pool across the whole of its inside, and a
    /// basin wherever its ground stood lower than its line and nowhere else inside its ring.</summary>
    [Test]
    public async Task The_water_a_walk_swims_is_the_water_the_world_holds()
    {
        var built = BuiltWorlds.Of(Waters, Intent());
        var water = BuiltWalk.Ground(built, Doc()).Water!;

        await Assert.That(water.Contains((0, 0))).IsTrue().Because("the middle of the pool is water");
        await Assert.That(water.Contains((33, 0))).IsTrue().Because("the hollow is under the basin's line");
        await Assert.That(water.Contains((22, 0))).IsFalse()
            .Because("the plate inside the basin's ring stands above its line, and a basin cuts nothing");
        await Assert.That(water.Contains((-20, 0))).IsFalse().Because("the plate between them is dry");
    }
}
