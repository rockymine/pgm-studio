using System.Text.Json.Nodes;
using PgmStudio.Migrations;
using TUnit.Assertions.Enums;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0137</c> writes each stored bank, shore and bed as paint rules before the stated ones.</summary>
[NotInParallel]
public sealed class BanksBecomeRulesMigrationTests
{
    private const string Sand = """{"kind":"solid","id":12}""";

    [Test]
    [Arguments("refinement_json")]
    [Arguments("sketch_layout_json")]
    public async Task Each_bank_is_a_rule_before_the_stated_ones_and_its_words_go(string kind)
    {
        var carried = await Carried(kind, $$$"""
            {"paint":[{"id":"road","material":{{{Sand}}}}],"modifiers":[{"id":"beck","op":"river","bank":4,"bed_material":{{{Sand}}}}],"dressing":{"props":[
              {"kind":"fluid","id":"canal","points":[[0,0],[9,0]],"shore":3,"shoreWander":false,"bank":{{{Sand}}}},
              {"kind":"fluid","id":"vent","fluid":"Lava","shape":"pool","shore":0,"bank":{{{Sand}}}},
              {"kind":"fluid","id":"bare","shape":"pool","shore":2,"shoreWander":true},
              {"kind":"tree","id":"oak","x":4,"z":9}]}}
            """);

        await Assert.That(carried["paint"]!.AsArray().Select(rule => rule!.ToJsonString())).IsEquivalentTo([
            Shore("beck-shore", """{"kind":"blocks","blocks":["water"],"of":"beck","side":"around"}"""),
            Shore("beck-shore-patches", """{"kind":"blocks","blocks":["water"],"of":"beck","side":"around","within":2},""" + Patches(91)),
            Shore("canal-shore", """{"kind":"blocks","blocks":["water"],"of":"canal","side":"around","within":3}"""),
            Rule("vent-bed", """{"kind":"blocks","blocks":["lava"],"of":"vent","side":"above"}"""),
            $$"""{"id":"road","material":{{Sand}}}""",
        ], CollectionOrdering.Matching);
        await Assert.That(carried["modifiers"]!.ToJsonString()).IsEqualTo("""[{"id":"beck","op":"river","bank":4}]""");
        await Assert.That(carried["dressing"]!["props"]!.ToJsonString()).IsEqualTo(
            """[{"kind":"fluid","id":"canal","points":[[0,0],[9,0]]},{"kind":"fluid","id":"vent","fluid":"Lava","shape":"pool"},{"kind":"fluid","id":"bare","shape":"pool"},{"kind":"tree","id":"oak","x":4,"z":9}]""");
    }

    [Test]
    public async Task A_shore_that_wandered_is_a_narrow_rule_and_a_wide_one_in_patches()
    {
        var carried = await Carried("sketch_layout_json", $$$"""
            {"dressing":{"props":[{"kind":"fluid","id":"mere","seed":4,"shape":"pool","bank":{{{Sand}}}},
              {"kind":"fluid","id":"rill","shore":1,"bank":{{{Sand}}}},{"kind":"fluid","shore":5,"bank":{{{Sand}}}}]}}
            """);

        await Assert.That(carried["paint"]!.AsArray().Select(rule => rule!.ToJsonString())).IsEquivalentTo([
            Shore("mere-shore", """{"kind":"blocks","blocks":["water"],"of":"mere","side":"around"}"""),
            Shore("mere-shore-patches", """{"kind":"blocks","blocks":["water"],"of":"mere","side":"around","within":2},""" + Patches(95)),
            Rule("rill-bed", """{"kind":"blocks","blocks":["water"],"of":"rill","side":"above"}"""),
            Shore("rill-shore-patches", """{"kind":"blocks","blocks":["water"],"of":"rill","side":"around"},""" + Patches(91)),
            Shore("water-shore", """{"kind":"blocks","blocks":["water"],"of":"water","side":"around","within":2}"""),
            Shore("water-shore-patches", """{"kind":"blocks","blocks":["water"],"of":"water","side":"around","within":5},""" + Patches(91)),
        ], CollectionOrdering.Matching);
        await Assert.That((string)carried["dressing"]!["props"]![2]!["id"]!).IsEqualTo("water");
    }

    [Test]
    [Arguments("ground", true)]
    [Arguments("deck", false)]
    public async Task A_shore_stays_off_a_bridge_where_a_layer_lies_over_its_water(string layer, bool covered)
    {
        const string layers = """{"layers":[{"id":"ground","layout":{"shapes":[]}},{"id":"deck","layout":{"shapes":[]}},{"id":"kite","thing":"kite","layout":{"shapes":[]}}]}""";
        var carried = await Carried("refinement_json", $$$"""
            {"dressing":{"props":[{"kind":"fluid","id":"beck","layer":"{{{layer}}}","shore":1,"shoreWander":false,"bank":{{{Sand}}}},
              {"kind":"fluid","id":"rill","layer":"{{{layer}}}","shore":0,"bank":{{{Sand}}}}]}}
            """, layers);

        const string around = """{"kind":"blocks","blocks":["water"],"of":"beck","side":"around"}""", under = """,{"kind":"blocks","blocks":["water"],"of":"beck","side":"below","within":16,"not":true}""";
        await Assert.That(carried["paint"]!.AsArray().Select(rule => rule!.ToJsonString())).IsEquivalentTo([
            Shore("beck-shore", around + (covered ? under : "")), Rule("rill-bed", """{"kind":"blocks","blocks":["water"],"of":"rill","side":"above"}"""),
        ], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("0.4", "water-bed", 1)]
    [Arguments("1.5", "water-shore", 2)]
    [Arguments("2.5", "water-shore", 3)]
    public async Task A_shore_of_half_a_block_more_keeps_its_outer_column(string shore, string id, int within)
    {
        var carried = await Carried("sketch_layout_json", $$$"""{"dressing":{"props":[{"kind":"fluid","shore":{{{shore}}},"shoreWander":false,"bank":{{{Sand}}}}]}}""");

        var rule = carried["paint"]!.AsArray().Single()!;
        await Assert.That(((string)rule["id"]!, (int?)rule["masks"]!.AsArray()[^1]!["within"] ?? 1)).IsEqualTo((id, within));
    }

    [Test]
    public async Task A_river_without_an_id_gets_one_for_its_rules()
    {
        var carried = await Carried("sketch_layout_json", $$$"""{"modifiers":[{"op":"coast","bed_material":{{{Sand}}}}]}""");

        await Assert.That(carried["modifiers"]!.ToJsonString()).IsEqualTo("""[{"op":"coast","id":"water"}]""");
        await Assert.That(carried["paint"]!.AsArray().Select(rule => (string)rule!["masks"]![1]!["of"]!).Distinct()).IsEquivalentTo(["water"]);
    }

    private static string Patches(int seed) => $$"""{"kind":"noise","seed":{{seed}},"scale":6,"octaves":1,"from":0.5}""";

    private static string Rule(string id, string masks) => $$"""{"id":"{{id}}","material":{{Sand}},"masks":[{{masks}}]}""";

    private static string Shore(string id, string masks) => Rule(id, """{"kind":"blocks","blocks":["air","water","lava"],"side":"above"},""" + masks);

    private static async Task<JsonNode> Carried(string kind, string stored, string? layout = null)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 136);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
            {
                artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);
                if (layout is not null) StoredDocumentRows.Beside(db, artifactId, "sketch_layout_json", layout);
            }
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 137);
            await using (var db = TestDb.Connect())
                return JsonNode.Parse(StoredDocumentRows.Data(db, artifactId))!;
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
