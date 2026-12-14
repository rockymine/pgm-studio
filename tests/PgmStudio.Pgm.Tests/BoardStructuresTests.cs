using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Boards;
using PgmStudio.Geom;

namespace PgmStudio.Pgm.Tests;

/// <summary>
/// The plan compiler's structure directives (docs/generator/rules-history.md ST1–ST4): wool-room bedrock
/// floors, entrance redstone rows, iron cubes with the spawn-piece renew flag, and approach walls whose top
/// height comes from the attack side (the wall pair member farther from the nearest wool marker). All in block
/// coordinates, fanned across the symmetry orbit.
/// </summary>
public sealed class BoardStructuresTests
{
    // A wool room (surface 13) over a two-step lane (mid 11, far 9); a wall on the mid|far elevation seam; a
    // separate spawn island carrying iron (renews) and a loose iron marker on 'far' (does not).
    private const string Json = """
        {
          "plan": 2,
          "globals": { "cell": 5, "symmetry": "rot_180", "surface": 9 },
          "pieces": [
            { "id": "wool", "role": "wool-room", "rect": [0, 4, 2, 2], "surface": 13 },
            { "id": "mid",  "role": "lane",      "rect": [0, 2, 2, 2], "surface": 11 },
            { "id": "far",  "role": "lane",      "rect": [0, 0, 2, 2] },
            { "id": "sp",   "role": "spawn",     "rect": [4, 0, 2, 2] }
          ],
          "placements": {
            "spawns": [ { "piece": "sp", "at": [5, 5], "facing": "front" } ],
            "wools":  [ { "piece": "wool", "at": [5, 5] } ],
            "iron":   [ { "piece": "sp", "at": [5, 5] }, { "piece": "far", "at": [5, 5] } ]
          },
          "walls": [ { "a": "mid", "b": "far" } ]
        }
        """;

    private static StructureIntent Structures()
    {
        var (_, intent) = BoardCompiler.Compile(BoardModel.Parse(Json)!);
        return intent.Structures!;
    }

    [Test]
    public async Task Entrance_redstone_lies_one_row_inside_the_room_along_the_seam()
    {
        var s = Structures();
        // seam at z=20 (wool's front), the last room row; ends where the torches sit.
        // The row, not the whole record: the stamp id on it is a different claim, asserted where it belongs.
        await Assert.That(s.RedstoneLines.Select(line => (line.X1, line.Z1, line.X2, line.Z2)))
                    .Contains((0, 20, 9, 20));
        // the orbit image lands one row inside the mirrored room too: a block at index c maps to −c−1,
        // so the rot_180 row sits at z=−21 spanning the room's x — not one block off, outside the room.
        await Assert.That(s.RedstoneLines.Select(line => (line.X1, line.Z1, line.X2, line.Z2)))
                    .Contains((-10, -21, -1, -21));
    }

    // A room whose only way in is NARROWER than ContactGraph.CorridorMin: the room spans z 20..29 and the
    // lane z 25..34, so they share five blocks of edge at x = 10. Five is under the ten-block minimum, so the
    // seam classifies Narrow rather than Land — while being flush (delta 0), walked, and the only way in.
    private const string NarrowEntryJson = """
        {
          "plan": 2,
          "globals": { "cell": 5, "symmetry": "rot_180", "surface": 9 },
          "pieces": [
            { "id": "wool", "role": "wool-room", "rect": [0, 4, 2, 2] },
            { "id": "lane", "role": "lane",      "rect": [2, 5, 4, 2] },
            { "id": "sp",   "role": "spawn",     "rect": [2, 0, 2, 3] }
          ],
          "placements": {
            "spawns": [ { "piece": "sp", "at": [5, 5] } ],
            "wools":  [ { "piece": "wool", "at": [5, 5] } ]
          }
        }
        """;

    [Test]
    public async Task A_narrow_seam_is_still_the_way_into_a_room_and_carries_its_entrance()
    {
        var (_, intent) = BoardCompiler.Compile(BoardModel.Parse(NarrowEntryJson)!);
        var s = intent.Structures!;

        // The seam is Narrow, not Land: 2 cells of shared edge against a corridor minimum above it. It is
        // nonetheless flush and walked, so ST1's entrance belongs on it. Filtering on ContactKind.Land alone
        // answers nothing here, which leaves the room with no entrance row and no cage door cut.
        // The seam is Narrow by width alone. Filtering the entry set on ContactKind.Land answers nothing
        // here, which leaves the room with no entrance row at all.
        await Assert.That(s.RedstoneLines).IsNotEmpty()
            .Because("a room reachable only across a narrow seam still has an entrance");

        // The row lies inside the room at the seam: x = 10 is the lane side, so the room's last column is 9,
        // and it spans the five blocks the two actually share rather than the room's whole depth.
        await Assert.That(s.RedstoneLines.Select(line => (line.X1, line.Z1, line.X2, line.Z2)))
                    .Contains((9, 25, 9, 29));
    }

