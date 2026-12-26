namespace PgmStudio.Geom.Tests;

/// <summary>The map read in steps along a direction.</summary>
public sealed class LatticeTests
{
    [Test]
    public async Task Steps_along_z_swap_the_two_axes_and_count_from_the_origin()
    {
        var lattice = new Lattice((0, 10), (0, 1), (1, 0));
        var steps = lattice.Steps(Columns.Of(ColumnRect.FromLast(3, 4, 5, 12)));

        await Assert.That(steps).IsEqualTo(Columns.Of(ColumnRect.FromLast(-6, 3, 2, 5)));
        await Assert.That(lattice.ToMap(-6, 3)).IsEqualTo(new Column(3, 4));
    }

    [Test]
    public async Task A_band_on_a_slant_lies_straight_in_steps_toward_its_length()
    {
        var band = Columns.Where(ColumnRect.FromLast(-40, -40, 40, 40), column => Math.Abs(column.X - column.Z) <= 7);
        var steps = Lattice.Toward((0.5, 0.5), (3, 3)).Steps(band);

        await Assert.That(steps.Bounds.Width).IsBetween(112, 118);
        await Assert.That(steps.Bounds.Depth).IsBetween(9, 13);
        await Assert.That(steps.Where(step => !band.Contains(Lattice.Toward((0.5, 0.5), (3, 3)).ToMap(step.X, step.Z)))).IsEmpty();
    }

    [Test]
    public async Task No_column_takes_no_step() =>
        await Assert.That(Lattice.Toward((0, 0), (1, 2)).Steps(Columns.Empty).IsEmpty).IsTrue();

    [Test]
    public async Task Between_two_points_it_runs_along_an_axis_until_the_ways_are_nearly_as_long()
    {
        await Assert.That(Lattice.Between((-10, 2), (12, 5), 1.25)).IsEqualTo(new Lattice((1, 0), (1, 0), (0, 1)));
        await Assert.That(Lattice.Between((2, 12), (5, -10), 1.25)).IsEqualTo(new Lattice((0, 1), (0, 1), (1, 0)));
        await Assert.That(Lattice.Between((0, 0), (50, 40), 1.25)).IsEqualTo(Lattice.Toward((25, 20), (5, 4)));
        await Assert.That(Lattice.Between((3, 3), (3, 3), 1.25)).IsNull();
    }
}
