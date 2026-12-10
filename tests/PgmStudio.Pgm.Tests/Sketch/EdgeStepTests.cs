using PgmStudio.Pgm.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>The step across one block edge is the least difference to any top beside it, and one block is walked.</summary>
public sealed class EdgeStepTests
{
    [Test]
    [Arguments(10, new[] { 11 }, 1, true)]
    [Arguments(10, new[] { 8 }, 2, false)]
    [Arguments(10, new[] { 3, 10, 20 }, 0, true)]
    [Arguments(10, new[] { 14, 6 }, 4, false)]
    public async Task A_step_is_the_nearest_top_beside_and_one_block_is_walked(int from, int[] beside, int step, bool walked)
    {
        await Assert.That(EdgeStep.Of(from, beside)).IsEqualTo(step);
        await Assert.That(EdgeStep.IsWalked(EdgeStep.Of(from, beside))).IsEqualTo(walked);
    }
}
