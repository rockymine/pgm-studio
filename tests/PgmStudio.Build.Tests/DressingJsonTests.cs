using PgmStudio.Build.Reading;
using PgmStudio.Build.Brushes;
using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Build.Lay;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>
/// The dressing document's serialization: a parse failure anywhere in the document has to surface,
/// naming the prop and the field, rather than being read as though the map carried no props at all. Every
/// "throws" assertion below is an invariant: each of these inputs would
/// otherwise silently produce <see cref="DressingDoc.Empty"/> (or, for a bare prop, <c>null</c>) and a 200 export.
/// </summary>
public sealed class DressingJsonTests
{
    // ── the shapes that still read as "nothing placed" ────────────────────────────────────────────────
    private static StatedOutline Line(params double[][] points) => new() { Type = OutlineKinds.Polyline, Vertices = points, Radius = 3 };

    private static StatedOutline Line(string ends, params double[][] points) => new() { Type = OutlineKinds.Polyline, Vertices = points, Radius = 3, Ends = ends };

    [Test]
    public async Task A_dressing_names_the_fields_it_does_not_have_and_none_of_a_height()
    {
        DressingJson.Deserialize("""{"props":[{"kind":"cloud","id":"c","seed":1,"x":2,"z":3,"height":{"at":40},"routee":1}]}""", out var unread);

        await Assert.That(unread).IsEquivalentTo(new[] { "props[0].routee" });
    }

    [Test]
    public async Task An_empty_document_reads_as_no_props_rather_than_a_fault()
    {
        // A map that never opened the phase carries no `props` key at all — that is not malformed, it is
        // the phase's own empty state, and it must not be confused with a document that tried to say
        // something and failed.
        await Assert.That(DressingJson.Deserialize("{}").Props).IsEmpty();
    }

    [Test]
    public async Task A_document_of_every_kind_round_trips()
    {
        var json = DressingJson.Serialize(new DressingDoc
        {
            Props =
            [
                new FluidProp { Id = "w", Outline = Line([0, 0], [10, 10]) },
                new TreeProp { Id = "t", Seed = 3, X = 1, Z = 1 },
                new BoulderProp { Id = "b", Seed = 4, X = 2, Z = 2 },
                new FloraProp { Id = "f", Seed = 5, Outline = new() { Type = OutlineKinds.Polygon, Vertices = [[0, 0], [10, 0], [10, 10]] } },
                new HouseProp { Id = "h", Seed = 6, Wings = [new AuthoredWing([[0, 0], [5, 5]])] },
            ],
        });

        var back = DressingJson.Deserialize(json);
        await Assert.That(DressingJson.Serialize(back)).IsEqualTo(json);
    }

    [Test]
    public async Task A_lines_ends_are_written_only_when_round()
    {
        var square = DressingJson.Serialize(new DressingDoc { Props = [new FluidProp { Id = "p", Outline = Line([0, 0], [10, 0]) }] });
        await Assert.That(square).DoesNotContain("ends");

        var json = DressingJson.Serialize(new DressingDoc
        {
            Props = [new FluidProp { Id = "f", Outline = Line("round", [0, 4], [10, 4]) }],
        });
        await Assert.That(json).Contains("\"ends\":\"round\"");
        var back = DressingJson.Deserialize(json).Props;
        await Assert.That(((FluidProp)back[0]).Outline!.Ends).IsEqualTo("round");
    }

    // ── the first-key constraint ────────────────────────────────────────────────────────────────
    /// <summary>A stated recipe reads back as it was written, and one spread on its placement is named by its label
    /// and its number of blocks.</summary>
    [Test]
    public async Task A_stated_recipe_round_trips_with_its_label_its_parts_its_builder_and_its_cut()
    {
        var doc = new DressingDoc
        {
            Props = [new RecipeProp { Id = "t", Seed = 3, X = 1, Z = 1, StyleKey = "cut", Style = Cut }],
            Styles = { ["cut"] = Cut },
        };
        var json = DressingJson.Serialize(doc);
        await Assert.That(json).Contains("""{"kind":"recipe","label":"tree","builder":"rockymine","cut":{"world":"showcase","x":8,"y":1,"z":-493,"at":null},"parts":[{"name":"foot","blocks":[[0,0,0,17,12]]},{"name":"crown","blocks":[[0,1,0,18,4]]}]}""");
        var tree = (RecipeProp)DressingJson.Deserialize(json).Props[0];
        await Assert.That((tree.StyleKey, tree.Style.Label, tree.Style.Builder, tree.Style.Cut)).IsEqualTo(("cut", PieceKinds.Tree, "rockymine", Cut.Cut));
        await Assert.That(tree.Style.Parts.Select(part => part.Name)).IsEquivalentTo([StampParts.Foot, StampParts.Crown]);
        await Assert.That(tree.Style.Blocks).IsEquivalentTo(Cut.Blocks);

        await Assert.That(DressingJson.SerializeStyle(Cut with { Builder = null, Cut = null })).DoesNotContain("builder").And.DoesNotContain("cut");
        var inline = DressingJson.Deserialize("""
            {"props":[{"kind":"recipe","id":"t","x":1,"z":1,"seed":3,"label":"object","parts":[{"name":"body","blocks":[[0,0,0,5,0],[0,1,0,85,0]]}]}]}
            """);
        await Assert.That(((RecipeProp)inline.Props[0]).StyleKey).IsEqualTo("object-2");
        await Assert.That(DressingJson.Serialize(inline)).DoesNotContain("mirrors");
        await Assert.That(((RecipeProp)DressingJson.Deserialize("""{"props":[{"kind":"recipe","id":"t","x":1,"z":1,"mirrors":false,"label":"object","parts":[]}]}""").Props[0]).Mirrors!.Value).IsFalse();
    }

