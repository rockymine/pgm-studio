namespace PgmStudio.Geom.Tests;

/// <summary>Where a move comes from.</summary>
public sealed class TranslationTests
{
    [Test]
    public async Task The_source_of_a_moved_point_is_the_point_before_the_move() =>
        await Assert.That(new Translation(2.5, -3).Source(4, 1)).IsEqualTo((1.5, 4.0));
}
