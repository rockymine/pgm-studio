using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// What a reset relies on: a schema rolled back and migrated up again is the schema a fresh database gets, and
/// neither holds a row outside the ledger.
/// </summary>
[NotInParallel]
public sealed class SchemaResetTests
{
    [Test]
    [Arguments(0L)]
    [Arguments(144L)]
    public async Task A_schema_taken_down_and_up_again_equals_a_fresh_one(long version)
    {
        await TestDb.RebuildSchemaAsync();
        var fresh = Snapshot();

        SchemaMigrator.MigrateDown(TestDb.ConnectionString, version);
        await TestDb.ResetSchemaAsync();

        await Assert.That(fresh.Rows).IsEmpty();
        var again = Snapshot();
        await Assert.That(again.Rows).IsEmpty();
        await Assert.That(string.Join('\n', again.Schema)).IsEqualTo(string.Join('\n', fresh.Schema));
    }

    private static (List<string> Schema, List<string> Rows) Snapshot()
    {
        using var db = TestDb.Connect();
        var columns = db.Query<string>(
            "SELECT CONCAT_WS(' ', table_name, column_name, column_type, is_nullable, IFNULL(column_default, '-'), IFNULL(collation_name, '-'), extra) "
            + "FROM information_schema.columns WHERE table_schema = DATABASE() ORDER BY table_name, column_name").ToList();
        var indexes = db.Query<string>(
            "SELECT CONCAT_WS(' ', table_name, index_name, seq_in_index, column_name, non_unique) "
            + "FROM information_schema.statistics WHERE table_schema = DATABASE() ORDER BY table_name, index_name, seq_in_index").ToList();
        var keys = db.Query<string>(
            "SELECT CONCAT_WS(' ', table_name, constraint_name, referenced_table_name, delete_rule, update_rule) "
            + "FROM information_schema.referential_constraints WHERE constraint_schema = DATABASE() ORDER BY table_name, constraint_name").ToList();
        var tables = db.Query<string>(
            "SELECT table_name FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name <> 'VersionInfo'").ToList();
        var rows = tables.Where(table => db.Execute<long>($"SELECT COUNT(*) FROM `{table}`") > 0).ToList();
        return ([.. columns, .. indexes, .. keys], rows);
    }
}