    private static readonly RecipeStyle Cut = RecipeStyle.TreeOf([[0, 0, 0, 17, 12], [0, 1, 0, 18, 4]], "rockymine", new WorldCut("showcase", 8, 1, -493));

    [Test]
    [Arguments("""{"kind":"recipe","label":"cloud","parts":[]}""", "label", "is 'cloud', not one of house, tree, boulder, object")]
    [Arguments("""{"kind":"recipe","parts":[{"blocks":[[0,0,0,5,0]]}]}""", "parts[0]", "states no name or no blocks")]
    [Arguments("""{"kind":"recipe","parts":[{"name":"body"}]}""", "parts[0]", "states no name or no blocks")]
    [Arguments("""{"kind":"recipe","parts":[{"name":"wing","blocks":[]},{"name":"wing","blocks":[]}]}""", "parts", "states the part 'wing' twice")]
    [Arguments("""{"kind":"recipe","parts":[{"name":"hull","blocks":[[0,0,0,5,0],[1,2,3,5,0]]},{"name":"mast","blocks":[[1,2,3,17,0]]}]}""", "parts", "states the block at (1, 2, 3) twice")]
    [Arguments("""{"kind":"tree","form":"copied","body":[[0,0,0,17,0]]}""", "form", null)]
    [Arguments("""{"kind":"tree","body":[[0,0,0,17,0]]}""", "body", null)]
    public async Task A_recipe_that_cannot_be_built_is_refused_at_the_field_that_is_wrong(string style, string field, string? detail)
    {
        var refused = Assert.Throws<DressingParseException>(() => DressingJson.Deserialize("{\"props\":[],\"styles\":{\"cart\":" + style + "}}"));

        await Assert.That(refused!.Field).IsEqualTo(field);
        await Assert.That(refused.Message).Contains("recipe 'cart'").And.Contains(detail ?? "");
    }

    [Test]
    [Arguments("""{"over":3}""", null)]
    [Arguments("""{"at":40}""", 40)]
    public async Task A_stated_recipe_takes_a_height_over_the_ground_or_a_course(string height, int? course)
    {
        var doc = DressingJson.Deserialize(Placed("cart", height));
        await Assert.That(((RecipeProp)doc.Props[0]).Course).IsEqualTo(course);
    }

    [Test]
    [Arguments("cart", """{"at":0}""")]
    [Arguments("cart", """{"at":256}""")]
    [Arguments("oak", """{"over":3}""")]
    [Arguments("oak", """{"at":40}""")]
    public async Task A_height_the_placement_cannot_take_is_refused(string style, string height)
    {
        var refused = Assert.Throws<DressingParseException>(() => DressingJson.Deserialize(Placed(style, height)));
        await Assert.That(refused!.Field).IsEqualTo("height");
    }

    private static string Placed(string style, string height) => $$$"""
        {"props":[{"kind":"{{{(style == "oak" ? "tree" : "recipe")}}}","id":"p","x":4,"z":-6,"seed":1,"style":"{{{style}}}","height":{{{height}}} }],
         "styles":{"cart":{"kind":"recipe","parts":[{"name":"body","blocks":[[0,0,0,5,0]]}]},"oak":{"kind":"tree","species":"oak","height":12} } }
        """;

    [Test]
    public async Task A_props_kind_reads_regardless_of_where_it_falls_in_the_object()
    {
        // `kind` last rather than first — a hand-edited or LLM-authored document has no reason to prefer one
        // key order over another, so the reader must not either.
        var doc = DressingJson.Deserialize(
            """{"props":[{"id":"p1","seed":1,"x":0,"z":0,"kind":"tree"}]}""");
        await Assert.That(doc.Props.Count).IsEqualTo(1);
        await Assert.That(doc.Props[0]).IsTypeOf<TreeProp>();
    }

