using PgmStudio.Fields.Noise;

namespace PgmStudio.Fields.Tests.Noise;

/// <summary>An arch stands on both ends of its line.</summary>
public sealed class WaveTests
{
    [Test]
    public async Task An_arch_is_nought_at_both_ends_and_whole_in_the_middle()
    {
        await Assert.That(Wave.Arch(0, 40)).IsEqualTo(0).Within(1e-9);
        await Assert.That(Wave.Arch(20, 40)).IsEqualTo(1).Within(1e-9);
        await Assert.That(Wave.Arch(40, 40)).IsEqualTo(0).Within(1e-9);
    }
}
