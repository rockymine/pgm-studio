using PgmStudio.Build.Reading;
using PgmStudio.Export;
using PgmStudio.Build.Brushes;
using PgmStudio.Minecraft;
using PgmStudio.Build;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;
using PgmStudio.Vocabulary;

using PgmStudio.Tests;
namespace PgmStudio.Export.Tests;

/// <summary>
/// The dressing stage's map-facing half: reading what an author placed, what the pass must leave bare,
/// and how the map is mirrored. <see cref="PgmStudio.Api.Tests.DressingPreviewTests"/> is the sibling for the
/// preview, which is asserted by what it <em>placed</em> rather than by the bytes it drew.
/// </summary>
public sealed class DressingScopeTests
{
    private static string Layout(string body) => $$$"""
        {"setup":{"bbox":{"min_x":-40,"max_x":40,"min_z":-40,"max_z":40}},
         "symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
         "layers":[{"base_y":0,"layout":{"shapes":[]}}]{{{body}}}}
        """;

    // ── what the author placed ─────────────────────────────────────────────────────────────────────
    [Test]
    public async Task The_edge_of_a_wool_room_is_left_out_where_no_ground_was_laid()
    {
        var regions = DressingScope.Regions(Standing.Stated(new MapIntent()), RoomShells.BuiltIn);

        await Assert.That(regions.ContainsKey(PlayRegions.WoolEdge)).IsFalse();
    }

    [Test]
    public async Task The_goals_a_house_keeps_off_hold_no_wool_and_no_monument_of_a_wool()
    {
        var intent = new MapIntent
        {
            Spawns = [new SpawnIntent { Team = "red", Point = new Pt(5, 8, 5) }],
            Wools = [new WoolIntent { Owner = "red", Color = "red", Spawn = new Pt(20, 8, 20), Monuments = [new MonumentIntent { Team = "red", Location = new(6, 9, 6) }] }],
            Destroyables = [new DestroyableIntent { Owner = "red", Name = "Monument", Anchor = new Pt(-20, 8, -20) }],
        };

        var regions = DressingScope.Regions(Standing.Stated(intent), RoomShells.BuiltIn);

        foreach (var goals in new[] { regions[PlayRegions.GoalNoSeal], regions[PlayRegions.GoalMarkerNoSeal] })
        {
            await Assert.That(goals.Contains(-20, -20)).IsTrue();
            await Assert.That(goals.Contains(20, 20) || goals.Contains(6, 6)).IsFalse();
        }
    }

    [Test]
    public async Task A_seal_is_a_goal_props_keep_off_and_none_a_house_keeps_off()
    {
        DestroyableIntent Goal(int at, bool seal) => new() { Owner = "red", Name = $"Monument {at}", Anchor = new Pt(at, 8, at), Seal = seal };
        var intent = new MapIntent { Spawns = [new SpawnIntent { Team = "red", Point = new Pt(5, 8, 5) }], Destroyables = [Goal(-20, seal: true), Goal(40, seal: false)] };

        var regions = DressingScope.Regions(Standing.Stated(intent), RoomShells.BuiltIn);

        foreach (var region in new[] { PlayRegions.Goal, PlayRegions.GoalMarker }) await Assert.That(regions[region].Contains(-20, -20)).IsTrue();
        foreach (var region in new[] { PlayRegions.GoalNoSeal, PlayRegions.GoalMarkerNoSeal })
        {
            await Assert.That(regions[region].Contains(-20, -20)).IsFalse();
            await Assert.That(regions[region].Contains(40, 40)).IsTrue();
        }
    }

    [Test]
    public async Task An_undressed_sketch_places_nothing()
    {
        // The map that never opened the phase exports exactly as it did before the stage existed.
        await Assert.That(DressingScope.PropsOf(Layout(""))).IsEmpty();
    }

    [Test]
    public async Task Every_kind_of_prop_is_read_back_as_the_kind_it_was_written_as()
    {
        var props = DressingScope.PropsOf(Layout("""
            ,"dressing":{"props":[
              {"kind":"stroke","id":"p","points":[[0,0],[20,10]],"radius":3,"style":"stones","seed":5,
               "blocks":[{"id":4,"data":0}]},
              {"kind":"tree","id":"t","x":10,"z":12,"species":"birch","height":22,"seed":9},
              {"kind":"boulder","id":"b","x":-8,"z":4,"form":"cairn","size":4,"seed":11},
              {"kind":"flora","id":"f","outline":{"type":"polygon","vertices":[[0,0],[10,0],[10,10]]},"spec":{"coverage":0.8},"seed":13}]}
            """));

        await Assert.That(props.Count).IsEqualTo(4);
        await Assert.That(((StrokeProp)props[0]).Style).IsEqualTo(StrokeStyle.Stones);
        await Assert.That(((TreeProp)props[1]).Style.Species).IsEqualTo("birch");
        await Assert.That(((BoulderProp)props[2]).Style.Form).IsEqualTo(BoulderForm.Cairn);
        await Assert.That(((FloraProp)props[3]).Spec.Coverage).IsEqualTo(0.8);
    }

