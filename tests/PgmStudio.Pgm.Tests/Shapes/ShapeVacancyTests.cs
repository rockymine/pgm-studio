using PgmStudio.Geom;
using PgmStudio.Build.Composition.Shapes;

namespace PgmStudio.Pgm.Tests.Shapes;

/// <summary>
/// A vacancy's mouth turns with the box it opens out of, onto the side its own rectangle now touches.
/// </summary>
public sealed class ShapeVacancyTests
{
    [Test]
    public async Task A_turned_vacancy_opens_on_the_edge_its_rectangle_touches()
    {
        // A bay along the top of a 7 × 4 box, open upward.
        var compound = new Compound([], [new ShapeVacancy("bay", ColumnRect.FromSize(2, 0, 3, 1), Side.North, [])]);
        foreach (var turn in Enum.GetValues<Turn>())
        {
            var (width, height) = turn.Extent(7, 4);
            var bay = compound.Turned(turn, 7, 4).Vacancies.Single();
            var touches = bay.Mouth switch
            {
                Side.North => bay.Rect.MinZ == 0,
                Side.South => bay.Rect.MaxZ == height,
                Side.West => bay.Rect.MinX == 0,
                _ => bay.Rect.MaxX == width,
            };
            await Assert.That(touches).IsTrue().Because(turn.ToString());
        }
    }
}
