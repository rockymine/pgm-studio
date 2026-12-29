using PgmStudio.Build.Masks;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using TUnit.Assertions.Enums;

namespace PgmStudio.Build.Tests;

/// <summary>What a layout is answered where a paint rule states a mask or an outline that cannot be read.</summary>
public sealed class PaintRuleFieldsTests
{
    private const string Layout = """
        {"themes":{"meadow":{"paint":[{"id":"rim"},{"id":"surface"},{"id":"wall"},{"id":"fill"}]}},"paint":[{"id":"lay","material":{"kind":"solid","id":4},"masks":[MASK]OUTLINE}],
         "modifiers":[{"id":"beck","op":"river"},{"id":"twice","op":"mound"}],
         "dressing":{"pieces":[{"kind":"fluid","id":"mere"},{"kind":"tree","id":"oak"},{"kind":"tree","id":"plate-oak"},{"kind":"boulder","id":"rock"},{"kind":"chest","id":"box"},{"kind":"house","id":"mill"},{"kind":"house","id":"inn"},{"kind":"house","id":"hotel","recipe":"lodge"}],
                     "recipes":{"lodge":{"kind":"blocks","parts":[{"name":"cloth","blocks":[[0,0,0,35,0]]}]}}},
         "pieces":[{"id":"arch","kind":"object"}],
         "layers":[{"id":"ground","layout":{"shapes":[{"id":"plate","type":"rectangle"},{"id":"twice","type":"rectangle"},{"id":"hall","type":"rectangle","operation":"enclose"}],"groups":[]}},
                   {"id":"arch-layer","piece":"arch","layout":{"shapes":[{"id":"pillar","type":"rectangle"}],"groups":[]}}]}
        """;

    private static List<Finding> Found(string mask, string outline = "") =>
        [.. FieldCheck.Of([.. LayoutFields.Rows.Where(row => row.Field.StartsWith("paint", StringComparison.Ordinal))], SketchLayout.Parse(Layout.Replace("MASK", mask).Replace("OUTLINE", outline.Length == 0 ? "" : $",\"outline\":{outline}"))!)];

    [Test]
    [Arguments("""{"kind":"depth","to":3}""")]
    [Arguments("""{"kind":"height","from":10,"to":10}""")]
    [Arguments("""{"kind":"blocks","blocks":["Water","sand"],"groups":["grey"],"side":"around","within":8}""")]
    [Arguments("""{"kind":"blocks","of":"beck","side":"above","within":16,"not":true}""")]
    [Arguments("""{"kind":"blocks","of":"plate"}""")]
    [Arguments("""{"kind":"blocks","blocks":["water"],"of":"beck","side":"around"}""")]
    [Arguments("""{"kind":"blocks","of":"mere","side":"beside"}""")]
    [Arguments("""{"kind":"blocks","of":"mere","side":"across","within":0}""")]
    [Arguments("""{"kind":"blocks","of":"mere","side":"across","within":16}""")]
    [Arguments("""{"kind":"blocks","of":"fluid","side":"across","within":8}""")]
    [Arguments("""{"kind":"blocks","of":"spawn ground","side":"across","within":2}""")]
    [Arguments("""{"kind":"blocks","of":"house","side":"above"}""")]
    [Arguments("""{"kind":"blocks","of":"house"}""")]
    [Arguments("""{"kind":"blocks","of":"house","parts":["roof"]}""")]
    [Arguments("""{"kind":"blocks","of":"tree","parts":["crown"]}""")]
    [Arguments("""{"kind":"blocks","of":"tree","side":"across","within":2}""")]
    [Arguments("""{"kind":"blocks","of":"oak","side":"beside"}""")]
    [Arguments("""{"kind":"blocks","of":"void","side":"beside","within":1.5}""")]
    [Arguments("""{"kind":"cell","seed":3,"cellSize":1,"jitter":0,"warp":0,"rise":2,"to":0.3}""")]
    [Arguments("""{"kind":"cell","to":0.3}""")]
    [Arguments("""{"kind":"voronoi","cellSize":5,"from":1}""")]
    [Arguments("""{"kind":"noise","scale":4,"octaves":3,"from":0.5}""")]
    public async Task A_mask_that_can_be_read_is_answered_with_nothing(string mask) => await Assert.That(Found(mask)).IsEmpty();

