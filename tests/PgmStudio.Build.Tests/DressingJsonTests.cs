using PgmStudio.Build.Brushes;
using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Houses;
using PgmStudio.Build.Painting;
using PgmStudio.Minecraft.Palette;
using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Build.Stamping;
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
                new StrokeProp { Id = "p", Seed = 1, Points = [[0, 0], [10, 10]], Pave = new SolidMaterial(Blocks.Gravel) },
                new FluidProp { Id = "w", Seed = 2, Points = [[0, 0], [10, 10]] },
                new TreeProp { Id = "t", Seed = 3, X = 1, Z = 1 },
                new BoulderProp { Id = "b", Seed = 4, X = 2, Z = 2 },
                new FloraProp { Id = "f", Seed = 5, Points = [[0, 0], [10, 0], [10, 10]] },
                new HouseProp { Id = "h", Seed = 6, Wings = [new AuthoredWing([[0, 0], [5, 5]])] },
            ],
        });

        var back = DressingJson.Deserialize(json);
        await Assert.That(DressingJson.Serialize(back)).IsEqualTo(json);
    }

    /// <summary>A path's wander is written only by a path that wanders, so every path already stored reads and
    /// writes as it did; one that does carries both numbers through a round trip.</summary>
    [Test]
    public async Task A_paths_wander_is_written_only_when_it_wanders()
    {
        var still = DressingJson.Serialize(new DressingDoc { Props = [new StrokeProp { Id = "p", Points = [[0, 0], [10, 0]] }] });
        await Assert.That(still).DoesNotContain("wander");

        var json = DressingJson.Serialize(new DressingDoc
        {
            Props = [new StrokeProp { Id = "p", Points = [[0, 0], [10, 0]], Wander = 3, WanderLength = 12 }],
        });
        await Assert.That(json).Contains("\"wander\":3");
        await Assert.That(json).Contains("\"wanderLength\":12");
        var back = (StrokeProp)DressingJson.Deserialize(json).Props[0];
        await Assert.That((back.Wander, back.WanderLength)).IsEqualTo((3.0, (int?)12));
    }

    [Test]
    public async Task A_lines_ends_are_written_only_when_round()
    {
        var square = DressingJson.Serialize(new DressingDoc { Props = [new StrokeProp { Id = "p", Points = [[0, 0], [10, 0]] }] });
        await Assert.That(square).DoesNotContain("ends");

        var json = DressingJson.Serialize(new DressingDoc
        {
            Props = [new StrokeProp { Id = "p", Points = [[0, 0], [10, 0]], Ends = LineEnds.Round },
                     new FluidProp { Id = "f", Points = [[0, 4], [10, 4]], Ends = LineEnds.Round }],
        });
        await Assert.That(json).Contains("\"ends\":\"round\"");
        var back = DressingJson.Deserialize(json).Props;
        await Assert.That(((StrokeProp)back[0]).Ends).IsEqualTo(LineEnds.Round);
        await Assert.That(((FluidProp)back[1]).Ends).IsEqualTo(LineEnds.Round);
    }

    // ── the first-key constraint ────────────────────────────────────────────────────────────────
    [Test]
    public async Task A_copied_tree_round_trips_with_its_body_and_names_its_key_by_its_block_count()
    {
        var doc = new DressingDoc
        {
            Props = [new TreeProp { Id = "t", Seed = 3, X = 1, Z = 1, StyleKey = "cut", Style = Cut }],
            Styles = { ["cut"] = Cut },
        };
        var json = DressingJson.Serialize(doc);
        await Assert.That(json).Contains("\"form\":\"copied\"");
        await Assert.That(json).Contains("\"body\":[[0,0,0,17,12],[0,1,0,18,4]]");
        var back = DressingJson.Deserialize(json);
        var tree = (TreeProp)back.Props[0];
        await Assert.That(tree.Style.Form).IsEqualTo(TreeForm.Copied);
        await Assert.That(tree.Style.BodyHeight).IsEqualTo(2);
        await Assert.That(tree.Style.BodyCells.Count()).IsEqualTo(2);
        await Assert.That(tree.Style.Cut).IsEqualTo(Cut.Cut);

        // Stated inline rather than under a key — the fields spread on the placement, the way a document
        // written before recipes had names states them — the recipe is named by what it is and how much of
        // it there is.
        var inline = DressingJson.Deserialize("""
            {"props":[{"kind":"tree","id":"t","x":1,"z":1,"seed":3,
              "form":"copied","body":[[0,0,0,17,12],[0,1,0,18,4]],"cut":{"world":"showcase","x":8,"y":1,"z":-493}}]}
            """);
        await Assert.That(((TreeProp)inline.Props[0]).StyleKey).IsEqualTo("copied-2");
    }

    private static readonly TreeStyle Cut = new()
    {
        Form = TreeForm.Copied, Body = [[0, 0, 0, 17, 12], [0, 1, 0, 18, 4]], Cut = new WorldCut("showcase", 8, 1, -493),
    };

    /// <summary>A copied recipe that names no cut is a body somebody wrote by hand: it is read as a schematic,
    /// keeping its body and its builder and dropping the tree knobs, and every tree placement wearing it is
    /// read as a schematic placement — both in the registry and spread inline on a placement.</summary>
    [Test]
    public async Task A_copied_body_naming_no_cut_is_read_as_a_schematic()
    {
        var doc = DressingJson.Deserialize("""
            {"props":[{"kind":"tree","id":"cart","x":4,"z":-6,"seed":1,"style":"made"},
                      {"kind":"tree","id":"oak","x":9,"z":9,"seed":1,"style":"oak"}],
             "styles":{"made":{"kind":"tree","form":"copied","species":"oak","height":9,
                               "body":[[0,0,0,5,0],[0,1,0,85,0]],"builder":"rockymine"},
                       "oak":{"kind":"tree","species":"oak","height":12}}}
            """);
        var made = (SchematicStyle)doc.Styles["made"];
        await Assert.That(made.BodyHeight).IsEqualTo(2);
        await Assert.That(made.Builder).IsEqualTo("rockymine");
        var cart = (SchematicProp)doc.Props.Single(prop => prop.Id == "cart");
        await Assert.That((cart.X, cart.Z, cart.StyleKey)).IsEqualTo((4, -6, "made"));
        await Assert.That(cart.Style).IsEqualTo(made);
        await Assert.That(doc.Props.Single(prop => prop.Id == "oak")).IsTypeOf<TreeProp>();

        await Assert.That(DressingJson.SerializeStyle(made))
            .IsEqualTo("""{"kind":"schematic","body":[[0,0,0,5,0],[0,1,0,85,0]],"builder":"rockymine"}""");

        var inline = DressingJson.Deserialize("""
            {"props":[{"kind":"tree","id":"t","x":1,"z":1,"seed":3,"form":"copied","body":[[0,0,0,5,0],[0,1,0,85,0]]}]}
            """);
        await Assert.That(inline.Props[0]).IsTypeOf<SchematicProp>();
        await Assert.That(((SchematicProp)inline.Props[0]).StyleKey).IsEqualTo("schematic-2");
    }

    /// <summary>A schematic stated as one reads back as it was written.</summary>
    [Test]
    public async Task A_schematic_round_trips_with_its_body_and_builder()
    {
        var style = new SchematicStyle { Body = [[0, 0, 0, 5, 0], [1, 0, 0, 5, 0], [0, 1, 0, 85, 0]], Builder = "rockymine" };
        var doc = new DressingDoc
        {
            Props = [new SchematicProp { Id = "cart", X = 4, Z = -6, Seed = 1, StyleKey = "cart", Style = style }],
            Styles = { ["cart"] = style },
        };
        var back = DressingJson.Deserialize(DressingJson.Serialize(doc));
        var cart = (SchematicProp)back.Props[0];
        await Assert.That(cart.Style.BodyCells.Count()).IsEqualTo(3);
        await Assert.That(cart.Style.Builder).IsEqualTo("rockymine");
    }

    /// <summary>A schematic or copied tree body stating one block twice is refused, naming the recipe and place.</summary>
    [Test]
    [Arguments("""{"props":[],"styles":{"cart":{"kind":"schematic","body":[[0,0,0,5,0],[1,2,3,5,0],[1,2,3,17,0]]}}}""")]
    [Arguments("""{"props":[],"styles":{"cart":{"kind":"tree","form":"copied","cut":{"world":"w","x":0,"y":0,"z":0},"body":[[0,0,0,17,0],[1,2,3,18,0],[1,2,3,18,0]]}}}""")]
    public async Task A_body_stating_one_block_twice_is_refused(string json)
    {
        var ex = Assert.Throws<DressingParseException>(() => DressingJson.Deserialize(json));

        await Assert.That(ex!.Field).IsEqualTo("body");
        await Assert.That(ex.Message).Contains("recipe 'cart'");
        await Assert.That(ex.Message).EndsWith("states the block at (1, 2, 3) twice");
    }

    /// <summary>A copied tree carries who built it into the map's registry, and one nobody named writes no
    /// <c>builder</c>.</summary>
    [Test]
    public async Task A_copied_trees_builder_is_written_only_when_it_names_one()
    {
        var built = Cut with { Builder = "rockymine" };
        var json = DressingJson.SerializeStyle(built);
        await Assert.That(json).Contains("\"builder\":\"rockymine\"");
        var doc = DressingJson.Deserialize("""{"props":[],"styles":{"cut":""" + json + "}}");
        await Assert.That(((TreeStyle)doc.Styles["cut"]).Builder).IsEqualTo("rockymine");

        await Assert.That(DressingJson.SerializeStyle(built with { Builder = null })).DoesNotContain("builder");
    }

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
            """{"props":[{"kind":"stroke","id":"p1","seed":1,"points":[[0,0],[1,1]],"pave":{"id":13,"data":0,"kind":"solid"}}]}""");
        await Assert.That(((StrokeProp)doc.Props[0]).Pave).IsEqualTo((TerrainMaterial)new SolidMaterial(13));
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
            """{"props":[{"kind":"fluid","id":"w1","seed":1,"points":[[0,0],[1,1]],"form":"Natural"}]}""");
        await Assert.That(((FluidProp)doc.Props[0]).Form).IsEqualTo(ChannelForm.Natural);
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
        await Assert.That(ex.Message).Contains("stroke");   // one of the six known prop kinds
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
            """{"props":[{"kind":"fluid","id":"wash","shape":"basin","points":[[0,0],[10,0],[10,10]]}]}"""));

        await Assert.That(ex!.Subject).Contains("wash");
        await Assert.That(ex.Field).IsEqualTo("level");
    }

    [Test]
    public async Task A_malformed_field_names_the_prop_and_the_field_rather_than_the_raw_codec_text()
    {
        var ex = Assert.Throws<DressingParseException>(() =>
            DressingJson.Deserialize(
                """{"props":[{"kind":"stroke","id":"d9","seed":1,"points":[[0,0],[1,1]],"radius":"wide"}]}"""));

        await Assert.That(ex.Subject).Contains("d9");
        await Assert.That(ex.Field).IsEqualTo("radius");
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
              {"kind":"stroke","id":"p1","seed":4,"points":[[0,0],[1,1]]},
              {"kind":"flora","id":"f1","seed":5,"points":[[0,0],[1,0],[1,1]]},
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
            DressingJson.DeserializeProp("""{"kind":"stroke","id":"p1","seed":1,"points":[[0,0],[1,1]],"radius":"wide"}"""));
        await Assert.That(ex.Field).IsEqualTo("radius");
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

        await Assert.That(point).IsEquivalentTo([PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.Chest, PieceKinds.Cloud, PieceKinds.Schematic]);
    }

    [Test]
    public async Task A_placement_is_stored_under_x_z_turn_and_height_alone()
    {
        var placement = typeof(IPointPlacement).GetProperties().Select(property => property.Name);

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
}
