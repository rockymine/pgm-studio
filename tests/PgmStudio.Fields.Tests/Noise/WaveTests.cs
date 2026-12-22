using PgmStudio.Fields.Noise;

namespace PgmStudio.Fields.Tests.Noise;

/// <summary>A wave repeats every wavelength, and an arch stands on both ends of its line.</summary>
public sealed class WaveTests
{
    [Test]
    public async Task A_wave_repeats_after_its_length()
    {
        var phase = Wave.Phase(seed: 5, wave: 1);
        for (var along = 0.0; along < 17; along += 0.5)
            await Assert.That(Wave.At(along + 17, 17, phase)).IsEqualTo(Wave.At(along, 17, phase)).Within(1e-9);
    }

    [Test]
    public async Task An_arch_is_nought_at_both_ends_and_whole_in_the_middle()
    {
        await Assert.That(Wave.Arch(0, 40)).IsEqualTo(0).Within(1e-9);
        await Assert.That(Wave.Arch(20, 40)).IsEqualTo(1).Within(1e-9);
        await Assert.That(Wave.Arch(40, 40)).IsEqualTo(0).Within(1e-9);
    }
}
