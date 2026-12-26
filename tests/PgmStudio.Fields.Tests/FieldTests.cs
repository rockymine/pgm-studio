using PgmStudio.Fields.Cells;
using PgmStudio.Fields.Noise;

namespace PgmStudio.Fields.Tests;

/// <summary>What the fields answer at a place, apart from any block.</summary>
public class FieldTests
{
    private static readonly (int X, int Y, int Z)[] Places =
        [.. from x in Enumerable.Range(-20, 40) from z in Enumerable.Range(-20, 40) select (x, (x + z) & 7, z)];

    [Test]
    public async Task Cells_of_one_block_without_jitter_draw_as_the_column_does()
    {
        var cells = new CellField(16, 1, Jitter: 0, Warp: 0);
        await Assert.That(Places.Where(at => cells.At(at.X, at.Y, at.Z) != PatternNoise.Unit(at.X, at.Z, 16))).IsEmpty();
    }

    [Test]
    public async Task A_cell_has_one_draw()
    {
        var cells = new CellField(3, 5, Jitter: 0, Warp: 0);
        var draws = Enumerable.Range(0, 5).SelectMany(x => Enumerable.Range(0, 5).Select(z => cells.At(x, 0, z))).Distinct();
        await Assert.That(draws.Count()).IsEqualTo(1);
    }

    [Test]
    public async Task A_field_without_rise_is_the_same_at_every_height()
    {
        await Assert.That(Places.Where(at => new VoronoiField(7, 9).At(at.X, 0, at.Z) != new VoronoiField(7, 9).At(at.X, 30, at.Z))).IsEmpty();
        await Assert.That(Places.Any(at => new VoronoiField(7, 9, Rise: 6).At(at.X, 0, at.Z) != new VoronoiField(7, 9, Rise: 6).At(at.X, 30, at.Z))).IsTrue();
    }

    [Test]
    public async Task Noise_and_draws_lie_from_0_to_1()
    {
        var noise = new NoiseField(5, 12, 3, PatternNoise.NoiseShape.Ridge, Rise: 4);
        var cells = new CellField(5, 6, Jitter: 80, Warp: 3, Rise: 4);
        await Assert.That(Places.SelectMany(at => new[] { noise.At(at.X, at.Y, at.Z), cells.At(at.X, at.Y, at.Z) }).Where(value => value is < 0 or >= 1)).IsEmpty();
    }
}