    [Test]
    public async Task The_maps_symmetry_is_what_the_pass_fans_props_through()
    {
        var symmetry = DressingScope.SymmetryOf(Layout(""));
        await Assert.That(symmetry.Mode).IsEqualTo(FoldMode.Rot180);
        await Assert.That(symmetry.Order).IsEqualTo(2);
        await Assert.That(symmetry.ImageCell(3, 4, 1)).IsEqualTo((-4, -5));
    }

    // ── what must be left bare ─────────────────────────────────────────────────────────────────────
    [Test]
    public async Task Nothing_is_placed_on_what_the_map_is_played_through()
    {
        var surface = new Dictionary<Column, int>();
        for (var z = 0; z < 40; z++)
        for (var x = 0; x < 40; x++)
            surface[(x, z)] = 8;
        var record = new WorldProvenance();
        record.Lay(surface.Keys, 0, 7);
        record.Lay(10, 30, 8, 9, new PieceId(PieceKinds.Object, "barrow", 0));
        record.Stage = BuildStages.GamePieces;
        record.Lay(30, 30, 7, 7, new PieceId(PieceKinds.WoolRoom, "red", 0));

        var intent = new MapIntent
        {
            Spawns = [new SpawnIntent { Team = "red", Point = new Pt(5, 8, 5) }],
            Wools = [new WoolIntent { Owner = "red", Color = "red", Spawn = new Pt(20, 8, 20) }],
        };
        var keptClear = DressingScope.KeptClearAt(record, surface, intent, DressingScope.Regions(Standing.Stated(intent), RoomShells.BuiltIn));

        // And the mask says WHAT each cell is held for, which is what a decline has to name.
        await Assert.That(keptClear(5, 5)).IsEqualTo(KeepOut.Spawn);       // the spawn
        await Assert.That(keptClear(6, 6)).IsEqualTo(KeepOut.Spawn);       // and its margin
        await Assert.That(keptClear(20, 20)).IsEqualTo(KeepOut.WoolRoom);  // the wool
        await Assert.That(keptClear(30, 30)).IsEqualTo(KeepOut.Built);
        await Assert.That(keptClear(32, 32)).IsEqualTo(KeepOut.Beside);
        await Assert.That(keptClear(10, 30)).IsEqualTo(KeepOut.Piece);
        await Assert.That(keptClear(11, 30)).IsEqualTo(KeepOut.Beside);
        await Assert.That(keptClear(15, 34)).IsNull();                     // plain terrain
    }

    [Test]
    public async Task Ground_cover_is_free_over_a_goal_and_the_goal_asks_a_different_question()
    {
        // A destroyable and a core are absent from the placement mask on purpose. Grass under a floating
        // monument is what a hand-built map has; what the goal actually asks for is that nothing HIDES it,
        // which is a wider rect and a different rule.
        var (world, surface) = Ground(-20, 40);
        var core = new MapIntent
        {
            Cores = [new CoreIntent { Owner = "red", Anchor = new Pt(20, 8, 20), Lava = 5, LavaHeight = 5 }],
        };

        await Assert.That(DressingScope.KeptClearAt(new WorldProvenance(), surface, core, DressingScope.Regions(Standing.Stated(core), RoomShells.BuiltIn))(20, 20)).IsNull();
    }

    [Test]
    public async Task A_goals_ground_reaches_past_its_own_blocks_whatever_size_it_was_authored_at()
    {
        // The clearance is measured from the FOOTPRINT, so it holds at any authored size. A square grown from
        // the marker covers the default sizes by coincidence and stops covering the casing itself the moment a
        // core is authored larger — at size 7 the outer ring of the casing is the goal's own blocks.
        var core = new MapIntent
        {
            Cores = [new CoreIntent { Owner = "red", Anchor = new Pt(20, 8, 20), Lava = 5, LavaHeight = 5 }],
        };
        var goalGround = DressingScope.GoalGroundAt(DressingScope.Regions(Standing.Stated(core), RoomShells.BuiltIn));

        await Assert.That(goalGround(23, 23)).IsTrue();      // the casing's own far corner
        await Assert.That(goalGround(27, 27)).IsTrue();      // the last block of its clearance (footprint + 4)
        await Assert.That(goalGround(28, 28)).IsFalse();     // and open ground beyond it
    }

