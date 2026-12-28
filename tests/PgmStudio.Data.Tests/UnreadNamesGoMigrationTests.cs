using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0160</c> takes the names no reader reads out of a stored layout or refinement, and only where they stand.</summary>
[NotInParallel]
public sealed class UnreadNamesGoMigrationTests
{
    [Test]
    [Arguments("""{"layers":[{"layout":{"shapes":[{"id":"a","intentRef":"w","tube":1,"height":3,"mirrors":false}],"groups":[{"mirrors":false}]}}]}""",
        """{"layers":[{"layout":{"shapes":[{"id":"a","height":3}],"groups":[{"mirrors":false}]}}]}""")]
    [Arguments("""{"layers":[],"modifiers":[{"op":"road","width":3}],"dressing":{"props":[{"kind":"fluid","form":"natural","edge":1.5,"depth":2},{"kind":"tree","form":"template","routeStandoff":0}]}}""",
        """{"layers":[],"modifiers":[{"op":"road"}],"dressing":{"props":[{"kind":"fluid","depth":2},{"kind":"tree","form":"template"}]}}""")]
    [Arguments("""{"bendShapes":[],"addShapes":[{"intentRef":"w","type":"rectangle"}],"addLayers":[{"shapes":[{"camber":1}]}]}""",
        """{"addShapes":[{"type":"rectangle"}],"addLayers":[{"shapes":[{}]}]}""")]
    [Arguments("""{"teams":[],"structures":{"ironCubes":[{"width":2}]}}""", """{"teams":[],"structures":{"ironCubes":[{"width":2}]}}""")]
    public async Task Only_the_unread_names_go(string stored, string carried)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 159);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 160);
            await using (var db = TestDb.Connect()) await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(carried);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
