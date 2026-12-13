using System.Text.Json;
using PgmStudio.Pgm.Boards;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests;

/// <summary>
/// The plan compiler's building blocks: team defs from the orbit order, facing→yaw, orbit fanning of spawns
/// and wools, auto/explicit wool colours, fanned+deduped build areas, and the framed bbox. Full seed
/// regression lives in <see cref="BoardSeedGoldenTests"/>.
/// </summary>
public sealed class BoardCompilerTests
{
    private static BoardModel Plan(string json) => BoardModel.Parse(json)!;

    /// <summary>The compiled board's first layer as a reader sees it, with the rooms drawn in from the
    /// compiled intent.</summary>
    private static List<SketchShape> Drawn(SketchLayout layout, PgmStudio.Pgm.Authoring.MapIntent intent) =>
        SketchLayout.Stack(SketchLayout.Parse(RoomShapes.Project(layout.ToJson(), intent)))[0].Shapes;
    /// <summary>A wall word turned through a half turn, which is what <c>rot_180</c> does to every wall.</summary>
    private static string Turned(string edge) => edge switch
    {
        EdgeWords.North => EdgeWords.South, EdgeWords.South => EdgeWords.North,
        EdgeWords.West => EdgeWords.East, _ => EdgeWords.West,
    };

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static string Ser(object o) => JsonSerializer.Serialize(o, Web);

    private const string Unit = """
        "pieces":[ {"id":"lane","role":"lane","rect":[1,5,2,6]}, {"id":"wr","role":"wool-room","rect":[-3,5,2,2]} ],
        "placements":{ "spawns":[ {"piece":"lane","at":[5,25],"facing":"front"} ],
                       "wools":[ {"piece":"wr","at":[5,5]} ] }
        """;

