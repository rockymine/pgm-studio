using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0158</c> takes the field <c>snow</c> out of every theme and leaves everything else as it stands.</summary>
[NotInParallel]
public sealed class ThemesStateNoSnowMigrationTests
{
    [Test]
    [Arguments("""{"themes":{"cold":{"snow":{"depth":3},"fill":1},"warm":{"fill":2}}}""", """{"themes":{"cold":{"fill":1},"warm":{"fill":2}}}""")]
    [Arguments("""{"themes":{"cold":{"fill":1,"snow":null}}}""", """{"themes":{"cold":{"fill":1}}}""")]
    [Arguments("""{"dressing":{"styles":{"snow":{"kind":"tree"}}},"themes":{"cold":{}}}""", """{"dressing":{"styles":{"snow":{"kind":"tree"}}},"themes":{"cold":{}}}""")]
    [Arguments("""{"themes":{"snow":{"fill":1}},"mapTheme":"snow"}""", """{"themes":{"snow":{"fill":1}},"mapTheme":"snow"}""")]
    [Arguments("""{"themes":"snow"}""", """{"themes":"snow"}""")]
    public async Task Only_the_snow_of_a_theme_goes(string stored, string carried)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 157);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 158);
            await using (var db = TestDb.Connect()) await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(carried);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
