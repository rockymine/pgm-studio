using PgmStudio.Export.Authors.Composition;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests.Composition;

/// <summary>
/// A composed board is handed over as a sketch: every box of the team unit is a shape of its own, named for the
/// box, and none is named for a piece; and the unit's shapes are one mirrored group.
/// </summary>
public sealed class ComposedSketchTests
{
    private static IEnumerable<(int Players, ulong Seed)> Sweep() =>
        from players in new[] { 8, 16, 24, 32 } from seed in Enumerable.Range(0, 6) select (players, (ulong)seed);

    [Test]
    public async Task Every_box_is_a_shape_of_its_own_in_the_one_group()
    {
        foreach (var (players, seed) in Sweep())
        {
            var stages = ComposedBoards.Of(new ComposeRequest(players, seed: seed));
            var sketch = ComposedSketch.Of(stages);
            var ground = SketchLayout.Stack(sketch.Layout)[0];
            var added = ground.Shapes.Where(shape => shape.Operation == "add").Select(shape => shape.Id).ToList();
            var boxes = stages.Unit.Rects.Select(piece => piece.Box.Id).Distinct().ToList();

            foreach (var box in boxes)
                await Assert.That(added.Any(id => id.StartsWith(box + "-", StringComparison.Ordinal))).IsTrue()
                    .Because($"box {box} is a shape @ {players}p seed {seed}");
            await Assert.That(stages.Unit.Rects.Any(piece => added.Any(id => id.StartsWith(piece.Id + "-", StringComparison.Ordinal))
                                                              && !boxes.Contains(piece.Id))).IsFalse()
                .Because($"no shape is named for a piece @ {players}p seed {seed}");
            var team = ground.Groups.Single(group => group.Id == "team").ShapeIds;
            await Assert.That(added.Where(id => boxes.Any(box => id.StartsWith(box + "-", StringComparison.Ordinal))).All(team.Contains))
                .IsTrue().Because($"the unit's shapes are one group @ {players}p seed {seed}");
        }
    }

    [Test]
    public async Task The_copies_of_a_wall_and_its_chests_are_the_images_of_the_drawn_ones()
    {
        var copies = 0;
        foreach (var (players, seed) in Sweep())
        {
            var sketch = ComposedSketch.Of(ComposedBoards.Of(new ComposeRequest(players, seed: seed)));
            if (sketch.Intent.Structures is not { } structures) continue;
            var fold = sketch.Layout.Fold();
            foreach (var chest in structures.Chests.Where(chest => chest.Stamp.Image > 0))
            {
                var drawn = structures.Chests.Single(one => one.Stamp == chest.Stamp.At(0));
                await Assert.That((chest.X, chest.Z)).IsEqualTo(fold.ImageCell(drawn.X, drawn.Z, chest.Stamp.Image))
                    .Because($"chest {chest.Stamp.Unit} @ {players}p seed {seed}");
                await Assert.That(structures.Walls.Any(wall => wall.Stamp.Image == chest.Stamp.Image
                    && wall.Cells().Any(cell => Math.Abs(cell.X - chest.X) + Math.Abs(cell.Z - chest.Z) == 1))).IsTrue();
                copies++;
            }
        }
        await Assert.That(copies).IsGreaterThan(0);
    }

    [Test]
    public async Task A_wool_rooms_line_lies_on_its_own_piece_with_a_free_block_before_the_house()
    {
        var doors = 0;
        foreach (var (players, seed) in Sweep())
        {
            var plan = ComposedBoards.Of(new ComposeRequest(players, seed: seed)).Plan;
            var lanes = plan.Rects.Where(rect => rect.Role is not (PieceRoles.WoolRoom or PieceRoles.Buffer)).Select(rect => rect.Rect.Scaled(plan.Cell)).ToList();
            var intent = ComposedSketch.Of(plan).Intent;
            foreach (var wool in intent.Wools!.Where(wool => wool.Stamp.Image == 0))
            {
                var because = $"{wool.Stamp} @ {players}p seed {seed}";
                var (piece, house) = Seat(wool);
                foreach (var side in RoomFraming.WoolFrame(wool, null).Doors.Select(door => door.Edge))
                {
                    doors++;
                    var line = Lines(intent).Single(line => piece.Strip(side, -1).Intersect(line) == line);
                    await Assert.That(house.Between(line)!.Value.Across(side).Length).IsEqualTo(1).Because($"{side}, {because}");
                    await Assert.That(lanes.Any(lane => lane.Intersect(line) is not null)).IsFalse().Because($"{side}, {because}");
                }
            }
        }
        await Assert.That(doors).IsGreaterThan(0);
    }