    [Test]
    public async Task A_nested_materials_kind_also_reads_out_of_order()
    {
        var doc = DressingJson.Deserialize(
            """{"props":[{"id":"p1","kind":"boulder","style":"rock"}],"styles":{"rock":{"rock":{"id":13,"data":0,"kind":"solid"},"kind":"boulder"}}}""");
        await Assert.That(((BoulderProp)doc.Props[0]).Style.Rock).IsEqualTo((TerrainMaterial)new SolidMaterial(13));
    }

    // ── the house upgrade ───────────────────────────────────────────────────────────────────────
    [Test]
    public async Task A_stored_house_with_two_corners_reads_as_one_wing()
    {
        // A stored building of two corners is one wing: a document a map already carries — or one
        // written by hand with two corners — still has to build the same house.
        var doc = DressingJson.Deserialize(
            """{"props":[{"kind":"house","id":"h1","seed":1,"points":[[0,0],[10,6]]}]}""");
        var house = (HouseProp)doc.Props[0];

        await Assert.That(house.Wings.Count).IsEqualTo(1);
        var plan = house.Plan();
        await Assert.That(plan).IsNotNull();
        await Assert.That(plan!.Bounds).IsEqualTo(ColumnRect.FromSize(0, 0, 11, 7));
    }

    /// <summary>
    /// <b>A wing that was a bare corner pair still builds the same house.</b> Every wing in every stored
    /// document was two corners and nothing else, which meant "wear the building's own everything" — and that
    /// is exactly what an entry stating nothing means now, so the upgrade is the corner pair moved under a
    /// key rather than any change to what it builds.
    /// </summary>
    [Test]
    public async Task A_wing_that_states_nothing_reads_as_a_wing_that_states_nothing()
    {
        var doc = DressingJson.Deserialize(
            """{"props":[{"kind":"house","id":"h1","seed":1,"wings":[[[0,0],[10,6]],[[0,7],[5,13]]]}]}""");
        var house = (HouseProp)doc.Props[0];

        await Assert.That(house.Wings.Count).IsEqualTo(2);
        await Assert.That(house.Wings[0].Spec).IsEqualTo(default(WingSpec));
        await Assert.That(house.Check()).IsEmpty();

        var plan = house.Plan()!;
        await Assert.That(plan.Wings[1].Projects).IsFalse();
        await Assert.That(plan.Wings[1].Ridge).IsNull();
    }

    /// <summary>
    /// <b>What a wing states reaches the building it raises.</b> The six are the whole of what a wing can say
    /// about itself apart from where it stands, and a document that held only two corners
    /// could state none of them, so every authored building marched and the second gable was unreachable.
    /// </summary>
    [Test]
    public async Task A_wing_states_its_own_storeys_roof_ridge_and_joint()
    {
        var doc = DressingJson.Deserialize(
            """
            {"props":[{"kind":"house","id":"h1","seed":1,"wings":[
              {"corners":[[0,6],[9,10]]},
              {"corners":[[0,0],[4,5]],"spec":{"storeysHigh":2,"form":"Hip","pitch":2,"roofSlab":44,
                                               "ridge":"AlongZ","projects":true}}
            ]}]}
            """);
        var wing = ((HouseProp)doc.Props[0]).Plan()!.Wings[1];

        await Assert.That((wing.Spec.StoreysHigh, wing.Spec.Pitch, wing.Spec.RoofSlab)).IsEqualTo((2, 2, (int?)44));
        await Assert.That((wing.Spec.Form, wing.Ridge, wing.Spec.Projects))
            .IsEqualTo(((RoofForm?)RoofForm.Hip, (RidgeAxis?)RidgeAxis.AlongZ, true));

        // And the round trip is the document: what is written is what reads back.
        var again = (HouseProp)DressingJson.Deserialize(DressingJson.Serialize(doc)).Props[0];
        await Assert.That(again.Wings[1].Spec).IsEqualTo(((HouseProp)doc.Props[0]).Wings[1].Spec);
    }

    /// <summary>
    /// <b>A style is snapshotted in two places, so it is read forward in both.</b> A house prop carries a
    /// whole style, and a style read straight off a stored document rather than through its own upgrade keeps
    /// whatever fields the record still happens to name and silently drops the rest — a building that quietly
    /// stops looking like itself, which is the one failure a snapshot's upgrade exists to prevent.
    /// </summary>
    [Test]
    public async Task A_house_props_style_is_read_forward_the_way_a_standalone_one_is()
    {
        var doc = DressingJson.Deserialize(
            """
            {"props":[{"kind":"house","id":"h1","seed":1,"wings":[[[0,0],[10,6]]],
              "style":{"overhang":2,"form":"hip","roof":{"kind":"solid","id":98,"data":0},
                       "sill":{"kind":"solid","id":4,"data":0}}}]}
            """);
        var style = ((HouseProp)doc.Props[0]).Style;

        await Assert.That(style.Roof.Overhang).IsEqualTo(2);
        await Assert.That(style.Roof.Form).IsEqualTo(RoofForm.Hip);
        await Assert.That(style.Roof.Body).IsEqualTo((TerrainMaterial)new SolidMaterial(98));
        await Assert.That(style.Foundation.Footing).IsEqualTo((TerrainMaterial?)new SolidMaterial(Blocks.Cobblestone));
    }

