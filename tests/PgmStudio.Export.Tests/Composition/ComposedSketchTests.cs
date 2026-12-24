using PgmStudio.Export.Authors.Composition;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;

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
    public async Task A_wool_rooms_zone_reaches_past_its_doors_alone_and_its_line_lies_on_the_edge()
    {
        var doors = 0;
        foreach (var (players, seed) in Sweep())
        {
            var stages = ComposedBoards.Of(new ComposeRequest(players, seed: seed));
            var intent = ComposedSketch.Of(stages).Intent;
            var lines = intent.Structures!.RedstoneLines.Select(line => ColumnRect.Around([(line.X1, line.Z1), (line.X2, line.Z2)])).ToList();
            var rooms = stages.Plan.Wools.Select(wool => stages.Plan.Rects.Single(rect => rect.Id == wool.RectId).Rect.Scaled(stages.Plan.Cell)).ToList();
            foreach (var (wool, at) in intent.Wools!.Where(wool => wool.Stamp.Image == 0).Select((wool, at) => (wool, at)))
            {
                var because = $"{wool.Stamp} @ {players}p seed {seed}";
                var frame = RoomFraming.WoolFrame(wool, null);
                var zone = wool.Protection.Ground().Bounds;
                await Assert.That(frame.Footprint).IsEqualTo(rooms[at].Grown(-RoomFrames.DefaultGap)).Because($"the house keeps its size, {because}");
                foreach (var side in Sides.All)
                {
                    var open = frame.Doors.Any(door => door.Edge == side);
                    var gap = open ? WoolRoomCriteria.LineRoomLeast : RoomFrames.DefaultGap;
                    await Assert.That(zone.Across(side)).IsEqualTo(Reach(frame.Footprint, side, gap, zone)).Because($"{side}, {because}");
                    if (!open) continue;
                    doors++;
                    await Assert.That(lines.Any(line => zone.Strip(side, -1).Intersect(line) == line)).IsTrue().Because($"line on the {side} edge, {because}");
                }
            }
        }
        await Assert.That(doors).IsGreaterThan(0);

        static Span Reach(ColumnRect house, Side side, int gap, ColumnRect zone) =>
            side.Positive() ? new(zone.Across(side).Min, house.Across(side).Max + gap) : new(house.Across(side).Min - gap, zone.Across(side).Max);
    }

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
