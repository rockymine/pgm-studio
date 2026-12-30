using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>
/// The rooms the export stamps, asked before it does: a red spawn on a 20-block region with a 12-block house and
/// a wool cage beside it frame cleanly, and each rule is made to fire by one change to them.
/// </summary>
public sealed class RoomCheckTests
{
    private static SpawnIntent Spawn() => new()
    {
        Id = "spawn-red", Team = "red", Stamp = new PieceId("spawn", "0", 0), Doors = [new StatedDoor("east")],
        X = 10.5, Z = 10.5, Height = new Height.Absolute(12), Protection = [new Rectangle(0, 0, 20, 20)], House = RoomHouse.Over(new Rectangle(4, 4, 16, 16)),
    };

    private static WoolIntent Wool(string id, int image = 0) => new()
    {
        Id = id, Owner = "blue", Stamp = new PieceId(PieceKinds.WoolRoom, id, image), Spawn = WoolSpawnIntent.At(new Pt(40.5, 12, 10.5)),
        Protection = [new Rectangle(32, 2, 50, 18)], House = RoomHouse.Over(new Rectangle(35, 5, 47, 15)),
        Monuments = [new MonumentIntent { Team = "red" }],
    };

    private static MapIntent Clean() => new() { Spawns = [Spawn()], Wools = [Wool("wool-lime")] };

    private static IEnumerable<string> Rules(MapIntent intent) => RoomCheck.Check(intent, RoomShells.BuiltIn).Select(finding => finding.Key);

    [Test]
    public async Task Rooms_that_frame_on_their_regions_break_nothing()
    {
        await Assert.That(Rules(Clean())).IsEmpty();
    }

