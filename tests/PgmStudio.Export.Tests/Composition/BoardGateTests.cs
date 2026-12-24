using PgmStudio.Export.Authors.Composition;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests.Composition;

/// <summary>The gate every composed board passes, and the sink that takes the attempts it drops.</summary>
public sealed class BoardGateTests
{
    [Test]
    public async Task Every_composed_board_meets_the_criteria_of_the_gate()
    {
        foreach (var players in new[] { 6, 12, 20, 30 })
            for (ulong seed = 1; seed <= 5; seed++)
            {
                var stages = ComposedBoards.Of(new ComposeRequest(players, seed: seed));
                await Assert.That(SketchMeasures.Failed(ComposedBoards.SpaceOf(stages), BoardGate.Asked)).IsEmpty();
                await Assert.That(BoardGate.Dropping(stages.Plan, stages.Unit, stages.Plan.Cell)).IsNull();
            }
    }

    /// <summary>Two doors on opposite sides leave a room 8 blocks deep a house 4 across.</summary>
    [Test]
    public async Task A_room_too_small_for_its_house_drops_the_board()
    {
        var stages = Composer.ComposeStages(new ComposeRequest(12, seed: 1));
        var (plan, room) = (stages.Plan, stages.Plan.Rects.Single(rect => rect.Id == stages.Plan.Wools[0].RectId).Rect);
        await Assert.That(BoardGate.Dropping(plan, stages.Unit, plan.Cell)).IsNull();

        plan.Rects.Add(new BoardRect("behind", PieceRoles.Piece, new ColumnRect(room.MinX, room.MaxZ, room.MaxX, room.MaxZ + room.Depth)));
        await Assert.That(BoardGate.Dropping(plan, stages.Unit, plan.Cell)?.Rule).IsEqualTo(RoomFrameRules.FootprintTooSmall);
    }

    [Test]
    public async Task The_sink_takes_each_dropped_attempt_in_order_and_changes_no_board()
    {
        var sink = new Taken();
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var request = new ComposeRequest(20, seed: seed);
            await Assert.That(ComposerFingerprint.SketchText(Composer.ComposeStages(request, sink)))
                .IsEqualTo(ComposerFingerprint.SketchText(ComposedBoards.Of(request)));
        }

        await Assert.That(sink.Records).IsNotEmpty();
        foreach (var board in sink.Records.GroupBy(record => record.Request.Seed))
            await Assert.That(board.Select(record => record.Attempt)).IsEquivalentTo(Enumerable.Range(0, board.Count())).Because($"seed {board.Key}");
        foreach (var record in sink.Records)
            await Assert.That(record.Rule is null).IsEqualTo(record.Stage != AttemptStage.Gate).Because($"seed {record.Request.Seed}, attempt {record.Attempt}");
    }

    [Test]
    public async Task The_wool_floor_binds_the_composer_alone_and_the_spawn_floor_a_drawn_map_too()
    {
        await Assert.That(BoardGate.Asked).Contains(LayoutCriteria.WoolOffCrossing).And.Contains(LayoutCriteria.SpawnFromCrossing);
        await Assert.That(SketchMeasures.Asked).DoesNotContain(LayoutCriteria.WoolOffCrossing).And.Contains(LayoutCriteria.SpawnFromCrossing);
    }

    [Test]
    public async Task Every_criterion_of_the_gate_answers_every_checked_in_sketch()
    {
        foreach (var file in Directory.GetFiles(BoardTestSupport.FixtureDir(), "*.layout.json").Select(Path.GetFileName).Order())
        {
            var name = file!.Replace(".layout.json", "");
            var intent = BoardTestSupport.LoadIntent($"{name}.intent.json");
            if (BoardReading.Space(ProjectedLayout.Of(BoardTestSupport.ReadFixture(file), intent), intent) is not { } space) continue;
            foreach (var criterion in BoardGate.Asked)
                await Assert.That(() => Judge.Ask(space, criterion)).ThrowsNothing().Because($"{criterion.Name} on {file}");
        }
    }

    private sealed class Taken : IComposeRejectSink
    {
        public List<RejectRecord> Records { get; } = [];
        public void Reject(RejectRecord record) => Records.Add(record);
    }
}
