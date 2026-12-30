using PgmStudio.Export.Authors;
using System.Text.Json;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Lay;

namespace PgmStudio.Export.Tests;

/// <summary>A place taken over as a shape of the layout: its own geometry under its own id, its heights as
/// thicknesses over the shape's floor.</summary>
public sealed class PlaceShapeTests
{
    private const string Layout = """
        {"symmetry":{"mode":"none","centerX":0,"centerZ":0},"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":0,"min_z":0,"max_x":60,"max_z":40,"height":10}],
           "groups":[]}}]}
        """;

    private static readonly Place Road = new("main-road", "Main road", Outline(OutlineKinds.Polyline, [[4, 20, 12], [30, 20, 18], [56, 20, 18]]), Kind: PlaceKinds.Road);

    private static StatedOutline Outline(string type, double[][] points) => type == OutlineKinds.Rectangle
        ? new() { Type = type, MinX = points[0][0], MinZ = points[0][1], MaxX = points[1][0], MaxZ = points[1][1] }
        : new() { Type = type, Vertices = points, Radius = type == OutlineKinds.Polyline ? 2 : null };

    private static PlacesDocument Approved(params Place[] places) => new([.. places], Verdict: PlaceVerdicts.Approved);

    private static Dictionary<Column, int> Tops(string layoutJson) =>
        SketchRasterizer.RasterizeColumns(layoutJson).ToDictionary(column => column.Cell, column => column.YTop);

    [Test]
    public async Task A_line_is_taken_over_as_a_polyline_under_its_own_id_whose_top_course_is_each_points_height()
    {
        var edit = PlaceShape.TakeOver(Layout, Approved(Road), "main-road", null, null, floor: 8, radius: null);

        await Assert.That(edit.Id).IsEqualTo("main-road");
        var shape = SketchLayout.Parse(edit.Layout!)!.Layers![0].Shapes.Single(drawn => drawn.Id == "main-road");
        await Assert.That(shape.Type).IsEqualTo(ShapeKinds.Polyline);
        await Assert.That(shape.AnchorHeights!).IsEquivalentTo(new double[] { 5, 11, 11 });
        await Assert.That(shape.Radius).IsEqualTo(2);

        var tops = Tops(edit.Layout!);
        await Assert.That(tops[(4, 20)] - 1).IsEqualTo(12);
        await Assert.That(tops[(30, 20)] - 1).IsEqualTo(18);
        await Assert.That(tops[(50, 20)] - 1).IsEqualTo(18);
        await Assert.That(tops[(30, 30)] - 1).IsEqualTo(9);
    }

    [Test]
    public async Task A_ring_and_a_box_stand_with_their_top_course_at_the_places_floor()
    {
        var ring = new Place("yard", "Yard", Outline(OutlineKinds.Polygon, [[10, 5], [20, 5], [20, 15], [10, 15]]), Kind: PlaceKinds.Flat, Floor: 14);
        var box = new Place("pad", "Pad", Outline(OutlineKinds.Rectangle, [[30, 20], [40, 30]]), Floor: 6);
        var places = Approved(ring, box);

        var withRing = PlaceShape.TakeOver(Layout, places, "yard", "ground", null, null, null);
        var withBoth = PlaceShape.TakeOver(withRing.Layout, places, "pad", "ground", null, null, null);
        var tops = Tops(withBoth.Layout!);

        await Assert.That(tops[(15, 10)] - 1).IsEqualTo(14);
        await Assert.That(tops[(35, 25)] - 1).IsEqualTo(6);
    }

    [Test]
    public async Task A_place_stating_no_height_is_its_outline_alone()
    {
        var track = new Place("track", "Track", Outline(OutlineKinds.Polyline, [[4, 4], [20, 4]]));
        var (shape, refusal) = PlaceShape.Of(track, 0, 2);

        await Assert.That(refusal).IsNull();
        await Assert.That(shape!.ContainsKey("height_mode") || shape.ContainsKey("anchor_heights") || shape.ContainsKey("floor")).IsFalse();
    }

    [Test]
    public async Task An_ellipse_and_a_curved_edge_are_taken_over_as_they_are_stated()
    {
        var round = new Place("round", "Round", new() { Type = OutlineKinds.Ellipse, CenterX = 20, CenterZ = 20, Radius = 8, RadiusZ = 4, Turn = 30 }, Kind: PlaceKinds.Flat, Floor: 14);
        var bay = new Place("bay", "Bay", new()
        {
            Type = OutlineKinds.Polygon, Vertices = [[30, 10], [40, 10], [40, 20], [30, 20]],
            Controls = new() { ["0"] = new() { Out = [33, 2] }, ["1"] = new() { In = [37, 2] } },
        });
        var edit = PlaceShape.TakeOver(Layout, Approved(round, bay), "round", null, null, null, null);
        edit = PlaceShape.TakeOver(edit.Layout, Approved(round, bay), "bay", null, null, null, null);

        var shapes = SketchLayout.Parse(edit.Layout!)!.Layers![0].Shapes.ToDictionary(shape => shape.Id);
        foreach (var place in new[] { round, bay })
            await Assert.That(SketchRasterizer.ShapeOf(shapes[place.Id]).Cells()).IsEquivalentTo(OutlineReader.ShapeOf(place.Outline)!.Cells());
        await Assert.That(shapes["round"].Height).IsEqualTo(15);
        await Assert.That(PlaceShape.Of(bay with { Kind = PlaceKinds.Hall, Floor = 5 }, 0).Refusal?.Field).IsEqualTo("outline.controls");
    }