    [Test]
    [Arguments("""{"kind":"steepness"}""", "kind")]
    [Arguments("""{"to":2}""", "kind")]
    [Arguments("""{"kind":"blocks","blocks":["water"],"side":"over"}""", "side")]
    [Arguments("""{"kind":"blocks","blocks":["water","rainbow"]}""", "blocks")]
    [Arguments("""{"kind":"blocks","groups":["pinks"]}""", "groups")]
    [Arguments("""{"kind":"blocks","of":"nowhere"}""", "of")]
    [Arguments("""{"kind":"blocks","of":"twice"}""", "of")]
    [Arguments("""{"kind":"blocks","of":"arch"}""", "of")]
    [Arguments("""{"kind":"blocks","of":"pillar"}""", "of")]
    [Arguments("""{"kind":"blocks","side":"above"}""", "")]
    [Arguments("""{"kind":"blocks","of":"mere","side":"around","within":9}""", "within")]
    [Arguments("""{"kind":"blocks","of":"mere","side":"below","within":17}""", "within")]
    [Arguments("""{"kind":"blocks","blocks":["water"],"side":"across"}""", "side")]
    [Arguments("""{"kind":"blocks","side":"across"}""", "")]
    [Arguments("""{"kind":"blocks","of":"mere","blocks":["water"],"side":"across"}""", "side")]
    [Arguments("""{"kind":"blocks","of":"mere","side":"across","within":17}""", "within")]
    [Arguments("""{"kind":"blocks","of":"enclosure","side":"at"}""", "of")]
    [Arguments("""{"kind":"blocks","of":"mere","side":"around","within":0}""", "within")]
    [Arguments("""{"kind":"blocks","of":"game pieces","side":"across"}""", "of")]
    [Arguments("""{"kind":"blocks","of":"trunk","side":"across"}""", "of")]
    [Arguments("""{"kind":"blocks","of":"tree","parts":["leafs"]}""", "parts")]
    [Arguments("""{"kind":"blocks","of":"drawn object","side":"across"}""", "of")]
    [Arguments("""{"kind":"blocks","of":"spawn ground","side":"beside"}""", "of")]
    [Arguments("""{"kind":"blocks","of":"void"}""", "of")]
    [Arguments("""{"kind":"blocks","of":"void","side":"across","within":2}""", "of")]
    [Arguments("""{"kind":"blocks","of":"void","side":"beside","blocks":["air"]}""", "of")]
    [Arguments("""{"kind":"depth","to":0}""", "to")]
    [Arguments("""{"kind":"depth","from":0,"to":3}""", "from")]
    [Arguments("""{"kind":"noise","scale":4,"from":50}""", "from")]
    [Arguments("""{"kind":"cell","cellSize":4,"to":1.5}""", "to")]
    [Arguments("""{"kind":"height","from":10,"to":9}""", "to")]
    [Arguments("""{"kind":"cell","cellSize":0,"to":0.3}""", "cellSize")]
    [Arguments("""{"kind":"voronoi","from":1}""", "cellSize")]
    [Arguments("""{"kind":"electric","from":0.3}""", "scale")]
    public async Task A_mask_that_cannot_be_read_is_refused_at_its_field(string mask, string field)
    {
        var found = Found(mask);

        await Assert.That(found.Select(finding => ($"{finding.Severity}", $"{finding.Field}")))
            .IsEquivalentTo([($"{Severity.Refusal}", field.Length == 0 ? "paint[0].masks[0]" : $"paint[0].masks[0].{field}")]);
        await Assert.That(found[0].Subjects!).IsEquivalentTo(["lay"]);
    }

    [Test]
    [Arguments("""{"kind":"blocks","of":"mill"}""")]
    [Arguments("""{"kind":"blocks","of":"mill","parts":["wall","roof"]}""")]
    [Arguments("""{"kind":"blocks","of":"mill","side":"around","within":2}""")]
    [Arguments("""{"kind":"blocks","of":"hall","parts":["floor"]}""")]
    [Arguments("""{"kind":"blocks","of":"hotel","parts":["cloth"]}""")]
    [Arguments("""{"kind":"blocks","of":"house","parts":["cloth"]}""")]
    public async Task A_house_or_a_hall_is_named_with_the_parts_it_has(string mask) => await Assert.That(Found(mask)).IsEmpty();

