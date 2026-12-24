using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>A caller that holds a layout as text reads its layers and shapes, and learns what the text states wrongly.</summary>
public sealed class LayoutTextTests
{
    private const string TwoLayers = """
        {"layers":[
          {"layout":{"shapes":[{"id":"land","type":"rectangle"}]}},
          {"id":"roof","layout":{"shapes":[{"id":"tiles","type":"polygon","vertices":[[0,0],[4,0],[4,4]]}]}}]}
        """;

    [Test]
    public async Task Layers_come_in_draw_order_and_each_has_an_id()
    {
        await Assert.That(LayoutText.Layers(TwoLayers).Select(layer => layer.Id!)).IsEquivalentTo(["layer0", "roof"]);
        foreach (var none in new[] { null, "{}", "not a layout" })
            await Assert.That(LayoutText.Layers(none)).IsEmpty();
    }

    [Test]
    public async Task A_shape_is_found_on_whichever_layer_it_is_drawn()
    {
        await Assert.That(LayoutText.Shape(TwoLayers, "tiles")!.Vertices!.Length).IsEqualTo(3);
        await Assert.That(LayoutText.Shape(TwoLayers, "nowhere")).IsNull();
    }

    [Test]
    public async Task Each_layer_answers_the_course_its_ground_starts_at()
    {
        var floors = LayoutText.Floors("""{"layers":[{"id":"ground"},{"id":"deck","base_y":14}]}""");
        await Assert.That(floors["ground"]).IsEqualTo(0);
        await Assert.That(floors["deck"]).IsEqualTo(14);
        await Assert.That(LayoutText.Floors("not a layout").Count).IsEqualTo(0);
    }

    [Test]
    public async Task The_stated_biome_is_answered_as_it_is_written()
    {
        await Assert.That(LayoutText.Biome("""{"biome":{"kind":"solid"}}""")).IsEqualTo("""{"kind":"solid"}""");
        foreach (var none in new[] { null, "{}", """{"biome":null}""", "not a layout" })
            await Assert.That(LayoutText.Biome(none)).IsNull();
    }

    [Test]
    public async Task A_blank_layout_is_one_empty_ground_layer_framed_only_where_a_width_is_stated()
    {
        var framed = SketchLayout.Parse(LayoutText.Blank(40, 20))!;
        await Assert.That(framed.Setup!.Bbox!.MinX).IsEqualTo(-20);
        await Assert.That(framed.Setup!.Bbox!.MaxZ).IsEqualTo(10);

        var bare = SketchLayout.Parse(LayoutText.Blank(null, 20))!;
        await Assert.That(bare.Setup).IsNull();
        await Assert.That(bare.Layers!.Single().Id).IsEqualTo(LayoutText.GroundId);
        await Assert.That(bare.Layers!.Single().Shapes).IsEmpty();
    }

    [Test]
    public async Task What_the_text_states_wrongly_is_named_by_its_path()
    {
        await Assert.That(LayoutText.Unreadable(TwoLayers, "layout")).IsNull();
        var fault = LayoutText.Unreadable("""{"layers":[{"base_y":"high"}]}""", "layout")!;
        await Assert.That(fault.Rule).IsEqualTo(RequestRules.Unreadable);
        await Assert.That(fault.Field!).Contains("base_y");

        await Assert.That(UnreadFields.OfLayout("""{"layers":[{"heigth":3}]}""")).IsEquivalentTo(["layers[0].heigth"]);
        await Assert.That(UnreadFields.OfLayout("not a layout")).IsEmpty();
    }

    [Test]
    public async Task The_symmetry_is_read_off_the_tree_and_is_none_where_none_is_stated()
    {
        var stated = System.Text.Json.Nodes.JsonNode.Parse("""{"symmetry":{"mode":"mirror_x","centerX":4}}""")!.AsObject();

        await Assert.That(LayoutText.Symmetry(stated)).IsEqualTo(new Geom.Fold(Geom.FoldMode.MirrorX, 4));
        await Assert.That(LayoutText.Symmetry([])).IsEqualTo(Geom.Fold.None);
    }
}
