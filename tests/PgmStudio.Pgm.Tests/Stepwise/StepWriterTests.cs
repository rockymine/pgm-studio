using PgmStudio.Domain;
using PgmStudio.Pgm.Stepwise;

namespace PgmStudio.Pgm.Tests.Stepwise;

/// <summary>The writer a step changes the volume through: its entry in the record says what it placed and what it
/// took, and whose blocks it took.</summary>
public sealed class StepWriterTests
{
    private static readonly GroundStep Pit = new("pit", (_, _, writer) =>
    {
        for (var y = 2; y <= 4; y++) writer.Cut(3, y, 5);
        writer.Cut(3, 12, 5);
    });

    private static readonly GroundStep Pillar = new("pillar", (_, _, writer) =>
    {
        for (var y = 3; y <= 8; y++) writer.Place(3, y, 5, GroundVolume.Stone);
        writer.Place(-4, 4, -6, GroundVolume.Bedrock);
    });

    private static readonly GroundStep Cap = new("cap", (_, _, writer) =>
    {
        for (var x = 2; x <= 4; x++) writer.Place(x, 8, 5, GroundVolume.Stone);
    });

    [Test]
    public async Task A_block_placed_over_another_step_s_block_is_cut_from_that_step()
    {
        var ground = StepwiseGround.Run(StepwiseBoards.HalfTurn(), [Floor.Rectangle(4), Pit, Pillar, Cap]);
        var cap = ground.Record!.Entry("cap")!;

        await Assert.That(cap.Cut).IsEquivalentTo(new[] { new Geom.ColumnSegment(3, 5, 8, 9, "pillar") });
        await Assert.That(cap.Placed.Count).IsEqualTo(3);
        await Assert.That(ground.Record.Entry("pillar")!.Read).IsEmpty();
    }

    [Test]
    public async Task A_cut_names_the_step_whose_blocks_it_took()
    {
        var ground = StepwiseGround.Run(StepwiseBoards.HalfTurn(), [Floor.Rectangle(4), Pit, Pillar]);
        var record = ground.Record!;

        await Assert.That(record.Entry("pit")!.Cut).IsEquivalentTo(new[] { new Geom.ColumnSegment(3, 5, 2, 5, "floor") });
        await Assert.That(record.Entry("pit")!.Placed).IsEmpty();
        await Assert.That(record.Entry("pillar")!.Cut).IsEmpty();
        await Assert.That(record.Entry("pillar")!.Placed).IsEquivalentTo(new[] { new Geom.ColumnSegment(3, 5, 3, 9, "pillar") });
    }

    [Test]
    public async Task The_record_and_the_volume_agree_on_every_block_s_owner()
    {
        var board = StepwiseBoards.HalfTurn(StepwiseBoards.RoadPlace("road", (-8, 4, 9), (0, 12, 10), (8, 20, 9)));
        GroundVolume? volume = null;
        var ground = StepwiseGround.Run(board,
            [Floor.Rectangle(4), Pit, Pillar, Road.Lay("road", new RoadParameters()), new GroundStep("look", (read, _, _) => volume = read)]);

        var owners = new Dictionary<(int X, int Y, int Z), string>();
        foreach (var entry in ground.Record!.Entries)
        {
            foreach (var run in entry.Cut)
                for (var y = run.YFloor; y < run.YTop; y++)
                    if (owners.GetValueOrDefault((run.X, y, run.Z)) == run.Layer) owners.Remove((run.X, y, run.Z));
            foreach (var run in entry.Placed)
                for (var y = run.YFloor; y < run.YTop; y++) owners[(run.X, y, run.Z)] = entry.Name;
        }

        var disagreeing = 0;
        for (var x = board.Drawn.MinX; x < board.Drawn.MaxX; x++)
            for (var z = board.Drawn.MinZ; z < board.Drawn.MaxZ; z++)
                for (var y = board.Bottom; y < board.Bottom + board.Height; y++)
                {
                    var owner = volume!.OwnerAt(x, y, z);
                    var named = owner == GroundVolume.Nobody ? null : ground.Record.Entries[owner].Name;
                    if (named != owners.GetValueOrDefault((x, y, z))) disagreeing++;
                    if ((owner == GroundVolume.Nobody) != (volume.BlockAt(x, y, z).Id == 0)) disagreeing++;
                }
        await Assert.That(disagreeing).IsEqualTo(0);
        await Assert.That(ground.Record.Entry(Road.StepName("road"))!.Placed).IsNotEmpty();
    }
}