    [Test]
    [Arguments("""{"kind":"blocks","of":"mill","parts":["chimney"]}""", "paint[0].masks[0].parts")]
    [Arguments("""{"kind":"blocks","of":"hotel","parts":["wall"]}""", "paint[0].masks[0].parts")]
    [Arguments("""{"kind":"blocks","of":"mill","parts":["cloth"]}""", "paint[0].masks[0].parts")]
    [Arguments("""{"kind":"blocks","of":"mill","parts":["void"]}""", "paint[0].masks[0].parts")]
    [Arguments("""{"kind":"blocks","of":"hall","parts":["wall"]}""", "paint[0].masks[0].parts")]
    [Arguments("""{"kind":"blocks","of":"mill","parts":[]}""", "paint[0].masks[0].parts")]
    [Arguments("""{"kind":"blocks","of":"mill","parts":[null]}""", "paint[0].masks[0].parts")]
    [Arguments("""{"kind":"blocks","of":"mere","parts":["wall"]}""", "paint[0].masks[0].parts")]
    [Arguments("""{"kind":"blocks","blocks":["sand"],"parts":["wall"]}""", "paint[0].masks[0].parts")]
    [Arguments("""{"kind":"blocks","of":"mill"},{"kind":"slope","from":10}""", "paint[0].masks[1].kind")]
    [Arguments("""{"kind":"blocks","of":"mill"},{"kind":"depth","to":1}""", "paint[0].masks[1].kind")]
    [Arguments("""{"kind":"blocks","of":"hall","parts":["surround"]}""", "paint[0].masks[0].parts")]
    [Arguments("""{"kind":"blocks","of":"hall","parts":["void"]}""", "paint[0].masks[0].parts")]
    public async Task A_rule_on_a_house_is_refused_where_it_cannot_be_read(string masks, string field)
    {
        var found = Found(masks);

        await Assert.That(found.Select(finding => ($"{finding.Severity}", $"{finding.Field}"))).IsEquivalentTo([($"{Severity.Refusal}", field)]);
    }

    [Test]
    public async Task Two_houses_at_once_paint_nothing_and_say_so()
    {
        var found = Found("""{"kind":"blocks","of":"mill"},{"kind":"blocks","of":"inn"}""");

        await Assert.That(found.Select(finding => $"{finding.Severity}")).IsEquivalentTo([$"{Severity.Complaint}"]);
        await Assert.That(found[0].Message).Contains("paints nothing");
    }

    [Test]
    public async Task A_path_after_a_rule_on_a_house_is_refused_and_told_where_to_move()
    {
        var layout = Layout.Replace(""" "masks":[MASK]OUTLINE}], """.Trim(),
            """ "masks":[{"kind":"blocks","of":"mill"}]},{"id":"way","label":"path","material":{"kind":"solid","id":4}}], """.Trim());
        var found = FieldCheck.Of([.. LayoutFields.Rows.Where(row => row.Field.StartsWith("paint", StringComparison.Ordinal))], SketchLayout.Parse(layout)!).ToList();

        await Assert.That(found.Select(finding => ($"{finding.Severity}", $"{finding.Field}"))).IsEquivalentTo([($"{Severity.Refusal}", "paint[1].label")]);
        await Assert.That(found[0].Message).Contains("after 'lay'").And.Contains("move it above");
    }

    [Test]
    public async Task The_bans_of_a_house_style_are_asked_of_a_rule_on_the_part()
    {
        var ore = Found("""{"kind":"blocks","of":"mill","parts":["wall"]}""");
        await Assert.That(ore).IsEmpty();

        var layout = Layout.Replace(""" "id":4} """.Trim(), """ "id":89} """.Trim()).Replace("MASK", """{"kind":"blocks","of":"mill"}""").Replace("OUTLINE", "");
        var found = FieldCheck.Of([.. LayoutFields.Rows.Where(row => row.Field.StartsWith("paint", StringComparison.Ordinal))], SketchLayout.Parse(layout)!).ToList();

        await Assert.That(found.Select(finding => finding.Rule ?? "")).IsEquivalentTo([HouseStyleRules.GlowstoneLight]);
    }

