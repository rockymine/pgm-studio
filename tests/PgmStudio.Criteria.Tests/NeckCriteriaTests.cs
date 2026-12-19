using PgmStudio.Measures;

namespace PgmStudio.Criteria.Tests;

public sealed class NeckCriteriaTests
{
    [Test]
    public async Task A_corridor_between_two_wide_squares_reads_as_a_neck_a_sixth_as_wide_as_the_land_beyond()
    {
        var land = Enumerable.Range(0, 19).SelectMany(x => Enumerable.Range(0, 19).Select(z => (x, z)))
            .Concat(Enumerable.Range(19, 20).SelectMany(x => Enumerable.Range(8, 3).Select(z => (x, z))))
            .Concat(Enumerable.Range(39, 19).SelectMany(x => Enumerable.Range(0, 19).Select(z => (x, z))))
            .ToHashSet();
        var line = Enumerable.Range(0, 58).Select(x => (x, 9)).ToList();

        var breadth = Extent.Breadth(land, line, NeckCriteria.Reach);
        var neck = NeckCriteria.Find(breadth);

        await Assert.That(breadth[29]).IsEqualTo(3);
        await Assert.That(neck).IsNotNull();
        await Assert.That(neck!.Width).IsEqualTo(3);
        await Assert.That(neck.Wider).IsGreaterThanOrEqualTo(NeckCriteria.Contrast * neck.Width);
    }

    [Test]
    public async Task Land_as_wide_all_the_way_has_no_neck()
    {
        var land = Enumerable.Range(0, 60).SelectMany(x => Enumerable.Range(0, 19).Select(z => (x, z))).ToHashSet();

        var neck = NeckCriteria.Find(Extent.Breadth(land, [.. Enumerable.Range(0, 60).Select(x => (x, 9))], NeckCriteria.Reach));

        await Assert.That(neck).IsNull();
    }
}