    // ── enum case ───────────────────────────────────────────────────────────────────────────────
    [Test]
    public async Task An_enum_value_reads_in_any_case_the_converter_is_given()
    {
        // The corpus this bug was found against writes `style`/`form` in the raw C# member spelling
        // (PascalCase) rather than the documented camelCase wire form. The converter tolerates either, so
        // this is not a fault the parser has to refuse — only the documentation had to settle on one case.
        var doc = DressingJson.Deserialize(
            """{"props":[{"kind":"fluid","id":"w1","seed":1,"outline":{"type":"polyline","vertices":[[0,0],[1,1]],"radius":2},"fluid":"Lava"}]}""");
        await Assert.That(((FluidProp)doc.Props[0]).Fluid).IsEqualTo(Fluid.Lava);
    }

    // ── the rough edge of a fluid ──────────────────────────────────────────────

    private const string Bow = """ "type":"polyline","vertices":[[0,0],[30,9]],"radius":3 """, Pond = """ "type":"ellipse","center_x":0,"center_z":0,"radius":9 """;

    private static string Drawn(string kind, string outline) => "{\"props\":[{\"kind\":" + kind + ",\"id\":\"beck\",\"outline\":{" + outline + "}}]}";

    [Test]
    [Arguments("\"fluid\"", Bow)]
    [Arguments("\"fluid\",\"shape\":\"pool\"", Pond)]
    [Arguments("\"fluid\",\"shape\":\"basin\",\"level\":8", Pond)]
    public async Task Every_fluid_states_its_rough_edge_in_its_outline(string kind, string outline)
    {
        FluidProp Read(string rough) => (FluidProp)DressingJson.Deserialize(Drawn(kind, outline + rough)).Props[0];

        await Assert.That(Read(""","rough":{"cell":2.5,"share":0.3,"seed":4}""").Outline!.Rough!.Cell).IsEqualTo(2.5);
        await Assert.That(Read(""","rough":null""").Outline!.Rough).IsNull();
        foreach (var (rough, field) in new[] { ("\"cell\":1.5,\"share\":0.3", "cell"), ("\"cell\":2,\"share\":0.6", "share"), ("\"cell\":5", "share"), ("\"share\":0.2", "cell") })
        {
            var refused = Assert.Throws<DressingParseException>(() => Read(",\"rough\":{" + rough + "}"));
            await Assert.That(refused.Field).IsEqualTo($"outline.rough.{field}");
        }
    }

    [Test]
    [Arguments("form", "\"stream\"")]
    [Arguments("edge", "0.8")]
    [Arguments("rough", "{\"cell\":5,\"share\":0.2}")]
    public async Task A_fluid_has_no_words_for_its_edge_beside_its_outline(string field, string value)
    {
        DressingJson.Deserialize("{\"props\":[{\"kind\":\"fluid\",\"id\":\"beck\",\"" + field + "\":" + value + ",\"outline\":{" + Bow + "}}]}", out var unread);
        await Assert.That(unread.Single()).EndsWith(field);
    }

    [Test]
    [Arguments("pool", "-4", true)]
    [Arguments("pool", "0", false)]
    [Arguments("pool", "null", false)]
    [Arguments("channel", "2", true)]
    [Arguments("basin", "2", true)]
    public async Task Only_a_pool_states_its_shallows_from_0_blocks(string shape, string shallows, bool refused)
    {
        var json = Drawn("\"fluid\",\"level\":8,\"shape\":\"" + shape + "\",\"shallows\":" + shallows, shape == "channel" ? Bow : Pond);

        if (refused) await Assert.That(Assert.Throws<DressingParseException>(() => DressingJson.Deserialize(json)).Field).IsEqualTo("shallows");
        else await Assert.That(DressingJson.Deserialize(json).Props.Count).IsEqualTo(1);
    }

    /// <summary>The roll of a rough shore stands in its <c>rough</c>, so one beside it is said to be unread.</summary>
    [Test]
    public async Task A_seed_beside_the_outline_of_a_fluid_is_unread()
    {
        DressingJson.Deserialize(Drawn("\"fluid\",\"shape\":\"pool\",\"seed\":4", Pond), out var ofWater);
        DressingJson.Deserialize(Drawn("\"flora\",\"seed\":4", Pond), out var ofCover);

        await Assert.That(ofWater).IsEquivalentTo(["props[0].seed"]);
        await Assert.That(ofCover).IsEmpty();
    }

    [Test]
    public async Task Ground_cover_takes_no_rough_edge()
    {
        var refused = Assert.Throws<DressingParseException>(() => DressingJson.Deserialize(Drawn("\"flora\"", Pond + ""","rough":{"cell":5,"share":0.2}""")));
        await Assert.That(refused.Field).IsEqualTo("outline.rough");
    }

