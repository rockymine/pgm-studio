using PgmStudio.Build.Reading;
using PgmStudio.Intent;
using System.Text.Json;
using PgmStudio.Geom;
using System.Text.Json.Nodes;
using PgmStudio.Export.Authors;
using PgmStudio.Vocabulary;
using TUnit.Assertions.Enums;

namespace PgmStudio.Export.Tests;

/// <summary>
/// <see cref="Refinement.Apply"/> — everything a board states that its plan cannot, applied onto the documents
/// the plan compiled to. What is asserted is that each statement lands where its route would put it, that a
/// statement reaching nothing is said rather than dropped in silence, and that a statement which does not say
/// what it means refuses the whole source.
/// </summary>
public sealed class RefinementTests
{
    private const string Layout = """
        {"layers":[{"id":"ground","name":"Ground","base_y":0,"layout":{
           "shapes":[
             {"id":"moor-12","type":"polygon","operation":"add","height":12,
              "vertices":[[0,0],[40,0],[40,40],[0,40]]},
             {"id":"crag-20","type":"polygon","operation":"add","height":20,
              "vertices":[[40,0],[60,0],[60,20],[40,20]]}],
           "groups":[{"id":"moor","name":"Moor","shapeIds":["moor-12","crag-20"]}]}}],
         "rooms":{"spawn-red":{"height":12}}}
        """;

    private const string Intent = """
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
         "meta":{"name":"Weirgate","authors":[],"contributors":[]},
         "teams":[{"id":"red","name":"Red","color":"red"}],
         "spawns":[{"id":"spawn-red","team":"red","x":5,"z":5,"protection":[{"points":[[2,2],[8,2],[8,8],[2,8]]}]}]}
        """;

    private static Refined Apply(string refinement) => Refinement.Apply(refinement, Layout, Intent);

    private static JsonObject Shape(Refined refined, string id) =>
        JsonNode.Parse(refined.LayoutJson)!["layers"]!.AsArray().OfType<JsonObject>()
            .SelectMany(layer => layer["layout"]!["shapes"]!.AsArray().OfType<JsonObject>())
            .Single(shape => shape["id"]!.GetValue<string>() == id);

    /// <summary>What the refined layout states about a room's ground — a room is the intent's, so the layout
    /// stores no shape for it.</summary>
    private static JsonObject Room(Refined refined, string id) =>
        JsonNode.Parse(refined.LayoutJson)!["rooms"]![id]!.AsObject();

    private static JsonArray Layers(Refined refined) => JsonNode.Parse(refined.LayoutJson)!["layers"]!.AsArray();

    [Test]
    public async Task A_refinement_states_whether_a_fall_hurts()
    {
        var refined = Apply("""{"fallDamage":false}""");

        await Assert.That(JsonNode.Parse(refined.IntentJson)!["fallDamage"]!.GetValue<bool>()).IsFalse();
    }

    [Test]
    public async Task A_theme_by_height_paints_the_compiled_ground_and_one_by_id_wins_even_on_a_room()
    {
        var refined = Apply("""
            {"themeByHeight":{"12":"heath","20":"scree"},"themeById":{"crag-20":"granite","spawn-red":"yard"}}
            """);

        await Assert.That(Shape(refined, "moor-12")["theme"]!.GetValue<string>()).IsEqualTo("heath");
        await Assert.That(Shape(refined, "crag-20")["theme"]!.GetValue<string>()).IsEqualTo("granite");
        await Assert.That(Room(refined, "spawn-red")["theme"]!.GetValue<string>()).IsEqualTo("yard")
            .Because("a room piece is not terrain, so only its own id reaches it");
        await Assert.That(refined.Findings).IsEmpty();
    }