    [Test]
    public async Task A_goals_ground_is_the_box_the_stamper_wrote_rather_than_a_square_on_its_marker()
    {
        // A cube-4 leans one block along +X/+Z, so the ground it covers is not centred on its anchor and a
        // symmetric square would hold the near faces while leaving the far ones short (OB8).
        var stamped = new MapIntent
        {
            Destroyables =
            [
                new DestroyableIntent
                {
                    Owner = "red", Name = "red's monument", Style = "cube-4", Materials = "obsidian",
                    Anchor = new Pt(0, 8, 0), Box = BlockCuboid.FromLast(-1, 12, -1, 2, 15, 2),
                },
            ],
        };
        var goalGround = DressingScope.GoalGroundAt(DressingScope.Regions(Standing.Stated(stamped), RoomShells.BuiltIn));

        await Assert.That(goalGround(6, 6)).IsTrue();        // the leaning corner plus its clearance
        await Assert.That(goalGround(7, 7)).IsFalse();
        await Assert.That(goalGround(-5, -5)).IsTrue();      // one block nearer on the other side, as the box leans
        await Assert.That(goalGround(-6, -6)).IsFalse();
    }

    // ── OB19: a tree, a boulder or a building inside a goal's clearance ───────────────────────────────
    // A single-block destroyable at (20,20): its GoalGroundAt clearance rect is [16,16]-[24,24] (the
    // footprint grown by GoalClearance = 4), and the prop keep-out reaches further — every cell nearer than
    // GoalStandoff = 10 to the marker, so [11,11]-[29,29]. Every test below is read against that one goal.
    private static MapIntent GoalAt20 => new()
    {
        Destroyables =
        [
            new DestroyableIntent
            {
                Owner = "red", Name = "red's monument", Style = "pillar-1", Materials = "obsidian",
                Anchor = new Pt(20, 8, 20), Box = BlockCuboid.FromLast(20, 8, 20, 20, 8, 20),
            },
        ],
    };

    /// <summary>
    /// <b>The mask, cell by cell.</b> It is two shapes over one goal: the ground the structure occupies
    /// grown by <c>GoalClearance</c>, and a <c>GoalStandoff</c> square about the marker, which reaches
    /// further than the first on anything smaller than a hall. What the mask turns away is the pass's to
    /// decide — <c>DecoratorTests</c> holds that — and this is the geometry it decides against.
    /// </summary>
    [Test]
    public async Task The_clearance_covers_the_structures_ground_and_the_markers_standoff()
    {
        var clearance = DressingScope.GoalClearanceAt(DressingScope.Regions(Standing.Stated(GoalAt20), RoomShells.BuiltIn));

        // Directly beside the goal: inside the box-grown clearance, which ends at 24.
        await Assert.That(clearance(18, 18)).IsTrue();
        await Assert.That(clearance(24, 24)).IsTrue();

        // Past the structure's own clearance and still nearer than the marker's ten-block standoff, measured
        // from the marker rather than from however wide the structure under it happens to be.
        await Assert.That(clearance(28, 20)).IsTrue();
        await Assert.That(clearance(29, 20)).IsTrue();

        // Exactly ten blocks from the marker stands, as does the far side of the board.
        await Assert.That(clearance(30, 20)).IsFalse();
        await Assert.That(clearance(10, 20)).IsFalse();
        await Assert.That(clearance(0, 0)).IsFalse();
    }

    /// <summary>A map with no destroyable and no core states no clearance, so the mask turns nothing away
    /// rather than every cell or none by accident.</summary>
    [Test]
    public async Task A_map_with_no_goal_has_no_clearance()
    {
        var clearance = DressingScope.GoalClearanceAt(DressingScope.Regions(Standing.Stated(new MapIntent()), RoomShells.BuiltIn));

        await Assert.That(clearance(0, 0)).IsFalse();
        await Assert.That(clearance(20, 20)).IsFalse();
    }

    // ── a capture point is a goal, and the pass reads it as one ───────────────────────────────────────
    // A point is the one goal that is ground rather than a small thing floating over it, so the two halves
    // of the clearance swap which one reaches further as the pad grows.
    private static MapIntent PointAt20(int size) => new()
    {
        ControlPoints = [new ControlPointIntent { Anchor = new Pt(20, 0, 20), Size = size }],
    };

