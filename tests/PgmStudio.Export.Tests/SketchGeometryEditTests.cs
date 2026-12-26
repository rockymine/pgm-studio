using PgmStudio.Export.Authors;
using System.Text.Json.Nodes;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;

namespace PgmStudio.Export.Tests;

/// <summary>
/// The invariants a geometry edit holds: what it touches, what it leaves alone, and what it refuses.
///
/// <para>Every case starts from a layout carrying a field no model has, because the reason the editor splices
/// the tree rather than round-tripping the model is that a partial edit must not cost the caller the parts it
/// did not address.</para>
/// </summary>
public sealed class SketchGeometryEditTests
{
    private const string Board = """
        {"symmetry":{"mode":"rot_180"},
         "unknownToEveryReader":{"kept":true},
         "layers":[
           {"id":"ground","base_y":0,"layout":{
             "shapes":[{"id":"s1","type":"rectangle","min_x":-4,"max_x":4,"min_z":-4,"max_z":4},
                       {"id":"s2","type":"ellipse","center_x":0,"center_z":0,"radius":3}],
             "groups":[{"id":"i","name":"I","mirrors":true,"shapeIds":["s1","s2"]}]}},
           {"id":"lid","base_y":12,"layout":{
             "shapes":[],"groups":[{"id":"gone","shapeIds":[]}]}}]}
        """;

    private static JsonObject Root(string json) => JsonNode.Parse(json)!.AsObject();
    private static JsonArray Shapes(string json, string layer) =>
        Root(json)["layers"]!.AsArray().OfType<JsonObject>()
            .First(entry => (string?)entry["id"] == layer)["layout"]!["shapes"]!.AsArray();
    private static JsonObject ShapeOf(string json, string id) =>
        Root(json)["layers"]!.AsArray().OfType<JsonObject>()
            .SelectMany(layer => layer["layout"]!["shapes"]!.AsArray().OfType<JsonObject>())
            .First(shape => (string?)shape["id"] == id);

    [Test]
    public async Task An_edit_leaves_every_field_no_reader_has_a_model_for()
    {
        var edited = SketchGeometryEdit.PatchShape(Board, "s1", new JsonObject { ["floor"] = 9 });
        await Assert.That((bool?)Root(edited.Layout!)["unknownToEveryReader"]!["kept"]).IsTrue();
    }

    [Test]
    public async Task A_patch_writes_the_stated_field_and_leaves_the_rest()
    {
        var edited = SketchGeometryEdit.PatchShape(Board, "s1", new JsonObject { ["floor"] = 9 });
        var shape = ShapeOf(edited.Layout!, "s1");
        await Assert.That((int?)shape["floor"]).IsEqualTo(9);
        await Assert.That((int?)shape["min_x"]).IsEqualTo(-4);
        await Assert.That((string?)shape["type"]).IsEqualTo("rectangle");
    }

    [Test]
    public async Task A_stated_null_takes_the_field_off()
    {
        var written = SketchGeometryEdit.PatchShape(Board, "s1", new JsonObject { ["relief_scope"] = "hold" });
        var cleared = SketchGeometryEdit.PatchShape(written.Layout, "s1", new JsonObject { ["relief_scope"] = null });
        await Assert.That(ShapeOf(cleared.Layout!, "s1").ContainsKey("relief_scope")).IsFalse();
    }

    [Test]
    public async Task A_patch_keeps_the_id_it_is_addressed_by()
    {
        var edited = SketchGeometryEdit.PatchShape(Board, "s1", new JsonObject { ["id"] = "renamed" });
        await Assert.That((string?)ShapeOf(edited.Layout!, "s1")["id"]).IsEqualTo("s1");
    }

    [Test]
    [Arguments("role")]
    [Arguments("height_authored")]
    public async Task A_patch_refuses_the_two_fields_a_room_owns(string field)
    {
        var edited = SketchGeometryEdit.PatchShape(Board, "s1", new JsonObject { [field] = "wool" });
        await Assert.That(edited.Layout).IsNull();
        await Assert.That(edited.Refusal!.Field).IsEqualTo(field);
    }