    [Test]
    public async Task A_statement_naming_a_shape_the_board_does_not_have_is_a_complaint_listing_the_ones_it_has()
    {
        var refined = Apply("""{"themeById":{"s3":"heath","moor-12":"heath"}}""");

        var finding = refined.Findings.Single();
        await Assert.That(finding.Rule).IsEqualTo(SourceRules.NamesNothing);
        await Assert.That(finding.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(finding.Message).Contains("moor-12");
        await Assert.That(Shape(refined, "moor-12")["theme"]!.GetValue<string>()).IsEqualTo("heath")
            .Because("the rest of the refinement is applied");
    }

    [Test]
    public async Task A_storey_goes_over_the_compiled_ground_or_under_it_and_one_stated_twice_refuses()
    {
        var refined = Apply("""
            {"addLayers":[
              {"id":"deck","base_y":30,"shapes":[],"groups":[]},
              {"id":"cellar","base_y":0,"below":true,"piece":"vault","shapes":[],"groups":[]}],
             "pieces":[{"id":"vault","kind":"object"}]}
            """);
        var twice = Apply("""{"addLayers":[{"id":"ground","base_y":10,"shapes":[],"groups":[]}]}""");

        await Assert.That(Layers(refined).Select(layer => layer!["id"]!.GetValue<string>()))
            .IsEquivalentTo(["cellar", "ground", "deck"]);
        await Assert.That(Layers(refined)[0]!["piece"]!.GetValue<string>()).IsEqualTo("vault");
        await Assert.That(JsonNode.Parse(refined.LayoutJson)!["pieces"]![0]!["id"]!.GetValue<string>()).IsEqualTo("vault");
        await Assert.That(twice.Findings.Single().Rule).IsEqualTo(SourceRules.LayerStatedTwice);
        await Assert.That(twice.Findings.Refuses).IsTrue();
        await Assert.That(twice.LayoutJson).IsEqualTo(Layout).Because("a refused source changes nothing");
    }

    [Test]
    public async Task A_drawn_shape_joins_the_compiled_grounds_first_group_unless_it_names_another()
    {
        var refined = Apply("""
            {"addShapes":[
              {"id":"tor","type":"ellipse","operation":"add","center_x":20,"center_z":20,"radius":4},
              {"id":"quay","type":"rectangle","operation":"add","min_x":0,"max_x":4,"min_z":0,"max_z":4,
               "group":"harbour"},
              {"id":"lost","type":"ellipse","operation":"add","center_x":0,"center_z":0,"radius":2,"layer":"attic"}]}
            """);

        var groups = Layers(refined)[0]!["layout"]!["groups"]!.AsArray();
        var moor = groups.Single(group => group!["id"]!.GetValue<string>() == "moor")!["shapeIds"]!.AsArray();
        var harbour = groups.Single(group => group!["id"]!.GetValue<string>() == "harbour")!["shapeIds"]!.AsArray();
        await Assert.That(moor.Select(id => id!.GetValue<string>())).Contains("tor");
        await Assert.That(harbour.Select(id => id!.GetValue<string>())).IsEquivalentTo(["quay"]);
        await Assert.That(Shape(refined, "tor").ContainsKey("layer")).IsFalse();
        var lost = refined.Findings.Single();
        await Assert.That(lost.Rule).IsEqualTo(SourceRules.NamesNothing);
        await Assert.That(lost.Message).Contains("attic");
    }

    [Test]
    public async Task Modifiers_land_on_the_layout_and_replace_the_ones_it_held()
    {
        var refined = Apply("""
            {"modifiers":[
              {"id":"knoll","op":"mound","rise":9,"mask":{"areas":[{"type":"ellipse","center_x":20, "center_z":20,"radius":6}],"mirror":false}},
              {"id":"flat","op":"level","top":12,"mask":{"areas":[{"type":"board"}],"mirror":true}}]}
            """);

        await Assert.That(refined.Findings.Count).IsEqualTo(0);
        var modifiers = JsonNode.Parse(refined.LayoutJson)!["modifiers"]!.AsArray();
        await Assert.That(modifiers.Select(modifier => modifier!["id"]!.GetValue<string>())).IsEquivalentTo(["knoll", "flat"]);
        await Assert.That(modifiers[0]!["rise"]!.GetValue<double>()).IsEqualTo(9d);
        await Assert.That(modifiers[1]!["mask"]!["areas"]![0]!["type"]!.GetValue<string>()).IsEqualTo("board");
        await Assert.That(JsonNode.Parse(refined.LayoutJson)!.AsObject().ContainsKey("relief")).IsFalse();
    }

    [Test]
    public async Task A_theme_registry_takes_its_first_theme_as_the_default_and_keeps_every_field_it_was_given()
    {
        var refined = Apply("""{"themes":{"heath":{"paint":[{"id":"fill","material":{"kind":"solid","id":2}}],"note":"kept"},"scree":{"paint":[]}}}""");

        var layout = JsonNode.Parse(refined.LayoutJson)!;
        await Assert.That(layout["mapTheme"]!.GetValue<string>()).IsEqualTo("heath");
        await Assert.That(layout["themes"]!["heath"]!["note"]!.GetValue<string>()).IsEqualTo("kept");
    }

    [Test]
    public async Task Point_edits_apply_in_order_and_a_bend_comes_after_them()
    {
        var refined = Apply("""
            {"editShapes":{"moor-12":[{"after":0},{"index":3,"x":44,"z":44},{"remove":1}]},
             "bend":{"crag-20":{"wander":1.5,"step":5,"seed":3}}}
            """);

        var moor = Shape(refined, "moor-12")["vertices"]!.AsArray().Select(point => point!.ToJsonString()).ToList();
        await Assert.That(moor).IsEquivalentTo(["[0,0]", "[40,0]", "[44,44]", "[0,40]"])
            .Because("the insert lands at 1, the move is stated against the ring as it then is, and the remove "
                     + "drops the point the insert added");
        await Assert.That(Shape(refined, "crag-20")["vertices"]!.AsArray().Count).IsGreaterThan(4);
        await Assert.That(Shape(refined, "crag-20").ContainsKey("controls")).IsTrue();
    }

    [Test]
    public async Task A_bend_named_to_one_edge_cuts_into_that_edge_and_no_other()
    {
        var refined = Apply("""
            {"bend":{"crag-20":{"wander":1.5,"step":5,"seed":3,"side":"in","edges":[1]}}}
            """);

        var crag = Shape(refined, "crag-20")["vertices"]!.AsArray()
            .Select(point => (X: point![0]!.GetValue<double>(), Z: point[1]!.GetValue<double>())).ToList();
        await Assert.That(refined.Findings.Count).IsEqualTo(0);
        await Assert.That(crag.Count).IsGreaterThan(4);
        await Assert.That(crag[..2]).IsEquivalentTo([(40.0, 0.0), (60.0, 0.0)]);
        await Assert.That(crag[^2..]).IsEquivalentTo([(60.0, 20.0), (40.0, 20.0)]);
        foreach (var (x, z) in crag[2..^2])
            await Assert.That(x <= 60 && z is > 0 and < 20).IsTrue()
                .Because($"({x}, {z}) is cut into edge 1, from (60, 0) to (60, 20), and pulled inward");
    }

    [Test]
    public async Task A_bend_naming_an_edge_the_outline_does_not_have_is_a_complaint_and_the_rest_lands()
    {
        var refined = Apply("""
            {"themeById":{"moor-12":"heath"},"bend":{"crag-20":{"wander":1.5,"step":5,"seed":3,"edges":[4]}}}
            """);

        var finding = refined.Findings.Single();
        await Assert.That(finding.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(finding.Field).IsEqualTo("bend.crag-20");
        await Assert.That(finding.Message).Contains("edge 4");
        await Assert.That(Shape(refined, "crag-20")["vertices"]!.AsArray().Count).IsEqualTo(4);
        await Assert.That(Shape(refined, "moor-12")["theme"]!.GetValue<string>()).IsEqualTo("heath");
    }

    [Test]
    [Arguments("ridge")]
    [Arguments("lane")]
    public async Task A_bend_of_a_line_keeps_its_two_ends_and_strays_no_farther_than_its_wander(string id)
    {
        var refined = Apply("""
            {"addShapes":[{"id":"ridge","type":"polyline","operation":"add","height":14,"radius":3,"vertices":[[0,20],[40,20]]}],
             "paint":[{"id":"lane","outline":{"type":"polyline","vertices":[[0,20],[40,20]],"radius":2},"material":{"kind":"solid","id":13}}],
             "bend":{"ID":{"wander":3,"step":10,"seed":5}}}
            """.Replace("ID", id));

        await Assert.That(refined.Findings.Count).IsEqualTo(0);
        var drawn = id == "lane"
            ? JsonNode.Parse(refined.LayoutJson)!["paint"]![0]!["outline"]!["vertices"]!.AsArray()
            : Shape(refined, id)["vertices"]!.AsArray();
        var line = drawn.Select(point => (X: point![0]!.GetValue<double>(), Z: point[1]!.GetValue<double>())).ToList();
        await Assert.That(line[0]).IsEqualTo((0.0, 20.0));
        await Assert.That(line[^1]).IsEqualTo((40.0, 20.0));
        await Assert.That(line.Max(point => Math.Abs(point.Z - 20))).IsBetween(1, 3);
    }

    [Test]
    public async Task A_bend_reaches_the_line_of_a_modifier_and_keeps_its_floors()
    {
        var refined = Apply("""
            {"modifiers":[{"id":"way","op":"tunnel","mask":{"areas":[{"type":"polyline","vertices":[[0,20],[20,20,12],[40,20,9]],"radius":3}]}}],
             "editShapes":{"way":[{"index":1,"x":24,"z":20}]},"bend":{"way":{"wander":3,"step":10,"seed":5}}}
            """);

        await Assert.That(refined.Findings.Count).IsEqualTo(0);
        var line = JsonNode.Parse(refined.LayoutJson)!["modifiers"]![0]!["mask"]!["areas"]![0]!["vertices"]!.AsArray()
            .Select(point => point!.AsArray().Select(number => (double)number!).ToArray()).ToList();
        await Assert.That(line.Max(point => Math.Abs(point[1] - 20))).IsBetween(1, 3);
        await Assert.That(line[0]).IsEquivalentTo([0.0, 20.0]);
        await Assert.That(line[^1]).IsEquivalentTo([40.0, 20.0, 9.0]);
        var floor = line.Single(point => point.Length > 2 && point[2] == 12);
        await Assert.That(Math.Abs(floor[0] - 24)).IsLessThan(2);
    }

    [Test]
    [Arguments("\"low\"")]
    [Arguments("null")]
    public async Task A_floor_that_is_no_number_stays_as_it_was_stated(string floor)
    {
        const string way = """{"id":"way","op":"tunnel","mask":{"areas":[{"type":"polyline","vertices":[[0,20],[20,20,FLOOR],[40,20]],"radius":3}]}}""";

        var moved = Apply("""{"modifiers":[WAY],"editShapes":{"way":[{"index":1,"x":24,"z":20}]}}""".Replace("WAY", way).Replace("FLOOR", floor));
        var bent = Apply("""{"modifiers":[WAY],"bend":{"way":{"wander":3,"step":10,"seed":5}}}""".Replace("WAY", way).Replace("FLOOR", floor));

        await Assert.That(Line(moved)[1]!.ToJsonString()).IsEqualTo($"[24,20,{floor}]");
        await Assert.That(Line(bent)[1]!.ToJsonString()).IsEqualTo($"[20,20,{floor}]");
        await Assert.That(bent.Findings.Single().Message).Contains("third entry is no number");

        static JsonArray Line(Refined refined) =>
            JsonNode.Parse(refined.LayoutJson)!["modifiers"]![0]!["mask"]!["areas"]![0]!["vertices"]!.AsArray();
    }

    [Test]
    public async Task A_pull_reaches_the_polygon_of_a_modifier()
    {
        var refined = Apply("""
            {"modifiers":[{"id":"knoll","op":"mound","mask":{"areas":[{"type":"polygon","vertices":[[0,0],[40,0],[40,40],[0,40]]}]}}],
             "editShapes":{"knoll":[{"pulls":{"0":[[0.5,4]]},"fan":false}]}}
            """);

        await Assert.That(refined.Findings.Count).IsEqualTo(0);
        var points = JsonNode.Parse(refined.LayoutJson)!["modifiers"]![0]!["mask"]!["areas"]![0]!["vertices"]!.AsArray();
        await Assert.That(points[1]!.ToJsonString()).IsEqualTo("[20,4]");
        await Assert.That(points.Count).IsEqualTo(5);
    }

    [Test]
    [Arguments("[]")]
    [Arguments("""[{"type":"ellipse","center_x":0,"center_z":0,"radius":5}]""")]
    [Arguments("""[{"type":"polyline","vertices":[[0,0],[9,0]],"radius":2},{"type":"polyline","vertices":[[0,9],[9,9]],"radius":2}]""")]
    public async Task A_bend_of_a_modifier_that_is_not_one_line_is_a_complaint(string areas)
    {
        var refined = Apply("""{"modifiers":[{"id":"way","op":"canyon","mask":{"areas":AREAS}}],"bend":{"way":{"wander":3,"step":10,"seed":5}}}"""
            .Replace("AREAS", areas));

        await Assert.That(refined.Findings.Single().Message).Contains("not one line or one polygon");
    }

    [Test]
    [Arguments("""{"type":"polygon","vertices":[[0,0],[40,0],[40,40],[0,40]]}""", "pool")]
    [Arguments("""{"type":"polyline","vertices":[[0,0],[40,0]],"radius":3}""", "channel")]
    public async Task A_bend_reaches_the_outline_of_a_piece(string drawn, string shape)
    {
        var refined = Apply("""
            {"dressing":{"pieces":[{"kind":"fluid","id":"mere","shape":"SHAPE","seed":1,"outline":DRAWN}]},
             "bend":{"mere":{"wander":1.5,"step":5,"seed":3}}}
            """.Replace("SHAPE", shape).Replace("DRAWN", drawn));

        await Assert.That(refined.Findings.Count).IsEqualTo(0);
        var outline = JsonNode.Parse(refined.LayoutJson)!["dressing"]!["pieces"]![0]!["outline"]!;
        await Assert.That(outline["vertices"]!.AsArray().Count).IsGreaterThan(4);
        if (shape == "pool") await Assert.That(outline["controls"]!.AsObject().Count).IsGreaterThan(0);
    }

    [Test]
    [Arguments("""{"wander":3,"step":10,"side":"in"}""", "side")]
    [Arguments("""{"wander":3,"step":10,"edges":[0]}""", "edges")]
    [Arguments("""{"wander":9,"step":10}""", "wander")]
    [Arguments("""{"wander":3,"step":3}""", "step")]
    public async Task A_bend_of_a_line_that_states_what_no_line_takes_is_a_complaint(string bend, string named)
    {
        var refined = Apply("""
            {"paint":[{"id":"lane","outline":{"type":"polyline","vertices":[[0,20],[40,20]],"radius":2},"material":{"kind":"solid","id":13}}],"bend":{"lane":BEND}}
            """.Replace("BEND", bend));

        await Assert.That(refined.Findings.Single().Message).Contains($"`{named}`");
        await Assert.That(JsonNode.Parse(refined.LayoutJson)!["paint"]![0]!["outline"]!["vertices"]!.AsArray().Count).IsEqualTo(2);
    }

    [Test]
    public async Task An_outline_is_written_as_the_points_of_every_shape_and_piece_carrying_its_id()
    {
        var refined = Apply("""
            {"dressing":{"pieces":[{"kind":"fluid","id":"mere","shape":"pool","seed":1},
                {"kind":"fluid","id":"beck","seed":1,"outline":{"type":"polyline","vertices":[[0,0],[9,0]],"radius":2,"ends":"round"}}]},
             "outlines":{"crag-20":{"at":[50,10],"radius":8,"radiusZ":6,"points":20,"wobble":0.1},
                         "mere":{"at":[10,30],"radius":4,"radiusZ":3,"points":12},
                         "beck":{"at":[10,60],"radius":4,"points":8}}}
            """);

        await Assert.That(refined.Findings.Count).IsEqualTo(0);
        var crag = Shape(refined, "crag-20");
        await Assert.That(crag["type"]!.GetValue<string>()).IsEqualTo("polygon");
        await Assert.That(crag["vertices"]!.AsArray().Count).IsEqualTo(20);
        var layout = JsonNode.Parse(refined.LayoutJson)!;
        await Assert.That(layout["dressing"]!["pieces"]![0]!["outline"]!["vertices"]!.AsArray().Count).IsEqualTo(12);
        var beck = layout["dressing"]!["pieces"]![1]!["outline"]!;
        await Assert.That(beck["vertices"]!.AsArray().Count).IsEqualTo(8);
        await Assert.That($"{beck["type"]} {beck["radius"]} {beck["ends"]}").IsEqualTo("polyline 2 round").Because("a channel stays the line it was");
    }

    [Test]
    [Arguments("""{"paint":[{"id":"lane","material":{"kind":"solid","id":13},LINE}],EDIT}""")]
    [Arguments("""{"dressing":{"pieces":[{"id":"lane","kind":"fluid","seed":1,LINE}]},EDIT}""")]
    public async Task A_point_edit_reaches_a_line_by_its_id_as_it_reaches_a_shape(string stated)
    {
        var refined = Apply(stated
            .Replace("LINE", "\"outline\":{\"type\":\"polyline\",\"vertices\":[[0,0],[20,0]],\"radius\":2}")
            .Replace("EDIT", "\"editShapes\":{\"lane\":[{\"after\":0},{\"index\":2,\"x\":20,\"z\":8}]}"));

        await Assert.That(refined.Findings.Count).IsEqualTo(0);
        var layout = JsonNode.Parse(refined.LayoutJson)!;
        var points = (layout["paint"]?[0] ?? layout["dressing"]!["pieces"]![0])!["outline"]!["vertices"]!.AsArray()
            .Select(point => $"{point![0]},{point[1]}").ToList();
        await Assert.That(points).IsEquivalentTo(new[] { "0,0", "10,0", "20,8" });
    }

    [Test]
    public async Task An_outline_reaching_no_outline_of_its_own_or_nothing_at_all_is_a_complaint()
    {
        var refined = Apply("""
            {"outlines":{"spawn-red":{"at":[5,5],"radius":3},"nowhere":{"at":[0,0],"radius":3}}}
            """);

        await Assert.That(refined.Findings.Count).IsEqualTo(2);
        await Assert.That(refined.Findings.Refuses).IsFalse();
        await Assert.That(refined.Findings.Single(finding => finding.Field == "outlines.spawn-red").Message).Contains("spawn");
        await Assert.That(refined.Findings.Single(finding => finding.Field == "outlines.nowhere").Rule)
            .IsEqualTo(SourceRules.NamesNothing);
        await Assert.That(Room(refined, "spawn-red")["height"]!.GetValue<double>()).IsEqualTo(12)
            .Because("the room is left as it was");
    }

    [Test]
    public async Task An_outline_whose_troughs_reach_its_centre_refuses_the_source()
    {
        var refined = Apply("""{"outlines":{"crag-20":{"at":[50,10],"radius":8,"wobble":1}}}""");

        await Assert.That(refined.Findings.Single().Rule).IsEqualTo(SourceRules.OutlineDrawsNoRing);
        await Assert.That(refined.Findings.Refuses).IsTrue();
    }

    /// <summary>A board whose one island stands on the axis: a rectangle about the centre, and a diamond whose
    /// two points on the x axis are their own images under <c>mirror_z</c>.</summary>
    private const string Axis = """
        {"layers":[{"id":"ground","name":"Ground","base_y":0,"layout":{
           "shapes":[
             {"id":"isle","type":"polygon","operation":"add","height":18,
              "vertices":[[-10,-6],[10,-6],[10,6],[-10,6]]},
             {"id":"tor","type":"polygon","operation":"add","height":22,
              "vertices":[[-8,0],[0,-5],[8,0],[0,5]]}],
           "groups":[{"id":"mid","name":"Mid","shapeIds":["isle","tor"]}]}}]}
        """;

    private static List<string> Ring(Refined refined, string id) =>
        [.. Shape(refined, id)["vertices"]!.AsArray().Select(point => point!.ToJsonString())];

    [Test]
    public async Task A_point_edit_to_a_shape_on_the_axis_is_made_at_every_image()
    {
        var turned = Refinement.Apply("""{"editShapes":{"isle":[{"after":0,"x":0,"z":-9}]}}""", Axis, Intent);
        var mirrored = Refinement.Apply("""{"editShapes":{"isle":[{"after":0,"x":-4,"z":-8}]}}""", Axis, Intent.Replace("rot_180", "mirror_x"));

        await Assert.That(turned.Findings.Count).IsEqualTo(0);
        await Assert.That(Ring(turned, "isle"))
            .IsEquivalentTo(["[-10,-6]", "[0,-9]", "[10,-6]", "[10,6]", "[0,9]", "[-10,6]"]);
        await Assert.That(Ring(mirrored, "isle"))
            .IsEquivalentTo(["[-10,-6]", "[-4,-8]", "[4,-8]", "[10,-6]", "[10,6]", "[-10,6]"])
            .Because("the edge crosses the mirror, so its image is the same edge and both points land on it in order");
    }

    [Test]
    public async Task A_point_edit_stating_fan_false_is_made_alone()
    {
        var refined = Refinement.Apply(
            """{"editShapes":{"isle":[{"after":0,"x":0,"z":-9,"fan":false}]}}""", Axis, Intent);

        await Assert.That(Ring(refined, "isle")).IsEquivalentTo(["[-10,-6]", "[0,-9]", "[10,-6]", "[10,6]", "[-10,6]"]);
    }

    [Test]
    public async Task Moving_a_point_the_symmetry_holds_off_its_line_is_a_complaint_and_the_point_moves()
    {
        var refined = Refinement.Apply("""{"editShapes":{"tor":[{"index":0,"x":-9,"z":2}]}}""", Axis, Intent.Replace("rot_180", "mirror_z"));

        var finding = refined.Findings.Single();
        await Assert.That(finding.Rule).IsEqualTo(SourceRules.EditOffItsAxis);
        await Assert.That(finding.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(Ring(refined, "tor")[0]).IsEqualTo("[-9,2]");
    }

    [Test]
    public async Task A_pull_inserts_points_a_fraction_along_an_edge_moved_across_it()
    {
        var refined = Apply("""{"editShapes":{"moor-12":[{"pulls":{"1":[[0.75,-3],[0.25,2]]}}]}}""");

        await Assert.That(refined.Findings.Count).IsEqualTo(0);
        await Assert.That(Ring(refined, "moor-12"))
            .IsEquivalentTo(["[0,0]", "[40,0]", "[38,10]", "[43,30]", "[40,40]", "[0,40]"], CollectionOrdering.Matching)
            .Because("edge 1 runs from (40, 0) to (40, 40): a quarter along is pulled 2 in and three quarters along "
                     + "is pushed 3 out, and the two land in order along the edge");
    }

    [Test]
    public async Task Pulls_on_several_edges_name_each_edge_on_the_ring_as_the_op_finds_it()
    {
        var refined = Apply("""{"editShapes":{"moor-12":[{"pulls":{"0":[[0.5,1]],"2":[[0.5,1]]}}]}}""");

        await Assert.That(Ring(refined, "moor-12"))
            .IsEquivalentTo(["[0,0]", "[20,1]", "[40,0]", "[40,40]", "[20,39]", "[0,40]"], CollectionOrdering.Matching)
            .Because("edge 2 is the edge the op found at 2, not the one the first pull's point renumbered");
    }

    [Test]
    public async Task A_pull_on_a_shape_on_the_axis_is_made_at_every_image()
    {
        var turned = Refinement.Apply("""{"editShapes":{"isle":[{"pulls":{"0":[[0.25,2]]}}]}}""", Axis, Intent);
        var mirrored = Refinement.Apply("""{"editShapes":{"isle":[{"pulls":{"0":[[0.25,2]]}}]}}""", Axis, Intent.Replace("rot_180", "mirror_x"));
        var alone = Refinement.Apply("""{"editShapes":{"isle":[{"pulls":{"0":[[0.25,2]]},"fan":false}]}}""", Axis, Intent);

        await Assert.That(turned.Findings.Count).IsEqualTo(0);
        await Assert.That(Ring(turned, "isle"))
            .IsEquivalentTo(["[-10,-6]", "[-5,-4]", "[10,-6]", "[10,6]", "[5,4]", "[-10,6]"], CollectionOrdering.Matching);
        await Assert.That(Ring(mirrored, "isle"))
            .IsEquivalentTo(["[-10,-6]", "[-5,-4]", "[5,-4]", "[10,-6]", "[10,6]", "[-10,6]"], CollectionOrdering.Matching)
            .Because("the edge crosses the mirror, so its image is the same edge run the other way: a quarter along "
                     + "becomes three quarters along");
        await Assert.That(Ring(alone, "isle")).IsEquivalentTo(["[-10,-6]", "[-5,-4]", "[10,-6]", "[10,6]", "[-10,6]"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_pull_onto_an_edge_the_ring_lacks_or_off_the_end_of_its_edge_is_a_complaint()
    {
        var missing = Apply("""{"editShapes":{"moor-12":[{"pulls":{"7":[[0.5,1]]}}]}}""");
        var past = Apply("""{"editShapes":{"moor-12":[{"pulls":{"0":[[1.5,1]]}}]}}""");

        foreach (var (refined, said) in new[] { (missing, "7"), (past, "1.5") })
        {
            var finding = refined.Findings.Single();
            await Assert.That(finding.Severity).IsEqualTo(Severity.Complaint);
            await Assert.That(finding.Field).IsEqualTo("editShapes.moor-12[0]");
            await Assert.That(finding.Message).Contains(said);
            await Assert.That(Ring(refined, "moor-12")).IsEquivalentTo(["[0,0]", "[40,0]", "[40,40]", "[0,40]"], CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task A_pull_that_folds_the_ring_is_a_complaint_and_the_ring_stays_as_it_was()
    {
        var refined = Apply("""{"editShapes":{"moor-12":[{"pulls":{"0":[[0.5,55]]}}]}}""");

        await Assert.That(refined.Findings.Single().Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(Ring(refined, "moor-12")).IsEquivalentTo(["[0,0]", "[40,0]", "[40,40]", "[0,40]"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_bend_on_a_shape_on_the_axis_draws_a_coast_that_is_its_own_image()
    {
        var refined = Refinement.Apply(
            """{"bend":{"isle":{"wander":2,"step":3,"seed":7,"side":"both"}}}""", Axis, Intent);

        var ring = Shape(refined, "isle")["vertices"]!.AsArray()
            .Select(point => new[] { point![0]!.GetValue<double>(), point[1]!.GetValue<double>() }).ToList();
        await Assert.That(ring.Count).IsGreaterThan(4);
        await Assert.That(new Fold(FoldMode.Rot180).SelfImage(ring)).IsNotNull();
    }

    [Test]
    public async Task Capture_points_and_generators_stated_once_are_fanned_across_the_board()
    {
        var refined = Apply("""
            {"controlPoints":[{"name":"Bench","anchor":{"x":-42,"y":0,"z":0}},
                              {"name":"Crusher","anchor":{"x":0,"y":0,"z":0}}],
             "spawners":[{"id":"iron","x":10.5,"z":20.5,"height":{"at":9},"drops":[{"material":"iron ingot"}]},
                         {"id":"gold","x":4,"z":4,"height":{"at":9},"drops":[{"material":"gold ingot"}]},
                         {"id":"gold-b","x":-4,"z":-4,"height":{"at":9},"drops":[{"material":"gold ingot"}]}]}
            """);

        var intent = JsonNode.Parse(refined.IntentJson)!;
        var stated = JsonSerializer.Deserialize<MapIntent>(refined.IntentJson, SketchLayout.Json)!;
        var points = SymmetryExpander.Expand(stated).ControlPoints!
            .Select(point => $"{point.Name} ({point.Anchor.X}, {point.Anchor.Z})").ToList();
        await Assert.That(stated.ControlPoints!.Count).IsEqualTo(2);
        await Assert.That(points).IsEquivalentTo(["Bench (-42, 0)", "Crusher (0, 0)", "Bench 2 (41, -1)"])
            .Because("block -42's image about the grid line is block 41, and the centre's pad overlaps its own image");
        var spawners = intent["spawners"]!.AsArray()
            .Select(spawner => $"{spawner!["id"]} ({spawner["x"]}, {spawner["z"]})").ToList();
        await Assert.That(spawners).IsEquivalentTo(
                ["iron (10.5, 20.5)", "gold (4, 4)", "gold-b (-4, -4)", "iron-2 (-10.5, -20.5)"])
            .Because("a generator already standing where an image would go is that image");
    }

    [Test]
    [Arguments("""{"x":1,"z":1}""")]
    [Arguments("""{"after":0,"pulls":{"0":[[0.5,1]]}}""")]
    public async Task An_edit_naming_no_single_index_refuses_the_source(string edit)
    {
        var refined = Apply($$$"""{"editShapes":{"moor-12":[{{{edit}}}]}}""");

        await Assert.That(refined.Findings.Single().Rule).IsEqualTo(SourceRules.EditStatesNoIndex);
        await Assert.That(refined.Findings.Refuses).IsTrue();
    }

    [Test]
    public async Task An_edit_the_board_refuses_is_a_complaint_and_the_rest_still_lands()
    {
        var refined = Apply("""
            {"editShapes":{"spawn-red":[{"remove":0}],"moor-12":[{"index":1,"x":42,"z":0}]}}
            """);

        await Assert.That(refined.Findings.Single().Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(refined.Findings.Single().Field).IsEqualTo("editShapes.spawn-red[0]");
        await Assert.That(Shape(refined, "moor-12")["vertices"]![1]!.ToJsonString()).IsEqualTo("[42,0]");
    }

    [Test]
    public async Task What_the_intent_cannot_be_compiled_to_is_written_onto_it()
    {
        var refined = Apply("""
            {"created":"2026-09-30","authors":["Opus 5",{"name":"rockymine","role":"author"}],
             "scoreLimit":250,"controlPoints":[{"name":"Mill","capture":{"min_x":0,"min_z":0,"max_x":4,"max_z":4}}]}
            """);

        var intent = JsonNode.Parse(refined.IntentJson)!;
        await Assert.That(intent["meta"]!["created"]!.GetValue<string>()).IsEqualTo("2026-09-30");
        await Assert.That(intent["meta"]!["name"]!.GetValue<string>()).IsEqualTo("Weirgate");
        await Assert.That(intent["meta"]!["authors"]![0]!["name"]!.GetValue<string>()).IsEqualTo("Opus 5");
        await Assert.That(intent["meta"]!["authors"]![1]!["role"]!.GetValue<string>()).IsEqualTo("author");
        await Assert.That(intent["scoreLimit"]!.GetValue<int>()).IsEqualTo(250);
        await Assert.That(intent["controlPoints"]!.AsArray().Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_material_named_once_is_copied_wherever_it_is_used_with_what_is_stated_beside_it()
    {
        var refined = Apply("""
            {"materials":{"strata":{"kind":"banded","bands":[{"id":24,"thickness":2}]}},
             "themes":{"heath":{"paint":[{"id":"fill","material":{"use":"strata"}},{"id":"wall","material":{"use":"strata","seed":9}}]}}}
            """);

        var layout = JsonNode.Parse(refined.LayoutJson)!;
        var (fill, wall) = (layout["themes"]!["heath"]!["paint"]![0]!["material"]!, layout["themes"]!["heath"]!["paint"]![1]!["material"]!);
        await Assert.That(fill["kind"]!.GetValue<string>()).IsEqualTo("banded");
        await Assert.That(wall["kind"]!.GetValue<string>()).IsEqualTo("banded");
        await Assert.That(wall["seed"]!.GetValue<int>()).IsEqualTo(9)
            .Because("a field stated beside a name is laid over the copy");
        await Assert.That(fill.AsObject().ContainsKey("seed")).IsFalse()
            .Because("each use is its own copy");
        await Assert.That(layout.AsObject().ContainsKey("materials")).IsFalse();
        await Assert.That(refined.Findings).IsEmpty();
    }

    [Test]
    public async Task A_material_used_by_a_name_the_registry_does_not_state_refuses_the_source()
    {
        var refined = Apply("""{"materials":{"strata":{"kind":"solid","id":1}},"themes":{"heath":{"paint":[{"id":"fill","material":{"use":"sand"}}]}}}""");

        var finding = refined.Findings.Single();
        await Assert.That(finding.Rule).IsEqualTo(SourceRules.UsesNoMaterial);
        await Assert.That(finding.Refuses).IsTrue();
        await Assert.That(finding.Message).Contains("names the material 'sand', which is not one of strata");
        await Assert.That(refined.LayoutJson).IsEqualTo(Layout).Because("a refused source changes nothing");
    }

    [Test]
    public async Task An_empty_refinement_leaves_both_documents_as_they_were()
    {
        var refined = Apply("{}");

        await Assert.That(JsonNode.DeepEquals(JsonNode.Parse(refined.LayoutJson), JsonNode.Parse(Layout))).IsTrue();
        await Assert.That(JsonNode.DeepEquals(JsonNode.Parse(refined.IntentJson), JsonNode.Parse(Intent))).IsTrue();
        await Assert.That(refined.Findings).IsEmpty();
    }

    [Test]
    public async Task A_line_takes_no_pulls()
    {
        const string line = """
            {"layers":[{"id":"ground","layout":{"shapes":[{"id":"ridge","type":"polyline","operation":"add","radius":3,"vertices":[[0,20],[40,20]]}],"groups":[]}}]}
            """;
        var pulled = SketchGeometryEdit.PullShape(line, "ridge", new Dictionary<int, IReadOnlyList<PgmStudio.Geom.RingPull.Pull>> { [0] = [new(0.5, 2)] });

        await Assert.That(pulled.Refusal?.Field).IsEqualTo("pulls");
    }
}
