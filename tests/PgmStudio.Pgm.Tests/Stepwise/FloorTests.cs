using PgmStudio.Domain;
using PgmStudio.Pgm.Stepwise;

namespace PgmStudio.Pgm.Tests.Stepwise;

/// <summary>The floor every stepwise board starts from.</summary>
public sealed class FloorTests
{
    [Test]
    public async Task Every_column_of_the_board_is_bedrock_under_stone_up_to_the_top()
    {
        var ground = StepwiseGround.Run(StepwiseBoards.HalfTurn(), [Floor.Rectangle(4)]);
        var floor = ground.Steps[0];

        var wrong = ground.Cells().Count(cell =>
            ground.BlockAt(floor, cell.X, 0, cell.Z) != GroundVolume.Bedrock
            || Enumerable.Range(1, 4).Any(y => ground.BlockAt(floor, cell.X, y, cell.Z) != GroundVolume.Stone)
            || ground.BlockAt(floor, cell.X, 5, cell.Z).Id != 0);
        await Assert.That(wrong).IsEqualTo(0);
        await Assert.That(ground.Record!.Entries[0].Placed.Count).IsEqualTo(ground.Board.Drawn.Width * ground.Board.Drawn.Depth);
    }
}