    [Test]
    public async Task Places_that_are_not_approved_are_refused()
    {
        foreach (var verdict in new[] { null, PlaceVerdicts.Proposed, PlaceVerdicts.Changes })
        {
            var edit = PlaceShape.TakeOver(Layout, new PlacesDocument([Road], Verdict: verdict), "main-road", null, null, 8, null);
            await Assert.That(edit.Layout).IsNull();
            await Assert.That(edit.Refusal?.Field).IsEqualTo("verdict");
        }
    }

    [Test]
    [Arguments(PlaceKinds.Room, OutlineKinds.Rectangle)]
    [Arguments(PlaceKinds.Hall, OutlineKinds.Polygon)]
    [Arguments(PlaceKinds.Lane, OutlineKinds.Polygon)]
    public async Task A_room_a_hall_and_a_lane_are_taken_over_as_an_enclosure_whose_floors_top_course_is_the_places_floor(string kind, string drawn)
    {
        double[][] points = drawn == OutlineKinds.Rectangle ? [[20, 10], [28, 18]] : [[20, 10], [28, 10], [28, 18], [20, 18]];
        var edit = PlaceShape.TakeOver(Layout, Approved(new Place("held", "Held", Outline(drawn, points), Kind: kind, Floor: 5)),
                                       "held", null, null, null, null);

        var shape = SketchLayout.Parse(edit.Layout!)!.Layers![0].Shapes.Single(stated => stated.Id == "held");
        await Assert.That(shape.Operation).IsEqualTo(ShapeOperations.Enclose);
        await Assert.That(EnclosureReader.Unread(shape)).IsNull();
        var enclosure = SketchRasterizer.Enclosures(edit.Layout!).Single();
        await Assert.That(enclosure.Floor.Count).IsEqualTo(64);
        await Assert.That(enclosure.Floor.Values.Distinct()).IsEquivalentTo([6]);
    }

    [Test]
    [Arguments(PlaceKinds.Stair, OutlineKinds.Rectangle, 12.0, "kind")]
    [Arguments(PlaceKinds.Path, OutlineKinds.Polyline, null, "kind")]
    [Arguments(PlaceKinds.Lane, OutlineKinds.Polyline, null, "outline")]
    [Arguments(PlaceKinds.Room, OutlineKinds.Rectangle, null, "outline")]
    public async Task A_stair_a_painted_path_and_an_enclosure_with_no_outline_or_floor_are_refused(string kind, string drawn, double? floor, string field)
    {
        double[][] points = drawn == OutlineKinds.Rectangle ? [[0, 0], [8, 8]] : [[0, 0], [8, 0], [8, 8]];
        var edit = PlaceShape.TakeOver(Layout, Approved(new Place("held", "Held", Outline(drawn, points), Kind: kind, Floor: floor)),
                                       "held", null, null, null, null);

        await Assert.That(edit.Layout).IsNull();
        await Assert.That(edit.Refusal?.Field).IsEqualTo(field);
    }

    [Test]
    public async Task A_point_a_height_under_the_floor_and_an_id_already_drawn_are_refused()
    {
        var mark = new Place("mark", "Mark", Outline(OutlineKinds.Point, [[3, 3, 12]]));
        var plate = new Place("plate", "Plate", Outline(OutlineKinds.Rectangle, [[0, 0], [4, 4]]));
        var places = Approved(mark, Road, plate);

        await Assert.That(PlaceShape.TakeOver(Layout, places, "mark", null, null, null, null).Refusal?.Field).IsEqualTo("outline");
        await Assert.That(PlaceShape.TakeOver(Layout, places, "main-road", null, null, floor: 13, null).Refusal?.Field).IsEqualTo("floor");
        await Assert.That(PlaceShape.TakeOver(Layout, places, "plate", null, null, null, null).Refusal?.Field).IsEqualTo("id");
        await Assert.That(PlaceShape.TakeOver(Layout, places, "main-road", "sky", null, 8, null).Refusal?.Field).IsEqualTo("layer");
        await Assert.That(PlaceShape.TakeOver(Layout, places, "nowhere", null, null, null, null).IsMissing).IsTrue();
    }
}
