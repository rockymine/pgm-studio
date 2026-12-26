using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0149</c> takes four words off a stored tunnel, and stops at one that moves its floor.</summary>
[NotInParallel]
public sealed class TunnelFloorsStandInTheirPointsMigrationTests
{
    [Test]
    [Arguments("sketch_layout_json")]
    [Arguments("refinement_json")]
    public async Task A_word_that_says_nothing_goes_and_the_rest_stays(string kind)
    {
        await Assert.That(await Carried(kind, """
            {"modifiers": [{"id":"way","op":"tunnel","sag":0,"cover":1,"undulation":0,"max_climb":0,"level_mouths":false}, {"id":"low","op":"tunnel","sag":2,"cover":2}, {"id":"deep","op":"tunnel","brush":"tube","sag":null}, {"op":"mound","rise":4}]}
            """)).IsEqualTo("""
            {"modifiers": [{"id":"way","op":"tunnel","cover":1}, {"id":"low","op":"tunnel","cover":2}, {"id":"deep","op":"tunnel","brush":"tube"}, {"op":"mound","rise":4}]}
            """);
    }

    [Test]
    [Arguments("""{"id":"way","op":"tunnel","brush":"tube","sag":1}""", "sag")]
    [Arguments("""{"id":"way","op":"tunnel","undulation":1.5}""", "undulation")]
    [Arguments("""{"id":"way","op":"tunnel","max_climb":0.5}""", "max_climb")]
    [Arguments("""{"id":"way","op":"tunnel","level_mouths":true}""", "level_mouths")]
    public async Task A_word_that_moves_the_floor_stops_the_migration_by_the_tunnel_name(string tunnel, string word)
    {
        var stopped = await Assert.That(async () => { await Carried("sketch_layout_json", $$"""{"modifiers":[{{tunnel}}]}"""); })
            .ThrowsException();

        await Assert.That(stopped!.ToString()).Contains($"`way` states `{word}`");
    }

    private static async Task<string> Carried(string kind, string stored)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 148);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", kind, stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 149);
            await using (var db = TestDb.Connect()) return StoredDocumentRows.Data(db, artifactId);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