    [Test]
    public async Task Rot_180_yields_two_teams_red_and_blue()
    {
        var (_, intent) = BoardCompiler.Compile(Plan($$"""{ "plan":2, "globals":{"cell":5,"symmetry":"rot_180"}, {{Unit}} }"""));
        await Assert.That(intent.Teams!.Select(t => t.Id)).IsEquivalentTo(new[] { "red", "blue" });
        await Assert.That(intent.Spawns.Count).IsEqualTo(2);
        await Assert.That(intent.Wools!.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Protection_and_room_are_the_marker_pieces_full_footprint()
    {
        var (_, intent) = BoardCompiler.Compile(Plan($$"""{ "plan":2, "globals":{"cell":5,"symmetry":"rot_180"}, {{Unit}} }"""));
        // Spawn protection = the whole 'lane' piece (rect [1,5,2,6] → blocks x 5..15, z 25..55), not the
        // smaller stamped cube around the spawn point.
        var prot = intent.Spawns.Single(s => s.Team == "red").Protection.Single();
        await Assert.That((prot.MinX, prot.MinZ, prot.MaxX, prot.MaxZ)).IsEqualTo((5d, 25d, 15d, 55d));
        // Wool room = the whole 'wr' piece (rect [-3,5,2,2] → blocks x -15..-5, z 25..35).
        var room = intent.Wools!.First(w => w.Owner == "red").Protection.Single();
        await Assert.That((room.MinX, room.MinZ, room.MaxX, room.MaxZ)).IsEqualTo((-15d, 25d, -5d, 35d));
    }

    [Test]
    [Arguments("mirror_x", true)]
    [Arguments("mirror_z", true)]
    [Arguments("rot_180", false)]
    public async Task A_rooms_image_says_whether_the_orbit_reflected_it(string mode, bool reflects)
    {
        // A reflection swaps a room's hands and a rotation keeps them, so the fan hands the stamper which one
        // it did. The authored unit is never reflected.
        var (_, intent) = BoardCompiler.Compile(Plan($$"""{ "plan":2, "globals":{"cell":5,"symmetry":"{{mode}}"}, {{Unit}} }"""));
        await Assert.That(intent.Spawns.Select(s => (s.Stamp.Image, s.Reflected)))
            .IsEquivalentTo(new[] { (0, false), (1, reflects) });
        await Assert.That(intent.Wools!.Select(w => (w.Stamp.Image, w.Reflected)))
            .IsEquivalentTo(new[] { (0, false), (1, reflects) });
    }

    /// <summary>Who a map is by is the plan's to say as much as its name is, so the compiled intent's meta
    /// carries all three — a bare string a name, an object a name with a note.</summary>
    [Test]
    public async Task The_plans_name_authors_and_contributors_reach_the_intent()
    {
        var (_, intent) = BoardCompiler.Compile(Plan($$"""
            { "plan":2, "globals":{"cell":5,"symmetry":"rot_180"},
              "meta":{"name":"Weirgate","authors":["the technique cards"],
                      "contributors":[{"name":"Opus","contribution":"relief"}]},
              {{Unit}} }
            """));

        await Assert.That(intent.Meta!.Name).IsEqualTo("Weirgate");
        await Assert.That(intent.Meta.Authors.Select(a => a.Name)).IsEquivalentTo(new[] { "the technique cards" });
        await Assert.That(intent.Meta.Contributors.Single().Contribution).IsEqualTo("relief");
    }

    [Test]
    public async Task Rot_90_yields_four_teams_in_orbit_order()
    {
        var (_, intent) = BoardCompiler.Compile(Plan($$"""{ "plan":2, "globals":{"symmetry":"rot_90"}, {{Unit}} }"""));
        await Assert.That(intent.Teams!.Select(t => t.Id).ToList()).IsEquivalentTo(new[] { "red", "blue", "yellow", "green" });
        await Assert.That(intent.Spawns.Count).IsEqualTo(4);
    }

    [Test]
    public async Task Front_facing_spawn_faces_the_centre()
    {
        var (_, intent) = BoardCompiler.Compile(Plan($$"""{ "plan":2, "globals":{"cell":5,"symmetry":"rot_180"}, {{Unit}} }"""));
        var red = intent.Spawns.Single(s => s.Team == "red");
        // team-0 spawn resolves to block (10,50); front (toward 0,0) quantizes to -Z → yaw 180
        await Assert.That(red.Point.X).IsEqualTo(10);
        await Assert.That(red.Point.Z).IsEqualTo(50);
        await Assert.That(red.Yaw).IsEqualTo(180);
        var blue = intent.Spawns.Single(s => s.Team == "blue");
        await Assert.That(blue.Yaw).IsEqualTo(0);       // rot_180 image faces +Z
    }

    [Test]
    public async Task Right_facing_is_absolute_plus_x_on_the_authored_unit_and_rotates_on_the_orbit_image()
    {
        // facing is absolute (front=−z, back=+z, left=−x, right=+x): an authored `right` spawn faces +x (east,
        // yaw 270) on team 0, independent of where the piece sits, and its rot_180 image faces −x (west, yaw 90).
        var p = Plan("""
        { "plan":2, "globals":{"symmetry":"rot_180","cell":5},
          "pieces":[ {"id":"lane","role":"piece","rect":[1,5,2,6]} ],
          "placements":{ "spawns":[ {"piece":"lane","at":[5,25],"facing":"right"} ] } }
        """);
        var (_, intent) = BoardCompiler.Compile(p);
        var red = intent.Spawns.Single(s => s.Team == "red");
        await Assert.That(red.Point.X).IsEqualTo(10);
        await Assert.That(red.Point.Z).IsEqualTo(50);
        await Assert.That(red.Yaw).IsEqualTo(270);      // +x faces east
        var blue = intent.Spawns.Single(s => s.Team == "blue");
        await Assert.That(blue.Yaw).IsEqualTo(90);      // rot_180 image faces −x (west)
    }

    [Test]
    public async Task First_wool_takes_the_team_colour()
    {
        var (_, intent) = BoardCompiler.Compile(Plan($$"""{ "plan":2, "globals":{"cell":5,"symmetry":"rot_180"}, {{Unit}} }"""));
        await Assert.That(intent.Wools!.Single(w => w.Owner == "red").Color).IsEqualTo("red");
        await Assert.That(intent.Wools!.Single(w => w.Owner == "blue").Color).IsEqualTo("blue");
    }

    [Test]
    public async Task An_explicit_wool_colour_is_respected()
    {
        var p = Plan("""
        { "plan":2, "globals":{"cell":5,"symmetry":"rot_180"},
          "pieces":[ {"id":"lane","role":"lane","rect":[1,5,2,6]} ],
          "placements":{ "wools":[ {"piece":"lane","at":[5,5],"color":"magenta"} ] } }
        """);
        var (_, intent) = BoardCompiler.Compile(p);
        await Assert.That(intent.Wools!.All(w => w.Color == "magenta")).IsTrue();
    }

    [Test]
    public async Task Build_areas_fan_across_the_orbit_and_dedupe_self_images()
    {
        var p = Plan("""
        { "plan":2, "globals":{"symmetry":"rot_180","cell":5},
          "pieces":[ {"id":"lane","role":"lane","rect":[1,5,2,6]} ],
          "zones":[ {"id":"mid","rect":[-3,-5,6,10]}, {"id":"bridge","rect":[3,7,2,2]} ] }
        """);
        var (_, intent) = BoardCompiler.Compile(p);
        // the centred band is its own rot_180 image → one area; the bridge fans to two
        await Assert.That(intent.Build!.Areas.Count).IsEqualTo(3);
    }

    /// <summary>The observer's height still comes off the plan's nominal surface — it is a camera position on
    /// a flat board, and there is no built terrain when this runs. The build ceiling deliberately does not:
    /// it is left unset here, because the answer is twenty blocks over the ground the world build produces and
    /// that ground does not exist yet. A number asserted here would be the one the export overwrites.</summary>
    [Test]
    public async Task Observer_defaults_to_surface_plus_fifteen_and_the_ceiling_is_left_to_the_world_build()
    {
        var (_, intent) = BoardCompiler.Compile(Plan($$"""
        { "plan":2, "globals":{"symmetry":"rot_180","surface":9}, {{Unit}} }
        """));
        await Assert.That(intent.Observer!.Point.Y).IsEqualTo(24);
        await Assert.That(intent.Build!.MaxHeight).IsNull();
    }

    [Test]
    public async Task A_half_cell_marker_offset_resolves_to_a_2_5_block_coordinate()
    {
        // a .5 offset on the half-cell lattice lands the marker on a 2.5-block half-cell: piece origin block
        // (0,0) + 0.5·5. The raw fractional coordinate flows through un-rounded (downstream floors it).
        var p = Plan("""
        { "plan":2, "globals":{"symmetry":"rot_180","cell":5},
          "pieces":[ {"id":"lane","role":"lane","rect":[0,0,2,2]} ],
          "placements":{ "wools":[ {"piece":"lane","at":[2.5,2.5]} ] } }
        """);
        var (_, intent) = BoardCompiler.Compile(p);
        await Assert.That(intent.Wools!.Any(w => w.Spawn.X == 2.5 && w.Spawn.Z == 2.5)).IsTrue();
    }

    [Test]
    public async Task A_buffer_overlapping_terrain_compiles_identically_to_the_plan_without_it()
    {
        // A buffer is non-generating: even one overlapping a terrain piece must leave the compiled pair byte-
        // identical — same layout shapes + fanned bbox, same intent (teams/spawns/wools/build/structures).
        const string unit = """
            "pieces":[ {"id":"lane","role":"lane","rect":[1,5,2,6]}, {"id":"wr","role":"wool-room","rect":[-3,5,2,2]} ],
            "placements":{ "spawns":[ {"piece":"lane","at":[5,25],"facing":"front"} ],
                           "wools":[ {"piece":"wr","at":[5,5]} ] }
            """;
        var (baseLayout, baseIntent) = BoardCompiler.Compile(Plan($$"""{ "plan":2, "globals":{"symmetry":"rot_180","cell":5}, {{unit}} }"""));
        var (bufLayout, bufIntent) = BoardCompiler.Compile(Plan($$"""
            { "plan":2, "globals":{"symmetry":"rot_180","cell":5},
              "pieces":[ {"id":"lane","role":"lane","rect":[1,5,2,6]}, {"id":"wr","role":"wool-room","rect":[-3,5,2,2]},
                         {"id":"buffer","role":"buffer","rect":[1,5,2,2]} ],
              "placements":{ "spawns":[ {"piece":"lane","at":[5,25],"facing":"front"} ],
                             "wools":[ {"piece":"wr","at":[5,5]} ] } }
            """));

        await Assert.That(Ser(bufLayout)).IsEqualTo(Ser(baseLayout));
        await Assert.That(Ser(bufIntent)).IsEqualTo(Ser(baseIntent));
    }

    [Test]
    public async Task Land_connected_pieces_union_into_one_shape()
    {
        // two abutting same-surface bars → one unioned shape, one island
        var p = Plan("""
        { "plan":2, "globals":{"symmetry":"rot_180","cell":5,"surface":9},
          "pieces":[ {"id":"a","role":"lane","rect":[0,0,2,4]}, {"id":"b","role":"lane","rect":[0,4,2,4]} ] }
        """);
        var (layout, _) = BoardCompiler.Compile(p);
        await Assert.That(SketchLayout.Stack(layout)[0].Shapes.Count).IsEqualTo(1);
        await Assert.That(SketchLayout.Stack(layout)[0].Groups.Count).IsEqualTo(1);
        await Assert.That(SketchLayout.Stack(layout)[0].Groups[0].Mirrors).IsTrue();
    }

    [Test]
    public async Task Named_shapes_fuse_only_the_pieces_named_alike_and_stay_one_group()
    {
        // three abutting same-surface bars, the first two named one shape and the third another → two shapes, each
        // named for its shape and its surface, in the one island
        var p = Plan("""
        { "plan":2, "globals":{"symmetry":"rot_180","cell":5,"surface":9},
          "pieces":[ {"id":"a","role":"lane","rect":[0,0,2,4]}, {"id":"b","role":"lane","rect":[0,4,2,4]},
                     {"id":"c","role":"lane","rect":[2,0,2,8]} ] }
        """);
        var (layout, _) = BoardCompiler.Compile(p, id => id == "c" ? "front" : "hub");
        var ground = SketchLayout.Stack(layout)[0];
        await Assert.That(ground.Shapes.Select(s => s.Id).Order().ToList()).IsEquivalentTo(new[] { "front-9", "hub-9" });
        await Assert.That(ground.Groups.Single().ShapeIds.Order().ToList()).IsEquivalentTo(new[] { "front-9", "hub-9" });
    }

    // A spawn-role piece abutting a wool-room-role piece at one surface, where the
    // single-height generator fuses same-plane pieces into one polygon.
    private const string StructuralUnit = """
        { "plan":2, "globals":{"symmetry":"rot_180","cell":5,"surface":9},
          "pieces":[ {"id":"sp","role":"spawn","rect":[0,0,2,2]}, {"id":"wr","role":"wool-room","rect":[2,0,2,2]} ],
          "placements":{ "spawns":[ {"piece":"sp","at":[5,5],"facing":"front"} ],
                         "wools":[ {"piece":"wr","at":[5,5]} ] } }
        """;

    [Test]
    public async Task Structural_pieces_surface_as_locked_role_rectangles_distinct_from_the_fused_terrain()
    {
        var (layout, intent) = BoardCompiler.Compile(Plan(StructuralUnit));
        var shapes = Drawn(layout, intent);
        var spawns  = shapes.Where(s => s.Role == "spawn").ToList();
        var wools   = shapes.Where(s => s.Role == "woolRoom").ToList();
        var terrain = shapes.Where(s => s.Role is null).ToList();

        // Both teams' spawn + wool room surface as their own labelled rectangles, named by their pieces' ids
        // and coloured for the sketch.
        await Assert.That(spawns.Count).IsEqualTo(2);
        await Assert.That(wools.Count).IsEqualTo(2);
        await Assert.That(spawns.All(s => s.Type == "rectangle")).IsTrue();
        await Assert.That(spawns.Select(s => s.Id)).IsEquivalentTo(intent.Spawns.Select(spawn => spawn.Id));
        await Assert.That(spawns.Single(s => s.Id == "spawn-red").Color).IsEqualTo("red");
        await Assert.That(wools.Select(w => w.Id)).IsEquivalentTo(new[] { "wool-red-red", "wool-blue-blue" });

        // The stored layout holds none of them: only what it states about each room's ground, every orbit image
        // at the authored room's height and with its doors turned onto the image.
        await Assert.That(SketchLayout.Stack(layout)[0].Shapes.Any(s => s.Role is not null)).IsFalse();
        await Assert.That(layout.Rooms!.Keys)
            .IsEquivalentTo(new[] { "spawn-red", "spawn-blue", "wool-red-red", "wool-blue-blue" });
        await Assert.That(layout.Rooms["spawn-red"].ReliefScope).IsNull();
        await Assert.That(layout.Rooms["spawn-blue"].Height).IsEqualTo(layout.Rooms["spawn-red"].Height);
        await Assert.That(layout.Rooms["wool-blue-blue"].Height).IsEqualTo(layout.Rooms["wool-red-red"].Height);
        await Assert.That(layout.Rooms["spawn-blue"].Doors!.Select(Turned))
            .IsEquivalentTo(layout.Rooms["spawn-red"].Doors!);

        // The terrain the pieces sit on has fused to fewer polygons than there are structural pieces — the very
        // case the annotation exists to survive.
        await Assert.That(terrain.Count).IsLessThan(spawns.Count + wools.Count);
    }

    // The same unit with both rooms stating a building, which is what the editor's own seeder writes onto a
    // drawn role piece.
    private const string StatedBuildings = """
        { "plan":2, "globals":{"symmetry":"rot_180","cell":5,"surface":9},
          "pieces":[ {"id":"sp","role":"spawn","rect":[0,0,2,2]}, {"id":"wr","role":"wool-room","rect":[2,0,2,2]} ],
          "placements":{ "spawns":[ {"piece":"sp","at":[5,5],"facing":"front","footprint":[1,1,8,6]} ],
                         "wools":[ {"piece":"wr","at":[5,5],"footprint":[1,1,8,8]} ] } }
        """;

    [Test]
    public async Task Each_region_carries_the_building_raised_inside_it()
    {
        var (layout, intent) = BoardCompiler.Compile(Plan(StatedBuildings));
        var shapes = Drawn(layout, intent);
        var buildings = shapes.Where(s => s.Role == StructuralRoles.Building).ToList();

        // One per room, named off the region shape it stands in, and carrying no height of its own — the
        // region is what a group's relief is held against.
        await Assert.That(buildings.Count).IsEqualTo(4);
        await Assert.That(buildings.Select(b => b.Id))
            .IsEquivalentTo(new[] { "spawn-red-building", "spawn-blue-building",
                                    "wool-red-red-building", "wool-blue-blue-building" });
        await Assert.That(buildings.All(b => b.Height is null && b.ReliefScope is null && b.Doors is null))
            .IsTrue();

        // Each stands inside the region it belongs to, and is the same rectangle the intent hands the export.
        foreach (var region in shapes.Where(s => s.Role is StructuralRoles.Spawn or StructuralRoles.WoolRoom))
        {
            var building = buildings.Single(b => b.Id == $"{region.Id}-building");
            await Assert.That(building.MinX >= region.MinX && building.MinZ >= region.MinZ
                              && building.MaxX <= region.MaxX && building.MaxZ <= region.MaxZ).IsTrue();
        }
        var spawnBuilding = buildings.Single(b => b.Id == "spawn-red-building");
        var spawnFootprint = intent.Spawns.Single(sp => sp.Team == "red").House!.Room!.Value;
        await Assert.That((spawnBuilding.MinX, spawnBuilding.MinZ, spawnBuilding.MaxX, spawnBuilding.MaxZ))
            .IsEqualTo(((int)spawnFootprint.MinX, (int)spawnFootprint.MinZ,
                        (int)spawnFootprint.MaxX, (int)spawnFootprint.MaxZ));
    }

    [Test]
    public async Task A_room_that_states_no_building_is_drawn_with_the_one_it_is_raised_as()
    {
        // A room stating no house is still a building in the world, so it is drawn as the default WX1 raises
        // and a drag on it starts from there.
        var (layout, intent) = BoardCompiler.Compile(Plan(StructuralUnit));
        var shapes = Drawn(layout, intent);
        var raised = intent.Spawns.Select(spawn => (spawn.Id, spawn.Raised()!.Room!.Value))
            .Concat((intent.Wools ?? []).Select(wool => (wool.Id, wool.Raised()!.Room!.Value)))
            .Where(room => intent.Spawns.All(spawn => spawn.Id != room.Id || spawn.House is null)
                           && (intent.Wools ?? []).All(wool => wool.Id != room.Id || wool.House is null))
            .ToList();
        await Assert.That(raised.Count).IsEqualTo(4);
        foreach (var (id, room) in raised)
        {
            var building = shapes.Single(s => s.Id == $"{id}-building");
            await Assert.That((building.MinX, building.MinZ, building.MaxX, building.MaxZ))
                .IsEqualTo((room.MinX, room.MinZ, room.MaxX, room.MaxZ)).Because(id);
        }
    }

    [Test]
    public async Task Structural_role_shapes_contribute_no_terrain_cells()
    {
        var (layout, intent) = BoardCompiler.Compile(Plan(StructuralUnit));
        var withRoles = SketchRasterizer.Rasterize(RoomShapes.Project(layout.ToJson(), intent)).ToHashSet();

        // The layout alone, which holds no room shape — an identical footprint proves the rasterizer never
        // turned a locked annotation into ground (they overlap the fused terrain but add nothing to it).
        var terrainOnly = SketchRasterizer.Rasterize(layout.ToJson()).ToHashSet();

        await Assert.That(terrainOnly.Count).IsGreaterThan(0);
        await Assert.That(withRoles.SetEquals(terrainOnly)).IsTrue();
    }

    [Test]
    public async Task Disjoint_same_surface_patches_bridged_by_another_surface_each_get_a_shape()
    {
        // one component: a surface-9 bridge shares a land border with two surface-11 patches that do not touch
        // each other (a gap between them). The surface-11 group is disjoint yet both patches must surface — the
        // union must not drop the smaller one.
        var p = Plan("""
        { "plan":2, "globals":{"symmetry":"rot_180","cell":5,"surface":9},
          "pieces":[ {"id":"bridge","role":"piece","rect":[0,0,6,2]},
                     {"id":"a","role":"piece","rect":[0,2,2,2],"surface":11},
                     {"id":"b","role":"piece","rect":[4,2,2,2],"surface":11} ] }
        """);
        var (layout, _) = BoardCompiler.Compile(p);
        // one island (all three pieces one component), one surface-9 shape, two surface-11 shapes
        await Assert.That(SketchLayout.Stack(layout)[0].Groups.Count).IsEqualTo(1);
        var surface11 = SketchLayout.Stack(layout)[0].Shapes.Where(s => s.Height == 11).ToList();
        await Assert.That(surface11.Count).IsEqualTo(2);
        // the two patches are A's block box x[0,10]z[10,20] and B's x[20,30]z[10,20]
        var boxes = surface11.Select(s => Bbox(s.Vertices!)).ToHashSet();
        await Assert.That(boxes.SetEquals(new[] { (0, 10, 10, 20), (20, 10, 30, 20) })).IsTrue();
    }

    // The integer bounding box (minX, minZ, maxX, maxZ) of a ring's vertices.
    private static (int, int, int, int) Bbox(IReadOnlyList<double[]> ring) =>
        ((int)ring.Min(v => v[0]), (int)ring.Min(v => v[1]), (int)ring.Max(v => v[0]), (int)ring.Max(v => v[1]));

    [Test]
    public async Task A_staircase_of_narrow_steps_compiles_to_one_island_with_a_shape_per_plateau()
    {
        // the author's idiom: a 1x3 bar plus three stepped 1x1 pieces (distinct surfaces), each meeting the
        // others over a 5-block (narrow) border. Narrow seams connect, so all four join one component and union
        // into a single island; the union splits into one shape per distinct surface (a stacked plateau).
        var p = Plan("""
        { "plan":2, "globals":{"symmetry":"rot_180","cell":5,"surface":9},
          "pieces":[ {"id":"bar","role":"piece","rect":[0,0,1,3]},
                     {"id":"step1","role":"piece","rect":[1,0,1,1]},
                     {"id":"step2","role":"piece","rect":[1,1,1,1],"surface":11},
                     {"id":"step3","role":"piece","rect":[1,2,1,1],"surface":13} ] }
        """);
        var (layout, _) = BoardCompiler.Compile(p);
        await Assert.That(SketchLayout.Stack(layout)[0].Groups.Count).IsEqualTo(1);
        // one shape per plateau: base 9 (bar + step1 unioned), 11, 13.
        await Assert.That(SketchLayout.Stack(layout)[0].Shapes.Count).IsEqualTo(3);
        await Assert.That(SketchLayout.Stack(layout)[0].Shapes.Select(s => s.Height!.Value).OrderBy(h => h).ToList())
            .IsEquivalentTo(new[] { 9d, 11d, 13d });
    }

    // The compiled layout's solid (x,z) footprint — what the world is actually built from.
    private static HashSet<(int, int)> Footprint(SketchLayout layout) =>
        [.. SketchRasterizer.Rasterize(JsonSerializer.Serialize(layout, SketchLayout.Json))];

    [Test]
    public async Task A_ring_of_pieces_keeps_its_enclosed_void()
    {
        // Four pieces frame a one-cell hole at cell (1,1) — blocks 5..10 on both axes. The patch's outline is
        // only its outer boundary, so without the declared void the hole would rasterize as solid ground.
        var (layout, _) = BoardCompiler.Compile(Plan("""
        { "plan":2, "globals":{"symmetry":"rot_180","cell":5,"surface":9},
          "pieces":[ {"id":"n","role":"piece","rect":[0,0,3,1]}, {"id":"s","role":"piece","rect":[0,2,3,1]},
                     {"id":"w","role":"piece","rect":[0,1,1,1]}, {"id":"e","role":"piece","rect":[2,1,1,1]} ] }
        """));
        var hole = SketchLayout.Stack(layout)[0].Shapes.Single(s => s.Operation == "subtract");
        await Assert.That(Bbox(hole.Vertices!)).IsEqualTo((5, 5, 10, 10));
        // it joins the island of the body that encloses it, so it mirrors with that body
        await Assert.That(SketchLayout.Stack(layout)[0].Groups.Single().ShapeIds.Contains(hole.Id)).IsTrue();

        var cells = Footprint(layout);
        await Assert.That(cells.Contains((7, 7))).IsFalse();      // inside the hole — void
        await Assert.That(cells.Contains((2, 2))).IsTrue();       // on the frame — ground
        await Assert.That(cells.Contains((-7, -7))).IsFalse();    // the rot_180 copy's hole, void too
    }

    [Test]
    public async Task Every_colour_the_compiler_picks_is_a_dye_PGM_resolves()
    {
        // A wool that states no colour has one picked: the team's colour for a team's first, then a cursor
        // over distinct dyes. Both sources are lists the compiler holds rather than the dye set itself, so
        // what has to hold is that the words they hand out are words PGM resolves — a colour it cannot
        // resolve is a map that will not load, and nothing between here and the server would say so.
        // rot_90 is the widest fan there is (four teams), so it exercises the whole team half of the choice.
        var (_, intent) = BoardCompiler.Compile(Plan("""
        { "plan":2, "globals":{"symmetry":"rot_90","cell":5,"surface":9},
          "pieces":[ {"id":"w1","role":"wool-room","rect":[2,2,2,2]},
                     {"id":"w2","role":"wool-room","rect":[6,2,2,2]},
                     {"id":"w3","role":"wool-room","rect":[2,6,2,2]} ],
          "placements":{ "wools":[ {"piece":"w1","at":[5,5]},
                                   {"piece":"w2","at":[5,5]},
                                   {"piece":"w3","at":[5,5]} ] } }
        """));
        await Assert.That(intent.Wools).IsNotNull();
        await Assert.That(intent.Wools!.Count).IsEqualTo(12);
        foreach (var wool in intent.Wools)
            await Assert.That(WoolColors.IsColor(wool.Color)).IsTrue();
    }

    [Test]
    public async Task A_buffer_subtracts_only_the_ground_no_piece_covers()
    {
        // a buffer half over a lane, half off its end: the covered half is inert, the open half is negative
        // space that was never terrain — so the lane keeps every block it generates.
        var (layout, _) = BoardCompiler.Compile(Plan("""
        { "plan":2, "globals":{"symmetry":"rot_180","cell":5,"surface":9},
          "pieces":[ {"id":"lane","role":"piece","rect":[0,0,2,2]},
                     {"id":"over","role":"buffer","rect":[1,0,2,2]} ] }
        """));
        var cells = Footprint(layout);
        await Assert.That(cells.Contains((7, 2))).IsTrue();       // lane block under the buffer — kept
        await Assert.That(cells.Contains((2, 2))).IsTrue();       // lane block clear of it — kept
        await Assert.That(cells.Contains((12, 2))).IsFalse();     // past the lane's end — void either way
    }

    // ── a compiled shape's id is an address, so it survives a plan that grows ────────

    /// <summary>Two islands and a buffer, so the compile emits a terrain shape per island, a second at a
    /// second surface, and a subtract for the buffer.</summary>
    private const string Islands = """
        { "plan":2, "globals":{"symmetry":"rot_180","cell":4,"surface":9},
          "pieces":[ {"id":"lane","role":"lane","rect":[1,5,2,6]},
                     {"id":"wr","role":"wool-room","rect":[-3,5,2,2]},
                     {"id":"shelf","role":"piece","rect":[8,5,3,3],"surface":13},
                     {"id":"gap","role":"buffer","rect":[-9,-9,3,3]} ],
          "placements":{ "spawns":[ {"piece":"lane","at":[5,25],"facing":"front"} ],
                         "wools":[ {"piece":"wr","at":[5,5]} ] } }
        """;

    private static IReadOnlyList<string> Terrain(BoardModel plan) =>
        [.. SketchLayout.Stack(BoardCompiler.Compile(plan).Layout)[0].Shapes
            .Where(shape => shape.Role is null).Select(shape => shape.Id)];

    /// <summary>A shape answers to the component's first piece and the surface it stands at, and a buffer's
    /// subtract to the buffer. Nothing in the id comes from where the shape happened to be emitted.</summary>
    [Test]
    public async Task A_compiled_shape_is_named_for_its_piece_and_its_surface()
    {
        var ids = Terrain(Plan(Islands));
        await Assert.That(ids).Contains("shelf-13");
        await Assert.That(ids).Contains("gap-cut");
        await Assert.That(ids.Any(id => id.StartsWith("s") && id[1..].All(char.IsDigit))).IsFalse();
    }

    /// <summary><b>The property the id exists for.</b> A theme, a relief scope and a bend are all keyed on a
    /// shape id, so inserting a piece must not hand every key a different shape. Only the new island's own
    /// shape appears; every id the plan already had is still the same shape.</summary>
    [Test]
    public async Task Inserting_a_piece_leaves_every_other_shapes_id_alone()
    {
        var before = Terrain(Plan(Islands));
        const string lane = "{\"id\":\"lane\",\"role\":\"lane\",\"rect\":[1,5,2,6]}";
        var grown = Islands.Replace(
            lane, "{\"id\":\"aaa-islet\",\"role\":\"piece\",\"rect\":[-20,-20,2,2],\"surface\":6}, " + lane);

        var after = Terrain(Plan(grown));
        await Assert.That(after.Except(before)).IsEquivalentTo(new[] { "aaa-islet-6" });
        await Assert.That(before.Except(after)).IsEmpty();
    }

    /// <summary>A surface breaking into disjoint patches numbers the ones past the first, so growing a
    /// second patch never renames the one that was there.</summary>
    [Test]
    public async Task A_second_patch_at_one_surface_is_numbered_and_the_first_is_not()
    {
        const string shelf = "{\"id\":\"shelf\",\"role\":\"piece\",\"rect\":[8,5,3,3],\"surface\":13}";
        var split = Islands.Replace(
            shelf, shelf + ", {\"id\":\"shelf-far\",\"role\":\"piece\",\"rect\":[16,5,3,3],\"surface\":13}");

        var ids = Terrain(Plan(split));
        await Assert.That(ids).Contains("shelf-13");
        await Assert.That(ids.Count(id => id.StartsWith("shelf"))).IsEqualTo(2);
    }
}
