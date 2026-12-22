using PgmStudio.Build.Brushes;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Brushes;

/// <summary>Stamps stand evenly along a line and read the height it states there.</summary>
public sealed class BrushedLineTests
{
    [Test]
    public async Task Stamps_stand_a_spacing_apart_and_climb_with_the_line()
    {
        var line = Shape.Line([[0, 0, 10], [12, 0, 16]], 2);
        var stamps = BrushedLine.Stamps(line, line, 12, spacing: 3).ToList();

        await Assert.That(stamps.Select(stamp => stamp.X)).IsEquivalentTo([0.0, 3, 6, 9, 12]);
        await Assert.That(stamps.Select(stamp => stamp.Height)).IsEquivalentTo([10.0, 11.5, 13, 14.5, 16]);
        await Assert.That(stamps.Select(stamp => stamp.Index)).IsEquivalentTo([0, 1, 2, 3, 4]);
    }
}
