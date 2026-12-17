using System.Text.Json;
using PgmStudio.Export;
using PgmStudio.Minecraft;
using PgmStudio.Build.Render;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Painting;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Stamping;
using PgmStudio.Domain;
using PgmStudio.Build.Houses;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Library;
using PgmStudio.World;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Export.Tests;

/// <summary>
/// The sketch → world assembly (no DB): a rectangular layout + a 2-team intent yields terrain, wool cages,
/// spawn cubes with auto-derived monuments, and an observer stand — plus a resolved intent whose spawns
/// are integer-snapped and whose monument locations point at the world air cells.
/// </summary>
public sealed class WorldBuilderTests
{
    private const string Layout =
        """
        {"setup":{"mirror_mode":"rot_180","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":1}],"groups":[]} }]}
        """;

    private static MapIntent SampleIntent() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent { Team = "red", Point = new Pt(-20, 1, 0), Yaw = 0 },
            new SpawnIntent { Team = "blue", Point = new Pt(20, 1, 0), Yaw = 180 },
        ],
        Wools =
        [
            new WoolIntent { Owner = "red", Color = "red", Spawn = new Pt(-10, 1, 10), Monuments = [new MonumentIntent { Team = "blue" }] },
            new WoolIntent { Owner = "blue", Color = "blue", Spawn = new Pt(10, 1, 10), Monuments = [new MonumentIntent { Team = "red" }] },
        ],
        Observer = new ObserverIntent { Point = new Pt(0, 20, 0), Yaw = 0 },
        Meta = new MetaIntent { Name = "Test", Authors = [new AuthorIntent { Name = "alice" }] },
    };

    [Test]
    public async Task Builds_terrain_cages_and_a_floating_observer_spawn()
    {
        var built = WorldBuilder.Build(Layout, SampleIntent());

        // Terrain: bedrock floor at y=0 under the footprint.
        await Assert.That(built.World.GetBlock(0, 0, 0)).IsEqualTo((Blocks.Bedrock, 0));

        // Observer stand floats at the authored Y=20; world spawn stands on it (21).
        await Assert.That(built.SpawnY).IsEqualTo(21);
        await Assert.That(built.World.GetBlock(0, 20, 0)).IsEqualTo((Blocks.Bedrock, 0));   // the pad

        // Wool cage at the (snapped) red wool spawn: 2×2 wool marker on the floor (surface top y=1).
        await Assert.That(built.World.GetBlock(-10, 1, 10)).IsEqualTo((Blocks.Wool, 14));   // red = 14
    }

    /// <summary>An observer on a two-team board's mirror line gets a holder toward each team, across the
    /// mirror, and none along it.</summary>
    [Test]
    public async Task An_observer_on_the_mirror_line_has_a_holder_toward_each_team()
    {
        var intent = SampleIntent() with { Symmetry = new SymmetryFrame { Mode = "mirror_x" } };
        var built = WorldBuilder.Build(Layout, intent);

        await Assert.That(built.World.GetBlock(-3, 21, -1)).IsEqualTo((Blocks.Bedrock, 0));   // toward red, west
        await Assert.That(built.World.GetBlock(2, 21, 0)).IsEqualTo((Blocks.Bedrock, 0));     // toward blue, east
        await Assert.That(built.World.GetBlock(-1, 21, -3).Id).IsEqualTo(Blocks.Air);        // none to the north
        await Assert.That(built.World.GetBlock(-1, 21, 2).Id).IsEqualTo(Blocks.Air);         // none to the south
        await Assert.That(built.ResolvedIntent.Observer!.Yaw).IsEqualTo(0);
    }

    /// <summary>An observer off the middle gets one holder, on the side toward the board's centre, and is turned
    /// to look over its signs into the middle: the resolved intent, which the map.xml is written from, carries
    /// the turn.</summary>
    [Test]
    public async Task An_observer_off_the_middle_looks_over_one_holder_into_it()
    {
        var intent = SampleIntent() with
        {
            Symmetry = new SymmetryFrame { Mode = "rot_180" },
            Observer = new ObserverIntent { Point = new Pt(0, 20, 15), Yaw = 0 },
        };
        var built = WorldBuilder.Build(Layout, intent);

        await Assert.That(built.World.GetBlock(-1, 21, 12)).IsEqualTo((Blocks.Bedrock, 0));   // the holder, north
        await Assert.That(built.World.GetBlock(-1, 21, 13).Id).IsEqualTo(Blocks.WallSign);
        await Assert.That(built.World.GetBlock(-1, 21, 17).Id).IsEqualTo(Blocks.Air);        // none to the south
        await Assert.That(built.ResolvedIntent.Observer!.Yaw).IsEqualTo(180);
    }

    // ── building on a given ground ─────────────────────────────────────────────────────────────
    [Test]
    public async Task Building_on_the_sketch_ground_is_building_the_sketch()
    {
        var intent = SampleIntent();
        var sketch = WorldBuilder.Build(Layout, intent);
        var onGround = WorldBuilder.BuildOn(BuildGround.OfSketch(Layout), intent, BuildOptions.OfSketch(Layout));

        await Assert.That(onGround.World.ColumnsDifferingFrom(sketch.World).Count()).IsEqualTo(0);
        await Assert.That((onGround.SpawnX, onGround.SpawnY, onGround.SpawnZ))
            .IsEqualTo((sketch.SpawnX, sketch.SpawnY, sketch.SpawnZ));
    }

    [Test]
    public async Task A_ground_no_sketch_drew_takes_the_rooms_an_intent_states()
    {
        // A flat square laid column by column, the way a ground source other than the sketch hands one over.
        var columns = new List<ColumnSegment>();
        for (var x = -40; x <= 40; x++)
            for (var z = -40; z <= 40; z++)
                columns.Add(new ColumnSegment(x, z, 0, 1, "ground"));
        var ground = new BuildGround(TerrainBuilder.Build(columns), columns, []);

        var built = WorldBuilder.BuildOn(ground, SampleIntent(), BuildOptions.OfSketch(Layout));

        await Assert.That(built.World.GetBlock(-10, 1, 10)).IsEqualTo((Blocks.Wool, 14));
        await Assert.That(built.ResolvedIntent.Wools![0].Monuments.Count).IsEqualTo(1);
        await Assert.That(built.Provenance.TopAt(-20, 0)?.Pass).IsEqualTo(ProvenancePass.Structure);
    }

    // ── the build record ───────────────────────────────────────────────────────────────────────
    [Test]
    public async Task Every_stage_records_the_courses_it_wrote_in_build_order()
    {
        var built = WorldBuilder.Build(Layout, SampleIntent());
        var stages = built.Provenance.Steps.Select(step => step.Stage).ToList();

        await Assert.That(stages[0]).IsEqualTo("shapes");
        await Assert.That(stages.IndexOf("ground")).IsLessThan(stages.IndexOf("structures"));
        await Assert.That(stages.IndexOf("structures")).IsLessThan(stages.IndexOf("gameplay"));
        await Assert.That(stages.IndexOf("gameplay")).IsLessThan(stages.IndexOf("markers"));
        await Assert.That(stages.IndexOf("markers")).IsLessThan(stages.IndexOf("paint"));
        await Assert.That(stages.IndexOf("paint")).IsLessThan(stages.IndexOf("props"));
        await Assert.That(stages[^1]).IsEqualTo("observer");

        // The ground under the red wool room spans the board's one course; the room stands on and over it.
        var ground = built.Provenance.Steps.Single(step => step.Stage == "ground").Courses[(-10, 10)];
        var rooms = built.Provenance.Steps.Single(step => step.Stage == "structures").Courses[(-10, 10)];
        await Assert.That(ground).IsEqualTo((0, 0));
        await Assert.That(rooms.TopCourse).IsGreaterThan(ground.TopCourse);

        // The observer stand, stated at y20, is the observer stage's and no earlier stage's.
        var observer = built.Provenance.Steps.Single(step => step.Stage == "observer").Courses[(0, 0)];
        await Assert.That(observer.Floor).IsEqualTo(20);
    }

    [Test]
    public async Task The_paint_stage_files_every_surface_column_and_the_props_stage_every_stroke_image()
    {
        // A plate ten thick under the half turn, with one paint rule laid everywhere and one road.
        const string layout =
            """
            {"setup":{"mirror_mode":"rot_180","center":{"cx":0,"cz":0}},"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
              {"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":10}],
             "groups":[]}}],
             "paint":[{"id":"sand","material":{"kind":"solid","id":12}}],
             "dressing":{"props":[{"kind":"stroke","id":"lane","points":[[-30,-30],[-30,-5]],"radius":1,"seed":5,
               "claimsGround":true,"pave":{"kind":"solid","id":13}}]}}
            """;
        var built = WorldBuilder.Build(layout, new MapIntent { Teams = SampleIntent().Teams });

        var painted = built.Provenance.Painted["ground"];
        await Assert.That(built.Surface.Keys.All(painted.ContainsKey)).IsTrue();
        await Assert.That(painted[(-35, -35)].Theme).IsEqualTo(Build.Painting.CellPaint.DefaultName);
        await Assert.That(painted[(-35, -35)].Rule).IsEqualTo("sand");

        // The record answers what laid each block of a column: the paint, with its rule, at the top course, and
        // the road's paving where the stroke laid it.
        var top = built.Surface[(-35, -35)] - 1;
        var laid = built.Provenance.LaidAt(-35, top, -35)!;
        await Assert.That(laid.Step.Stage).IsEqualTo(BuildStepKinds.Paint);
        await Assert.That((laid.Layer, laid.Paint!.Rule, laid.Courses!.Value.Ruled)).IsEqualTo(("ground", (string?)"sand", true));
        await Assert.That(laid.ToString()).IsEqualTo("paint: ground default surface rule sand");
        var paved = built.Provenance.Routes[0].Paved[0];
        await Assert.That(built.Provenance.LaidAt(paved.X, paved.Y, paved.Z)!.Step.Stage).IsEqualTo("props");
        await Assert.That(built.Provenance.LaidAt(-35, 250, -35)).IsNull();

        var routes = built.Provenance.Routes;
        await Assert.That(routes.Select(route => route.Owner.Image)).IsEquivalentTo(new[] { 0, 1 });
        await Assert.That(routes[0].From).IsEqualTo((-30, -30));
        await Assert.That(routes[1].From).IsEqualTo((30, 30));
        await Assert.That(routes.All(route => route.Paved.Count > 0)).IsTrue();
        foreach (var route in routes)
            await Assert.That(route.Paved.All(course => built.World.GetBlock(course.X, course.Y, course.Z).Id == 13)).IsTrue();
    }

    [Test]
    public async Task Each_modifier_records_the_courses_it_raised()
    {
        // A plate ten thick, with a level raising x −10 to 10 to the top of course 29.
        const string hill =
            """
            {"setup":{"mirror_mode":"none","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
              {"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":10}],
             "groups":[]} }],
             "modifiers": [
               { "id": "hill", "op": "level", "top": 30, "inner": 1, "outer": 1,
                 "mask": { "areas": [ { "kind": "polygon", "points": [[-10, -20], [10, -20], [10, 20], [-10, 20]] } ], "mirror": false } } ]}
            """;
        var built = WorldBuilder.Build(hill, SampleIntent() with { Wools = [], Observer = null });
        var stages = built.Provenance.Steps.Select(step => step.Stage).ToList();

        await Assert.That(stages.Take(3 + GroundFixes.Count).ToList())
            .IsEquivalentTo([.. new[] { "shapes", "modifier hill" }, .. GroundFixes.Stages, "ground"]);
        var shapes = built.Provenance.Steps[0].Courses[(0, 0)];
        var raised = built.Provenance.Steps[1].Courses[(0, 0)];
        await Assert.That(raised.Floor).IsEqualTo(shapes.TopCourse + 1);
        await Assert.That(raised.TopCourse).IsGreaterThan(raised.Floor);
        await Assert.That(built.Provenance.Steps[1].Courses.ContainsKey((30, 30))).IsFalse();
    }

    [Test]
    public async Task A_build_asked_to_stop_after_a_stage_stands_as_it_was_then()
    {
        // After the structures the wool room's house stands and its wool pad is not laid yet; the gameplay
        // stage lays it.
        var shells = WorldBuilder.Build(Layout, SampleIntent(), "structures");
        await Assert.That(shells.Provenance.Steps[^1].Stage).IsEqualTo("structures");
        await Assert.That(shells.World.GetBlock(-10, 1, 10)).IsNotEqualTo((Blocks.Wool, 14));

        var options = BuildOptions.OfSketch(Layout) with { StopAfter = "gameplay" };
        var built = WorldBuilder.BuildOn(BuildGround.OfSketch(Layout), SampleIntent(), options);

        await Assert.That(built.Provenance.Steps[^1].Stage).IsEqualTo("gameplay");
        await Assert.That(built.World.GetBlock(-10, 1, 10)).IsEqualTo((Blocks.Wool, 14));
        await Assert.That(built.World.GetBlock(0, 20, 0)).IsEqualTo((0, 0));   // no observer stand yet

        var full = WorldBuilder.Build(Layout, SampleIntent());
        var roomsOfFull = full.Provenance.Steps.Single(step => step.Stage == "gameplay").Courses;
        await Assert.That(built.Provenance.Steps[^1].Courses.Count).IsEqualTo(roomsOfFull.Count);
    }

    // ── the room cap ───────────────────────────────────────────────────────────────────────────
    [Test]
    public async Task A_room_of_either_kind_past_the_cap_is_told_so()
    {
        var field = new PgmRectangle(-35, -35, -5, -5);   // 30 by 30 blocks, the protection a room is framed on
        var intent = SampleIntent();
        intent = intent with
        {
            Spawns = [intent.Spawns[0] with { Protection = [field] }, intent.Spawns[1]],
            Wools = [intent.Wools![0] with { Spawn = new Pt(-20, 1, -20), Protection = [field] }, intent.Wools[1]],
        };

        var capped = WorldBuilder.Build(Layout, intent).Declines.Where(finding => finding.Rule == RoomFrameRules.RoomIsAField);

        await Assert.That(capped.Select(finding => finding.Message.Split(' ')[1])).IsEquivalentTo(new[] { "spawn", "wool" })
            .Because("a wool room is a room, and the cap is asked of every room the world builds");
    }

    // ── the bedrock box ────────────────────────────────────────────────────────────────────────
    private static string WithRoomStyles(string wool, string spawn) =>
        Layout.TrimEnd()[..^1] + $",\"roomStyles\":{{\"wool\":{wool},\"spawn\":{spawn}}}}}";

    private static List<Finding> ShellComplaints(BuiltWorld built) =>
        [.. built.Declines.Where(finding => finding.Rule == RoomFrameRules.BedrockBox)];

    [Test]
    public async Task A_board_that_binds_no_room_style_is_told_so_once_for_each_kind_of_room()
    {
        var complaints = ShellComplaints(WorldBuilder.Build(Layout, SampleIntent()));

        await Assert.That(complaints.Select(finding => finding.Field ?? ""))
            .IsEquivalentTo(new[] { "roomStyles.wool", "roomStyles.spawn" });
        await Assert.That(complaints.All(finding => finding.Severity == Severity.Complaint)).IsTrue();
        await Assert.That(complaints.All(finding => finding.SubjectIds.Count == 2)).IsTrue()
            .Because("both teams' rooms of a kind stand in the one shell the kind binds");
    }

    [Test]
    public async Task The_complaint_counts_every_orbit_image_and_names_the_unit_once()
    {
        // Two images of one wool unit, the way a fanned plan carries a mirrored pair of rooms.
        var intent = SampleIntent();
        intent = intent with
        {
            Wools = [.. intent.Wools!.Select((wool, image) => wool with { Stamp = new StampId("wool", "0", image) })],
        };

        var wool = ShellComplaints(WorldBuilder.Build(Layout, intent)).Single(finding => finding.Field == "roomStyles.wool");

        await Assert.That(wool.Message).StartsWith("2 wool rooms have");
        await Assert.That(wool.SubjectIds).IsEquivalentTo(new[] { "0" });
    }

    [Test]
    public async Task A_room_style_of_the_boards_own_or_no_building_raises_nothing()
    {
        var timber = HouseStyle.Wool with { Wall = RoomPart.Of(new SolidMaterial(Blocks.Planks), HouseStyle.Wool.Wall.Extent) };
        var built = WorldBuilder.Build(WithRoomStyles(HouseStyleJson.Serialize(timber), "null"), SampleIntent());

        await Assert.That(ShellComplaints(built)).IsEmpty();
    }

    [Test]
    public async Task A_binding_that_copies_the_shell_is_still_the_shell()
    {
        var built = WorldBuilder.Build(
            WithRoomStyles(HouseStyleJson.Serialize(HouseStyle.Wool), HouseStyleJson.Serialize(HouseStyle.Spawn)),
            SampleIntent());

        await Assert.That(ShellComplaints(built).Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_board_with_no_wool_rooms_is_not_told_about_their_shell()
    {
        var built = WorldBuilder.Build(Layout, SampleIntent() with { Wools = [] });

        await Assert.That(ShellComplaints(built).Select(finding => finding.Field ?? ""))
            .IsEquivalentTo(new[] { "roomStyles.spawn" });
    }

    [Test]
    public async Task A_wool_room_stating_no_door_stands_on_its_house_with_one_door_toward_the_middle()
    {
        // A wool room placed on the sketch states its house and no door: the cage is that house, and with no
        // ground to read it takes one door, on the side of its region facing the board's middle.
        var wool = new WoolIntent
        {
            Owner = "red", Spawn = new Pt(-20.5, 1, 0.5), Protection = [new PgmRectangle(-32, -12, -8, 12)],
            House = RoomHouse.Over(new PgmRectangle(-27, -6, -13, 8)),
        };

        var frame = WorldBuilder.WoolFrame(wool, HouseStyle.Wool);

        await Assert.That((frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ)).IsEqualTo((-27, -6, -13, 8));
        await Assert.That(frame.Doors.Select(door => door.Edge)).IsEquivalentTo(new[] { Side.East });
    }

    [Test]
    public async Task A_room_cuts_the_door_width_its_house_states_and_its_wall_where_it_states_none()
    {
        // A 14-across room whose interior is 12: its wall takes the common 4, and a house stating 2 takes 2, on
        // both kinds of room and on the default frame a room with no region resolves.
        var wool = new WoolIntent
        {
            Owner = "red", Spawn = new Pt(-20.5, 1, 0.5), Protection = [new PgmRectangle(-32, -12, -8, 12)],
            House = RoomHouse.Over(new PgmRectangle(-27, -6, -13, 8)),
        };
        var spawn = new SpawnIntent
        {
            Team = "red", Point = new Pt(-20, 1, 0), Protection = [new PgmRectangle(-30, -10, -10, 10)], Doors = [new StatedDoor("east")],
        };
        var bare = new SpawnIntent { Team = "red", Point = new Pt(-20, 1, 0), Doors = [new StatedDoor("east")] };
        var narrow = HouseStyle.Wool with { Doorway = HouseStyle.Wool.Doorway with { Width = 2 } };
        var narrowSpawn = HouseStyle.Spawn with { Doorway = HouseStyle.Spawn.Doorway with { Width = 2 } };

        await Assert.That(WorldBuilder.WoolFrame(wool, HouseStyle.Wool).Doors[0].Width).IsEqualTo(4);
        await Assert.That(WorldBuilder.WoolFrame(wool, narrow).Doors[0].Width).IsEqualTo(2);
        await Assert.That(WorldBuilder.SpawnRoom(spawn, HouseStyle.Spawn).Frame.Doors[0].Width).IsEqualTo(4);
        await Assert.That(WorldBuilder.SpawnRoom(spawn, narrowSpawn).Frame.Doors[0].Width).IsEqualTo(2);
        await Assert.That(WorldBuilder.SpawnRoom(bare, narrowSpawn).Frame.Doors[0].Width).IsEqualTo(2);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task A_reflected_room_resolves_a_reflected_frame(bool reflected)
    {
        // The frame is what the stampers lay a room's off-centre choices out by, so the reflection the fan
        // recorded on the intent has to reach it — on the region-framed path and on the default one alike.
        var region = new SpawnIntent
        {
            Team = "red", Point = new Pt(-20, 1, 0), Protection = [new PgmRectangle(-30, -10, -10, 10)], Doors = [new StatedDoor("east")],
            Reflected = reflected,
        };
        var bare = new SpawnIntent { Team = "red", Point = new Pt(-20, 1, 0), Reflected = reflected };
        var wool = new WoolIntent
        {
            Owner = "red", Spawn = new Pt(-20, 1, 0), Protection = [new PgmRectangle(-30, -10, -10, 10)], Reflected = reflected,
        };

        await Assert.That(WorldBuilder.SpawnRoom(region, HouseStyle.Spawn).Frame.Reflected).IsEqualTo(reflected);
        await Assert.That(WorldBuilder.SpawnRoom(bare, HouseStyle.Spawn).Frame.Reflected).IsEqualTo(reflected);
        await Assert.That(WorldBuilder.WoolFrame(wool, HouseStyle.Wool).Reflected).IsEqualTo(reflected);
    }

    /// <summary>The sky markers are a stage of their own, so the gameplay stage's courses in a room's column stop
    /// at the room's contents and the courses between them and the marker are read as the stages that laid them.</summary>
    [Test]
    public async Task A_sky_marker_is_laid_by_its_own_stage_and_the_gameplay_stops_under_it()
    {
        var built = WorldBuilder.Build(Layout, SampleIntent());
        var floorY = built.ResolvedIntent.Build!.MaxHeight!.Value + BuildCeiling.MarkerOver;
        var gameplay = built.Provenance.Steps.Single(step => step.Stage == "gameplay").Courses;
        var markers = built.Provenance.Steps.Single(step => step.Stage == "markers").Courses;

        await Assert.That(markers[(-10, 10)].Floor).IsGreaterThanOrEqualTo(floorY);
        await Assert.That(gameplay.Values.Max(span => span.TopCourse)).IsLessThan(floorY);
        await Assert.That(built.Provenance.LaidAt(-10, floorY + 1, 10)!.Step.Stage).IsEqualTo("markers");
    }

    /// <summary>A slab drawn on a layer naming a thing is that thing's to a goal's roof read; the same slab on a
    /// layer of ground is the board's own, and so is the ground under it.</summary>
    [Test]
    public async Task A_roof_drawn_for_a_thing_is_named_and_a_roof_of_ground_is_not()
    {
        static string WithSlab(bool thing) =>
            """
            {"setup":{"mirror_mode":"none","center":{"cx":0,"cz":0}},
             "things":[{"id":"hut","kind":"structure"}],
             "layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":1}],"groups":[]} },
                        { "id": "slab", "base_y": 0, THING "layout":{"shapes":[{"id":"s","type":"rectangle","operation":"add","min_x":24,"min_z":24,"max_x":30,"max_z":30,"floor":10,"height":1}],"groups":[]} }]}
            """.Replace("THING", thing ? "\"thing\": \"hut\"," : "");
        var drawn = GoalEyes.Of(WorldBuilder.Build(WithSlab(thing: true), SampleIntent()));
        var ground = GoalEyes.Of(WorldBuilder.Build(WithSlab(thing: false), SampleIntent()));

        await Assert.That(drawn.ThingAt!(27, 10, 27)).IsEqualTo("the thing on layer 'slab'");
        await Assert.That(drawn.ThingAt!(27, 0, 27)).IsNull();
        await Assert.That(ground.ThingAt!(27, 10, 27)).IsNull();
    }

    [Test]
    public async Task Every_wool_room_carries_a_sky_marker_in_its_own_wool_colour()
    {
        // No Build intent is authored here and none is needed: the cap is measured off the world the build
        // produced, and the markers hang five over it. Read off the resolved intent rather than re-derived —
        // what this test is about is the colour of each room's marker, and a second derivation of the
        // altitude is a second answer free to disagree with the one the stamp used.
        var built = WorldBuilder.Build(Layout, SampleIntent());
        var floorY = built.ResolvedIntent.Build!.MaxHeight!.Value + BuildCeiling.MarkerOver;

        // The default 10×10 shell centres on the (snapped) wool spawn point for each room.
        await Assert.That(built.World.GetBlock(-10, floorY + 1, 10)).IsEqualTo((Blocks.Wool, 14));   // red room
        await Assert.That(built.World.GetBlock(10, floorY + 1, 10)).IsEqualTo((Blocks.Wool, 11));    // blue room
    }

    [Test]
    public async Task A_wool_rooms_ground_is_the_terrain_it_stands_on()
    {
        // A room is entered through its region rather than through its floor, so nothing under it is sealed:
        // the ground keeps the material the plateau gave it, inside the shell and out in the piece's ring
        // alike, and the pad is the one course that is not terrain.
        // A raised plateau, so the sunk floor is a real course of ground rather than clamped off the world
        // bottom: solid to y=4, first air at y=5, so the room's floor is the platform's own top block.
        const string plateau =
            """
            {"setup":{"mirror_mode":"none","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":5}],"groups":[]} }]}
            """;
        var intent = SampleIntent();
        var piece = new PgmRectangle(-16, 4, -4, 16);
        intent = new MapIntent
        {
            Teams = intent.Teams, Spawns = intent.Spawns, Observer = intent.Observer, Meta = intent.Meta,
            Wools =
            [
                new WoolIntent
                {
                    Owner = "red", Color = "red", Spawn = new Pt(-10, 1, 10), Protection = [piece],
                    Doors = [StatedDoor.At(Side.South, (piece.MinX + piece.MaxX) / 2, piece.MaxZ)],
                    Monuments = [new MonumentIntent { Team = "blue" }],
                },
            ],
        };

        var built = WorldBuilder.Build(plateau, intent);
        var pad = built.ResolvedIntent.Wools![0].Spawn;
        await Assert.That(pad.Y).IsEqualTo(4);

        // The pad is wool at the floor course, and what carries it is the plateau rather than a plinth.
        await Assert.That(built.World.GetBlock((int)pad.X, (int)pad.Y, (int)pad.Z))
            .IsEqualTo((Blocks.Wool, 14));
        await Assert.That(built.World.GetBlock((int)pad.X, (int)pad.Y - 1, (int)pad.Z).Id)
            .IsNotEqualTo(Blocks.Bedrock);

        // …and the piece's own ring, outside the shell, is untouched ground where the entrance line runs.
        await Assert.That(built.World.GetBlock((int)piece.MinX, (int)pad.Y, (int)piece.MinZ).Id)
            .IsNotEqualTo(Blocks.Bedrock);
    }

    [Test]
    public async Task Team_tint_owns_terrain_by_island_and_leaves_anchorless_land_neutral()
    {
        // Three separate islands (no mirroring): a red-spawn island, a blue-spawn island, and one with no
        // anchor. Each is a height-5 plateau, so the painter walls their edges. Themed with Meadow — a
        // team-tinted wall is what this test is about, and unthemed stone carries no team colour at all.
        var layout = new SketchLayout
        {
            Setup = new SketchSetup { MirrorMode = "none", Center = new SketchCenter { Cx = 0, Cz = 0 } },
            Layers = [SketchLayer.Ground(
                [
                    new SketchShape { Id = "a", Type = "rectangle", Operation = "add", MinX = -30, MaxX = -10, MinZ = -10, MaxZ = 10, Height = 5 },
                    new SketchShape { Id = "b", Type = "rectangle", Operation = "add", MinX = 10, MaxX = 30, MinZ = -10, MaxZ = 10, Height = 5 },
                    new SketchShape { Id = "c", Type = "rectangle", Operation = "add", MinX = -5, MaxX = 5, MinZ = 30, MaxZ = 50, Height = 5 },
                ],
                [])],
            Themes = new Dictionary<string, JsonElement>
            {
                ["map"] = JsonSerializer.Deserialize<JsonElement>(TerrainThemeJson.Serialize(SeedFolder.Meadow)),
            },
            MapTheme = "map",
        }.ToJson();
        var intent = new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
            Spawns =
            [
                new SpawnIntent { Team = "red", Point = new Pt(-20, 5, 0), Yaw = 0 },
                new SpawnIntent { Team = "blue", Point = new Pt(20, 5, 0), Yaw = 180 },
            ],
            Observer = new ObserverIntent { Point = new Pt(0, 30, 0), Yaw = 0 },
            Meta = new MetaIntent { Name = "Islands", Authors = [] },
        };

        var w = WorldBuilder.Build(layout, intent).World;
        // A left edge (x=-30) → red clay wall (14); B right edge (x=29) → blue clay (11);
        // the anchorless island C edge → neutral light-grey clay (8).
        await Assert.That(w.GetBlock(-30, 2, 0)).IsEqualTo((Blocks.StainedClay, 14));
        await Assert.That(w.GetBlock(29, 2, 0)).IsEqualTo((Blocks.StainedClay, 11));
        await Assert.That(w.GetBlock(-5, 2, 40)).IsEqualTo((Blocks.StainedClay, 8));
        // A rim stays quartz regardless of team.
        await Assert.That(w.GetBlock(-30, 4, 0)).IsEqualTo((Blocks.QuartzBlock, 0));
    }

    [Test]
    public async Task Resolves_snapped_spawns_and_derived_monument_locations()
    {
        var built = WorldBuilder.Build(Layout, SampleIntent());
        var resolved = built.ResolvedIntent;

        // Spawns snapped to whole integers, Y = floor + 1 (standing on the cube floor).
        await Assert.That(resolved.Spawns[0].Point).IsEqualTo(new Pt(-20, 2, 0));

        // The red wool (captured by blue) has its monument located inside blue's spawn cube (near x=20),
        // and the world has a bedrock pedestal below + glass cap above that air cell.
        var mon = resolved.Wools![0].Monuments[0];
        await Assert.That(mon.Team).IsEqualTo("blue");
        await Assert.That(Math.Abs(mon.Location.X - 20) <= 4).IsTrue();

        var (mx, my, mz) = ((int)mon.Location.X, (int)mon.Location.Y, (int)mon.Location.Z);
        await Assert.That(built.World.GetBlock(mx, my, mz)).IsEqualTo((Blocks.Air, 0));           // placement cell
        await Assert.That(built.World.GetBlock(mx, my - 1, mz)).IsEqualTo((Blocks.Bedrock, 0));   // pedestal
        await Assert.That(built.World.GetBlock(mx, my + 1, mz).Id).IsEqualTo(Blocks.StainedGlass); // cap
    }

    [Test]
    public async Task A_capturer_without_a_spawn_gets_no_monument_rather_than_one_at_the_origin()
    {
        // green has no spawn cube, so it has no placement cell; the auto-wired wool must not emit a
        // green monument at (0,0,0).
        var intent = new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" },
                     new TeamDef { Id = "green", Color = "green" }],
            Spawns =
            [
                new SpawnIntent { Team = "red", Point = new Pt(-20, 1, 0), Yaw = 0 },
                new SpawnIntent { Team = "blue", Point = new Pt(20, 1, 0), Yaw = 180 },
            ],
            Wools = [new WoolIntent { Owner = "red", Color = "red", Spawn = new Pt(-10, 1, 10), Monuments = [] }],
            Observer = new ObserverIntent { Point = new Pt(0, 20, 0), Yaw = 0 },
            Meta = new MetaIntent { Name = "Test", Authors = [new AuthorIntent { Name = "alice" }] },
        };

        var mons = WorldBuilder.Build(Layout, intent).ResolvedIntent.Wools![0].Monuments;

        await Assert.That(mons.Any(m => m.Team == "blue")).IsTrue();           // blue has a spawn → kept
        await Assert.That(mons.Any(m => m.Team == "green")).IsFalse();         // green has no spawn → skipped
        await Assert.That(mons.Any(m => m.Location == new Pt(0, 0, 0))).IsFalse();  // no phantom at origin
    }

    [Test]
    public async Task A_gold_team_gets_an_orange_cube_not_white()
    {
        // "gold" is a chat colour with no wool of its own; it must coerce to orange (damage 1), not the
        // damage-0 white fallback. Its spawn (yaw 0 → door on the +Z wall) leaves the -Z wall strip intact.
        var intent = new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "gold", Color = "gold" }],
            Spawns =
            [
                new SpawnIntent { Team = "red", Point = new Pt(-20, 1, 0), Yaw = 180 },
                new SpawnIntent { Team = "gold", Point = new Pt(20, 1, 0), Yaw = 0 },
            ],
            Wools = [new WoolIntent { Owner = "red", Color = "red", Spawn = new Pt(-10, 1, 10), Monuments = [new MonumentIntent { Team = "gold" }] }],
            Observer = new ObserverIntent { Point = new Pt(0, 20, 0), Yaw = 0 },
            Meta = new MetaIntent { Name = "Test", Authors = [new AuthorIntent { Name = "alice" }] },
        };

        var built = WorldBuilder.Build(Layout, intent);
        // Gold cube anchored at (20,0), floor y=1: the -Z wall strip (layer 4 → y=5) is orange stained clay.
        await Assert.That(built.World.GetBlock(19, 5, -4)).IsEqualTo((Blocks.StainedClay, 1));
    }

    [Test]
    public async Task An_author_elevated_island_caps_the_cube_floor_instead_of_throwing()
    {
        // A very tall island pushes the surface to the world ceiling; the cube floor must clamp so its roof
        // stays under y=256 rather than throwing ArgumentOutOfRangeException mid-export.
        const string tall =
            """
            {"setup":{"mirror_mode":"rot_180","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":300}],"groups":[]} }]}
            """;
        var intent = new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }],
            Spawns = [new SpawnIntent { Team = "red", Point = new Pt(10, 1, 0), Yaw = 0 }],
            Wools = [],
            Observer = new ObserverIntent { Point = new Pt(0, 20, 0), Yaw = 0 },
            Meta = new MetaIntent { Name = "Tall", Authors = [new AuthorIntent { Name = "alice" }] },
        };

        var built = WorldBuilder.Build(tall, intent);   // must not throw
        // Floor clamped to MaxHeight - RoofLayer - 1 = 247; the 2×2 wool marker sits there.
        await Assert.That(built.World.GetBlock(10, 247, 0).Id).IsEqualTo(Blocks.Wool);
    }

    [Test]
    public async Task No_observer_stands_the_world_spawn_on_real_terrain_not_the_void()
    {
        // An off-origin footprint with no observer: the world spawn must land on an actual terrain column,
        // not float at (0, y, 0) over the void.
        const string offset =
            """
            {"setup":{"mirror_mode":"rot_180","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":10,"min_z":10,"max_x":35,"max_z":35,"height":5}],"groups":[]} }]}
            """;
        var intent = new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }],
            Spawns = [new SpawnIntent { Team = "red", Point = new Pt(20, 1, 20), Yaw = 0 }],
            Wools = [],
            Observer = null,
            Meta = new MetaIntent { Name = "NoObs", Authors = [new AuthorIntent { Name = "alice" }] },
        };

        var built = WorldBuilder.Build(offset, intent);

        await Assert.That(built.World.GetBlock(0, 0, 0).Id).IsEqualTo(Blocks.Air);                 // origin is off-island
        await Assert.That((built.SpawnX, built.SpawnZ)).IsNotEqualTo((0, 0));                       // not the naive origin
        await Assert.That(built.World.GetBlock(built.SpawnX, 0, built.SpawnZ).Id).IsEqualTo(Blocks.Bedrock);  // real column
    }

    [Test]
    public async Task A_build_area_over_the_void_is_outlined_in_redstone_at_y_one()
    {
        // A buildable platform clear of the terrain (which ends at x=40): the outline is the whole marker, and
        // the export path is what has to carry it — the geometry itself is BuildMarkerStamper's.
        var intent = SampleIntent();
        var built = WorldBuilder.Build(Layout, new MapIntent
        {
            Teams = intent.Teams, Spawns = intent.Spawns, Wools = intent.Wools,
            Observer = intent.Observer, Meta = intent.Meta,
            Build = new BuildIntent { MaxHeight = 40, Areas = [new PgmRectangle(50, 0, 58, 8)] },
        });

        // Ringed two blocks out on the west side, with the air gap and the platform itself left empty.
        await Assert.That(built.World.GetBlock(48, 1, 0)).IsEqualTo((Blocks.RedstoneWire, 0));
        await Assert.That(built.World.GetBlock(48, 1, -2)).IsEqualTo((Blocks.RedstoneWire, 0));   // the corner turn
        await Assert.That(built.World.GetBlock(49, 1, 0).Id).IsEqualTo(Blocks.Air);
        await Assert.That(built.World.GetBlock(54, 1, 4).Id).IsEqualTo(Blocks.Air);
    }

    // ── provenance ────────────────────────────────────────────────────────────────────────────
    // "A block does not know what placed it" — these prove the build itself records the answer instead,
    // against the exact fault the bug report names: a stamped room reads Structure whatever it is built
    // from, and terrain the painter finishes in a built-looking material stays Ground because nothing after
    // the rasterizer claimed it.

    [Test]
    public async Task A_wool_rooms_footprint_is_claimed_structure_regardless_of_what_it_is_built_from()
    {
        var built = WorldBuilder.Build(Layout, SampleIntent());

        // The default 10×10 shell centred on the (snapped) red wool spawn (-10, 10) — well inside its frame.
        await Assert.That(built.Provenance.TopAt(-10, 10)?.Pass).IsEqualTo(ProvenancePass.Structure);
        await Assert.That(built.Provenance.TopAt(20, 0)?.Pass).IsEqualTo(ProvenancePass.Structure);   // blue's spawn cube
    }

    [Test]
    public async Task Plain_terrain_the_painter_finishes_in_a_built_looking_material_stays_ground()
    {
        // A map-wide theme whose surface is stone brick (98) — exactly the material RenderCategories reads
        // as Structure by default (RenderCategoriesTests), and exactly what a town terrace or a mesa hull is
        // painted in on Ashen Quarry. Nothing stamps anything here: the whole board is one flat plaza.
        var themedLayout = new SketchLayout
        {
            Setup = new SketchSetup { MirrorMode = "rot_180", Center = new SketchCenter { Cx = 0, Cz = 0 } },
            Layers = [SketchLayer.Ground([new SketchShape
                {
                    Id = "a", Type = "rectangle", Operation = "add",
                    MinX = -40, MinZ = -40, MaxX = 40, MaxZ = 40, Height = 4,
                }],
                [])],
            Themes = new Dictionary<string, JsonElement>
            {
                ["map"] = JsonSerializer.Deserialize<JsonElement>(
                    TerrainThemeJson.Serialize(TerrainTheme.Default with { Surface = new BucketSetting(new SolidMaterial(98), 1) })),
            },
            MapTheme = "map",
        }.ToJson();

        var intent = new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }],
            Spawns = [new SpawnIntent { Team = "red", Point = new Pt(30, 4, -30), Yaw = 0 }],
            Wools = [],
            Observer = new ObserverIntent { Point = new Pt(0, 20, 0), Yaw = 0 },
            Meta = new MetaIntent { Name = "Plaza", Authors = [] },
        };
        var built = WorldBuilder.Build(themedLayout, intent);

        // The material alone reads Structure — proving the theme actually painted the built-looking block.
        // Surface top is y=4 (height 4), the one-block bedrock floor takes y=0, so the painted surface
        // course — the one this theme names stone brick — is the topmost solid block, y=3.
        var (blockId, _) = built.World.GetBlock(-20, 3, 20);
        await Assert.That(blockId).IsEqualTo(98);
        await Assert.That(RenderCategories.Of(blockId)).IsEqualTo(RenderCategory.Structure);

        // The recorded provenance disagrees, correctly: nothing stamped this column, so it is Ground.
        await Assert.That(built.Provenance.TopAt(-20, 20)?.Pass).IsEqualTo(ProvenancePass.Ground);

        // Well away from the spawn cube it stamped, which IS Structure.
        await Assert.That(built.Provenance.TopAt(30, -30)?.Pass).IsEqualTo(ProvenancePass.Structure);
    }

    // ── provenance owner ──────────────────────────────────────────────────────────────────────
    // "A claim wants an owner" — every stamp that claims Structure names which thing it is claiming for,
    // so a build with several stamped things records several distinct owners rather than one flat layer.

    [Test]
    public async Task Two_different_wool_rooms_claim_two_different_owners()
    {
        var built = WorldBuilder.Build(Layout, SampleIntent());

        var redOwner = built.Provenance.TopAt(-10, 10)?.Owner;    // red wool room
        var blueOwner = built.Provenance.TopAt(10, 10)?.Owner;    // blue wool room

        // Both rooms are identified, and the two are different things rather than two entries of one.
        await Assert.That(redOwner).IsNotNull();
        await Assert.That(blueOwner).IsNotNull();
        await Assert.That(redOwner!.Value.Identity).IsNotEqualTo(blueOwner!.Value.Identity);
    }

    [Test]
    public async Task A_wool_room_and_a_spawn_cube_claim_different_owners_even_though_both_are_structure()
    {
        var built = WorldBuilder.Build(Layout, SampleIntent());

        var woolOwner = built.Provenance.TopAt(-10, 10)?.Owner;   // red wool room
        var spawnOwner = built.Provenance.TopAt(20, 0)?.Owner;    // blue's spawn cube

        await Assert.That(built.Provenance.TopAt(-10, 10)?.Pass).IsEqualTo(ProvenancePass.Structure);
        await Assert.That(built.Provenance.TopAt(20, 0)?.Pass).IsEqualTo(ProvenancePass.Structure);
        await Assert.That(woolOwner).IsNotEqualTo(spawnOwner);
    }

    [Test]
    public async Task Every_column_of_a_ground_claim_shares_the_no_owner_reading()
    {
        var built = WorldBuilder.Build(Layout, SampleIntent());
        // Terrain far from every stamp: still plain rasterized ground, so its owner is the shared "nothing
        // identified" reading rather than a per-column identity nobody assigned it.
        await Assert.That(built.Provenance.TopAt(0, -30)?.Pass).IsEqualTo(ProvenancePass.Ground);
        await Assert.That(built.Provenance.TopAt(0, -30)?.Owner).IsNull();
    }

    [Test]
    public async Task Every_slice_of_the_authored_intent_survives_the_resolve()
    {
        // The resolve rebuilds the intent to hand back snapped spawns and derived monuments. It named its
        // fields once, and a named rebuild drops whatever was added to the record after it was written —
        // WaterLanes was, so a lane an author stored reached the resolve and never left it, and the export
        // clears the lane region before rewriting from this copy. Asserted over the whole record rather than
        // over that one field, so the next slice added cannot go the same way unnoticed.
        var intent = SampleIntent() with
        {
            WaterLanes = new WaterLaneIntent { Rects = [new PgmRectangle(-5, -5, 5, 5)] },
        };

        var built = WorldBuilder.Build(Layout, intent);

        await Assert.That(built.ResolvedIntent.WaterLanes).IsNotNull();
        await Assert.That(built.ResolvedIntent.WaterLanes!.Rects.Count).IsEqualTo(1);
    }

    // ── a claim covers what the stamp wrote and no more ───────────────────────────────────────
    /// <summary>A plateau carrying one wool room on a known 12×12 piece, so the only Structure claim on the
    /// board is that room's own and its bounds are arithmetic rather than a guess: the shell is the piece
    /// inset one block per side (WX1), so <c>[-15,-5) × [5,15)</c>.</summary>
    private static BuiltWorld WoolRoomOnly()
    {
        const string plateau =
            """
            {"setup":{"mirror_mode":"none","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":5}],"groups":[]} }]}
            """;
        var piece = new PgmRectangle(-16, 4, -4, 16);
        return WorldBuilder.Build(plateau, new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
            Observer = new ObserverIntent { Point = new Pt(0, 20, 0), Yaw = 0 },
            Meta = new MetaIntent { Name = "Test", Authors = [new AuthorIntent { Name = "alice" }] },
            Wools =
            [
                new WoolIntent
                {
                    Owner = "red", Color = "red", Spawn = new Pt(-10, 1, 10), Protection = [piece],
                    Stamp = new StampId("wool", "w0", 0),
                    Doors = [StatedDoor.At(Side.South, (piece.MinX + piece.MaxX) / 2, piece.MaxZ)],
                    Monuments = [new MonumentIntent { Team = "blue" }],
                },
            ],
        });
    }

    /// <summary>The same plateau carrying one approach wall: 25 blocks along x, 2 across z, so the two
    /// conventions disagree visibly on both axes rather than only on a square.</summary>
    private static BuiltWorld WallOnly()
    {
        const string plateau =
            """
            {"setup":{"mirror_mode":"none","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":5}],"groups":[]} }]}
            """;
        return WorldBuilder.Build(plateau, new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }],
            Observer = new ObserverIntent { Point = new Pt(0, 20, 0), Yaw = 0 },
            Meta = new MetaIntent { Name = "Test", Authors = [new AuthorIntent { Name = "alice" }] },
            Structures = new StructureIntent
            {
                Walls = [new WallStructure([[-10, 5], [15, 5]], 8, new StampId("wall", "w0", 0))],
            },
        });
    }

    [Test]
    public async Task A_walls_claim_stops_where_its_bedrock_does()
    {
        // StampWall fills [minX, maxX) and ClaimRect walks max-inclusive, so a rect carried across by hand
        // recorded a bedrock line a column wider on each axis than the one a player meets. Every read that
        // trusts the sidecar draws it that way, and a wall's thickness is exactly what decides whether it can
        // be built over.
        var built = WallOnly();

        // The last column inside the footprint carries the bedrock and the claim that names it.
        await Assert.That(built.World.GetBlock(14, 2, 5).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(built.Provenance.TopAt(14, 5)?.Owner?.Kind).IsEqualTo("wall");

        // One column past the max-exclusive bound on either axis: no bedrock, and no claim.
        foreach (var (x, z) in new[] { (15, 5), (14, 6), (15, 6) })
        {
            await Assert.That((x, z, built.World.GetBlock(x, 2, z).Id)).IsNotEqualTo((x, z, Blocks.Bedrock));
            await Assert.That((x, z, built.Provenance.TopAt(x, z)?.Owner?.Kind)).IsEqualTo((x, z, (string?)null));
        }
    }

    [Test]
    public async Task Every_column_a_wall_claims_carries_the_wall()
    {
        // The invariant over the whole footprint rather than at a corner: as many claimed columns as the
        // stamp filled, each of them bedrock. A rect one wider on either axis fails along the whole edge —
        // 26 x 3 = 78 claimed against the 25 x 2 = 50 that were built.
        var built = WallOnly();

        var claimed = 0;
        for (var x = -15; x <= 20; x++)
        for (var z = 0; z <= 10; z++)
        {
            if (built.Provenance.TopAt(x, z)?.Owner is not { Kind: "wall" }) continue;
            claimed++;
            await Assert.That((x, z, built.World.GetBlock(x, 2, z).Id)).IsEqualTo((x, z, Blocks.Bedrock));
        }

        await Assert.That(claimed).IsEqualTo(25 * 2);   // [-10,15) x [4,6), max-exclusive on both axes
    }

    [Test]
    public async Task A_room_claims_exactly_the_columns_its_frame_covers()
    {
        // The stamp's footprint is max-EXCLUSIVE — FoundationCells walks [minX, maxX) — and ClaimRect's is
        // max-inclusive, so a rect carried across by hand claims a column past the room on each axis. Asserted
        // over the whole footprint rather than at a corner: a rect one wider on either axis claims 121 where
        // the room covers 100.
        var built = WoolRoomOnly();

        var claimed = 0;
        for (var x = -25; x <= 5; x++)
        for (var z = -5; z <= 25; z++)
            if (built.Provenance.StackAt(x, z).Any(claim => claim.Owner is { Kind: "wool" })) claimed++;

        await Assert.That(claimed).IsEqualTo(10 * 10);   // [-15,-5) x [5,15), the piece inset one per side

        // One column past the max-exclusive bound on either axis belongs to nothing the room stamped.
        foreach (var (x, z) in new[] { (-5, 14), (-6, 15), (-5, 15) })
            await Assert.That((x, z, built.Provenance.StackAt(x, z).Any(claim => claim.Owner is { Kind: "wool" }))).IsEqualTo((x, z, false));
    }

    // ── a stamp switched off is not stamped ─────────────────────────────────────────────────────────────

    private static int Count(VoxelWorld world, int block, int minY = 0, int maxY = 60)
    {
        var count = 0;
        for (var x = -60; x <= 60; x++)
        for (var z = -60; z <= 60; z++)
        for (var y = minY; y <= maxY; y++)
            if (world.GetBlock(x, y, z).Id == block) count++;
        return count;
    }

    [Test]
    public async Task A_build_area_with_its_outline_off_is_not_outlined()
    {
        var intent = SampleIntent();
        var built = WorldBuilder.Build(Layout, intent with
        {
            Build = new BuildIntent { MaxHeight = 40, Areas = [new PieceArea(50, 0, 58, 8, StampsOff: [StampSwitches.Outline])] },
        });

        await Assert.That(built.World.GetBlock(48, 1, 0).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_wall_with_its_bedrock_off_stands_nowhere_and_claims_nothing()
    {
        var walled = WallOnly();
        var unwalled = WorldBuilder.Build(
            """
            {"setup":{"mirror_mode":"none","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":5}],"groups":[]} }]}
            """,
            new MapIntent
            {
                Teams = [new TeamDef { Id = "red", Color = "red" }],
                Observer = new ObserverIntent { Point = new Pt(0, 20, 0), Yaw = 0 },
                Meta = new MetaIntent { Name = "Test", Authors = [new AuthorIntent { Name = "alice" }] },
                Structures = new StructureIntent
                {
                    Walls = [new WallStructure([[-10, 5], [15, 5]], 8, new StampId("wall", "w0", 0), StampsOff: [StampSwitches.Wall])],
                },
            });

        await Assert.That(walled.World.GetBlock(14, 6, 5).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(unwalled.World.GetBlock(14, 6, 5).Id).IsNotEqualTo(Blocks.Bedrock);
        await Assert.That(unwalled.Provenance.TopAt(14, 5)?.Owner?.Kind).IsNotEqualTo("wall");
    }

    [Test]
    public async Task A_wool_room_with_its_loot_and_marker_off_stamps_neither()
    {
        var intent = SampleIntent();
        var stamped = WorldBuilder.Build(Layout, intent);
        var bare = WorldBuilder.Build(Layout, intent with
        {
            Wools = [.. intent.Wools!.Select(wool => wool with { StampsOff = [StampSwitches.Loot, StampSwitches.Marker] })],
        });
        var ceiling = stamped.ResolvedIntent.Build!.MaxHeight!.Value + 1;

        await Assert.That(Count(stamped.World, Blocks.Chest)).IsGreaterThan(0);
        await Assert.That(Count(bare.World, Blocks.Chest)).IsEqualTo(0);
        await Assert.That(Count(stamped.World, Blocks.Wool, ceiling, 255)).IsGreaterThan(0);
        await Assert.That(Count(bare.World, Blocks.Wool, ceiling, 255)).IsEqualTo(0);
    }
}
