using PgmStudio.Domain;
using PgmStudio.Pgm.Stepwise;

namespace PgmStudio.Pgm.Tests.Stepwise;

/// <summary>The volume a stepwise ground's steps write: stored over the drawn part, read and written anywhere on the
/// board, so a write lands on every image of the board.</summary>
public sealed class GroundVolumeTests
{
    private static GroundStep Marks(params (int X, int Y, int Z)[] blocks) => new("marks", (_, _, writer) =>
    {
        foreach (var (x, y, z) in blocks) writer.Place(x, y, z, GroundVolume.Stone);
    });

    [Test]
    public async Task A_write_lands_on_every_image_of_the_board()
    {
        var board = StepwiseBoards.HalfTurn();
        (int X, int Y, int Z)[] written = [(3, 7, 4), (-12, 2, -9), (19, 30, 29)];

        var ground = StepwiseGround.Run(board, [Marks(written)]);

        foreach (var (x, y, z) in written)
            for (var image = 0; image < board.Images; image++)
            {
                var (ix, iz) = board.Image(x, z, image);
                await Assert.That(ground.BlockAt(ground.Steps[0], ix, y, iz)).IsEqualTo(GroundVolume.Stone);
            }
        var solid = ground.Cells().Sum(cell => Enumerable.Range(0, board.Height)
            .Count(y => ground.BlockAt(ground.Steps[0], cell.X, y, cell.Z).Id != 0));
        await Assert.That(solid).IsEqualTo(written.Length * board.Images);
    }

    [Test]
    public async Task A_read_at_an_image_answers_the_drawn_block_and_off_the_board_answers_air()
    {
        var board = StepwiseBoards.HalfTurn();
        var volume = new GroundVolume(board);
        GroundVolume? seen = null;
        StepwiseGround.Run(board, [Marks((5, 3, 6)), new GroundStep("look", (read, _, _) => seen = read)]);

        await Assert.That(seen!.BlockAt(-6, 3, -7)).IsEqualTo(GroundVolume.Stone);
        await Assert.That(seen.BlockAt(5, 3, 6)).IsEqualTo(GroundVolume.Stone);
        await Assert.That(seen.BlockAt(5, 3, 40)).IsEqualTo((0, 0));
        await Assert.That(seen.BlockAt(5, 99, 6)).IsEqualTo((0, 0));
        await Assert.That(seen.GroundBelow(-6, 20, -7)).IsEqualTo(3);
        await Assert.That(volume.Top(5, 6)).IsEqualTo(board.Bottom - 1);
    }

    [Test]
    public async Task The_board_is_its_drawn_part_and_every_image_of_it()
    {
        var board = StepwiseBoards.HalfTurn();

        var cells = board.Cells().ToList();

        await Assert.That(cells.Count).IsEqualTo(board.Drawn.Width * board.Drawn.Depth * board.Images);
        await Assert.That(cells.Distinct().Count()).IsEqualTo(cells.Count);
        await Assert.That(board.Whole).IsEqualTo(new Geom.BlockRect(-20, -30, 20, 30));
    }
}
