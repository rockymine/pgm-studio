using PgmStudio.Geom;

namespace PgmStudio.Intent.Tests;

/// <summary>
/// The WX rules over the design's test set: footprints from the piece
/// (WX1/WX2), the parity-driven square pad with clearance shift (WX3–WX5), and doors on the entry
/// interfaces at wall-parity widths (WX6/WX7).
/// </summary>
public sealed class RoomFramesTests
{
    private static readonly Rectangle FullTopEntry = new(0, 0, 10, 0);

    // ── WX1/WX2 — footprints ────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task Baseline_10x10_piece_yields_the_shipped_8x8_shell()
    {
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 10, 10), footprint: null, shellBound: true, 5, 5, RoomFrames.EntryDoors([FullTopEntry], new ColumnRect(0, 0, 10, 10)), spawn: false, out var raised)!;
        await Assert.That(raised).IsEmpty();
        await Assert.That((frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ)).IsEqualTo((1, 1, 9, 9));
        await Assert.That((frame.Pad.MinX, frame.Pad.MinZ, frame.Pad.Size)).IsEqualTo((4, 4, 2));
        await Assert.That(frame.Pad.Shifted).IsFalse();
        // 6-across interior → the common 4-wide door, centred.
        await Assert.That(frame.Doors[0]).IsEqualTo(new RoomDoor(Side.North, 3, 4));
    }

    [Test]
    public async Task Deep_10x20_piece_yields_an_8x18_shell_with_the_door_on_the_short_edge()
    {
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 10, 20), footprint: null, shellBound: true, 5, 15, RoomFrames.EntryDoors([FullTopEntry], new ColumnRect(0, 0, 10, 20)), spawn: false, out _)!;
        await Assert.That((frame.MaxX - frame.MinX, frame.MaxZ - frame.MinZ)).IsEqualTo((8, 18));
        await Assert.That(frame.Doors[0].Edge).IsEqualTo(Side.North);
        await Assert.That(frame.Doors[0].Width).IsEqualTo(4);
        // The marker sits deep at the dead end — the pad follows it, not the room centre.
        await Assert.That((frame.Pad.MinX, frame.Pad.MinZ, frame.Pad.Size)).IsEqualTo((4, 14, 2));
    }

    [Test]
    public async Task A_room_under_5_blocks_across_is_resolved()
    {
        // A 5×5 piece insets to 3×3.
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 5, 5), footprint: null, shellBound: true, 2.5, 2.5,
            RoomFrames.EntryDoors([new(0, 0, 5, 0)], new ColumnRect(0, 0, 5, 5)), spawn: false, out var raised);
        await Assert.That(frame).IsNotNull();
        await Assert.That(raised).IsEmpty();
    }

    [Test]
    public async Task A_footprint_too_small_for_walls_keeps_its_room_and_simply_has_no_building()
    {
        // The contents are what a room is, and they need the same floor whether or not something stands over
        // them. A 4×4 footprint holds a pad and its four chest corners; it cannot hold walls, so the walls are
        // not there — the same rectangle either way, and no refusal for asking.
        var piece = new ColumnRect(0, 0, 4, 4);
        var footprint = new ColumnRect(0, 0, 4, 4);
        foreach (var bound in new[] { false, true })
        {
            var room = RoomFrames.Resolve(piece, footprint, bound, 2, 2, RoomFrames.EntryDoors([new(0, 0, 4, 0)], piece), spawn: false, out var raised);
            await Assert.That(raised).IsEmpty();
            await Assert.That((room!.MinX, room.MinZ, room.MaxX, room.MaxZ)).IsEqualTo((0, 0, 4, 4));
            await Assert.That(room.Pad.Size).IsEqualTo(2);
            await Assert.That(room.Wall).IsEqualTo(0);                    // no walls stand at this span
            await Assert.That(RoomFrames.Interior(room, null, null, out _).Chests.Select(chest => (chest.X, chest.Z))).Contains((0, 0));
        }

        // One more block on each axis and the same binding raises them.
        var roomy = RoomFrames.Resolve(new ColumnRect(0, 0, 5, 5), new ColumnRect(0, 0, 5, 5), shellBound: true,
            2.5, 2.5, RoomFrames.EntryDoors([new(0, 0, 5, 0)], new ColumnRect(0, 0, 5, 5)), spawn: false, out _)!;
        await Assert.That(roomy.Wall).IsEqualTo(1);
    }

    [Test]
    [Arguments(2.5, false)]
    [Arguments(3.0, true)]
    public async Task A_walled_house_5_across_has_a_one_block_pad_and_a_door_clear_of_its_corners(double marker, bool shifted)
    {
        var house = new ColumnRect(0, 0, 5, 5);
        var frame = RoomFrames.Resolve(house, house, shellBound: true, marker, marker,
            RoomFrames.EntryDoors([new(0, 0, 5, 0)], house), spawn: false, out var raised)!;
        await Assert.That(raised).IsEmpty();
        await Assert.That((frame.Pad.MinX, frame.Pad.MinZ, frame.Pad.Size, frame.Pad.Shifted)).IsEqualTo((2, 2, 1, shifted));
        await Assert.That(frame.Doors.Single()).IsEqualTo(new RoomDoor(Side.North, 2, 1));
    }

    [Test]
    public async Task A_house_nobody_stated_keeps_6_across_on_a_piece_8_deep()
    {
        var piece = new ColumnRect(0, 0, 12, 8);
        var frame = RoomFrames.Resolve(piece, footprint: null, shellBound: true, 6, 4,
            RoomFrames.EntryDoors([new(0, 0, 12, 0)], piece), spawn: false, out _)!;
        await Assert.That(frame.Footprint.ShortSide).IsEqualTo(6);
    }

    [Test]
    public async Task A_footprint_reaching_past_its_piece_refuses_with_WX12()
    {
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 10, 10), new ColumnRect(1, 1, 12, 9), shellBound: true,
            5, 5, RoomFrames.EntryDoors([new(0, 0, 10, 0)], new ColumnRect(0, 0, 10, 10)), spawn: false, out var raised);
        await Assert.That(frame).IsNull();
        await Assert.That(raised.Refuses).IsTrue();
        await Assert.That(raised.Single().Rule).IsEqualTo("WX12");
    }

    [Test]
    public async Task An_authored_footprint_takes_the_place_of_the_piece_inset()
    {
        // The piece is the ground and the region; the footprint is the building raised on it. A 7×14 hall
        // set toward the back of a 20×20 piece is what the two being one rectangle could not say.
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 20, 20), new ColumnRect(6, 5, 13, 19), shellBound: true,
            10, 16, [new AskedDoor(Side.North)], spawn: true, out var raised)!;
        await Assert.That(raised).IsEmpty();
        await Assert.That((frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ)).IsEqualTo((6, 5, 13, 19));
        // The door is cut into the footprint's own wall, not the piece's edge.
        await Assert.That(frame.Doors[0].Edge).IsEqualTo(Side.North);
        await Assert.That(frame.Doors[0].Lo).IsGreaterThanOrEqualTo(6);
        await Assert.That(frame.Doors[0].Lo + frame.Doors[0].Width).IsLessThanOrEqualTo(13);
    }

    // ── WX3/WX4/WX5 — the pad ───────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task Centre_parity_marker_takes_a_3x3_pad_when_the_interior_affords_it()
    {
        // A 9×9 piece: shell 7×7, interior 5×5 — the 3×3 pad fits with exactly the one-block ring.
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 9, 9), footprint: null, shellBound: true, 4.5, 4.5, RoomFrames.EntryDoors([new(0, 0, 9, 0)], new ColumnRect(0, 0, 9, 9)), spawn: false, out _)!;
        await Assert.That((frame.Pad.MinX, frame.Pad.MinZ, frame.Pad.Size)).IsEqualTo((3, 3, 3));
        await Assert.That(frame.Pad.Shifted).IsFalse();
        await Assert.That((frame.Pad.CenterX, frame.Pad.CenterZ)).IsEqualTo((4.5, 4.5));
    }

    [Test]
    public async Task Centre_parity_pad_degrades_to_1x1_jointly_in_a_minimum_interior()
    {
        // An 8×10 piece: the 4-across interior can't clear a 3×3, so the pad is 1×1 — never a 1×3.
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 8, 10), footprint: null, shellBound: true, 4.5, 4.5, RoomFrames.EntryDoors([new(0, 0, 8, 0)], new ColumnRect(0, 0, 8, 10)), spawn: false, out _)!;
        await Assert.That(frame.Pad.Size).IsEqualTo(1);
    }

    [Test]
    public async Task Corner_cell_marker_shifts_the_pad_inward_and_the_centre_follows()
    {
        // Cell-4 board, marker at a corner cell's centre: block (2,2) is the interior boundary, so the
        // ideal pad sits flush against two walls and shifts to keep the clearance (WX4); the exported
        // point is the shifted pad's centre (WX5).
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 8, 8), footprint: null, shellBound: true, 2, 2, RoomFrames.EntryDoors([new(0, 0, 8, 0)], new ColumnRect(0, 0, 8, 8)), spawn: false, out _)!;
        await Assert.That(frame.Pad.Shifted).IsTrue();
        await Assert.That((frame.Pad.MinX, frame.Pad.MinZ)).IsEqualTo((3, 3));
        await Assert.That((frame.Pad.CenterX, frame.Pad.CenterZ)).IsEqualTo((4.0, 4.0));
    }

    [Test]
    public async Task Mixed_parity_marker_is_moved_onto_one_parity_with_a_complaint()
    {
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 10, 10), footprint: null, shellBound: true, 5, 2.5, RoomFrames.EntryDoors([FullTopEntry], new ColumnRect(0, 0, 10, 10)), spawn: false, out var raised)!;
        await Assert.That(raised.Select(finding => (finding.Key, finding.Refuses))).IsEquivalentTo([("WX3", false)]);
        await Assert.That(frame.Pad.CenterX % 1).IsEqualTo(frame.Pad.CenterZ % 1);
    }

    // ── WX6/WX7 — entries and door widths ───────────────────────────────────────────────────────────────

    [Test]
    public async Task No_entry_interface_refuses_with_WX6()
    {
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 10, 10), footprint: null, shellBound: true, 5, 5, [], spawn: false, out var raised);
        await Assert.That(frame).IsNull();
        await Assert.That(raised.Refuses).IsTrue();
        await Assert.That(raised.Single().Rule).IsEqualTo("WX6");
    }

    [Test]
    public async Task Every_entry_interface_cuts_its_own_door()
    {
        // A land seam on the top edge and a build-zone edge on the left both open doors (WX6).
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 12, 12), footprint: null, shellBound: true, 6, 6,
            RoomFrames.EntryDoors([new(2, 0, 10, 0), new(0, 3, 0, 9)], new ColumnRect(0, 0, 12, 12)), spawn: false, out _)!;
        await Assert.That(frame.Doors.Count).IsEqualTo(2);
        await Assert.That(frame.Doors.Select(d => d.Edge))
            .IsEquivalentTo([Side.North, Side.West]);
    }

    [Test]
    public async Task Door_width_follows_the_wall()
    {
        await Assert.That(RoomFrames.DoorWidth(4)).IsEqualTo(2);    // the minimum interior
        await Assert.That(RoomFrames.DoorWidth(5)).IsEqualTo(3);    // odd wall → odd door
        await Assert.That(RoomFrames.DoorWidth(6)).IsEqualTo(4);    // the common width
        await Assert.That(RoomFrames.DoorWidth(7)).IsEqualTo(3);
        await Assert.That(RoomFrames.DoorWidth(16)).IsEqualTo(4);
    }

    [Test]
    public async Task A_stated_door_width_stays_clear_of_the_corners_and_centres_on_its_wall()
    {
        for (var interior = 4; interior <= 18; interior++)
            for (var stated = 1; stated <= 12; stated++)
            {
                var width = RoomFrames.DoorWidth(interior, stated);
                await Assert.That(width).IsGreaterThanOrEqualTo(1);
                await Assert.That(width).IsLessThanOrEqualTo(interior - 2).Because("the door-wall corners stay walled");
                await Assert.That((interior - width) % 2).IsEqualTo(0).Because("the door centres on its wall");
                await Assert.That(width).IsGreaterThanOrEqualTo(Math.Min(stated, interior - 2) - 1)
                    .Because("a width is narrowed by one at most to centre");
                if (stated >= 2 && stated <= interior - 2 && (interior - stated) % 2 == 0)
                    await Assert.That(width).IsEqualTo(stated).Because("a width that fits and centres is the width cut");
            }
        await Assert.That(RoomFrames.DoorWidth(6, 2)).IsEqualTo(2);   // a stated two where the wall's own is four
        await Assert.That(RoomFrames.DoorWidth(7, 2)).IsEqualTo(1);   // an odd wall centres a single door
        await Assert.That(RoomFrames.DoorWidth(6, 1)).IsEqualTo(2);   // an even wall cannot centre a single one
        await Assert.That(RoomFrames.DoorWidth(6, null)).IsEqualTo(RoomFrames.DoorWidth(6));
    }

    [Test]
    public async Task A_room_cuts_the_door_its_house_states_and_seats_nothing_in_front_of_it()
    {
        // An 8×8 shell's 6-across interior takes a 4-wide door by its wall, and the 2 its house states instead.
        var piece = new ColumnRect(0, 0, 10, 10);
        var stated = RoomFrames.Resolve(piece, footprint: null, shellBound: true, 5, 5, [new AskedDoor(Side.North)],
            spawn: true, out _, doorWidth: 2)!;
        await Assert.That(stated.Doors[0]).IsEqualTo(new RoomDoor(Side.North, 4, 2));

        var seats = RoomFrames.Interior(stated, null, null, out _).Monuments;
        var inFront = seats.Where(seat => seat.Z == stated.Interior.MinZ && seat.X >= 4 && seat.X < 6).ToList();
        await Assert.That(inFront).IsEmpty().Because("the cells just inside the opening are the way in");
        var byWall = RoomFrames.Interior(
            RoomFrames.Resolve(piece, footprint: null, shellBound: true, 5, 5, [new AskedDoor(Side.North)], spawn: true, out _)!,
            null, null, out _).Monuments;
        await Assert.That(seats.Count).IsEqualTo(byWall.Count + 2).Because("a narrower door frees two door-row seats");
    }

    [Test]
    public async Task The_iron_cube_stands_where_it_did_whatever_door_the_house_states()
    {
        // The cube is placed against the room's footprint, never its door, so a stated width moves neither the
        // room nor the cube in front of it (WX8).
        IronResolution Iron(int? width) => RoomFrames.ResolveRoom(new ColumnRect(0, 0, 20, 20), footprint: null,
            shellBound: true, 10, 16, [new AskedDoor(Side.North)], spawn: true, [(10, 1.5)], out _, width)!.Iron[0];
        foreach (var width in (int?[])[1, 2, 3, 8, 16])
            await Assert.That(Iron(width)).IsEqualTo(Iron(null));
        await Assert.That(Iron(16).Placeable).IsTrue();
    }

    [Test]
    public async Task Spawn_door_centres_on_its_yaw_derived_wall()
    {
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 10, 10), footprint: null, shellBound: true, 5, 5, [new AskedDoor(Side.East)], spawn: true, out _)!;
        await Assert.That(frame.Doors.Count).IsEqualTo(1);
        await Assert.That(frame.Doors[0]).IsEqualTo(new RoomDoor(Side.East, 3, 4));
    }

    // ── monument capacity ───────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task Monument_slots_fill_corners_then_the_back_wall_and_skip_the_door_opening()
    {
        // The minimum room: 4×4 interior, 2-wide door → 4 corners + 2 back mids; the two door-row mid
        // cells sit inside the door opening and are never seated.
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 8, 8), footprint: null, shellBound: true, 4, 4, [new AskedDoor(Side.North)], spawn: true, out _)!;
        var slots = RoomFrames.Interior(frame, null, null, out _).Monuments;
        await Assert.That(slots.Count).IsEqualTo(6);
        // Corners first: the door wall pair (z=2), then the back pair (z=5).
        await Assert.That((slots[0].X, slots[0].Z)).IsEqualTo((2, 2));
        await Assert.That((slots[1].X, slots[1].Z)).IsEqualTo((5, 2));
        await Assert.That((slots[2].X, slots[2].Z)).IsEqualTo((2, 5));
        await Assert.That((slots[3].X, slots[3].Z)).IsEqualTo((5, 5));
        // The fill: back-wall mids only.
        await Assert.That(slots.Skip(4).All(s => s.Z == 5)).IsTrue();
    }

    [Test]
    [Arguments(Side.North)]
    [Arguments(Side.South)]
    [Arguments(Side.West)]
    [Arguments(Side.East)]
    public async Task The_nth_monument_seat_of_a_room_and_of_its_rot_180_image_are_images(Side door)
    {
        // A half-turn about the board's centre carries block cell (x, z) onto (-1 - x, -1 - z) and a door onto
        // the opposite wall. Seats are filled in order, so wool n of one team and wool n of the other stand
        // at each other's image only if the whole list is.
        var room = RoomFrames.Resolve(new ColumnRect(-14, -20, -2, -8), footprint: null, shellBound: true,
            -8, -14, [new AskedDoor(door)], spawn: true, out _)!;
        var image = RoomFrames.Resolve(new ColumnRect(2, 8, 14, 20), footprint: null, shellBound: true,
            8, 14, [new AskedDoor(door.Opposite())], spawn: true, out _)!;
        var seats = RoomFrames.Interior(room, null, null, out _).Monuments;
        var turned = RoomFrames.Interior(image, null, null, out _).Monuments;

        await Assert.That(string.Join(" ", turned.Select(seat => (-1 - seat.X, -1 - seat.Z, seat.Wall.Opposite()))))
            .IsEqualTo(string.Join(" ", seats.Select(seat => (seat.X, seat.Z, seat.Wall))));
    }

    [Test]
    [Arguments(Side.North, true)]
    [Arguments(Side.South, true)]
    [Arguments(Side.West, true)]
    [Arguments(Side.East, true)]
    [Arguments(Side.North, false)]
    [Arguments(Side.South, false)]
    [Arguments(Side.West, false)]
    [Arguments(Side.East, false)]
    public async Task The_nth_monument_seat_of_a_room_and_of_its_mirror_image_are_images(Side door, bool acrossX)
    {
        // mirror_x carries block cell x onto -1 - x and keeps z, turning a wall facing ±x onto the opposite one
        // and keeping a wall facing ±z; mirror_z the same with the axes swapped. The image is a reflection, so
        // its frame is resolved reflected, and its n-th seat has to stand at the image of the room's n-th.
        Side Mirror(Side edge) => edge.AlongX() == acrossX ? edge : edge.Opposite();
        Column Cell(int x, int z) => acrossX ? (-1 - x, z) : (x, -1 - z);
        var room = RoomFrames.Resolve(new ColumnRect(-14, -20, -2, -8), footprint: null, shellBound: true,
            -8, -14, [new AskedDoor(door)], spawn: true, out _)!;
        var image = (acrossX
            ? RoomFrames.Resolve(new ColumnRect(2, -20, 14, -8), footprint: null, shellBound: true,
                8, -14, [new AskedDoor(Mirror(door))], spawn: true, out _)!
            : RoomFrames.Resolve(new ColumnRect(-14, 8, -2, 20), footprint: null, shellBound: true,
                -8, 14, [new AskedDoor(Mirror(door))], spawn: true, out _)!) with { Reflected = true };
        var seats = RoomFrames.Interior(room, null, null, out _).Monuments;
        var mirrored = RoomFrames.Interior(image, null, null, out _).Monuments;

        await Assert.That(string.Join(" ", mirrored.Select(seat => (Cell(seat.X, seat.Z), Mirror(seat.Wall)))))
            .IsEqualTo(string.Join(" ", seats.Select(seat => ((seat.X, seat.Z), seat.Wall))));
    }

    // ── WX15–WX16 — the interior a house states ─────────────────────────────────────────────────────────

    /// <summary>A walled 12 by 13 room filling its piece from (-10, -10), its marker on the grid line at (-4, -4)
    /// and one door asked on <paramref name="door"/> — odd along one axis, so a wall has a middle cell.</summary>
    private static RoomFrame Hall(Side door, bool reflected) =>
        RoomFrames.Resolve(new ColumnRect(-10, -10, 2, 3), new ColumnRect(-10, -10, 2, 3), shellBound: true,
            -4, -4, [new AskedDoor(door)], spawn: true, out _)! with { Reflected = reflected };

    private static List<(int Dx, int Dz)> Offsets(RoomFrame frame, IEnumerable<Column> cells) =>
        [.. cells.Select(cell => (cell.X - frame.MinX, cell.Z - frame.MinZ))];

    [Test]
    [Arguments(Side.North, false)]
    [Arguments(Side.South, false)]
    [Arguments(Side.West, false)]
    [Arguments(Side.East, true)]
    [Arguments(Side.North, true)]
    [Arguments(Side.East, false)]
    public async Task A_house_stating_the_derived_cells_is_built_as_one_stating_none(Side door, bool reflected)
    {
        // What a drag writes first is the whole derived list, so every chest has to open and every seat hug the
        // same way stated as derived, or moving one marker would turn the rest.
        var frame = Hall(door, reflected);
        var derived = RoomFrames.Interior(frame, null, null, out var none);
        var stated = RoomFrames.Interior(frame,
            Offsets(frame, derived.Chests.Select(chest => new Column(chest.X, chest.Z))),
            Offsets(frame, derived.Monuments.Select(seat => new Column(seat.X, seat.Z))), out var refusal);

        await Assert.That(none).IsNull();
        await Assert.That(refusal).IsNull();
        await Assert.That(string.Join(" ", stated.Chests)).IsEqualTo(string.Join(" ", derived.Chests));
        await Assert.That(string.Join(" ", stated.Monuments)).IsEqualTo(string.Join(" ", derived.Monuments));
    }

    [Test]
    public async Task A_stated_cell_stands_at_its_offset_from_the_rooms_corner_in_the_order_stated()
    {
        var frame = Hall(Side.North, reflected: false);   // footprint from (-10, -10), interior 1 in from it
        var interior = RoomFrames.Interior(frame, [(5, 11), (1, 6)], [(10, 6), (1, 1), (5, 11)], out var refusal);

        await Assert.That(refusal).IsNull();
        // A chest against the back wall opens toward the door; one halfway between the door wall and the back
        // wall opens toward the door too.
        await Assert.That(interior.Chests[0]).IsEqualTo(new ChestStack(-5, 1, Side.North));
        await Assert.That(interior.Chests[1]).IsEqualTo(new ChestStack(-9, -4, Side.North));
        // A seat hugs its nearest wall: the east side wall, the door-wall corner, then the back wall.
        await Assert.That(interior.Monuments[0]).IsEqualTo(new MonumentSlot(0, -4, Side.East));
        await Assert.That(interior.Monuments[1]).IsEqualTo(new MonumentSlot(-9, -9, Side.North));
        await Assert.That(interior.Monuments[2]).IsEqualTo(new MonumentSlot(-5, 1, Side.South));
    }

    [Test]
    [Arguments(0, 3, "WX15")]     // on the west wall's course
    [Arguments(11, 3, "WX15")]    // on the east wall's course
    [Arguments(5, 12, "WX15")]    // outside the footprint
    [Arguments(5, 6, "WX15")]     // on the pad
    public async Task A_stated_cell_off_the_floor_or_on_the_pad_is_refused_and_the_derived_cells_stand(int dx, int dz, string rule)
    {
        var frame = Hall(Side.North, reflected: false);
        var derived = RoomFrames.Interior(frame, null, null, out _);
        var interior = RoomFrames.Interior(frame, [(1, 1), (dx, dz)], [(dx, dz)], out var refusal);

        await Assert.That(refusal?.Rule).IsEqualTo(rule);
        await Assert.That(string.Join(" ", interior.Chests)).IsEqualTo(string.Join(" ", derived.Chests));
        await Assert.That(string.Join(" ", interior.Monuments)).IsEqualTo(string.Join(" ", derived.Monuments));
    }

    [Test]
    public async Task Two_stated_cells_on_one_cell_are_refused()
    {
        var frame = Hall(Side.North, reflected: false);
        RoomFrames.Interior(frame, null, [(1, 1), (2, 1), (1, 1)], out var refusal);

        await Assert.That(refusal?.Rule).IsEqualTo(RoomFrameRules.InteriorCellShared);
    }

    // ── WX8/WX9 — iron beside the room ──────────────────────────────────────────────────────────────────

    [Test]
    public async Task A_spawn_piece_opens_with_ground_in_front_of_its_door_and_the_iron_stands_in_it()
    {
        // The default footprint keeps one block of clean floor on three sides and DefaultDoorGap in front of
        // the door, so a 20×20 piece facing −z opens as an 18×14 room with five blocks of ground ahead of it.
        // The cube stands in that ground, and the room gives up nothing to make space.
        var room = RoomFrames.ResolveRoom(new ColumnRect(0, 0, 20, 20), footprint: null, shellBound: true,
            10, 16, [new AskedDoor(Side.North)], spawn: true, [(10, 1.5)], out var raised)!;
        await Assert.That(raised).IsEmpty();
        await Assert.That((room.Frame.MinX, room.Frame.MinZ, room.Frame.MaxX, room.Frame.MaxZ))
            .IsEqualTo((1, 5, 19, 19));

        var iron = room.Iron[0];
        await Assert.That(iron.Placeable).IsTrue();
        await Assert.That((iron.MinX, iron.MinZ, iron.Size)).IsEqualTo((9, 0, RoomFrames.IronSpan));
        // In front of the room rather than beside it, with the standing room the rule keeps.
        await Assert.That(iron.MinZ + iron.Size).IsLessThanOrEqualTo(room.Frame.MinZ - RoomFrames.IronGap);
    }

    [Test]
    public async Task A_cube_is_one_size_whatever_its_markers_parity()
    {
        // No ladder: a grid-line marker and a block-centre marker both centre the same cube, each put back on
        // the block lattice. Nothing about the marker chooses a size.
        var piece = new ColumnRect(0, 0, 20, 20);
        var onGrid = RoomFrames.ResolveRoom(piece, null, shellBound: true, 10, 16, [new AskedDoor(Side.North)], spawn: true,
            [(10, 1.5)], out _)!.Iron[0];
        var onCentre = RoomFrames.ResolveRoom(piece, null, shellBound: true, 10, 16, [new AskedDoor(Side.North)], spawn: true,
            [(6.5, 1.5)], out _)!.Iron[0];
        await Assert.That(onGrid.Size).IsEqualTo(RoomFrames.IronSpan);
        await Assert.That(onCentre.Size).IsEqualTo(RoomFrames.IronSpan);
        await Assert.That((onGrid.MinX, onGrid.MinZ)).IsEqualTo((9, 0));
        await Assert.That((onCentre.MinX, onCentre.MinZ)).IsEqualTo((5, 0));
    }

    [Test]
    public async Task The_room_keeps_the_footprint_it_was_given_whatever_the_iron_asks_for()
    {
        // Whether a cube seats, is refused, or there are two of them, the shell is the one WX1 resolved with
        // no iron on the piece at all.
        var piece = new ColumnRect(0, 0, 20, 20);
        var alone = RoomFrames.Resolve(piece, null, shellBound: true, 10, 16, [new AskedDoor(Side.North)], spawn: true, out _)!;
        (double X, double Z)[][] cases =
        [
            [(10, 1.5)],                    // one cube, seated
            [(6.5, 1.5), (13.5, 1.5)],      // two, both seated
            [(10, 4.5)],                    // one too close to the shell to seat
        ];
        foreach (var irons in cases)
        {
            var room = RoomFrames.ResolveRoom(piece, null, shellBound: true, 10, 16, [new AskedDoor(Side.North)], spawn: true,
                [.. irons], out _)!;
            await Assert.That((room.Frame.MinX, room.Frame.MinZ, room.Frame.MaxX, room.Frame.MaxZ))
                .IsEqualTo((alone.MinX, alone.MinZ, alone.MaxX, alone.MaxZ));
        }
    }

    [Test]
    public async Task A_cube_with_no_clear_air_to_the_shell_is_unplaceable_and_the_room_stands()
    {
        // WX9 — an unplaceable marker is not an error: it stamps nothing, the room takes its full footprint,
        // and the marker stays on the board for validation to flag.
        var room = RoomFrames.ResolveRoom(new ColumnRect(0, 0, 20, 20), footprint: null, shellBound: true,
            10, 16, [new AskedDoor(Side.North)], spawn: true, [(10, 4.5)], out var raised)!;
        await Assert.That(raised).IsEmpty();
        await Assert.That(room.Iron[0].Placeable).IsFalse();
        await Assert.That((room.Frame.MinX, room.Frame.MinZ, room.Frame.MaxX, room.Frame.MaxZ))
            .IsEqualTo((1, 5, 19, 19));
    }

    [Test]
    public async Task A_cube_that_would_hang_off_the_piece_is_unplaceable()
    {
        var room = RoomFrames.ResolveRoom(new ColumnRect(0, 0, 20, 20), footprint: null, shellBound: true,
            10, 16, [new AskedDoor(Side.North)], spawn: true, [(0.5, 1.5)], out _)!;
        await Assert.That(room.Iron[0].Placeable).IsFalse();
    }

    [Test]
    public async Task Iron_landing_is_mirror_consistent()
    {
        // Away-from-zero rounding is what makes an orbit image of the cube cover the images of its cells
        // instead of a row one block off. The shell does not yield, so this is all that has to mirror.
        var piece = new ColumnRect(0, 0, 20, 20);
        var west = RoomFrames.ResolveRoom(piece, null, shellBound: true, 10, 16, [new AskedDoor(Side.North)], spawn: true,
            [(6.5, 1.5)], out _)!.Iron[0];
        var east = RoomFrames.ResolveRoom(piece, null, shellBound: true, 10, 16, [new AskedDoor(Side.North)], spawn: true,
            [(13.5, 1.5)], out _)!.Iron[0];
        await Assert.That(west.Placeable).IsTrue();
        await Assert.That(east.Placeable).IsTrue();
        await Assert.That(20 - (east.MinX + east.Size)).IsEqualTo(west.MinX);
        await Assert.That(east.MinZ).IsEqualTo(west.MinZ);
    }

    [Test]
    public async Task A_larger_room_gains_capacity_from_its_longer_walls()
    {
        var small = RoomFrames.Resolve(new ColumnRect(0, 0, 8, 8), footprint: null, shellBound: true, 4, 4, [new AskedDoor(Side.North)], spawn: true, out _)!;
        var large = RoomFrames.Resolve(new ColumnRect(0, 0, 14, 14), footprint: null, shellBound: true, 7, 7, [new AskedDoor(Side.North)], spawn: true, out _)!;
        var smallSeats = RoomFrames.Interior(small, null, null, out _).Monuments.Count;
        var largeSeats = RoomFrames.Interior(large, null, null, out _).Monuments.Count;
        await Assert.That(largeSeats).IsGreaterThan(smallSeats);
    }

    [Test]
    public async Task A_door_stated_beyond_the_frame_keeps_its_place_and_one_within_it_is_clamped_onto_its_wall()
    {
        // The frame is x 1..7 of a piece reaching x 20: a door at x 12 stands on another wing of the house.
        var beyond = RoomFrames.Resolve(new ColumnRect(0, 0, 20, 10), new ColumnRect(1, 1, 7, 9), shellBound: true, 4, 4,
            [new AskedDoor(Side.North, 12, 0)], spawn: false, out _)!;
        var within = RoomFrames.Resolve(new ColumnRect(0, 0, 20, 10), new ColumnRect(1, 1, 7, 9), shellBound: true, 4, 4,
            [new AskedDoor(Side.North, 6.5, 1)], spawn: false, out _)!;

        await Assert.That(beyond.Doors.Single()).IsEqualTo(new RoomDoor(Side.North, 11, 2, 0));
        await Assert.That(within.Doors.Single().Lo + within.Doors.Single().Width).IsLessThanOrEqualTo(within.MaxX - 1)
            .Because("a door within the frame's span is clamped onto the run between its corners");
        await Assert.That(within.Doors.Single().Line).IsEqualTo(1);
    }
}