    // ── what still has to refuse ───────────────────────────────────────────────────────────────────────

    /// <summary>A house recipe's shell is a style snapshot, so a part it states as null where the record cannot
    /// hold one is refused by its path. Read past, the null reaches the style gate and the stamper as a
    /// dereference.</summary>
    [Test]
    [Arguments("""{"props":[{"kind":"house","id":"h1","seed":1,"wings":[[[0,0],[6,6]]],"style":"bothy"}],"styles":{"bothy":{"kind":"house","shell":{"beams":null}}}}""")]
    [Arguments("""{"props":[{"kind":"house","id":"h1","seed":1,"wings":[[[0,0],[6,6]]],"style":{"beams":null}}]}""")]
    public async Task A_house_recipe_stating_beams_as_null_is_refused_by_its_path(string json)
    {
        var ex = Assert.Throws<DressingParseException>(() => DressingJson.Deserialize(json));

        await Assert.That(ex!.Field).IsEqualTo("shell.beams");
        await Assert.That(ex.Message).EndsWith("is stated as null");
    }

    /// <summary>The walk is the style reader's own, so a part nested inside another is named by its whole
    /// path under the recipe.</summary>
    [Test]
    public async Task A_recipe_stating_a_nested_part_as_null_is_refused_by_its_path()
    {
        var ex = Assert.Throws<DressingParseException>(() => DressingJson.Deserialize(
            """{"props":[],"styles":{"b":{"kind":"house","shell":{"roof":{"gableWindows":null}}}}}"""));

        await Assert.That(ex!.Field).IsEqualTo("shell.roof.gableWindows");
    }

    [Test]
    public async Task A_tree_turned_off_a_quarter_is_refused_and_a_quarter_turn_reads()
    {
        const string Styles = "\"styles\":{\"oak\":{\"kind\":\"tree\",\"species\":\"oak\",\"height\":8}}";
        var ex = Assert.Throws<DressingParseException>(() => DressingJson.Deserialize(
            $$"""{"props":[{"kind":"tree","id":"t","x":0,"z":0,"style":"oak","turn":45}],{{Styles}}}"""));
        await Assert.That(ex!.Field).IsEqualTo("turn");

        var doc = DressingJson.Deserialize($$"""{"props":[{"kind":"tree","id":"t","x":0,"z":0,"style":"oak","turn":270}],{{Styles}}}""");
        await Assert.That(((TreeProp)doc.Props[0]).Turn).IsEqualTo(270);
    }

    [Test]
    public async Task An_unknown_kind_names_the_prop_and_lists_the_kinds_it_could_have_been()
    {
        var ex = Assert.Throws<DressingParseException>(() =>
            DressingJson.Deserialize("""{"props":[{"kind":"tren","id":"d7","seed":1,"x":0,"z":0}]}"""));

        await Assert.That(ex.Subject).Contains("d7");
        await Assert.That(ex.Field).IsEqualTo("kind");
        await Assert.That(ex.Message).Contains("tren");
        await Assert.That(ex.Message).Contains("fluid");   // one of the known prop kinds
    }

    [Test]
    public async Task A_missing_kind_is_named_as_missing_rather_than_as_a_generic_parse_failure()
    {
        var ex = Assert.Throws<DressingParseException>(() =>
            DressingJson.Deserialize("""{"props":[{"id":"d8","seed":1,"x":0,"z":0}]}"""));

        await Assert.That(ex.Field).IsEqualTo("kind");
        await Assert.That(ex.Message).Contains("d8");
    }

    [Test]
    public async Task A_recipe_material_with_no_kind_is_named_by_its_field_rather_than_failing_the_studio()
    {
        // A storey's deck is a material, and a band stack written in its place names no kind: the codec's
        // NotSupportedException, which is the document's fault and has to leave here as one.
        var ex = Assert.Throws<DressingParseException>(() => DressingJson.Deserialize(
            """{"styles":{"lookout":{"kind":"house","shell":{"storeys":[{"clear":3,"deck":{"stack":{"bands":[]},"extent":1}}]}}},"props":[]}"""));

        await Assert.That(ex.Subject).Contains("lookout");
        await Assert.That(ex.Field ?? "").Contains("deck");
        await Assert.That(ex.Message).DoesNotContain("System.Text.Json");
    }

    /// <summary>A basin is its fluid filled to a level and has no line of its own to fall back on, so one
    /// stating none is refused by the field it left out.</summary>
    [Test]
    public async Task A_basin_stating_no_level_is_refused_by_that_field()
    {
        var ex = Assert.Throws<DressingParseException>(() => DressingJson.Deserialize(
            """{"props":[{"kind":"fluid","id":"wash","shape":"basin","outline":{"type":"polygon","vertices":[[0,0],[10,0],[10,10]]}}]}"""));

        await Assert.That(ex!.Subject).Contains("wash");
        await Assert.That(ex.Field).IsEqualTo("level");
    }

