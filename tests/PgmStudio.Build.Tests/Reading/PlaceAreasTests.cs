using PgmStudio.Build.Reading;

namespace PgmStudio.Pgm.Tests;

/// <summary>The ground a place holds: the inside of its outline, round a point what lies within its reach, and nothing
/// where the outline does not draw.</summary>
public sealed class PlaceAreasTests
{
    private const string Places = """
        {"places": [
          {"id": "yard", "name": "Yard", "outline": {"type": "rectangle", "min_x": 0, "min_z": 0, "max_x": 10, "max_z": 10}},
          {"id": "road", "name": "Road", "outline": {"type": "polyline", "vertices": [[0, 20, 30], [20, 20, 31]], "radius": 2}, "kind": "road"},
          {"id": "middle", "name": "Middle", "outline": {"type": "point", "vertices": [[40, 40]]}, "reach": 2},
          {"id": "corner", "name": "Corner", "outline": {"type": "point", "vertices": [[-8, 60]]}, "reach": 2},
          {"id": "block", "name": "Block", "outline": {"type": "point", "vertices": [[-7.5, 60.5]]}, "reach": 2},
          {"id": "alone", "name": "Alone", "outline": {"type": "point", "vertices": [[-8, 60]]}},
          {"id": "pond", "name": "Pond", "outline": {"type": "ellipse", "center_x": 80, "center_z": 80, "radius": 6, "radius_z": 2}},
          {"id": "bay", "name": "Bay", "outline": {"type": "polygon", "vertices": [[100, 0], [110, 0], [110, 10], [100, 10]], "controls": {"0": {"out": [103, -8]}, "1": {"in": [107, -8]}}}},
          {"id": "stray", "name": "Stray", "outline": {"type": "polygon", "vertices": [[0, 0], [1, 1]]}}
        ]}
        """;

    [Test]
    public async Task A_box_holds_its_area_and_nothing_past_it()
    {
        var yard = PlaceAreas.Of(Places)["yard"];
        await Assert.That(yard.Holds(5, 5)).IsTrue();
        await Assert.That(yard.Holds(10, 10)).IsTrue().Because("its rim is part of it");
        await Assert.That(yard.Holds(11, 5)).IsFalse();
    }

    [Test]
    public async Task A_line_and_a_point_hold_the_ground_within_the_reach_of_them()
    {
        var areas = PlaceAreas.Of(Places);
        await Assert.That(areas["road"].Holds(10, 20 + 2)).IsTrue();
        await Assert.That(areas["road"].Holds(10, 20 + 2 + 0.5)).IsFalse();
        await Assert.That(areas["middle"].Holds(40 + 2, 40)).IsTrue();
        await Assert.That(areas["middle"].Holds(40 + 2 + 0.5, 40)).IsFalse();
    }

    private static IEnumerable<(int X, int Z)> Held(string id) => PlaceAreas.Of(Places)[id].Cells().Select(cell => (cell.Column.X, cell.Column.Z)).Order();

    [Test]
    public async Task A_points_reach_is_measured_from_where_it_is_stated()
    {
        await Assert.That(Held("corner")).IsEquivalentTo(new[]
        {
            (-10, 59), (-10, 60), (-9, 58), (-9, 59), (-9, 60), (-9, 61), (-8, 58), (-8, 59), (-8, 60), (-8, 61), (-7, 59), (-7, 60),
        });
        await Assert.That(Held("block")).IsEquivalentTo(new[]
        {
            (-9, 59), (-9, 60), (-9, 61), (-8, 59), (-8, 60), (-8, 61), (-7, 59), (-7, 60), (-7, 61),
        });
        await Assert.That(PlaceAreas.Of(Places)["block"].Holds(-5.5, 60.5)).IsTrue().Because("its rim is part of it");
    }

    [Test]
    public async Task A_point_with_no_reach_holds_the_one_column_it_falls_in() =>
        await Assert.That(Held("alone")).IsEquivalentTo(new[] { (-8, 60) });

    [Test]
    public async Task An_ellipse_and_a_curved_edge_hold_what_they_enclose()
    {
        var areas = PlaceAreas.Of(Places);
        await Assert.That(areas["pond"].Holds(85, 80)).IsTrue();
        await Assert.That(areas["pond"].Holds(80, 85)).IsFalse();
        await Assert.That(areas["bay"].Holds(105, -4)).IsTrue().Because("the edge bends out to z -6");
        await Assert.That(areas["bay"].Holds(105, -7)).IsFalse();
    }

    [Test]
    public async Task A_place_that_does_not_draw_holds_nothing_and_still_names_its_id()
    {
        await Assert.That(PlaceAreas.Of(Places).ContainsKey("stray")).IsFalse();
        await Assert.That(PlaceAreas.Ids(Places)).IsEquivalentTo(new[] { "yard", "road", "middle", "corner", "block", "alone", "pond", "bay", "stray" });
        await Assert.That(PlaceAreas.Of("not json").Count).IsEqualTo(0);
        await Assert.That(PlaceAreas.Ids(null).Count).IsEqualTo(0);
    }
}
