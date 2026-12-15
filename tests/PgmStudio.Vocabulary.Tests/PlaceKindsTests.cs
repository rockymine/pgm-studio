using PgmStudio.Vocabulary;

namespace PgmStudio.Vocabulary.Tests;

/// <summary>The words a place says what it is for by: each kind is drawn as a line or as an area, and never as a
/// point.</summary>
public sealed class PlaceKindsTests
{
    [Test]
    public async Task Every_kind_takes_a_shape_and_no_kind_takes_a_point()
    {
        await Assert.That(PlaceKinds.All.Distinct().Count()).IsEqualTo(PlaceKinds.All.Length);
        foreach (var kind in PlaceKinds.All)
        {
            await Assert.That(PlaceKinds.Shapes(kind)).IsNotEmpty().Because(kind);
            await Assert.That(PlaceKinds.Shapes(kind)).DoesNotContain(PlaceShapes.Point).Because(kind);
            foreach (var shape in PlaceKinds.Shapes(kind)) await Assert.That(PlaceShapes.All).Contains(shape);
        }
    }

    [Test]
    public async Task A_line_kind_is_a_line_alone_and_a_word_no_kind_takes_nothing()
    {
        await Assert.That(PlaceKinds.Shapes(PlaceKinds.Road)).IsEquivalentTo(new[] { PlaceShapes.Polyline });
        await Assert.That(PlaceKinds.Shapes(PlaceKinds.Room)).IsEquivalentTo(new[] { PlaceShapes.Rectangle });
        await Assert.That(PlaceKinds.Shapes(PlaceKinds.Hall)).IsEquivalentTo(new[] { PlaceShapes.Rectangle, PlaceShapes.Polygon });
        await Assert.That(PlaceKinds.Shapes("village")).IsEmpty();
        await Assert.That(PlaceKinds.Shapes(null)).IsEmpty();
    }
}