    [Test]
    public async Task A_pad_moved_in_a_room_is_complained_of_on_every_image_of_it()
    {
        WoolIntent Near(string id, int image) => Wool(id) with
        {
            Stamp = new PieceId(PieceKinds.WoolRoom, "wool-lime", image), Spawn = WoolSpawnIntent.At(new Pt(35.5, 12, 10.5)),
        };
        var intent = Clean() with { Wools = [Near("wool-lime", 0), Near("wool-lime-2", 1)] };

        var found = RoomCheck.Check(intent, RoomShells.BuiltIn).Where(finding => finding.Rule == RoomFrameRules.PadClearance).ToList();

        await Assert.That(found.Count).IsEqualTo(1);
        await Assert.That(found[0].Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(found[0].Subjects!).IsEquivalentTo(new[] { "wool-lime", "wool-lime-2" });
        await Assert.That(found[0].Message).Contains("every image of it ('wool-lime-2')");
    }

    [Test]
    public async Task A_room_stating_no_house_is_held_to_the_length_of_a_building()
    {
        var field = new Rectangle(20, 0, 50, 30);
        var wide = Clean() with { Wools = [Wool("wool-lime") with { House = null, Protection = [field], Spawn = WoolSpawnIntent.At(new Pt(35, 12, 15)) }] };

        await Assert.That(Rules(wide)).Contains(LayoutRules.BuildingFootprint);
    }

    [Test]
    public async Task Only_a_spawn_cube_that_renews_is_a_renewing_footprint()
    {
        var intent = Clean() with { Spawns = [Spawn() with { Protection = [new Rectangle(0, 0, 30, 30)], Iron = [new IronCube(22, 22, Renew: true), new IronCube(26, 4, Renew: false)] }] };

        var footprints = RoomFraming.RenewableCubeFootprints(intent, RoomShells.BuiltIn);

        await Assert.That(footprints.Select(cube => (cube.MinX, cube.MinZ))).IsEquivalentTo(new[] { (22, 22) });
    }

    [Test]
    public async Task A_house_reaching_off_its_region_is_refused_and_named_by_its_room()
    {
        var off = Clean() with { Spawns = [Spawn() with { House = RoomHouse.Over(new Rectangle(12, 4, 24, 16)) }] };

        var found = RoomCheck.Check(off, RoomShells.BuiltIn).Single();

        await Assert.That(found.Rule).IsEqualTo(RoomFrameRules.FootprintOffPiece);
        await Assert.That(found.Message).StartsWith("the spawn room of 'spawn-red' has a footprint");
        await Assert.That(found.Subjects!).IsEquivalentTo(new[] { "spawn-red" });
    }

    [Test]
    public async Task A_wool_room_whose_stated_doors_name_no_wall_has_no_door()
    {
        var closed = Clean() with { Wools = [Wool("wool-lime") with { Doors = [new StatedDoor("up", 40, 8)] }] };

        await Assert.That(Rules(closed)).IsEquivalentTo(new[] { RoomFrameRules.RoomUnreachable });
    }

    [Test]
    public async Task Iron_with_no_place_for_its_cube_is_complained_of()
    {
        var stray = Clean() with { Spawns = [Spawn() with { Iron = [IronCube.Around(30.5, 10.5)] }] };

        await Assert.That(Rules(stray)).IsEquivalentTo(new[] { RoomFrameRules.IronFit });
    }

    [Test]
    public async Task A_spawn_room_seating_fewer_monuments_than_its_team_captures_is_refused()
    {
        var many = Clean() with { Wools = [.. Enumerable.Range(0, 40).Select(at => Wool($"wool-{at}"))] };

        await Assert.That(Rules(many)).Contains(RoomFrameRules.MonumentSeatsStated);
        await Assert.That(Rules(Clean())).DoesNotContain(RoomFrameRules.MonumentSeatsStated);
    }

    [Test]
    public async Task A_wool_whose_monument_stands_outside_the_spawn_needs_no_seat_in_it()
    {
        var outside = Clean() with
        {
            Spawns = [Spawn() with { House = Spawn().House! with { Monuments = [] } }],
            Wools = [Wool("wool-lime") with { Monuments = [new MonumentIntent { Team = "red", Location = new Pt(40, 12, 40) }] }],
        };

        await Assert.That(Rules(outside)).DoesNotContain(RoomFrameRules.MonumentSeatsStated);
    }

    [Test]
    public async Task A_stated_seat_on_a_wall_or_a_chest_on_the_pad_is_refused_and_named_by_its_room()
    {
        var walled = Clean() with { Spawns = [Spawn() with { House = Spawn().House! with { Monuments = [[0, 3]] } }] };
        var padded = Clean() with { Wools = [Wool("wool-lime") with { House = Wool("wool-lime").House! with { Chests = [[1, 1], [5, 5]] } }] };

        var seat = RoomCheck.Check(walled, RoomShells.BuiltIn).Single();
        var chest = RoomCheck.Check(padded, RoomShells.BuiltIn).Single();

        await Assert.That(seat.Rule).IsEqualTo(RoomFrameRules.InteriorCellOutside);
        await Assert.That(seat.Message).StartsWith("the spawn room of 'spawn-red' states monument seat 0 at (0, 3)");
        await Assert.That(chest.Rule).IsEqualTo(RoomFrameRules.InteriorCellOutside);
        await Assert.That(chest.Subjects!).IsEquivalentTo(new[] { "wool-lime" });
    }

    [Test]
    public async Task A_house_stating_fewer_seats_than_its_team_captures_is_refused_by_its_own_rule()
    {
        var none = Clean() with { Spawns = [Spawn() with { House = Spawn().House! with { Monuments = [] } }] };

        await Assert.That(Rules(none)).IsEquivalentTo(new[] { RoomFrameRules.MonumentSeatsStated });
    }

    [Test]
    public async Task A_rooms_interior_is_answered_on_its_frame_with_the_wools_it_seats()
    {
        var stated = Clean() with { Spawns = [Spawn() with { House = Spawn().House! with { Monuments = [[2, 1], [1, 9]] } }] };

        var built = RoomCheck.Interior(stated, "spawn-red", RoomShells.BuiltIn)!;
        var derived = RoomCheck.Interior(Clean(), "wool-lime", RoomShells.BuiltIn)!;

        await Assert.That(built.Stated).IsTrue();
        await Assert.That(built.Seated).IsEqualTo(1);
        await Assert.That(built.Interior.Monuments.Select(seat => (seat.X, seat.Z))).IsEquivalentTo(new[] { (6, 5), (5, 13) });
        await Assert.That(derived.Stated).IsFalse();
        await Assert.That(derived.Interior.Chests.Count).IsEqualTo(4);
        await Assert.That(RoomCheck.Interior(Clean(), "spawn-green", RoomShells.BuiltIn)).IsNull();
    }

    [Test]
    public async Task An_image_the_symmetry_carried_is_not_asked_again()
    {
        var mirrored = Clean() with { Wools = [Wool("wool-lime"), Wool("wool-lime", image: 1) with { Doors = [new StatedDoor("up", 40, 8)] }] };

        await Assert.That(Rules(mirrored)).IsEmpty();
    }
}