    [Test]
    public async Task A_room_whose_only_seam_is_narrow_still_has_an_entry_to_cut_a_door_from()
    {
        var (_, intent) = BoardCompiler.Compile(BoardModel.Parse(NarrowEntryJson)!);

        // A wool's doors are the ones the cage is cut with, one per entry segment, and none from a plan means
        // the room is unreachable: the validator refuses on it. A room whose only seam is narrow answering
        // none seals the wool inside a solid box.
        await Assert.That(intent.Wools).IsNotNull();
        foreach (var wool in intent.Wools!)
            await Assert.That(wool.Doors).IsNotEmpty()
                .Because("no door seals the room, and this room is reachable");
    }

    [Test]
    public async Task Spawn_piece_iron_rides_the_spawn_and_loose_iron_stays_a_directive()
    {
        var (_, intent) = BoardCompiler.Compile(BoardModel.Parse(Json)!);
        var s = intent.Structures!;
        // Iron on the spawn piece is absent from the directives — it rides the spawn intent and resolves
        // beside the room at export (WX8), fanned with its spawn to both teams.
        await Assert.That(s.IronCubes.Any(c => c.Renew)).IsFalse();
        await Assert.That(intent.Spawns.Count).IsEqualTo(2);
        await Assert.That(intent.Spawns.All(sp => sp.Iron.Count == 1)).IsTrue();
        await Assert.That(intent.Spawns.Any(sp => sp.Iron[0] is { X: 25, Z: 5 })).IsTrue();
        // Loose iron on 'far' rides the directives instead, never renewed, already resolved to the corner
        // its cube stamps on: the marker at block (5,5) centres a span-3 cube at (4,4).
        await Assert.That(s.IronCubes.Any(c => c is { MinX: 4, MinZ: 4, Renew: false })).IsTrue();
        await Assert.That(s.IronCubes.Count).IsEqualTo(2);   // the loose marker + its orbit image only
    }

    [Test]
    public async Task A_loose_marker_whose_cube_would_hang_off_its_piece_stamps_nothing()
    {
        // The piece bounds the cube on this path exactly as it does beside a spawn room (WX8). A marker half
        // a block inside the corner centres a cube reaching a block past it, which resolves unplaceable and
        // produces no directive at all — rather than writing iron into whatever is next to the piece (WX9).
        const string plan = """
        {
          "plan": 2,
          "globals": { "cell": 5, "surface": 9 },
          "pieces": [ { "id": "lane", "role": "lane", "rect": [0, 0, 2, 2] } ],
          "placements": { "iron": [ { "piece": "lane", "at": [0.5, 0.5] } ] }
        }
        """;
        // The unplaceable marker is this plan's only directive, so the intent carries no structures at all.
        var (_, intent) = BoardCompiler.Compile(BoardModel.Parse(plan)!);
        await Assert.That(intent.Structures?.IronCubes ?? []).IsEmpty();

        // The same marker two blocks further in has room for its cube and stamps one.
        var (_, seated) = BoardCompiler.Compile(BoardModel.Parse(plan.Replace("[0.5, 0.5]", "[2.5, 2.5]"))!);
        await Assert.That(seated.Structures!.IronCubes.Select(c => (c.MinX, c.MinZ))).Contains((1, 1));
    }

    [Test]
    public async Task Wall_top_comes_from_the_attack_side_the_lower_farther_lane()
    {
        var s = Structures();
        // approach = 'far' (distance 2 to the wool) over 'mid' (distance 1); far surface 9 → three courses
        // of bedrock standing over it, so the last one is at 9+2=11 (the stamper caps that with cobweb).
        await Assert.That(s.Walls.All(w => w.TopY == 11)).IsTrue();
        // not the defence side 'mid' (surface 11 → would be 13).
        await Assert.That(s.Walls.Any(w => w.TopY == 13)).IsFalse();
        // Along the z-seam at z=10, which puts its two columns at z 9 and 10.
        await Assert.That(s.Walls.Any(w => w.Start.Z == 10 && w.End.Z == 10)).IsTrue();
    }

    [Test]
    public async Task The_chest_opens_on_the_approach_and_the_orbit_follows_the_piece()
    {
        // The face is derived, not authored: 'far' is two hops from the wool where 'mid' is one, so 'far'
        // approaches and the chest opens toward it — away from the wool, the side both teams reach the line
        // across. 'far' lies below the seam at z=10, so the team-0 wall opens its min face. Its rot_180 image
        // sits at negative z with 'far' now ABOVE it, so that wall opens its max face — the same piece, the
        // other face. Reading a face off the footprint's coordinates instead would open the two walls toward
        // opposite teams.
        var s = Structures();
        await Assert.That(s.Walls.Count).IsEqualTo(2);
        await Assert.That(s.Chests.Where(c => c.Z == 8).Select(c => c.Facing)).IsEquivalentTo(new[] { "north" });
        await Assert.That(s.Chests.Where(c => c.Z == -9).Select(c => c.Facing)).IsEquivalentTo(new[] { "south" });
    }
}
