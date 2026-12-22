using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Api.Services;
using PgmStudio.Build.Stamping;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Render.Debug;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Api.Tests;

/// <summary>The colourings of a debug board that read the build record and the walk.</summary>
public sealed class DebugTonesTests
{
    private static BuildStep Laid(string stage, PieceId piece, int y, params (int X, int Z)[] cells) =>
        new(stage, "lay", piece)
        {
            Laid = [new StepPart(null, cells.ToDictionary(cell => cell, _ => CourseSet.Span(y, y)))],
        };

    /// <summary>Four columns of ground, a tree and its image over two of them, and a goal's sky marker over a third.</summary>
    private static BuiltWorld Board()
    {
        var record = new WorldProvenance();
        record.AddStep(Laid(BuildStages.Ground, new PieceId(PieceKinds.Shape, "land", 0), 10, (0, 0), (1, 0), (2, 0), (3, 0)));
        record.AddStep(Laid(BuildStages.Populate, new PieceId(PieceKinds.Tree, "oak", 0), 12, (0, 0)));
        record.AddStep(Laid(BuildStages.Populate, new PieceId(PieceKinds.Tree, "oak", 1), 12, (1, 0)));
        record.AddStep(Laid(BuildStages.GamePieces, new PieceId(PieceKinds.Marker, "goal", 0), 90, (2, 0)));
        return new BuiltWorld(new VoxelWorld(), 0, 1, 0, Standing.Stated(new MapIntent()), record, RoomShells.BuiltIn);
    }

    private static Dictionary<string, int> Counted(string by) =>
        DebugTones.Of(Board(), by).ToDictionary(tone => tone.Label, tone => tone.Columns.Count);

    /// <summary>What stands on top names a column, and a sky marker does not hide the ground under it.</summary>
    [Test]
    public async Task A_column_is_named_by_the_piece_on_top_of_it()
    {
        await Assert.That(Counted(DebugTones.Family)).IsEquivalentTo(new Dictionary<string, int> { ["ground"] = 2, ["tree"] = 2 });
        await Assert.That(Counted(DebugTones.Stage)).IsEquivalentTo(new Dictionary<string, int> { ["ground"] = 2, ["populate"] = 2 });
    }

    /// <summary>The images of one piece share a name and a colour.</summary>
    [Test]
    public async Task The_images_of_a_piece_are_one_group() =>
        await Assert.That(Counted(DebugTones.Piece)).IsEquivalentTo(new Dictionary<string, int> { ["shape land"] = 2, ["tree oak"] = 2 });

    /// <summary>Naming one group greys every other column.</summary>
    [Test]
    public async Task Only_the_named_groups_keep_their_colour()
    {
        var board = new DebugBoard();
        DebugTones.Paint(board, DebugTones.Of(Board(), DebugTones.Family), new HashSet<string> { "tree" });
        await Assert.That(board.ColumnSets.Select(set => (set.Label, set.Blocks.Count))).IsEquivalentTo([("everything else", 2), ("tree", 2)]);
    }

    /// <summary>Every walked column falls into one band, and ground the walk cannot reach is named so.</summary>
    [Test]
    public async Task A_walk_is_banded_by_its_cost()
    {
        var places = Enumerable.Range(0, 40).Select(x => new WalkPlace(x, 0, 11)).Append(new WalkPlace(90, 0, 11)).ToHashSet();
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), new ColumnRect(0, 0, 91, 1));
        var tones = DebugTones.Walked(ground, Walk.Field(new WalkPlace(0, 0, 11), ground, WalkAim.Travel), "distance");

        await Assert.That(tones.Sum(tone => tone.Columns.Count)).IsEqualTo(41);
        await Assert.That(tones.Count(tone => tone.Label.EndsWith("blocks away", StringComparison.Ordinal))).IsEqualTo(8);
        await Assert.That(tones.Single(tone => tone.Label == "never reached").Columns).IsEquivalentTo([(90, 0)]);
    }

    /// <summary>Changed columns are drawn by what changed, over ground that holds both builds.</summary>
    [Test]
    public async Task A_comparison_colours_the_columns_that_changed()
    {
        var before = new Dictionary<(int X, int Z), int> { [(0, 0)] = 10, [(9, 0)] = 8 };
        var after = new Dictionary<(int X, int Z), int> { [(0, 0)] = 12 };

        var board = MeasuredBoards.Changed(new WorldDiff([(0, 0), (9, 0)], [], [(1, 0)]), before, after, "two versions");

        await Assert.That(board.ColumnSets.Select(set => (set.Label, set.Blocks.Count)))
            .IsEquivalentTo([("ground changed, 2 columns", 2), ("something on or in the ground changed, 1 columns", 1)]);
        await Assert.That(board.Heights![(0, 0)]).IsEqualTo(12);
        await Assert.That(board.Heights![(9, 0)]).IsEqualTo(8);
    }
}
