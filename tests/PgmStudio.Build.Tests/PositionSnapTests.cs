using PgmStudio.Geom;
using PgmStudio.Minecraft;
using PgmStudio.Build.Stamping;

namespace PgmStudio.Build.Tests;

/// <summary>Snapping + door orientation for structure anchoring (spec §5).</summary>
public sealed class PositionSnapTests
{
    [Test]
    public async Task Surface_y_uses_the_column_top_or_the_fallback()
    {
        var surface = new Dictionary<(int, int), int> { [(3, 4)] = 70 };
        await Assert.That(PositionSnap.SurfaceY((3, 4), surface, 1)).IsEqualTo(70);
        await Assert.That(PositionSnap.SurfaceY((9, 9), surface, 1)).IsEqualTo(1);
    }
}
