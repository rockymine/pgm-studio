using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0126</c> states mouth 4 on each stored tunnel that states none and leaves every other carve as it was.</summary>
[NotInParallel]
public sealed class TunnelsStateTheirMouthMigrationTests
{
    private const string Layout = """
        {"modifiers":[{"id":"a","op":"tunnel","cover":3},{"id":"b","op":"tunnel","mouth":0},{"id":"c","op":"tunnel","mouth":1},{"id":"d","op":"tunnel","mouth":null},{"id":"e","op":"shaft"}]}
        """;

    private const string Carried = """
        {"modifiers":[{"id":"a","op":"tunnel","mouth":4,"cover":3},{"id":"b","op":"tunnel","mouth":0},{"id":"c","op":"tunnel","mouth":1},{"id":"d","op":"tunnel","mouth":4},{"id":"e","op":"shaft"}]}
        """;

    [Test]
    public async Task Only_a_tunnel_that_states_no_mouth_is_given_one_and_a_second_run_changes_nothing()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 125);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", Layout);

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 126);
            await using (var db = TestDb.Connect())
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(Carried);

            SchemaMigrator.MigrateDown(TestDb.ConnectionString, 125);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 126);
            await using (var db = TestDb.Connect())
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(Carried);
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
