using PgmStudio.Vocabulary;

namespace PgmStudio.Vocabulary.Tests;

/// <summary>The words a place says what it is for by: each kind is drawn as a line or as an area, and never as a
/// point.</summary>
public sealed class PlaceKindsTests
{
    [Test]
    public async Task Every_kind_takes_an_outline_and_no_kind_takes_a_point()
    {
        await Assert.That(PlaceKinds.All.Distinct().Count()).IsEqualTo(PlaceKinds.All.Length);
        foreach (var kind in PlaceKinds.All)
        {
            await Assert.That(PlaceKinds.Outlines(kind)).IsNotEmpty().Because(kind);
            await Assert.That(PlaceKinds.Outlines(kind)).DoesNotContain(OutlineKinds.Point).Because(kind);
            foreach (var outline in PlaceKinds.Outlines(kind)) await Assert.That(OutlineKinds.All).Contains(outline);
        }
    }

    [Test]
    public async Task A_line_kind_is_a_line_alone_and_a_word_no_kind_takes_nothing()
    {
        await Assert.That(PlaceKinds.Outlines(PlaceKinds.Road)).IsEquivalentTo(new[] { OutlineKinds.Polyline });
        await Assert.That(PlaceKinds.Outlines(PlaceKinds.Room)).IsEquivalentTo(new[] { OutlineKinds.Rectangle });
        await Assert.That(PlaceKinds.Outlines(PlaceKinds.Hall)).IsEquivalentTo(new[] { OutlineKinds.Rectangle, OutlineKinds.Polygon });
        await Assert.That(PlaceKinds.Outlines("village")).IsEmpty();
        await Assert.That(PlaceKinds.Outlines(null)).IsEmpty();
    }
}