    [Test]
    [Arguments("""{"kind":"flora","id":"d9"}""", "outline")]
    [Arguments("""{"kind":"flora","id":"d9","points":[[0,0],[9,0],[9,9]]}""", "outline")]
    [Arguments("""{"kind":"flora","id":"d9","outline":{"type":"polyline","vertices":[[0,0],[9,0]],"radius":2}}""", "outline.type")]
    [Arguments("""{"kind":"flora","id":"d9","outline":{"type":"polygon","vertices":[[0,0],[9,0]]}}""", "outline.vertices")]
    [Arguments("""{"kind":"flora","id":"d9","outline":{"type":"polygon","vertices":[[0,0],[1e999,0],[9,9]]}}""", "outline.vertices")]
    [Arguments("""{"kind":"flora","id":"d9","outline":{"type":"polygon","vertices":[[0,0],[9,0,4],[9,9]]}}""", "outline.vertices")]
    [Arguments("""{"kind":"fluid","id":"d9","shape":"pool","outline":{"type":"ellipse","center_x":4,"center_z":4}}""", "outline.radius")]
    [Arguments("""{"kind":"fluid","id":"d9","shape":"pool","outline":{"type":"point","vertices":[[4,4]]}}""", "outline.type")]
    [Arguments("""{"kind":"fluid","id":"d9","shape":"pool","points":[[0,0],[9,0],[9,9]]}""", "outline")]
    [Arguments("""{"kind":"fluid","id":"d9","points":[[0,0],[9,0]],"radius":3}""", "outline")]
    [Arguments("""{"kind":"fluid","id":"d9","outline":{"type":"polyline","vertices":[[0,0],[9,0]]}}""", "outline.radius")]
    [Arguments("""{"kind":"fluid","id":"d9","shape":"basin","level":9,"outline":{"type":"polyline","vertices":[[0,0],[9,0]],"radius":2}}""", "outline.type")]
    [Arguments("""{"kind":"fluid","id":"d9","shape":"basin","level":9}""", "outline")]
    [Arguments("""{"kind":"fluid","id":"d9","outline":{"type":"rectangle","min_x":0,"min_z":0,"max_x":9,"max_z":9}}""", "outline.type")]
    public async Task An_area_without_an_outline_it_can_be_drawn_with_is_refused_by_the_field(string prop, string field)
    {
        var ex = Assert.Throws<DressingParseException>(() => DressingJson.Deserialize($$"""{"props":[{{prop}}]}"""));

        await Assert.That(ex.Field).IsEqualTo(field);
        await Assert.That(ex.Subject).Contains("d9");
        await Assert.That(ex.Message).Contains("d9");
        await Assert.That(ex.Finding.Rule).IsEqualTo(DressingRules.UnreadableField);
    }

    [Test]
    public async Task An_outline_is_written_with_the_fields_it_states()
    {
        var written = DressingJson.SerializeProp(new FluidProp { Id = "pond", Shape = FluidShape.Pool, Outline = new() { Type = OutlineKinds.Ellipse, CenterX = 4, CenterZ = 5, Radius = 3 } });

        await Assert.That(written).Contains("""
            "outline":{"center_x":4,"center_z":5,"radius":3,"type":"ellipse"}
            """.Trim());
    }

    [Test]
    public async Task A_malformed_field_names_the_prop_and_the_field_rather_than_the_raw_codec_text()
    {
        var ex = Assert.Throws<DressingParseException>(() =>
            DressingJson.Deserialize(
                """{"props":[{"kind":"fluid","id":"d9","seed":1,"outline":{"type":"polyline","vertices":[[0,0],[1,1]],"radius":2},"depth":"deep"}]}"""));

        await Assert.That(ex.Subject).Contains("d9");
        await Assert.That(ex.Field).IsEqualTo("depth");
        await Assert.That(ex.Message).DoesNotContain("System.Text.Json");   // no raw codec noise
    }

    [Test]
    public async Task One_bad_prop_costs_the_whole_document_rather_than_being_skipped_silently()
    {
        // The failure mode this bug produced: fifty good props and one bad one exported as zero, silently.
        // The fix does not quietly drop the one bad prop and keep the other forty-nine either — a partial,
        // silently-shortened document is the same fault with fewer symptoms. It refuses the document.
        var manyGoodOneBad = """
            {"props":[
              {"kind":"tree","id":"t1","seed":1,"x":0,"z":0},
              {"kind":"tree","id":"t2","seed":2,"x":1,"z":1},
              {"kind":"boulder","id":"b1","seed":3,"x":2,"z":2},
              {"kind":"fluid","id":"p1","seed":4,"outline":{"type":"polyline","vertices":[[0,0],[1,1]],"radius":2}},
              {"kind":"flora","id":"f1","seed":5,"outline":{"type":"polygon","vertices":[[0,0],[1,0],[1,1]]}},
              {"kind":"wtaer","id":"bad1","seed":6,"points":[[0,0],[1,1]]}
            ]}
            """.Replace("\n", "").Replace("  ", "");
        Assert.Throws<DressingParseException>(() => DressingJson.Deserialize(manyGoodOneBad));
        await Task.CompletedTask;
    }

