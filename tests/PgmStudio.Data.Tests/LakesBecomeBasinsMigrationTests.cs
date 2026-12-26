using System.Text.Json.Nodes;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0127</c> carries each stored lake to a crater and a basin of water, with the rules that named it.</summary>
[NotInParallel]
public sealed class LakesBecomeBasinsMigrationTests
{
    private const string Layout = """
        {"modifiers":[
           {"id":"mere","name":"The mere","op":"lake","level":9,"depth":3,"bed_material":{"kind":"solid","id":12},"mask":{"areas":[{"kind":"ellipse","at":[-24,0],"rx":8,"rz":6}]}},
           {"id":"tarn","op":"lake","bed_material":{"kind":"solid","id":12},"mask":{"areas":[{"kind":"ellipse","at":[20.5,0.5],"rx":4,"rz":4}],"mirror":false}},
           {"id":"dry","op":"lake","off":true,"level":9,"mask":{"areas":[{"kind":"ellipse","at":[0,10],"rx":4,"rz":4}],"mirror":true}},
           {"id":"fed","op":"lake","level":9,"mask":{"areas":[{"kind":"ellipse","at":[0,-10],"rx":4,"rz":4}],"mirror":true}},
           {"id":"beck","op":"river","mask":{"areas":[{"kind":"line","points":[[0,-10],[30,-10]],"width":3}]}}],
         "paint":[{"id":"edge","material":{"kind":"solid","id":13},"near":{"modifier":"mere","width":2}}],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-40,"min_z":-20,"max_x":40,"max_z":20,"height":10}],"groups":[]}}]}
        """;

    private const string Joined = """
        {"modifiers":[
           {"id":"pool","op":"lake","leaves":["rock"],"mask":{"areas":[{"kind":"ellipse","at":[0,0],"rx":10,"rz":10},{"kind":"ellipse","at":[-4,12],"rx":5,"rz":5}],"mirror":false}},
           {"id":"pool-2","op":"noise","off":true,"mask":{"areas":[{"kind":"ellipse","at":[30,0],"rx":3,"rz":3}]}}],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-40,"min_z":-30,"max_x":40,"max_z":30,"height":10}],"groups":[]}}]}
        """;

    [Test]
    public async Task Two_overlapping_areas_of_a_one_sided_lake_hold_one_water_with_no_dry_column()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 126);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", Joined);

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 127);
            string carried;
            await using (var db = TestDb.Connect())
                carried = StoredDocumentRows.Data(db, artifactId);
            var coast = JsonNode.Parse(carried)!["modifiers"]!.AsArray().Single(modifier => (string)modifier!["op"]! == "coast")!;
            var ids = JsonNode.Parse(carried)!["modifiers"]!.AsArray().Select(modifier => (string)modifier!["id"]!).ToList();
            await Assert.That(ids).IsEquivalentTo(["pool", "pool-3", "pool-water", "pool-2"]);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
            await using (var db = TestDb.Connect())
                carried = StoredDocumentRows.Data(db, artifactId);
            var water = SketchRasterizer.WaterOf(carried);
            var inside = RegionSpan.Cells(new Rectangle(-10, -10, 10, 17)).Where(column =>
                Math.Pow(column.Centre[0], 2) + Math.Pow(column.Centre[1], 2) < 81
                || Math.Pow(column.Centre[0] + 4, 2) + Math.Pow(column.Centre[1] - 12, 2) < 16).ToList();

            await Assert.That(inside.Where(column => !water.ContainsKey(column))).IsEmpty();
            await Assert.That((double)coast["level"]!).IsEqualTo(9).Because("the ground round both areas stands at 10");
            await Assert.That((string)coast["leaves"]![0]!).IsEqualTo("rock");
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }

    private const string Sloped = """
        {"modifiers":[
           {"id":"brim","op":"lake","level":9,"mask":{"areas":[{"kind":"ellipse","at":[0,0],"rx":6,"rz":6}]}}],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"high","type":"rectangle","operation":"add","min_x":-30,"min_z":-20,"max_x":0,"max_z":20,"height":10},
           {"id":"low","type":"rectangle","operation":"add","min_x":0,"min_z":-20,"max_x":30,"max_z":20,"height":6}],"groups":[]}}]}
        """;

    [Test]
    public async Task A_lake_whose_basin_would_leak_becomes_a_coast()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 126);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", Sloped);

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 127);
            await using (var db = TestDb.Connect())
            {
                var layout = JsonNode.Parse(StoredDocumentRows.Data(db, artifactId))!;
                var ops = layout["modifiers"]!.AsArray().Select(modifier => (string)modifier!["op"]!);
                await Assert.That(ops).IsEquivalentTo(["crater", "coast"]);
                await Assert.That(layout["dressing"]).IsNull();
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }

    [Test]
    public async Task A_lake_becomes_a_crater_with_its_water_and_a_second_run_changes_nothing()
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
            var modifiers = layout["modifiers"]!.AsArray().ToDictionary(modifier => (string)modifier!["id"]!, modifier => modifier!);
            var basins = layout["dressing"]!["props"]!.AsArray();
            var paint = layout["paint"]!.AsArray();

            await Assert.That(modifiers.Keys).IsEquivalentTo(["mere", "tarn", "tarn-water", "dry", "fed", "fed-water", "beck"]);
            await Assert.That((double)modifiers["mere"]["floor"]!).IsEqualTo(6);
            await Assert.That((double)modifiers["mere"]["mask"]!["areas"]![0]!["rx"]!).IsEqualTo(20);
            await Assert.That((string)modifiers["mere"]["name"]!).IsEqualTo("The mere");
            await Assert.That((bool)modifiers["dry"]["off"]!).IsTrue();
            await Assert.That((double)modifiers["dry"]["mask"]!["areas"]![0]!["rx"]!).IsEqualTo(4)
                        .Because("a rule near a switched-off lake keeps its reach");

            await Assert.That(basins.Select(basin => (string)basin!["id"]!)).IsEquivalentTo(["mere-water"])
                        .Because("a one-sided pond, or one a river meets, is a coast");
            await Assert.That((double)basins[0]!["level"]!).IsEqualTo(8);
            await Assert.That((double)modifiers["tarn-water"]["level"]!).IsEqualTo(9).Because("the ground round it stands at 10");
            await Assert.That((int)modifiers["tarn-water"]["bed_material"]!["id"]!).IsEqualTo(12);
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