    /// <summary>A pad narrower than the standoff is answered by the standoff, exactly as a monument is: the
    /// ring a fight happens on is the same ring whatever the goal is built of.</summary>
    [Test]
    public async Task A_narrow_pads_clearance_is_the_markers_standoff()
    {
        var clearance = DressingScope.GoalClearanceAt(DressingScope.Regions(Standing.Stated(PointAt20(3)), RoomShells.BuiltIn));

        await Assert.That(clearance(29, 20)).IsTrue();     // the last block nearer than the standoff
        await Assert.That(clearance(30, 20)).IsFalse();    // exactly ten from the marker stands
    }

    /// <summary>And a pad wider than the ring keeps its own margin, because the footprint half of the
    /// clearance grows with it — a prop never stands on a pad's edge however large the pad was authored.</summary>
    [Test]
    public async Task A_wide_pads_clearance_reaches_past_its_own_edge()
    {
        // Size 15 centred on (20,20) covers 13..27, so the footprint clearance ends at 31 and the standoff
        // square, which ends at 29, is the narrower of the two.
        var clearance = DressingScope.GoalClearanceAt(DressingScope.Regions(Standing.Stated(PointAt20(ObjectiveDefaults.MaxControlPointSize)), RoomShells.BuiltIn));

        await Assert.That(clearance(27, 20)).IsTrue();     // the pad's own far edge
        await Assert.That(clearance(31, 20)).IsTrue();     // footprint + GoalClearance
        await Assert.That(clearance(32, 20)).IsFalse();
    }

    /// <summary>The pad the stamper cut is what the clearance is measured from where there is one, the same
    /// rule a monument's box states (OB8) — so a pad the orbit moved is not two derivations agreeing.</summary>
    [Test]
    public async Task A_pads_ground_is_the_course_the_stamper_cut()
    {
        var point = PointAt20(7);
        var record = new WorldProvenance();
        record.LayRect(30, 30, 36, 36, 64, 64, point.ControlPoints!.Single().Stamp, StampParts.Pad);
        var goalGround = DressingScope.GoalGroundAt(DressingScope.Regions(new Standing(point, record), RoomShells.BuiltIn));

        await Assert.That(goalGround(40, 40)).IsTrue();    // the stamped course grown by GoalClearance
        await Assert.That(goalGround(41, 41)).IsFalse();
        await Assert.That(goalGround(20, 20)).IsFalse();   // and nothing at the anchor the box overrides
    }

    // ── the cells the map is played between ───────────────────────────────────────────────────────────
    /// <summary>Every objective family is a place the board is walked to (<c>DR-WAY</c>), a capture point
    /// included — the same set the coverage read walks its journeys over, because a corridor is only a
    /// corridor because someone travels it.</summary>
    [Test]
    public async Task The_cells_the_map_is_played_between_hold_a_point_beside_the_other_three_families()
    {
        var intent = new MapIntent
        {
            Spawns = [new SpawnIntent { Team = "red", Point = new Pt(0, 8, -60), Yaw = 0 }],
            Destroyables =
            [
                new DestroyableIntent
                {
                    Owner = "red", Name = "red's monument", Style = "pillar-1", Materials = "obsidian",
                    Anchor = new Pt(-30, 8, 0),
                },
            ],
            Cores = [new CoreIntent { Owner = "blue", Anchor = new Pt(30, 8, 0), Lava = 5, LavaHeight = 5 }],
            ControlPoints = [new ControlPointIntent { Anchor = new Pt(0, 0, 0) }],
        };

        await Assert.That(DressingScope.WaypointsOf(intent))
            .IsEquivalentTo(new Column[] { (0, -60), (-30, 0), (30, 0), (0, 0) });
    }

    /// <summary>A board played only for hills is still a board with places in it, so the walk has pairs to
    /// take rather than one spawn and nowhere to go.</summary>
    [Test]
    public async Task A_capture_board_is_played_between_its_spawns_and_its_hills()
    {
        var intent = new MapIntent
        {
            Spawns =
            [
                new SpawnIntent { Team = "red", Point = new Pt(0, 8, -60), Yaw = 0 },
                new SpawnIntent { Team = "blue", Point = new Pt(0, 8, 60), Yaw = 180 },
            ],
            ControlPoints =
            [
                new ControlPointIntent { Anchor = new Pt(0, 0, 0) },
                new ControlPointIntent { Anchor = new Pt(-40, 0, 0) },
                new ControlPointIntent { Anchor = new Pt(40, 0, 0) },
            ],
        };

        await Assert.That(DressingScope.WaypointsOf(intent).Count).IsEqualTo(5);
    }

