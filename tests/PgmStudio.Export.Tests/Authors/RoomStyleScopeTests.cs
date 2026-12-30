using System.Text.Json;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Builder;
using PgmStudio.Vocabulary;
using PgmStudio.Geom;
using PgmStudio.Build;
using PgmStudio.Export;
using PgmStudio.Minecraft;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Measures;
using PgmStudio.Tests;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

/// <summary>
/// The room styles a map binds (G34c): read off the sketch layout and
/// carried into the export. A map that never picked one exports the bedrock boxes, a map that did gets the
/// shell it picked, and a room's house stating a style of its own wears that one instead.
/// </summary>
public sealed class RoomStyleScopeTests
{
    private const string Plain =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":1}],"groups":[]} }]}
        """;

    /// <summary>The same layout with the two shells bound — the snapshot form the Rooms step writes. A kind
    /// left out here is absent from the JSON entirely, which is the "never picked one" state; passing
    /// <c>"null"</c> as its raw text is the other one, the map asking for no building.</summary>
    private static string Bound(RoomShell? wool = null, RoomShell? spawn = null)
        => BoundRaw(wool is null ? null : Written(wool), spawn is null ? null : Written(spawn));

    private static string Written(RoomShell shell) =>
        $"{{\"style\":{HouseStyleJson.Serialize(shell.Style)},\"paint\":{JsonSerializer.Serialize(shell.Paint)}}}";

    private static RoomShell InSandstone(HouseStyle style) => new(style, JsonSerializer.Deserialize<List<PaintRuleJson>>(
        """[{"id":"wall","masks":[{"kind":"blocks","parts":["wall"]}],"material":{"kind":"solid","id":24}}]""")!);

    private static string BoundRaw(string? wool = null, string? spawn = null)
    {
        var parts = new List<string>();
        if (wool is not null) parts.Add($"\"wool\":{wool}");
        if (spawn is not null) parts.Add($"\"spawn\":{spawn}");
        return Plain[..^1] + $",\"roomStyles\":{{{string.Join(',', parts)}}}}}";
    }

    private static MapIntent Intent() => new()
    {
        Symmetry = new Fold(FoldMode.Rot180),
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent { Team = "red", X = -20, Z = 0, Height = new Height.Absolute(1), Turn = 0 },
            new SpawnIntent { Team = "blue", X = 20, Z = 0, Height = new Height.Absolute(1), Turn = 180 },
        ],
        Wools =
        [
            new WoolIntent { Owner = "red", Color = "red", Spawn = WoolSpawnIntent.At(new Pt(-10, 1, 10)), Monuments = [new MonumentIntent { Team = "blue" }] },
            new WoolIntent { Owner = "blue", Color = "blue", Spawn = WoolSpawnIntent.At(new Pt(10, 1, 10)), Monuments = [new MonumentIntent { Team = "red" }] },
        ],
        Observer = new ObserverIntent { X = 0, Z = 0, Height = new Height.Absolute(40), Turn = 0 },
    };

    // ── what a map binds ───────────────────────────────────────────────────────────────────────────
    [Test]
    public async Task A_house_stating_its_own_style_wears_it_over_the_maps()
    {
        var stated = new RoomHouse { Style = JsonDocument.Parse(HouseStyleJson.Serialize(HouseStyle.Spawn)).RootElement };

        await Assert.That(HouseStyleJson.Serialize(RoomStyleScope.StyleOf(stated, HouseStyle.Wool, HouseStyle.Wool)!))
            .IsEqualTo(HouseStyleJson.Serialize(HouseStyle.Spawn)).Because("the house's own style, not the map's wool shell");
        await Assert.That(RoomStyleScope.StyleOf(new RoomHouse(), HouseStyle.Wool, HouseStyle.Wool)).IsEqualTo(HouseStyle.Wool)
            .Because("a house stating no style wears the map's");
        await Assert.That(RoomStyleScope.StyleOf(null, null, HouseStyle.Wool)).IsNull();
        var open = new RoomHouse { Style = JsonDocument.Parse("null").RootElement };
        await Assert.That(RoomStyleScope.StyleOf(open, HouseStyle.Wool, HouseStyle.Wool)).IsNull()
            .Because("a stated null asks for open ground");
    }

    [Test]
    public async Task A_map_that_never_picked_one_gets_the_built_in_shells()
    {
        var (wool, spawn) = RoomStyleScope.StylesOf(Plain);

        await Assert.That(wool).IsEqualTo(RoomShell.Wool);
        await Assert.That(spawn).IsEqualTo(RoomShell.Spawn);
    }

    [Test]
    public async Task Each_kind_is_bound_on_its_own_and_the_other_keeps_its_default()
    {
        var tall = RoomShell.Wool with { Style = HouseStyle.Wool with { Storeys = [HouseStyle.Wool.Storeys[0] with { Clear = 11 }] } };
        var (wool, spawn) = RoomStyleScope.StylesOf(Bound(wool: tall));

        await Assert.That(wool!.Style.WallCourses).IsEqualTo(11);
        await Assert.That(spawn).IsEqualTo(RoomShell.Spawn);
    }

    [Test]
    public async Task An_unreadable_snapshot_costs_that_map_its_shell_and_not_its_export()
    {
        var layout = Plain[..^1] + ",\"roomStyles\":{\"wool\":{\"style\":{\"storeys\":\"not a list\"}}}}";
        var (wool, spawn) = RoomStyleScope.StylesOf(layout);

        await Assert.That(wool).IsEqualTo(RoomShell.Wool);
        await Assert.That(spawn).IsEqualTo(RoomShell.Spawn);
    }

    [Test]
    public async Task An_explicit_null_asks_for_no_building_and_absence_still_asks_for_the_built_in()
    {
        // The two states a nullable snapshot would have collapsed into one. Absence is a map that never opened
        // the step; null is a map that opened it and said the ground is the room.
        var (wool, spawn) = RoomStyleScope.StylesOf(BoundRaw(spawn: "null"));

        await Assert.That(spawn).IsNull();
        await Assert.That(wool).IsEqualTo(RoomShell.Wool);
    }

    [Test]
    public async Task A_spawn_asking_for_no_building_gets_its_pad_and_nothing_over_it()
    {
        var open = WorldBuilder.Build(BoundRaw(spawn: "null"), Intent());
        var built = WorldBuilder.Build(Plain, Intent());

        // The pad is still there — a spawn is its point first, and the shell is what is optional around it.
        var point = open.Standing.PointOf(open.Intent.Spawns[0]);
        await Assert.That(open.World.GetBlock((int)point.X, (int)point.Y - 1, (int)point.Z).Id)
            .IsEqualTo(Blocks.Wool);

        // …and no building stands over it: not one course of the shell's own team-tinted clay, where the map
        // that never asked has a room's worth.
        await Assert.That(Count(open.World, -20, 0, Blocks.StainedClay)).IsEqualTo(0);
        await Assert.That(Count(built.World, -20, 0, Blocks.StainedClay)).IsGreaterThan(0);

        // The monument stays. It is seated against the room's walls but is not one of them — a spawn on open
        // ground still has to be somewhere the other team's wool is placed.
        var monument = open.Standing.MonumentsOf(open.Intent.Wools![1])[0].Location;
        await Assert.That(open.World.GetBlock((int)monument.X, (int)monument.Y, (int)monument.Z).Id)
            .IsEqualTo(0);                                                              // the placement cell
        await Assert.That(open.World.GetBlock((int)monument.X, (int)monument.Y - 1, (int)monument.Z).Id)
            .IsEqualTo(Blocks.Bedrock);                                                 // its pedestal
    }

    [Test]
    public async Task A_bound_form_without_a_paint_is_plain_oak()
    {
        var (wool, _) = RoomStyleScope.StylesOf(BoundRaw(wool: $"{{\"style\":{HouseStyleJson.Serialize(HouseStyle.Wool)}}}"));

        await Assert.That(wool!.Paint).IsEmpty();
    }

    [Test]
    public async Task A_paint_without_a_form_is_laid_over_the_built_in_one()
    {
        var painted = InSandstone(HouseStyle.Wool);
        var (wool, _) = RoomStyleScope.StylesOf(BoundRaw(wool: $"{{\"paint\":{JsonSerializer.Serialize(painted.Paint)}}}"));

        await Assert.That(wool!.Style).IsEqualTo(HouseStyle.Wool);
        await Assert.That(wool.Paint.Select(rule => rule.Id)).IsEquivalentTo(["wall"]);
    }

    // ── what the export does with them ─────────────────────────────────────────────────────────────
    [Test]
    public async Task The_bound_shell_is_the_one_the_export_stamps()
    {
        // Sandstone walls: a block no bedrock box ever places, so finding it says the binding travelled the
        // whole way rather than that a default happened to match.
        var built = WorldBuilder.Build(Bound(wool: InSandstone(HouseStyle.Wool)), Intent());

        await Assert.That(Count(built.World, -10, 10, Blocks.Sandstone)).IsGreaterThan(0);
        // And only the wool rooms: a spawn room is a different kind, so it kept its own bedrock box.
        await Assert.That(Count(built.World, -20, 0, Blocks.Sandstone)).IsEqualTo(0);
    }

    [Test]
    public async Task A_gate_reading_a_room_reads_the_one_that_stands()
    {
        // A region that states no footprint resolves a different rectangle bound and open — a shell insets a
        // wall, and the default footprint is picked to seat the pad inside whatever is left — so the room's
        // far edge moves with the binding. What must hold is that a gate measuring from the room measures
        // from the one that stands: the dressing pass's door approach begins one block past it, whichever it
        // is. A gate that assumed a shell keeps a lane clear two rows short of the open room's door.
        var intent = new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }],
            Spawns =
            [
                new SpawnIntent
                {
                    Team = "red", X = 5, Z = 5, Height = new Height.Absolute(1), Turn = 0, Protection = [new Rectangle(0, 0, 10, 10)],
                },
            ],
        };

        var walled = RoomFraming.SpawnRoom(intent.Spawns[0], HouseStyle.Spawn).Frame;
        var open = RoomFraming.SpawnRoom(intent.Spawns[0], null).Frame;
        await Assert.That(open.MaxZ).IsNotEqualTo(walled.MaxZ);      // the premise a gate has to read

        foreach (var shells in (RoomShells[])[RoomShells.BuiltIn, new RoomShells(RoomShell.Wool, null)])
        {
            var frame = RoomFraming.SpawnRoom(intent.Spawns[0], shells.Spawn?.Style).Frame;
            var approach = (Func<int, int, bool>)DressingScope.Regions(Standing.Stated(intent), shells)[PlayRegions.DoorApproach].Contains;

            await Assert.That(approach(5, frame.MaxZ - 1)).IsFalse();
            await Assert.That(approach(5, frame.MaxZ)).IsTrue();
        }
    }

    [Test]
    [Arguments(0, Side.South)]
    [Arguments(90, Side.West)]
    [Arguments(180, Side.North)]
    [Arguments(270, Side.East)]
    public async Task A_doors_lane_starts_at_the_column_in_front_of_its_wall_and_spans_the_face(int yaw, Side face)
    {
        // A frame's max bounds are exclusive: the wall on a +x face stands at MaxX - 1 and the first column in
        // front of it is MaxX. The lane runs SpawnApproach columns out from there, over the face's own width.
        var intent = new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }],
            Spawns =
            [
                new SpawnIntent
                {
                    Team = "red", X = 50, Z = 50, Height = new Height.Absolute(1), Turn = yaw, Protection = [new Rectangle(45, 45, 55, 55)],
                },
            ],
        };
        var frame = RoomFraming.SpawnRoom(intent.Spawns[0], HouseStyle.Spawn).Frame;
        await Assert.That(frame.Doors.Select(door => door.Edge).Distinct().ToList()).IsEquivalentTo([face]);
        var approach = (Func<int, int, bool>)DressingScope.Regions(Standing.Stated(intent), RoomShells.BuiltIn)[PlayRegions.DoorApproach].Contains;
        var reach = DressingScope.SpawnApproach;

        // (outward, along) → world cell: `outward` counts columns from the wall's own (0) outward, `along` runs the face.
        Func<int, int, Column> at = face switch
        {
            Side.East => (outward, along) => (frame.MaxX - 1 + outward, along),
            Side.West => (outward, along) => (frame.MinX - outward, along),
            Side.South => (outward, along) => (along, frame.MaxZ - 1 + outward),
            _ => (outward, along) => (along, frame.MinZ - outward),
        };
        var (first, last) = face is Side.East or Side.West
            ? (frame.MinZ, frame.MaxZ - 1)
            : (frame.MinX, frame.MaxX - 1);
        bool Kept(int outward, int along) { var (x, z) = at(outward, along); return approach(x, z); }

        await Assert.That(Kept(0, (first + last) / 2)).IsFalse();         // the wall itself
        await Assert.That(Kept(1, (first + last) / 2)).IsTrue();          // the column in front of the door
        await Assert.That(Kept(reach, first)).IsTrue();
        await Assert.That(Kept(reach + 1, first)).IsFalse();
        await Assert.That(Kept(1, first)).IsTrue();
        await Assert.That(Kept(1, last)).IsTrue();
        await Assert.That(Kept(1, first - 1)).IsFalse();
        await Assert.That(Kept(1, last + 1)).IsFalse();
    }

    [Test]
    public async Task An_unbound_map_exports_the_shell_it_always_did()
    {
        // The stage-one promise, held at the far end of the pipeline: the two worlds are the same world.
        var plain = WorldBuilder.Build(Plain, Intent());
        var bound = WorldBuilder.Build(Bound(wool: RoomShell.Wool, spawn: RoomShell.Spawn), Intent());

        for (var y = 1; y < 30; y++)
        for (var x = -25; x <= 25; x += 1)
        for (var z = -5; z <= 15; z += 1)
            await Assert.That(bound.World.GetBlock(x, y, z)).IsEqualTo(plain.World.GetBlock(x, y, z));
    }

    [Test]
    public async Task Both_teams_get_the_same_building()
    {
        // The reason there is no per-room binding: a shell is fanned across the symmetry orbit, so both teams
        // have to face the same one. Counted as the shell's *own* material rather than every block in the room
        // — the two spawn rooms differ by design in what they hold, since each seats a monument for the other
        // team's wool.
        var built = WorldBuilder.Build(
            Bound(spawn: InSandstone(HouseStyle.Spawn)),
            Intent());

        var red = Count(built.World, -20, 0, Blocks.Sandstone);
        await Assert.That(red).IsGreaterThan(0);
        await Assert.That(Count(built.World, 20, 0, Blocks.Sandstone)).IsEqualTo(red);
    }

    // ── the shell against the build ceiling (WX10) ─────────────────────────────────────────────────
    [Test]
    public async Task The_shipped_shells_stand_under_the_build_ceiling()
    {
        await Assert.That(RoomStyleScope.Check(HouseStyle.Wool, "roomStyles.wool")).IsEmpty();
        await Assert.That(RoomStyleScope.Check(HouseStyle.Spawn, "roomStyles.spawn")).IsEmpty();
    }

    [Test]
    public async Task A_shell_asked_for_no_building_at_all_has_no_height_to_refuse()
    {
        await Assert.That(RoomStyleScope.Check(null, "roomStyles.wool")).IsEmpty();
    }

    [Test]
    public async Task A_stack_that_would_swallow_its_own_marker_is_a_complaint_at_bind_time()
    {
        // A goal marker hangs BuildCeiling.MarkerOver over the ceiling, and a room's shell is authored
        // geometry no cap reaches — so without this the marker ends up inside the building it points at.
        var tower = HouseStyle.Wool with
        {
            Storeys = [.. Enumerable.Repeat(new Storey { Clear = 5 }, 5)],
        };

        var finding = RoomStyleScope.Check(tower, "roomStyles.wool").Single();

        await Assert.That(finding.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(finding.Rule).IsEqualTo(RoomFrameRules.ShellOverCeiling);
        await Assert.That(finding.Field).IsEqualTo("roomStyles.wool");
        await Assert.That(finding.Message).Contains(BuildCeiling.OverGround.ToString());
    }

    [Test]
    public async Task A_shell_at_the_ceiling_itself_stands()
    {
        // The cap is what a player may build to, so a shell reaching exactly that far is legal: the refusal
        // is for one that goes past it.
        var atTheCap = HouseStyle.Wool with
        {
            Storeys = [HouseStyle.Wool.Storeys[0] with { Clear = BuildCeiling.OverGround - 1 }],
        };

        await Assert.That(atTheCap.TopCourse).IsEqualTo(BuildCeiling.OverGround);
        await Assert.That(RoomStyleScope.Check(atTheCap, "roomStyles.wool")).IsEmpty();
    }

    /// <summary>How many blocks of one kind stand in one room's own footprint — a count rather than a set, so a
    /// room that got half a shell would fail. The radius is the room's: a default shell frames 9 cells across
    /// the marker, and a window any wider reaches the neighbouring room (the red spawn and the red wool room stand
    /// 10 apart here), which would read one room's material as the other's.</summary>
    private static int Count(VoxelWorld world, int x, int z, int blockId)
    {
        var found = 0;
        for (var y = 1; y < 24; y++)
        for (var dx = -5; dx <= 5; dx++)
        for (var dz = -5; dz <= 5; dz++)
            if (world.GetBlock(x + dx, y, z + dz).Id == blockId) found++;
        return found;
    }

    [Test]
    [Arguments(PieceKinds.WoolRoom, DressingScope.WoolApproach)]
    [Arguments(PieceKinds.Spawn, DressingScope.SpawnApproach)]
    public async Task The_approach_of_a_built_room_runs_out_from_its_door_over_the_whole_face(string kind, int reach)
    {
        var room = new PieceId(kind, "0", 0);
        var record = new WorldProvenance();
        record.LayRect(0, 0, 4, 4, 10, 13, room, StampParts.HouseRing[0]);
        record.Clear([(4, 2)], 10, 12, room, StampParts.HouseDoor);

        await Assert.That(DressingScope.BuiltApproaches(record).ToList()).IsEquivalentTo(ColumnRect.FromSize(5, 0, reach, 5).Cells().ToList());
    }

    [Test]
    public async Task The_approach_is_the_middle_of_the_ground_a_walk_off_the_door_may_cross()
    {
        var room = new PieceId(PieceKinds.WoolRoom, "0", 0);
        var record = new WorldProvenance();
        record.LayRect(0, 0, 4, 4, 10, 13, room, StampParts.HouseRing[0]);
        record.Clear([(4, 1)], 10, 12, room, StampParts.HouseDoor);
        var (blocks, beside) = (RoomFloor.AheadReach, RoomFloor.BesideReach);

        var crossed = RoomFloor.Fronts(record).Single().Ahead(new DoorReach(blocks, beside));

        await Assert.That(crossed).IsEqualTo(new ColumnRect(4, -beside, 5 + blocks, 5 + beside));
        await Assert.That(DressingScope.BuiltApproaches(record).Bounds).IsEqualTo(new ColumnRect(5, crossed.MinZ + beside, crossed.MaxX, crossed.MaxZ - beside));
    }
}
