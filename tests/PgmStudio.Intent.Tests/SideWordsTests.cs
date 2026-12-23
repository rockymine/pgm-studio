using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Intent.Tests;

/// <summary>A side's wire word reads back as the same side, and is its name in lower case.</summary>
public sealed class SideWordsTests
{
    [Test]
    public async Task Every_side_reads_back_from_its_word()
    {
        foreach (var side in Sides.All)
        {
            await Assert.That(SideWords.OfWord(side.Word())).IsEqualTo(side);
            await Assert.That(side.Word()).IsEqualTo(side.ToString().ToLowerInvariant());
        }
        await Assert.That(EdgeWords.All).IsEquivalentTo(Sides.All.Select(side => side.Word()));
    }

    [Test]
    public async Task A_word_that_names_no_side_reads_as_none()
        => await Assert.That(SideWords.OfWord("-z")).IsNull();

    [Test]
    [Arguments(Side.South, 0)]
    [Arguments(Side.West, 90)]
    [Arguments(Side.North, 180)]
    [Arguments(Side.East, 270)]
    public async Task A_side_is_looked_out_of_at_its_yaw(Side side, double yaw)
        => await Assert.That(side.Yaw()).IsEqualTo(yaw);
}
