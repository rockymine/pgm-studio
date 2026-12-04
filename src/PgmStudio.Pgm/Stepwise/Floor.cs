namespace PgmStudio.Pgm.Stepwise;

/// <summary>The ground a stepwise board starts from.</summary>
public static class Floor
{
    /// <summary>The step named <c>floor</c>: every column of the board filled from its bottom course, laid in bedrock,
    /// up to <paramref name="top"/> in stone.</summary>
    public static GroundStep Rectangle(int top) => new("floor", (volume, _, writer) =>
    {
        var (board, drawn) = (volume.Board, volume.Board.Drawn);
        var highest = Math.Min(top, board.Bottom + board.Height - 1);
        for (var x = drawn.MinX; x < drawn.MaxX; x++)
            for (var z = drawn.MinZ; z < drawn.MaxZ; z++)
            {
                writer.Place(x, board.Bottom, z, GroundVolume.Bedrock);
                for (var y = board.Bottom + 1; y <= highest; y++) writer.Place(x, y, z, GroundVolume.Stone);
            }
    });
}
