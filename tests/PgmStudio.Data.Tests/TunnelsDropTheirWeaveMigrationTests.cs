using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0138</c> takes the weave off a stored tunnel, and stops at one whose line would move.</summary>
[NotInParallel]
public sealed class TunnelsDropTheirWeaveMigrationTests
{
    [Test]
    [Arguments("sketch_layout_json")]
    [Arguments("refinement_json")]
    public async Task A_weave_without_waves_goes_and_the_rest_stays(string kind)
    {
        await Assert.That(await Carried(kind, """
            {"modifiers": [{"id":"way","op":"tunnel","weave":2.5,"cover":1}, {"id":"low","op":"tunnel","cover":2,"weave":0,"weave_waves":[9]}, {"op":"tunnel","weave":2,"weave_waves":[]}, {"op":"mound","rise":4}], "note":"weave"}
            """)).IsEqualTo("""
            {"modifiers": [{"id":"way","op":"tunnel","cover":1}, {"id":"low","op":"tunnel","cover":2}, {"op":"tunnel"}, {"op":"mound","rise":4}], "note":"weave"}
            """);
    }

    [Test]
    public async Task A_tunnel_that_weaves_stops_the_migration_by_its_name()
    {
        var stopped = await Assert.That(async () => { await Carried("sketch_layout_json",
            """{"modifiers":[{"id":"way","op":"tunnel","weave":2,"weave_waves":[9]}]}"""); }).ThrowsException();

        await Assert.That(stopped!.ToString()).Contains("`way`");
    }

    private static async Task<string> Carried(string kind, string stored)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 137);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 138);
            await using (var db = TestDb.Connect()) return StoredDocumentRows.Data(db, artifactId);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
