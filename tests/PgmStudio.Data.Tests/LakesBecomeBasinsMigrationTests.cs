using System.Text.Json.Nodes;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0127</c> carries each stored lake to a crater and a basin of water, with the rules that named it.</summary>
[NotInParallel]
public sealed class LakesBecomeBasinsMigrationTests
{
    private const string Layout = """
        {"modifiers":[{"id":"mere","op":"lake","level":9,"depth":3,"bed_material":{"kind":"solid","id":12},"mask":{"areas":[{"kind":"ellipse","at":[0,0],"rx":8,"rz":6}],"mirror":false}},
                      {"id":"tarn","op":"lake","mask":{"areas":[{"kind":"ellipse","at":[20.5,0.5],"rx":4,"rz":4}],"mirror":false}}],
         "paint":[{"id":"edge","material":{"kind":"solid","id":13},"near":{"modifier":"mere","width":2}}],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-40,"min_z":-20,"max_x":40,"max_z":20,"height":10}],"groups":[]}}]}
        """;

    [Test]
    public async Task A_lake_becomes_a_crater_and_a_basin_at_its_level_and_a_second_run_changes_nothing()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 126);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", Layout);

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 127);
            string carried;
            await using (var db = TestDb.Connect())
                carried = StoredDocumentRows.Data(db, artifactId);
            var layout = JsonNode.Parse(carried)!;
            var modifiers = layout["modifiers"]!.AsArray();
            var basins = layout["dressing"]!["props"]!.AsArray();
            var paint = layout["paint"]!.AsArray();

            await Assert.That(modifiers.Select(modifier => (string)modifier!["op"]!)).IsEquivalentTo(["crater", "crater"]);
            await Assert.That((double)modifiers[0]!["floor"]!).IsEqualTo(6);
            await Assert.That((double)modifiers[0]!["mask"]!["areas"]![0]!["rx"]!).IsEqualTo(20);
            await Assert.That(basins.Select(basin => (string)basin!["id"]!)).IsEquivalentTo(["mere-water", "tarn-water"]);
            await Assert.That((double)basins[0]!["level"]!).IsEqualTo(8);
            await Assert.That((double)basins[1]!["level"]!).IsEqualTo(8).Because("the ground round it stands at 10, so the lake stood at 9");
            await Assert.That(paint.Select(rule => (string)rule!["near"]!["fluid"]!)).IsEquivalentTo(["mere-water", "mere-water"]);
            await Assert.That((string)paint[0]!["id"]!).IsEqualTo("mere-water-bed");

            SchemaMigrator.MigrateDown(TestDb.ConnectionString, 126);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 127);
            await using (var db = TestDb.Connect())
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(carried);
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
