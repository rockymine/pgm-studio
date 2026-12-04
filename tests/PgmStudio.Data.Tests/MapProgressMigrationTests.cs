using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// <c>M0098</c> renames <c>map.stage</c> to <c>map.progress</c>: every row keeps the word it held, a row inserted
/// without one still starts at <c>edit</c>, and no <c>stage</c> column is left. Rolls the schema back and
/// forward, so it runs apart from every other database test.
/// </summary>
[NotInParallel]
public sealed class MapProgressMigrationTests
{
    [Test]
    public async Task Every_map_keeps_its_word_under_the_new_column()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 97);
        try
        {
            await using (var db = TestDb.Connect())
            {
                foreach (var word in (string[])["sketch", "configure", "edit"])
                    db.Execute("INSERT INTO map (slug, stage) VALUES (@slug, @word)",
                        new DataParameter("slug", $"at-{word}"), new DataParameter("word", word));
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 98);

            await using (var db = TestDb.Connect())
            {
                var kept = db.Query(row => (Slug: row.GetString(0), Progress: row.GetString(1)),
                    "SELECT slug, progress FROM map").ToDictionary(row => row.Slug, row => row.Progress);
                await Assert.That(kept).IsEquivalentTo(new Dictionary<string, string>
                {
                    ["at-sketch"] = "sketch", ["at-configure"] = "configure", ["at-edit"] = "edit",
                });

                db.Execute("INSERT INTO map (slug) VALUES ('unstated')");
                await Assert.That(db.Execute<string>("SELECT progress FROM map WHERE slug = 'unstated'")).IsEqualTo("edit")
                    .Because("the column keeps its default");
                await Assert.That(db.Execute<long>("SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = DATABASE() "
                                                   + "AND table_name = 'map' AND column_name = 'stage'")).IsEqualTo(0L);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