    [Test]
    public async Task A_ban_is_not_asked_of_a_part_a_mask_leaves_out()
    {
        const string ore = """ "id":78} """;
        const string walls = """{"kind":"blocks","of":"mill"},{"kind":"blocks","of":"mill","parts":["wall","head","gable","post","bay","beam","roof","verge","canopy","canopyVerge","porchPost","rail"],"not":true}""";
        var layout = Layout.Replace(""" "id":4} """.Trim(), ore.Trim()).Replace("MASK", walls).Replace("OUTLINE", "");

        await Assert.That(FieldCheck.Of([.. LayoutFields.Rows.Where(row => row.Field.StartsWith("paint", StringComparison.Ordinal))], SketchLayout.Parse(layout)!)).IsEmpty();
    }

    [Test]
    public async Task A_smallest_patch_on_a_rule_on_a_house_is_named_as_unread()
    {
        var layout = Layout.Replace(""" "masks":[MASK]OUTLINE}], """.Trim(), """ "masks":[{"kind":"blocks","of":"mill"}],"patchFloor":20}], """.Trim());
        var found = FieldCheck.Of([.. LayoutFields.Rows.Where(row => row.Field.StartsWith("paint", StringComparison.Ordinal))], SketchLayout.Parse(layout)!);

        await Assert.That(found.Select(finding => $"{finding.Field}")).IsEquivalentTo(["paint[0].patchFloor"]);
    }

    [Test]
    public async Task What_is_no_ground_is_refused_with_that_reason()
    {
        await Assert.That(Found("""{"kind":"blocks","of":"box"}""")[0].Message).Contains("no rule paints this or looks for it");
        await Assert.That(Found("""{"kind":"blocks","of":"twice"}""")[0].Message).Contains("stated 2 times");
    }

    [Test]
    public async Task A_field_its_kind_does_not_read_is_named()
    {
        var found = Found("""{"kind":"depth","to":2,"within":3}""");

        await Assert.That(found.Select(finding => ($"{finding.Severity}", $"{finding.Rule}", $"{finding.Field}"))).IsEquivalentTo([($"{Severity.Complaint}", RequestRules.Unread, "paint[0].masks[0].within")]);
    }

    [Test]
    [Arguments("""{"kind":"blocks","blocks":["water"],"within":2}""")]
    [Arguments("""{"kind":"blocks","blocks":["water"],"side":"at","within":2}""")]
    public async Task A_distance_without_a_side_is_named(string mask) =>
        await Assert.That(Found(mask).Select(finding => ($"{finding.Severity}", $"{finding.Rule}", $"{finding.Field}")))
            .IsEquivalentTo([($"{Severity.Complaint}", RequestRules.Unread, "paint[0].masks[0].within")]);

    [Test]
    public async Task What_is_drawn_beside_the_id_of_an_outline_is_named() =>
        await Assert.That(Found("""{"kind":"depth","to":1}""", """{"of":"beck","radius":4}""").Select(finding => ($"{finding.Severity}", $"{finding.Rule}", $"{finding.Field}")))
            .IsEquivalentTo([($"{Severity.Complaint}", RequestRules.Unread, "paint[0].outline.radius")]);

    [Test]
    [Arguments("""{"type":"polyline","vertices":[[0,0],[4,0]],"radius":2}""", 0)]
    [Arguments("""{"of":"beck"}""", 0)]
    [Arguments("""{"type":"point","vertices":[[0,0]]}""", 1)]
    [Arguments("""{"type":"polyline","vertices":[[0,0],[4,0]]}""", 1)]
    [Arguments("{}", 1)]
    public async Task An_outline_is_drawn_with_the_kinds_that_cover_ground(string outline, int faults) =>
        await Assert.That(Found("""{"kind":"depth","to":1}""", outline).Count).IsEqualTo(faults);

