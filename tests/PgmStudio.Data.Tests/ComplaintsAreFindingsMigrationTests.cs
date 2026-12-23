using LinqToDB;
using LinqToDB.Async;
using PgmStudio.Data.Schema;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0123</c> drops the stored complaints of a composed board and keeps the rest of its card.</summary>
[NotInParallel]
public sealed class ComplaintsAreFindingsMigrationTests
{
    [Test]
    public async Task A_board_loses_its_count_and_its_complaints_and_keeps_its_spend()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 122);
        try
        {
            await using (var db = TestDb.Connect())
                await db.InsertAsync(new ComposedBoardRow
                {
                    ComposerVersion = "v", Band = "micro", Symmetry = "rot_180", Cell = 4, Seed = 1, WoolCount = 1, Wools = "", Hub = "",
                    Frontline = "", LayoutJson = "{}", IntentJson = "{}", Svg = "", Complaints = 1,
                    CardJson = """{"complaints":[{"criterion":"lane width","says":"8 blocks"}],"spend":{"band":"micro"}}""",
                });

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 123);

            await using (var db = TestDb.Connect())
            {
                var row = await db.ComposedBoards.SingleAsync();
                await Assert.That(row.Complaints).IsNull();
                await Assert.That(row.CardJson.Replace(" ", "")).IsEqualTo("""{"spend":{"band":"micro"}}""");
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