    [Test]
    public async Task A_patch_of_an_id_that_names_nothing_is_missing_rather_than_refused()
    {
        var edited = SketchGeometryEdit.PatchShape(Board, "nobody", new JsonObject { ["floor"] = 9 });
        await Assert.That(edited.IsMissing).IsTrue();
    }

    [Test]
    public async Task An_added_shape_joins_the_group_it_names()
    {
        var edited = SketchGeometryEdit.AddShape(Board, "ground",
            new JsonObject { ["type"] = "rectangle" }, "i");
        var group = Root(edited.Layout!)["layers"]!.AsArray()[0]!["layout"]!["groups"]!.AsArray()[0]!;
        await Assert.That(group["shapeIds"]!.AsArray().Select(id => (string)id!))
            .IsEquivalentTo(new[] { "s1", "s2", edited.Id });
    }

    [Test]
    public async Task An_added_shape_naming_a_new_group_opens_it()
    {
        var edited = SketchGeometryEdit.AddShape(Board, "ground",
            new JsonObject { ["type"] = "rectangle" }, "east");
        var groups = Root(edited.Layout!)["layers"]!.AsArray()[0]!["layout"]!["groups"]!.AsArray();
        var opened = groups.OfType<JsonObject>().Single(group => (string?)group["id"] == "east");
        await Assert.That((bool?)opened["mirrors"]).IsTrue();
        await Assert.That(opened["shapeIds"]!.AsArray().Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_shape_naming_no_group_on_a_grouped_layer_is_refused()
    {
        var edited = SketchGeometryEdit.AddShape(Board, "ground",
            new JsonObject { ["type"] = "rectangle" }, null);
        await Assert.That(edited.Layout).IsNull();
        await Assert.That(edited.Refusal!.Field).IsEqualTo("group");
        await Assert.That(edited.Refusal!.Message).Contains("names no `group`, and the layer has 1 group");
    }

    [Test]
    public async Task A_shape_naming_no_group_on_an_ungrouped_layer_is_taken()
    {
        var bare = SketchGeometryEdit.PutLayer(Board, "bare", new JsonObject { ["base_y"] = 30 });
        var edited = SketchGeometryEdit.AddShape(bare.Layout, "bare",
            new JsonObject { ["type"] = "rectangle" }, null);
        await Assert.That(Shapes(edited.Layout!, "bare").Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_free_id_is_kept_and_a_taken_one_is_minted_from_the_type()
    {
        var kept = SketchGeometryEdit.AddShape(Board, "ground",
            new JsonObject { ["id"] = "east-pier", ["type"] = "rectangle" }, "i");
        await Assert.That(kept.Id).IsEqualTo("east-pier");

        var minted = SketchGeometryEdit.AddShape(Board, "ground",
            new JsonObject { ["id"] = "s1", ["type"] = "rectangle" }, "i");
        await Assert.That(minted.Id).IsEqualTo("rectangle-1");
    }

    [Test]
    public async Task A_removed_shape_leaves_no_group_listing_it()
    {
        var edited = SketchGeometryEdit.RemoveShape(Board, "s1");
        var group = Root(edited.Layout!)["layers"]!.AsArray()[0]!["layout"]!["groups"]!.AsArray()[0]!;
        await Assert.That(group["shapeIds"]!.AsArray().Select(id => (string)id!))
            .IsEquivalentTo(new[] { "s2" });
        await Assert.That(Shapes(edited.Layout!, "ground").Count).IsEqualTo(1);
    }

    [Test]
    public async Task Putting_a_layer_without_a_layout_keeps_the_shapes_it_carried()
    {
        var edited = SketchGeometryEdit.PutLayer(Board, "ground", new JsonObject { ["base_y"] = 4 });
        await Assert.That(Shapes(edited.Layout!, "ground").Count).IsEqualTo(2);
        await Assert.That((int?)Root(edited.Layout!)["layers"]!.AsArray()[0]!["base_y"]).IsEqualTo(4);
    }

    [Test]
    public async Task Putting_a_layer_with_a_layout_replaces_the_shapes_it_carried()
    {
        var edited = SketchGeometryEdit.PutLayer(Board, "ground", new JsonObject
        {
            ["layout"] = new JsonObject { ["shapes"] = new JsonArray(), ["groups"] = new JsonArray() },
        });
        await Assert.That(Shapes(edited.Layout!, "ground").Count).IsEqualTo(0);
    }

    [Test]
    public async Task Putting_an_id_the_stack_does_not_carry_adds_a_layer_at_the_end()
    {
        var edited = SketchGeometryEdit.PutLayer(Board, "roof", new JsonObject { ["base_y"] = 24 });
        var layers = Root(edited.Layout!)["layers"]!.AsArray();
        await Assert.That(layers.Count).IsEqualTo(3);
        await Assert.That((string?)layers[2]!["id"]).IsEqualTo("roof");
    }

    [Test]
    public async Task Removing_a_group_leaves_its_shapes_on_the_layer()
    {
        var edited = SketchGeometryEdit.RemoveGroup(Board, "ground", "i");
        await Assert.That(Shapes(edited.Layout!, "ground").Count).IsEqualTo(2);
        await Assert.That(Root(edited.Layout!)["layers"]!.AsArray()[0]!["layout"]!["groups"]!.AsArray().Count)
            .IsEqualTo(0);
    }

    [Test]
    public async Task A_layer_that_named_itself_is_addressed_by_its_id_and_one_that_did_not_by_its_position()
    {
        const string unnamed = """{"layers":[{"base_y":0,"layout":{"shapes":[],"groups":[]}}]}""";
        var edited = SketchGeometryEdit.PutLayer(unnamed, "layer0", new JsonObject { ["base_y"] = 6 });
        var layers = Root(edited.Layout!)["layers"]!.AsArray();
        await Assert.That(layers.Count).IsEqualTo(1);
        await Assert.That((int?)layers[0]!["base_y"]).IsEqualTo(6);
    }

    /// <summary>A 28 × 28 hexagon whose corner at (28,28) is raised to 16 and whose middle of the east wall,
    /// (28,14), dips to 4 — a slope a point edit can keep or lose.</summary>
    private const string Sloped = """
        {"symmetry":{"mode":"mirror_x","centerX":1000,"centerZ":0},"layers":[{"id":"ground","base_y":0,"layout":{
           "shapes":[{"id":"hill","type":"polygon","operation":"add","floor":0,"height":6,
                      "vertices":[[0,0],[28,0],[28,14],[28,28],[0,28],[0,14]],
                      "anchor_heights":[6,6,4,16,6,6]}],
           "groups":[{"id":"i","name":"I","mirrors":false,"shapeIds":["hill"]}]}}]}
        """;

    private static double[] Heights(string json) =>
        [.. ShapeOf(json, "hill")["anchor_heights"]!.AsArray().Select(height => (double)height!)];

    private static Dictionary<Column, int> Tops(string json) =>
        SketchRasterizer.RasterizeColumns(json).ToDictionary(column => new Column(column.X, column.Z), column => column.YTop);

    [Test]
    public async Task An_added_point_takes_the_height_its_edge_has_where_it_stands()
    {
        var middle = SketchGeometryEdit.InsertVertex(Sloped, "hill", after: 2, x: null, z: null, out _);
        var offCentre = SketchGeometryEdit.InsertVertex(Sloped, "hill", after: 2, x: 28, z: 25, out _);

        await Assert.That(Heights(middle.Layout!)).IsEquivalentTo(new double[] { 6, 6, 4, 10, 16, 6, 6 });
        await Assert.That(Heights(offCentre.Layout!)[3]).IsEqualTo(13);
    }

    [Test]
    [MatrixDataSource]
    public async Task A_height_halfway_between_two_courses_rounds_up_on_every_edge([Matrix(0, 1, 2, 3, 4, 5, 6, 7)] int edge)
    {
        const string leaning = """
            {"symmetry":{"mode":"none","centerX":0,"centerZ":0},"layers":[{"id":"ground","base_y":0,"layout":{
               "shapes":[{"id":"hill","type":"polygon","operation":"add","floor":0,
                          "vertices":[[3,1],[17,4],[30,2],[41,13],[38,29],[23,34],[9,31],[1,17]],
                          "anchor_heights":[4,7,4,7,4,7,4,7]}],
               "groups":[{"id":"i","name":"I","mirrors":false,"shapeIds":["hill"]}]}}]}
            """;

        var added = SketchGeometryEdit.InsertVertex(leaning, "hill", after: edge, x: null, z: null, out _);

        await Assert.That(Heights(added.Layout!)[edge + 1]).IsEqualTo(6);
    }

    [Test]
    public async Task An_added_point_on_an_edge_leaves_the_ground_where_it_was()
    {
        var inserted = SketchGeometryEdit.InsertVertex(Sloped, "hill", after: 2, x: null, z: null, out _);

        await Assert.That(Tops(inserted.Layout!)).IsEquivalentTo(Tops(Sloped));
    }

    [Test]
    public async Task A_removed_point_takes_its_own_height_with_it_and_the_rest_keep_theirs()
    {
        var removed = SketchGeometryEdit.RemoveVertex(Sloped, "hill", index: 2);

        await Assert.That(Heights(removed.Layout!)).IsEquivalentTo(new double[] { 6, 6, 16, 6, 6 });
    }

    [Test]
    public async Task A_pull_keeps_the_heights_in_step_with_the_outline()
    {
        var pulled = SketchGeometryEdit.PullShape(Sloped, "hill",
            new Dictionary<int, IReadOnlyList<PgmStudio.Geom.RingPull.Pull>> { [4] = [new(0.5, 2)] }, fan: false);
        var shape = ShapeOf(pulled.Layout!, "hill");

        await Assert.That(shape["anchor_heights"]!.AsArray().Count).IsEqualTo(shape["vertices"]!.AsArray().Count);
        await Assert.That(Heights(pulled.Layout!).Take(4)).IsEquivalentTo(new double[] { 6, 6, 4, 16 });
    }

    [Test]
    public async Task Heights_that_did_not_line_up_are_left_as_they_stand()
    {
        var mismatched = Sloped.Replace("[6,6,4,16,6,6]", "[6,6,4,16]");
        var removed = SketchGeometryEdit.RemoveVertex(mismatched, "hill", index: 2);

        await Assert.That(Heights(removed.Layout!)).IsEquivalentTo(new double[] { 6, 6, 4, 16 });
    }

    private const string Dressed = """
        {"layers":[{"id":"ground","layout":{"shapes":[],"groups":[]}}],
         "paint":[{"id":"road","outline":{"type":"polyline","vertices":[[0,0],[10,0]],"radius":3},"material":{"kind":"solid","id":13}}],
         "dressing":{"props":[
           {"id":"meadow","kind":"flora","outline":{"type":"polygon","vertices":[[0,0],[10,0],[10,10]]}},
           {"id":"oak","kind":"tree","at":[4,4]},
           {"id":"mere","kind":"fluid","shape":"pool","outline":{"type":"polygon","vertices":[[0,0],[10,0],[10,10]]}},
           {"id":"beck","kind":"fluid","outline":{"type":"polyline","vertices":[[0,0],[10,0]],"radius":3}}]}}
        """;

    private static double[][] PointsOf(string json, string id) =>
        [.. SketchGeometryEdit.PropPoints(json, id)!
            .Select(point => new[] { (double)point![0]!, (double)point[1]! })];

    [Test]
    [Arguments("road")]
    [Arguments("beck")]
    public async Task A_route_takes_a_point_at_its_middle_and_has_no_edge_after_its_last(string route)
    {
        var added = SketchGeometryEdit.InsertVertex(Dressed, route, after: 0, x: null, z: null, out var index);
        var past = SketchGeometryEdit.InsertVertex(Dressed, route, after: 1, x: null, z: null, out _);

        await Assert.That(index).IsEqualTo(1);
        await Assert.That(PointsOf(added.Layout!, route)[1]).IsEquivalentTo(new double[] { 5, 0 });
        await Assert.That(past.Refusal).IsNotNull();
    }

    [Test]
    public async Task A_route_keeps_two_points_and_a_ground_cover_three()
    {
        var road = SketchGeometryEdit.RemoveVertex(Dressed, "road", index: 0);
        var meadow = SketchGeometryEdit.RemoveVertex(Dressed, "meadow", index: 0);
        var longer = SketchGeometryEdit.InsertVertex(Dressed, "meadow", after: 2, x: null, z: null, out _);
        var trimmed = SketchGeometryEdit.RemoveVertex(longer.Layout, "meadow", index: 3);

        await Assert.That(road.Refusal).IsNotNull();
        await Assert.That(meadow.Refusal).IsNotNull();
        await Assert.That(PointsOf(longer.Layout!, "meadow")[3]).IsEquivalentTo(new double[] { 5, 5 });
        await Assert.That(PointsOf(trimmed.Layout!, "meadow").Length).IsEqualTo(3);
    }

    [Test]
    public async Task A_fluid_pool_is_a_ring_with_an_edge_back_to_its_first_point()
    {
        var closed = SketchGeometryEdit.InsertVertex(Dressed, "mere", after: 2, x: null, z: null, out _);
        var kept = SketchGeometryEdit.RemoveVertex(Dressed, "mere", index: 0);

        await Assert.That(PointsOf(closed.Layout!, "mere")[3]).IsEquivalentTo(new double[] { 5, 5 });
        await Assert.That(kept.Refusal).IsNotNull();
    }

    [Test]
    public async Task A_point_put_into_a_curved_ground_cover_moves_the_handles_after_it_on()
    {
        const string curved = """
            {"dressing":{"props":[{"id":"meadow","kind":"flora","outline":{"type":"polygon","vertices":[[0,0],[10,0],[10,10],[0,10]],
              "controls":{"0":{"in":[-2,2]},"3":{"in":[2,12]}}}}]}}
            """;
        var added = SketchGeometryEdit.InsertVertex(curved, "meadow", after: 0, x: null, z: null, out _);
        var controls = Root(added.Layout!)["dressing"]!["props"]![0]!["outline"]!["controls"]!.AsObject();

        await Assert.That(controls.Select(handle => handle.Key).ToArray()).IsEquivalentTo(new[] { "4" });
        await Assert.That((double)controls["4"]!["in"]![1]!).IsEqualTo(12);
    }

    [Test]
    public async Task A_moved_route_point_moves_alone_and_the_rule_keeps_its_other_fields()
    {
        var moved = SketchGeometryEdit.MoveVertex(Dressed, "road", index: 1, x: 12, z: 6);
        var road = Root(moved.Layout!)["paint"]![0]!["outline"]!;

        await Assert.That(PointsOf(moved.Layout!, "road")[0]).IsEquivalentTo(new double[] { 0, 0 });
        await Assert.That(PointsOf(moved.Layout!, "road")[1]).IsEquivalentTo(new double[] { 12, 6 });
        await Assert.That((double?)road["radius"]).IsEqualTo(3);
    }

    [Test]
    public async Task A_point_edit_refuses_a_prop_with_no_outline_and_misses_an_id_nothing_carries()
    {
        var tree = SketchGeometryEdit.MoveVertex(Dressed, "oak", index: 0, x: 1, z: 1);
        var nothing = SketchGeometryEdit.MoveVertex(Dressed, "nowhere", index: 0, x: 1, z: 1);

        await Assert.That(tree.Refusal).IsNotNull();
        await Assert.That(nothing.Layout).IsNull();
        await Assert.That(nothing.Refusal).IsNull();
    }
}
