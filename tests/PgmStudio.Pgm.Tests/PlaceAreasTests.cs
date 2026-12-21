using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests;

/// <summary>The ground a place holds: a rectangle or a polygon its area, a point or a polyline what lies within the reach of
/// it, and a place that does not draw holds nothing.</summary>
public sealed class PlaceAreasTests
{
    private const string Places = """
        {"places": [
          {"id": "yard", "name": "Yard", "shape": "rectangle", "points": [[10, 10], [0, 0]]},
          {"id": "road", "name": "Road", "shape": "polyline", "kind": "road", "points": [[0, 20, 30], [20, 20, 31]]},
          {"id": "middle", "name": "Middle", "shape": "point", "points": [[40, 40]]},
          {"id": "stray", "name": "Stray", "shape": "polygon", "points": [[0, 0], [1, 1]]}
        ]}
        """;

    [Test]
    public async Task A_box_holds_its_area_and_nothing_past_it()
    {
        var yard = PlaceAreas.Of(Places)["yard"];
        await Assert.That(PlaceAreas.Holds(yard, 5, 5)).IsTrue();
        await Assert.That(PlaceAreas.Holds(yard, 10, 10)).IsTrue().Because("its rim is part of it");
        await Assert.That(PlaceAreas.Holds(yard, 11, 5)).IsFalse();
    }

    [Test]
    public async Task A_line_and_a_point_hold_the_ground_within_the_reach_of_them()
    {
        var areas = PlaceAreas.Of(Places);
        await Assert.That(PlaceAreas.Holds(areas["road"], 10, 20 + PlaceAreas.Reach)).IsTrue();
        await Assert.That(PlaceAreas.Holds(areas["road"], 10, 20 + PlaceAreas.Reach + 0.5)).IsFalse();
        await Assert.That(PlaceAreas.Holds(areas["middle"], 40 + PlaceAreas.Reach, 40)).IsTrue();
        await Assert.That(PlaceAreas.Holds(areas["middle"], 40 + PlaceAreas.Reach + 0.5, 40)).IsFalse();
    }

    [Test]
    public async Task A_place_that_does_not_draw_holds_nothing_and_still_names_its_id()
    {
        await Assert.That(PlaceAreas.Of(Places).ContainsKey("stray")).IsFalse();
        await Assert.That(PlaceAreas.Ids(Places)).IsEquivalentTo(new[] { "yard", "road", "middle", "stray" });
        await Assert.That(PlaceAreas.Of("not json").Count).IsEqualTo(0);
        await Assert.That(PlaceAreas.Ids(null).Count).IsEqualTo(0);
    }
}