    // ── a door's approach is part of the keep-out mask ────────────────────────────────────────────────
    // A spawn at (0,0) with yaw 0 faces +Z, and with no piece it resolves the legacy marker-anchored room
    // ([-5,5] on both axes) — so the approach lane is that face's width, twenty blocks out: z 6..25.
    private static MapIntent SpawnFacingPosZ => new()
    {
        Spawns = [new SpawnIntent { Team = "red", Point = new Pt(0, 8, 0), Yaw = 0 }],
    };

    [Test]
    public async Task The_ground_in_front_of_a_spawn_door_is_kept_clear_and_the_ground_behind_it_is_not()
    {
        var (world, surface) = Ground(-40, 80);
        var keptClear = DressingScope.KeptClearAt(new WorldProvenance(), surface, SpawnFacingPosZ, DressingScope.Regions(Standing.Stated(SpawnFacingPosZ), RoomShells.BuiltIn));

        await Assert.That(keptClear(0, 15)).IsEqualTo(KeepOut.Approach);   // in the lane
        await Assert.That(keptClear(0, -15)).IsNull();                     // behind the room
        await Assert.That(keptClear(0, 30)).IsNull();                      // past the lane's reach
    }

    [Test]
    public async Task The_mask_turns_every_kind_away_from_the_approach_boulders_included()
    {
        // A low-cover argument would exempt boulders. A boulder is tall enough
        // that the sightline argument does not hold for it, and a mask that reads the prop's kind before
        // deciding whether a lane is a lane is a carve-out nobody driving the studio can predict.
        var (world, surface) = Ground(-40, 80);
        var keptClear = DressingScope.KeptClearAt(new WorldProvenance(), surface, SpawnFacingPosZ, DressingScope.Regions(Standing.Stated(SpawnFacingPosZ), RoomShells.BuiltIn));

        await Assert.That(keptClear(0, 15)).IsEqualTo(KeepOut.Approach);
    }

    [Test]
    public async Task A_wool_rooms_entry_keeps_the_shorter_lane_clear()
    {
        // A legacy wool at (0,0) resolves the default cage with one door, on its −z face where every side faces
        // the middle alike, so that face carries a ten-block approach — z −8..−12 stands in it; z −17 and past
        // is beyond it, and the doorless +z face keeps nothing clear.
        var wool = new MapIntent
        {
            Wools = [new WoolIntent { Owner = "blue", Color = "blue", Spawn = new Pt(0, 8, 0) }],
        };
        var (world, surface) = Ground(-40, 80);
        var keptClear = DressingScope.KeptClearAt(new WorldProvenance(), surface, wool, DressingScope.Regions(Standing.Stated(wool), RoomShells.BuiltIn));

        await Assert.That(keptClear(0, -10)).IsEqualTo(KeepOut.Approach);
        await Assert.That(keptClear(0, -21)).IsNull();
        await Assert.That(keptClear(0, 10)).IsNull();
    }

    // ── the point-and-radius foliage render's source ───────────────────────────────────────────────────
    [Test]
    public async Task Every_tree_reports_its_anchor_and_a_positive_measured_radius()
    {
        var points = DressingScope.TreeFootprints(Layout(
            ",\"dressing\":{\"props\":[{\"kind\":\"tree\",\"id\":\"t1\",\"seed\":1,\"x\":30,\"z\":30,"
            + "\"species\":\"oak\",\"height\":16}]}"));

        // The fixture's setup carries rot_180, so one authored tree fans to two images — the same order the
        // dressing pass itself stamps them in.
        await Assert.That(points.Count).IsEqualTo(2);
        var here = points.Single(point => point.X == 30 && point.Z == 30);

        await Assert.That(here.Radius).IsGreaterThan(0);
        // Both images of the same authored tree carry the same measured radius — the crown is a property of
        // the prop, not of where a particular image happens to land.
        await Assert.That(points.Select(point => point.Radius).Distinct()).Count().IsEqualTo(1);
    }

    /// <summary>A flat grass field over <paramref name="span"/> blocks from <paramref name="origin"/>, and the
    /// surface map that goes with it — the ground every mask question below is asked against.</summary>
    private static (VoxelWorld World, Dictionary<Column, int> Surface) Ground(int origin, int span)
    {
        var world = new VoxelWorld();
        var surface = new Dictionary<Column, int>();
        for (var z = origin; z < origin + span; z++)
        for (var x = origin; x < origin + span; x++)
        {
            world.SetBlock(x, 7, z, Blocks.Grass);
            surface[(x, z)] = 8;
        }
        return (world, surface);
    }
}