    [Test]
    public async Task A_blob_of_json_the_reader_cannot_parse_at_all_is_refused_rather_than_dressing_nothing()
    {
        // The document is not even syntactically JSON — still refused by name rather than read as though the
        // map carried no props.
        Assert.Throws<DressingParseException>(() => DressingJson.Deserialize("{ not json"));
    }

    [Test]
    public async Task A_document_that_is_not_an_object_is_refused_rather_than_read_as_empty()
    {
        // A bare list of props, with no `props` wrapper, is not this document's contract —
        // refusing it by name beats reading it as "nothing placed".
        var ex = Assert.Throws<DressingParseException>(() =>
            DressingJson.Deserialize("""[{"kind":"tree","id":"t1","seed":1,"x":0,"z":0}]"""));
        await Assert.That(ex.Message).Contains("list");
    }

    [Test]
    public async Task DeserializeProp_names_the_field_rather_than_returning_null()
    {
        var ex = Assert.Throws<DressingParseException>(() =>
            DressingJson.DeserializeProp("""{"kind":"fluid","id":"p1","seed":1,"outline":{"type":"polyline","vertices":[[0,0],[1,1]],"radius":2},"depth":"deep"}"""));
        await Assert.That(ex.Field).IsEqualTo("depth");
    }

    [Test]
    public async Task DeserializeProp_resolves_a_key_against_the_registry_it_is_joining()
    {
        var registry = new Dictionary<string, PropStyle> { ["granite-6"] = new BoulderStyle { Size = 6 } };

        var prop = (BoulderProp)DressingJson.DeserializeProp(
            """{"kind":"boulder","id":"b1","seed":1,"x":0,"z":0,"style":"granite-6"}""", registry);

        await Assert.That(prop.Style.Size).IsEqualTo(6.0);
        var ex = Assert.Throws<DressingParseException>(() => DressingJson.DeserializeProp(
            """{"kind":"boulder","id":"b2","seed":1,"x":0,"z":0,"style":"granite-9"}""", registry));
        await Assert.That(ex.Field).IsEqualTo("style");
    }

    [Test]
    public async Task DeserializeProp_names_an_unknown_kind_rather_than_returning_null()
    {
        var ex = Assert.Throws<DressingParseException>(() => DressingJson.DeserializeProp("""{"kind":"unicorn"}"""));
        await Assert.That(ex.Field).IsEqualTo("kind");
        await Assert.That(ex.Message).Contains("unicorn");
    }

    [Test]
    public async Task A_well_formed_prop_still_deserializes_normally()
    {
        var prop = DressingJson.DeserializeProp("""{"kind":"tree","id":"t1","seed":1,"x":3,"z":4}""");
        await Assert.That(((TreeProp)prop).X).IsEqualTo(3);
    }

    [Test]
    public async Task Every_refusal_carries_the_export_gates_rule_id()
        => await Assert.That(DressingRules.UnreadableField).IsEqualTo("DR-DOC");

    /// <summary>A chest's contents are read as stated and refused where the game could not hold them.</summary>
    [Test]
    [Arguments("""{"kind":"chest","id":"c","items":[{"item":"bow","slot":3},{"item":"arrow","slot":3}]}""", "items[1].slot")]
    [Arguments("""{"kind":"chest","id":"c","items":[{"item":"bow","slot":27}]}""", "items[0].slot")]
    [Arguments("""{"kind":"chest","id":"c","items":[{"item":"arrow","count":65}]}""", "items[0].count")]
    [Arguments("""{"kind":"chest","id":"c","items":[{"item":""}]}""", "items[0].item")]
    [Arguments("""{"kind":"chest","id":"c","items":[{"item":"bow","enchantments":[{"name":"vorpal"}]}]}""", "items[0].enchantments[0].name")]
    public async Task A_chest_the_game_could_not_hold_is_refused_naming_the_field(string prop, string field)
    {
        var refused = Assert.Throws<DressingParseException>(() => DressingJson.Deserialize($$"""{"props":[{{prop}}]}"""));
        await Assert.That(refused.Message).Contains(field);
    }

    [Test]
    public async Task A_chest_reads_its_items_turn_and_course()
    {
        var chest = DressingJson.Deserialize("""
            {"props":[{"kind":"chest","id":"c","x":4,"z":-2,"turn":90,"height":{"at":18},
              "items":[{"item":"bow","slot":0,"enchantments":[{"name":"power","level":1}]},{"item":"arrow","count":32}]}]}
            """).Props.OfType<ChestProp>().Single();

        await Assert.That(chest.Turn).IsEqualTo(90);
        await Assert.That(chest.Course).IsEqualTo(18);
        await Assert.That(chest.Items.Count).IsEqualTo(2);
        await Assert.That(chest.Items[0].Enchantments.Single().Name).IsEqualTo("power");
        await Assert.That(chest.Items[1].Count).IsEqualTo(32);
    }
}