    [Test]
    [Arguments("""{"of":"beck"}""", 0)]
    [Arguments("""{"of":"yard"}""", 0)]
    [Arguments("""{"of":"mere"}""", 1)]
    [Arguments("""{"of":"beck","type":"rectangle"}""", 1)]
    public async Task An_outline_is_of_a_modifier_or_a_place_and_drawn_or_of_one(string outline, int faults)
    {
        var layout = SketchLayout.Parse(Layout.Replace("MASK", "").Replace("OUTLINE", $",\"outline\":{outline}"))!;
        var held = FieldCheck.Of(PaintRuleFields.Held, new PlacedPaint(layout, ["yard"])).ToList();

        await Assert.That(held.Select(finding => finding.Rule ?? "")).IsEquivalentTo(Enumerable.Repeat(TerrainThemeRules.HeldToNothing, faults), CollectionOrdering.Matching);
    }

    [Test]
    public async Task Every_field_of_a_mask_is_read_by_some_kind()
    {
        var fields = typeof(MaskJson).GetProperties().Select(field => ((System.Text.Json.Serialization.JsonPropertyNameAttribute)field
            .GetCustomAttributes(typeof(System.Text.Json.Serialization.JsonPropertyNameAttribute), false)[0]).Name).Except(["kind"]);

        await Assert.That(MaskKinds.All.SelectMany(PaintRuleFields.ReadBy).Distinct()).IsEquivalentTo(fields);
    }

    [Test]
    [Arguments("""{"kind":"blocks","of":"oak","parts":["crown","trunk","foot"]}""")]
    [Arguments("""{"kind":"blocks","of":"rock","parts":["rock","bed"]}""")]
    [Arguments("""{"kind":"blocks","of":"ground","parts":["rim","surface","wall","fill"]}""")]
    [Arguments("""{"kind":"blocks","of":"oak","parts":["crown"],"not":true}""")]
    public async Task The_parts_of_a_piece_and_of_the_ground_are_taken(string mask) => await Assert.That(Found(mask)).IsEmpty();

    [Test]
    [Arguments("""{"kind":"blocks","of":"oak","parts":["rock"]}""")]
    [Arguments("""{"kind":"blocks","of":"rock","parts":["crown"]}""")]
    [Arguments("""{"kind":"blocks","of":"ground","parts":["floor"]}""")]
    [Arguments("""{"kind":"blocks","of":"beck","parts":["wall"]}""")]
    public async Task A_part_a_piece_does_not_have_is_refused(string mask) =>
        await Assert.That(Found(mask).Select(finding => finding.Field)).Contains("paint[0].masks[0].parts");

    [Test]
    public async Task A_goal_is_no_piece_a_rule_paints()
    {
        await Assert.That(Found("""{"kind":"blocks","of":"red-monument"}""")).IsNotEmpty();
    }

    [Test]
    public async Task An_id_of_a_shape_and_a_tree_is_refused()
    {
        var layout = Layout.Replace("MASK", """{"kind":"blocks","of":"plate"}""").Replace("OUTLINE", "").Replace("\"id\":\"plate-oak\"", "\"id\":\"plate\"");
        var found = FieldCheck.Of([.. LayoutFields.Rows.Where(row => row.Field.StartsWith("paint", StringComparison.Ordinal))], SketchLayout.Parse(layout)!);

        await Assert.That(found.Select(finding => finding.Message)).Contains(message => message.Contains("2 times"));
    }

    private static List<Finding> FoundIn(string rules) =>
        [.. FieldCheck.Of([.. LayoutFields.Rows.Where(row => row.Field.StartsWith("paint", StringComparison.Ordinal))], SketchLayout.Parse(
            """{"layers":[{"id":"ground","layout":{"shapes":[{"id":"plate","type":"rectangle"}],"groups":[]}}],"dressing":{"pieces":[{"kind":"tree","id":"oak"}]},"paint":[RULES]}""".Replace("RULES", rules))!)];

    private static string Growing(string id, string masks, string more = "") =>
        $$"""{"id":"{{id}}","material":{"kind":"solid","id":31,"data":1},"masks":[{"kind":"blocks","blocks":["air"]},{{masks}}]{{more}}}""";

