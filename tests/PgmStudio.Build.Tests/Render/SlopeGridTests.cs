using PgmStudio.Tests;
using PgmStudio.World;
using PgmStudio.Build.Render;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Render;

/// <summary>The relief read as a grid of worst-neighbour differences, classed as walk, climb 1 block and climb 2 or more.</summary>
public sealed class SlopeGridTests
{
    [Test]
    public async Task A_flat_board_is_all_walked()
    {
        var surface = new Dictionary<Column, int>();
        for (var x = 0; x <= 5; x++) for (var z = 0; z <= 5; z++) surface[(x, z)] = 10;

        var grid = SlopeGrid.Build(surface, every: 1)!;

        await Assert.That(grid.ClimbMore).IsEqualTo(0);
        await Assert.That(grid.ClimbOne).IsEqualTo(0);
        await Assert.That(grid.Walked).IsEqualTo(surface.Count);
        await Assert.That(grid.ClimbRuns).IsEmpty();

        foreach (var row in SlopeGrid.Rows(grid))
            await Assert.That(row).IsEqualTo(new string('0', row.Length));
    }

    [Test]
    public async Task An_8_block_riser_reads_as_a_climb_run_across_the_step()
    {
        // A plateau at y0 for x 0..4 meeting one at y8 for x 5..9: both columns straddling the step read the
        // 8-block rise to their neighbour, so it prints as one 8-connected run astride it.
        var surface = new Dictionary<Column, int>();
        for (var z = 0; z <= 4; z++)
        {
            for (var x = 0; x <= 4; x++) surface[(x, z)] = 0;
            for (var x = 5; x <= 9; x++) surface[(x, z)] = 8;
        }

        var grid = SlopeGrid.Build(surface, every: 1)!;

        await Assert.That(grid.ClimbMore).IsEqualTo(10);            // x=4 and x=5, five rows each
        await Assert.That(grid.Walked).IsEqualTo(surface.Count - 10);
        await Assert.That(grid.ClimbRuns.Count).IsEqualTo(1);
        var run = grid.ClimbRuns[0];
        await Assert.That(run.Cells).IsEqualTo(10);
        await Assert.That(run.MinX).IsEqualTo(4);
        await Assert.That(run.MaxX).IsEqualTo(5);
        await Assert.That(run.MinZ).IsEqualTo(0);
        await Assert.That(run.MaxZ).IsEqualTo(4);

        var text = SlopeGrid.Render(grid, new WorldProvenance());
        await Assert.That(text).Contains("climb runs: 1, largest 10 at x 4..5 z 0..4");
    }

    [Test]
    public async Task Counts_sum_to_the_sampled_cells_ground_or_void()
    {
        var surface = new Dictionary<Column, int>();
        for (var x = 0; x <= 3; x++)
            for (var z = 0; z <= 3; z++)
                if (x != 2 || z != 2) surface[(x, z)] = 5;   // one void cell inside the sampled box

        var grid = SlopeGrid.Build(surface, every: 1)!;

        var sampled = grid.Width * grid.Height;
        var voided = grid.Classes.Count(stepClass => stepClass is null);
        await Assert.That(grid.Walked + grid.ClimbOne + grid.ClimbMore + voided).IsEqualTo(sampled);
    }

    [Test]
    public async Task A_board_with_no_ground_column_has_no_grid()
    {
        await Assert.That(SlopeGrid.Build(new Dictionary<Column, int>(), every: 1)).IsNull();
    }

    [Test]
    public async Task A_house_and_a_fluid_print_over_their_class()
    {
        var record = new WorldProvenance();
        for (var x = 0; x <= 2; x++) record.Lay(x, 0, 0, 9);
        record.Lay(1, 0, 9, 9, new PieceId("house", "barn", 0));
        record.Lay(2, 0, 9, 9, new PieceId("fluid", "lava", 0));
        var surface = new Dictionary<Column, int> { [(0, 0)] = 10, [(1, 0)] = 10, [(2, 0)] = 10 };

        var text = SlopeGrid.Render(SlopeGrid.Build(surface, every: 1)!, record);

        await Assert.That(text.Split('\n').Any(line => line.EndsWith(" .H~"))).IsTrue();
    }
}
