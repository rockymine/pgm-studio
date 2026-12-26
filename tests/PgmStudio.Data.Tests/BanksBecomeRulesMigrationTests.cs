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
            Rule("beck-shore", """{"kind":"blocks","blocks":["water"],"of":"beck","side":"around","within":2}"""),
            Rule("canal-shore", """{"kind":"blocks","blocks":["water"],"of":"canal","side":"around","within":3}"""),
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

        static string Patches(int seed) => $$"""{"kind":"noise","seed":{{seed}},"scale":6,"octaves":1,"from":0.5}""";
        await Assert.That(carried["paint"]!.AsArray().Select(rule => rule!.ToJsonString())).IsEquivalentTo([
            Rule("mere-shore", """{"kind":"blocks","blocks":["water"],"of":"mere","side":"around"}"""),
            Rule("mere-shore-patches", """{"kind":"blocks","blocks":["water"],"of":"mere","side":"around","within":2},""" + Patches(95)),
            Rule("rill-bed", """{"kind":"blocks","blocks":["water"],"of":"rill","side":"above"}"""),
            Rule("rill-shore-patches", """{"kind":"blocks","blocks":["water"],"of":"rill","side":"around"},""" + Patches(91)),
            Rule("water-shore", """{"kind":"blocks","blocks":["water"],"of":"water","side":"around","within":2}"""),
            Rule("water-shore-patches", """{"kind":"blocks","blocks":["water"],"of":"water","side":"around","within":5},""" + Patches(91)),
        ], CollectionOrdering.Matching);
        await Assert.That((string)carried["dressing"]!["props"]![2]!["id"]!).IsEqualTo("water");
    }

    [Test]
    [Arguments("ground", true)]
    [Arguments("deck", false)]
    public async Task A_bank_stays_off_a_bridge_where_a_layer_lies_over_its_water(string layer, bool covered)
    {
        const string layers = """{"layers":[{"id":"ground","layout":{"shapes":[]}},{"id":"deck","layout":{"shapes":[]}},{"id":"kite","thing":"kite","layout":{"shapes":[]}}]}""";
        var carried = await Carried("refinement_json", $$$"""
            {"dressing":{"props":[{"kind":"fluid","id":"beck","layer":"{{{layer}}}","shore":0,"bank":{{{Sand}}}}]}}
            """, layers);

        const string over = ""","of":"beck","side":"above"}""", under = """,{"kind":"blocks","blocks":["water"],"of":"beck","side":"below","within":16,"not":true}""";
        await Assert.That(carried["paint"]![0]!.ToJsonString()).IsEqualTo(Rule("beck-bed", """{"kind":"blocks","blocks":["water"]""" + over + (covered ? under : "")));
    }

    private static string Rule(string id, string masks) => $$"""{"id":"{{id}}","material":{{Sand}},"masks":[{"kind":"depth","to":1},{{masks}}]}""";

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