    private const string OnGrass = """{"kind":"blocks","blocks":["grass block"],"side":"below"}""";

    [Test]
    [Arguments("""{"kind":"blocks","blocks":["grass block"],"side":"below"}""")]
    [Arguments("""{"kind":"blocks","of":"plate","side":"above","within":3}""")]
    [Arguments("""{"kind":"blocks","blocks":["oak log"],"side":"beside"},{"kind":"blocks","of":"oak","side":"across","within":2}""")]
    public async Task A_rule_into_the_air_names_what_it_grows_on(string masks) => await Assert.That(FoundIn(Growing("a", masks))).IsEmpty();

    [Test]
    [Arguments("""{"kind":"cell","to":0.3}""", "paint[0].masks")]
    [Arguments("""{"kind":"blocks","blocks":["grass block"],"side":"below","not":true}""", "paint[0].masks")]
    [Arguments("""{"kind":"blocks","blocks":["air"],"side":"above"}""", "paint[0].masks")]
    [Arguments("""{"kind":"blocks","of":"oak","side":"across"}""", "paint[0].masks")]
    [Arguments("""{"kind":"blocks","of":"void","side":"beside"}""", "paint[0].masks")]
    [Arguments("""{"kind":"blocks","blocks":["grass block"],"side":"below"},{"kind":"depth","to":1}""", "paint[0].masks[2].kind")]
    public async Task A_rule_into_the_air_that_names_no_block_with_a_side_is_refused(string masks, string field)
    {
        var said = FoundIn(Growing("a", masks)).Single();

        await Assert.That(said.Severity).IsEqualTo(Severity.Refusal);
        await Assert.That(said.Field).IsEqualTo(field);
    }

    [Test]
    public async Task A_rule_into_the_air_may_name_an_earlier_one_and_no_later_one()
    {
        const string onFirst = """{"kind":"blocks","of":"first","side":"below"}""";
        var (first, second) = (Growing("first", OnGrass), Growing("second", onFirst));

        await Assert.That(FoundIn($"{first},{second}")).IsEmpty();
        await Assert.That(FoundIn($"{second},{first}").Single().Field).IsEqualTo("paint[0].masks[1].of");
        await Assert.That(FoundIn(first + """,{"id":"ground","material":{"kind":"solid","id":3},"masks":[{"kind":"blocks","of":"first","side":"above"}]}""").Single().Field)
            .IsEqualTo("paint[1].masks[0].of");
        await Assert.That(FoundIn($"{first.Replace("first", "plate")},{second.Replace("first", "plate")}").Single().Severity).IsEqualTo(Severity.Refusal);
    }

    [Test]
    public async Task A_rule_into_the_air_is_told_which_rules_it_may_name()
    {
        static string On(string id) => Growing("second", $$"""{"kind":"blocks","of":"{{id}}","side":"below"}""");
        var misspelt = FoundIn($"{Growing("first", OnGrass)},{On("frist")}").Single();
        var later = FoundIn($"{On("first")},{Growing("first", OnGrass)}").Single();

        await Assert.That(misspelt.Fault!.Takes).Contains("first");
        await Assert.That(later.Message).Contains("a rule above it in the list");
    }

    [Test]
    public async Task A_null_for_the_id_is_read_and_not_thrown()
    {
        var rule = Growing("a", OnGrass);

        await Assert.That(() => FoundIn(rule.Replace("\"id\":\"a\"", "\"id\":null"))).ThrowsNothing();
    }

    [Test]
    public async Task A_path_may_follow_a_rule_into_the_air_that_names_a_tree()
    {
        const string road = """{"id":"road","label":"path","material":{"kind":"solid","id":13},"outline":{"type":"rectangle","min_x":0,"min_z":0,"max_x":9,"max_z":9}}""";

        const string nearOak = """{"kind":"blocks","of":"oak","side":"beside","not":true}""";
        await Assert.That(FoundIn($"{Growing("a", $"{OnGrass},{nearOak}")},{road}")).IsEmpty();
        await Assert.That(FoundIn(Growing("a", OnGrass, ""","label":"path" """)).Any(finding => finding.Field == "paint[0].label" && finding.Severity == Severity.Refusal)).IsTrue();
    }
}