    [Test]
    public async Task A_room_beside_a_lane_is_pushed_back_from_it_with_its_house_and_marker()
    {
        var (piece, house, spawn) = Seated(room: new(100, 40, 108, 52), lanes: new ColumnRect(92, 20, 100, 60));
        await Assert.That(piece).IsEqualTo(new ColumnRect(100, 40, 109, 52));
        await Assert.That(house).IsEqualTo(new ColumnRect(102, 41, 108, 51));
        await Assert.That((spawn.X, spawn.Z)).IsEqualTo((105, 46));
    }

    [Test]
    public async Task A_room_between_two_lanes_stays_and_its_house_is_shortened()
    {
        var (piece, house, spawn) = Seated(new(100, 40, 108, 56), new ColumnRect(100, 20, 108, 40), new ColumnRect(100, 56, 108, 80));
        await Assert.That(piece).IsEqualTo(new ColumnRect(100, 40, 108, 56));
        await Assert.That(house).IsEqualTo(new ColumnRect(101, 42, 107, 54));
        await Assert.That((spawn.X, spawn.Z)).IsEqualTo((104, 48));
    }

    [Test]
    public async Task A_room_on_a_corner_of_two_lanes_takes_no_land_and_its_house_is_smaller()
    {
        var (piece, house, _) = Seated(new(100, 40, 112, 52), new ColumnRect(92, 20, 100, 52), new ColumnRect(100, 32, 112, 40));
        await Assert.That(piece).IsEqualTo(new ColumnRect(100, 40, 112, 52));
        await Assert.That(house).IsEqualTo(new ColumnRect(102, 42, 111, 51));
    }

    [Test]
    [Arguments(8, null)]
    [Arguments(12, 9)]
    public async Task A_room_with_ground_behind_it_has_a_shorter_house_or_is_refused(int depth, int? across)
    {
        var unit = Unit(new(100, 40, 100 + depth, 52),
            new ColumnRect(92, 20, 100, 60), new ColumnRect(92, 60, 100 + depth, 68), new ColumnRect(100 + depth, 52, 108 + depth, 68));
        var seated = WoolRoomSeat.Seat(unit, new Fold(FoldMode.Rot180), 1, out var refused);
        await Assert.That(refused).IsEqualTo(across is null ? "room" : null);
        await Assert.That(seated is null ? (int?)null : Seat(ComposedSketch.Of(Board(seated)).Intent.Wools![0]).House.Width).IsEqualTo(across);
    }

    [Test]
    public async Task The_back_row_of_a_room_counts_as_land_of_its_team()
    {
        var unit = Unit(new(100, 40, 108, 52), new ColumnRect(92, 20, 100, 60));
        var seated = WoolRoomSeat.Seat(unit, new Fold(FoldMode.Rot180), 1, out _)!;
        await Assert.That(Composer.LandCells(seated, 1) - Composer.LandCells(unit, 1)).IsEqualTo(12);
    }

    [Test]
    public async Task A_void_behind_a_room_is_cut_out_beside_the_pushed_room()
    {
        var plan = Board(new(108, 40, 116, 52), new ColumnRect(100, 20, 108, 80), new ColumnRect(108, 72, 140, 80), new ColumnRect(132, 20, 140, 72), new ColumnRect(108, 20, 132, 28));
        var sketch = ComposedSketch.Of(plan);
        var land = Columns.Of(SketchRasterizer.Rasterize(sketch.Layout.ToJson()));
        await Assert.That(sketch.Intent.Wools![0].Protection.Ground().All(land.Contains)).IsTrue();
        await Assert.That(land.Contains(new Column(117, 46))).IsFalse();
    }

