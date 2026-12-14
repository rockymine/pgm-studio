using LinqToDB;
using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// <c>M0110</c> compiles every stored plan, a <c>plan</c> row and a map's <c>plan_json</c> document alike, into the
/// sketch it builds and keeps it in <c>sketch_archive</c>; the plan table and the maps' plan documents go. Rolls
/// the schema back and forward, so it runs apart from every other database test.
/// </summary>
[NotInParallel]
public sealed class PlansBecomeSketchesMigrationTests
{
    private const string Plan = """
        {"plan":2,"globals":{"cell":4,"symmetry":"rot_180"},
         "pieces":[{"id":"yard","role":"spawn","rect":[-3,6,6,4]},{"id":"lane","role":"piece","rect":[-2,1,4,5]}],
         "placements":{"spawns":[{"piece":"yard","at":[12,8],"facing":"front"}]}}
        """;

    [Test]
    public async Task Every_stored_plan_is_kept_as_the_sketch_it_builds()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 109);
        try
        {
            await using (var db = TestDb.Connect())
            {
                db.Execute("INSERT INTO `plan` (name, origin, plan_json, content_hash, seed, composer_version, created_at, updated_at) "
                           + "VALUES ('row', 'generated', @plan, REPEAT('0', 64), 7, 'v1', NOW(), NOW())",
                    new DataParameter("plan", Plan));
                StoredDocumentRows.Artifact(db, "planned", "plan_json", Plan);
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 110);

            await using (var db = TestDb.Connect())
            {
                var kept = db.Query<Archived>(
                    "SELECT origin AS Origin, map_slug AS Slug, layout_json AS Layout, intent_json AS Intent FROM sketch_archive ORDER BY id").ToList();
                await Assert.That(kept.Select(row => row.Origin)).IsEquivalentTo(["generated", "map"]);
                await Assert.That(kept[1].Slug).IsEqualTo("planned");
                foreach (var row in kept)
                {
                    await Assert.That(row.Layout).Contains("\"shapes\"");
                    await Assert.That(row.Intent).Contains("spawn-red");
                }
                await Assert.That(db.Execute<long>("SELECT COUNT(*) FROM map_artifact WHERE kind = 'plan_json'")).IsEqualTo(0);
                await Assert.That(db.Execute<long>(
                    "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name = 'plan'")).IsEqualTo(0);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }

    private sealed class Archived
    {
        public string Origin { get; set; } = "";
        public string? Slug { get; set; }
        public string Layout { get; set; } = "";
        public string Intent { get; set; } = "";
    }
}