/// <summary>Every thing placed at a point states one placement: anchor, turn and height, under the same names.</summary>
public sealed class PointPropTests
{
    [Test]
    public async Task The_point_kinds_are_the_ones_that_state_a_placement()
    {
        var point = typeof(PlacedProp).GetCustomAttributes(typeof(JsonDerivedTypeAttribute), false).Cast<JsonDerivedTypeAttribute>()
            .Where(derived => derived.DerivedType.IsAssignableTo(typeof(IPointPlacement))).Select(derived => (string)derived.TypeDiscriminator!);

        await Assert.That(point).IsEquivalentTo([PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.Chest, PieceKinds.Cloud, StatedRecipes.Kind]);
    }

    [Test]
    public async Task A_placement_is_stored_under_x_z_turn_and_height_alone()
    {
        var placement = typeof(IPointPlacement).GetProperties().Concat(typeof(IStatedHeight).GetProperties()).Select(property => property.Name);

        await Assert.That(placement).IsEquivalentTo([nameof(IPointPlacement.X), nameof(IPointPlacement.Z), nameof(IPointPlacement.Turn),
            nameof(IPointPlacement.Height), nameof(IPointPlacement.Course)]);
        await Assert.That(DressingJson.SerializeProp(new ChestProp { Id = "c", X = 1, Z = 2, Turn = 90, Height = new Height.Absolute(18) }))
            .Contains("\"turn\":90,\"height\":{\"at\":18}");
    }

    [Test]
    [Arguments("""{"over":2}""")]
    [Arguments("""{"each":0}""")]
    [Arguments("""{"at":70}""")]
    public async Task Every_height_reads_back_as_it_was_stored(string stored)
    {
        var height = JsonSerializer.Deserialize<Height>(stored);

        await Assert.That(JsonSerializer.Serialize(height)).IsEqualTo(stored);
    }

    [Test]
    public async Task A_prop_stated_over_each_column_is_refused()
    {
        var stored = DressingJson.SerializeProp(new ChestProp { Id = "c", Height = new Height.Local(0) });

        await Assert.That(() => DressingJson.DeserializeProp(stored)).Throws<DressingParseException>();
    }

    [Test]
    [Arguments("tapered", true)]
    [Arguments("pointed", false)]
    [Arguments("round", true)]
    public async Task A_channel_ends_with_a_word_for_the_end_of_a_line(string ends, bool read)
    {
        var json = $$"""{"props":[{"kind":"fluid","id":"beck","shape":"channel","outline":{"type":"polyline","vertices":[[0,0],[9,0]],"radius":2,"ends":"{{ends}}"} }]}""";

        if (read) await Assert.That(DressingJson.Deserialize(json).Props.Count).IsEqualTo(1);
        else await Assert.That(() => DressingJson.Deserialize(json)).Throws<DressingParseException>().WithMessageContaining("one of square, round, tapered");
    }

    [Test]
    [Arguments("""{"share":0}""", 0.0)]
    [Arguments("""{"share":0.5}""", 0.5)]
    [Arguments("null", 0.25)]
    public async Task A_boulder_states_how_rough_it_is(string rough, double share)
    {
        var rock = (BoulderProp)DressingJson.Deserialize(Boulder(rough)).Props[0];

        await Assert.That(rock.Style.Share).IsEqualTo(share);
        await Assert.That(((BoulderProp)DressingJson.Deserialize(DressingJson.Serialize(new DressingDoc { Props = [rock] })).Props[0]).Style.Share).IsEqualTo(share);
    }

    [Test]
    [Arguments("""{"share":0.51}""", "rough.share")]
    [Arguments("""{"share":-0.1}""", "rough.share")]
    [Arguments("{}", "rough.share")]
    [Arguments("""{"share":0.2,"cell":4}""", "rough.cell")]
    [Arguments("""{"share":0.2,"seed":4}""", "rough.seed")]
    [Arguments("""{"share":"much"}""", "rough.share")]
    public async Task A_boulder_refuses_a_rough_edge_it_cannot_build(string rough, string field)
    {
        var refused = await Assert.That(() => DressingJson.Deserialize(Boulder(rough))).Throws<DressingParseException>();

        await Assert.That(refused!.Field).EndsWith(field);
        await Assert.That(refused.Message).Contains("recipe 'rock'");
    }

    private static string Boulder(string rough) =>
        """{"props":[{"kind":"boulder","id":"b","x":1,"z":1,"seed":3,"style":"rock"}],"styles":{"rock":{"kind":"boulder","form":"round","size":4,"rough":ROUGH}}}""".Replace("ROUGH", rough);
}
