using PgmStudio.Export.Authors.Composition;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Reading;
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
    public async Task A_wool_house_leaves_a_free_block_and_the_redstone_line_on_its_own_piece()
    {
        var doors = 0;
        foreach (var (players, seed) in Sweep())
        {
            var plan = ComposedBoards.Of(new ComposeRequest(players, seed: seed)).Plan;
            var intent = ComposedSketch.Of(plan).Intent;
            foreach (var wool in intent.Wools!.Where(wool => wool.Stamp.Image == 0))
            {
                var because = $"{wool.Stamp} @ {players}p seed {seed}";
                var frame = RoomFraming.WoolFrame(wool, HouseStyle.Wool);
                var piece = wool.Protection.Ground().Bounds;
                await Assert.That(plan.Rects.Any(rect => rect.Rect.Scaled(plan.Cell) == piece)).IsTrue().Because($"the piece stays on the cells, {because}");
                await Assert.That(frame.Wall).IsEqualTo(1).Because(because);
                await Assert.That((frame.Pad.CentreX, frame.Pad.CentreZ)).IsEqualTo((wool.Spawn.X, wool.Spawn.Z)).Because(because);
                foreach (var side in frame.Doors.Select(door => door.Edge))
                {
                    doors++;
                    var line = intent.Structures!.RedstoneLines.Select(line => ColumnRect.Around([(line.X1, line.Z1), (line.X2, line.Z2)]))
                        .Single(line => piece.Strip(side, -1).Intersect(line) == line);
                    await Assert.That(frame.Footprint.Between(line)!.Value.Across(side).Length).IsEqualTo(1).Because($"{side}, {because}");
                }
            }
        }
        await Assert.That(doors).IsGreaterThan(0);
    }

    [Test]
    [Arguments(8, 5)]
    [Arguments(16, 13)]
    public async Task A_wool_house_gives_up_a_block_at_each_door_and_nowhere_else(int depth, int across)
    {
        var one = House(new(100, 40, 100 + depth, 52), new ColumnRect(92, 20, 100, 60));
        await Assert.That((one.Width, one.Depth)).IsEqualTo((across, 10));
        var two = House(new(100, 40, 100 + depth, 52), new ColumnRect(92, 20, 100, 52), new ColumnRect(100, 32, 100 + depth, 40));
        await Assert.That((two.Width, two.Depth)).IsEqualTo((across, 9));
    }

    private static ColumnRect House(ColumnRect room, params ColumnRect[] lanes)
    {
        var plan = new ComposedBoard
        {
            Cell = 1, Symmetry = FoldMode.Rot180, Surface = 9,
            Rects = [new BoardRect("room", PieceRoles.WoolRoom, room), .. lanes.Select((lane, at) => new BoardRect($"lane-{at}", PieceRoles.Piece, lane))],
            Wools = [new WoolMarker("room")],
        };
        return RoomFraming.WoolFrame(ComposedSketch.Of(plan).Intent.Wools![0], HouseStyle.Wool).Footprint;
    }

    /// <summary>What a composed board compiles to is a stack of one, so the composer and a hand-drawn flat
    /// board state the same document rather than two shapes a reader has to tell apart.</summary>
    [Test]
    public async Task A_composed_board_emits_one_ground_layer()
    {
        var stack = SketchLayout.Stack(ComposedSketch.Of(ComposedBoards.Of(new ComposeRequest(12, seed: 1))).Layout);
        await Assert.That(stack.Count).IsEqualTo(1);
        await Assert.That(stack[0].Id).IsEqualTo(LayoutText.GroundId);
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