    [Test]
    [Arguments(100, 0)]
    [Arguments(106, 2)]
    public async Task A_void_the_ground_covers_or_parts_is_cut_out_in_as_many_pieces_as_are_left(int from, int cuts)
    {
        var board = Board(new(100, 40, 108, 52), new ColumnRect(92, 20, 100, 60), new ColumnRect(from, 70, cuts == 0 ? 120 : 110, 80));
        board.Rects.Add(new BoardRect("void-1", PieceRoles.Buffer, new(100, 70, 120, 80)));
        var layout = ComposedSketch.Of(board).Layout;
        await Assert.That(SketchLayout.Stack(layout).Single().Shapes!.Count(shape => shape.Operation == ShapeOperations.Subtract)).IsEqualTo(cuts);
    }

    private static TeamUnit Unit(ColumnRect room, params ColumnRect[] lanes)
    {
        var box = new BoxRef("wool", TeamRoles.Wool);
        var marker = new Marker("room", room.Width / 2.0, room.Depth / 2.0);
        return new TeamUnit(
            [new UnitRect("room", room, box, PieceRoles.WoolRoom), .. lanes.Select((lane, at) => new UnitRect($"lane-{at}", lane, box))],
            marker, SpawnFacings.Front, [marker]);
    }

    private static ComposedBoard Board(TeamUnit unit) => new()
    {
        Cell = 1, Symmetry = FoldMode.Rot180, Surface = 9,
        Rects = [.. unit.Rects.Select(rect => new BoardRect(rect.Id, rect.Role, rect.Rect, rect.Back))],
        Wools = [.. unit.Wools.Select(wool => new WoolMarker(wool.RectId, [wool.X, wool.Z]))],
    };

    private static ComposedBoard Board(ColumnRect room, params ColumnRect[] lanes) =>
        Board(WoolRoomSeat.Seat(Unit(room, lanes), new Fold(FoldMode.Rot180), 1, out _)!);

    private static (ColumnRect Piece, ColumnRect House, Pt Spawn) Seated(ColumnRect room, params ColumnRect[] lanes)
    {
        var wool = ComposedSketch.Of(Board(room, lanes)).Intent.Wools![0];
        var (piece, house) = Seat(wool);
        return (piece, house, wool.Spawn);
    }

    private static (ColumnRect Piece, ColumnRect House) Seat(WoolIntent wool) =>
        (wool.Protection.Ground().Bounds, RoomFraming.WoolFrame(wool, null).Footprint);

    private static IEnumerable<ColumnRect> Lines(MapIntent intent) =>
        intent.Structures!.RedstoneLines.Select(line => ColumnRect.Around([(line.X1, line.Z1), (line.X2, line.Z2)]));

    /// <summary>What a composed board compiles to is a stack of one, so the composer and a hand-drawn flat
    /// board state the same document rather than two shapes a reader has to tell apart.</summary>
    [Test]
    public async Task A_composed_board_emits_one_ground_layer()
    {
        var stack = SketchLayout.Stack(ComposedSketch.Of(ComposedBoards.Of(new ComposeRequest(12, seed: 1))).Layout);
        await Assert.That(stack.Count).IsEqualTo(1);
        await Assert.That(stack[0].Id).IsEqualTo(SketchLayer.GroundId);
        await Assert.That(stack[0].BaseY).IsEqualTo(0);
    }

    [Test]
    public async Task A_label_names_the_board_for_the_players_asked()
    {
        var sketch = ComposedSketch.Of(ComposedBoards.Of(new ComposeRequest(8, seed: 4)));
        var labelled = Composer.Label(sketch.Intent, 11, 2, 4);
        await Assert.That(labelled.MaxPlayers).IsEqualTo(11);
        await Assert.That(labelled.Meta!.Name).IsEqualTo("Composed p11 t2 #4");
    }
}
