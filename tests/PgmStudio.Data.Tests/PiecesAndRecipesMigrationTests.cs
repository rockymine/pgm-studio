using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0161</c> writes a stored layout or refinement in the words piece and recipe: the lists, the key a
/// piece names its recipe by, the kind on the piece, the layer's piece and a placement line's id.</summary>
[NotInParallel]
public sealed class PiecesAndRecipesMigrationTests
{
    [Test]
    [Arguments("""{"layers":[{"thing":"barn"}],"things":[{"id":"barn","kind":"object"}]}""",
        """{"layers":[{"piece":"barn"}],"pieces":[{"id":"barn","kind":"object"}]}""")]
    [Arguments("""{"dressing":{"styles":{"boat":{"kind":"recipe","label":"object","parts":[]}},"props":[{"kind":"recipe","id":"a","style":"boat"},{"kind":"tree","id":"b","style":"oak"}]}}""",
        """{"dressing":{"recipes":{"boat":{"kind":"blocks","parts":[]}},"pieces":[{"kind":"object","id":"a","recipe":"boat"},{"kind":"tree","id":"b","recipe":"oak"}]}}""")]
    [Arguments("""{"dressing":{"styles":{"pine":{"kind":"recipe","label":"tree","parts":[]}},"props":[{"kind":"recipe","style":"pine"}]}}""",
        """{"dressing":{"recipes":{"pine":{"kind":"blocks","parts":[]}},"pieces":[{"kind":"tree","recipe":"pine"}]}}""")]
    [Arguments("""{"dressing":{"styles":{"span":{"kind":"recipe","label":"bridge","parts":[]}},"props":[{"kind":"recipe","style":"span"}]}}""",
        """{"dressing":{"recipes":{"span":{"kind":"blocks","parts":[]}},"pieces":[{"kind":"bridge","recipe":"span"}]}}""")]
    [Arguments("""{"addLayers":[{"thing":"barn"}],"dressing":{"props":[{"kind":"house","style":{"library":"croft"}}],"placement":[{"id":"prop off tree","for":["house"]}]}}""",
        """{"addLayers":[{"piece":"barn"}],"dressing":{"pieces":[{"kind":"house","recipe":{"library":"croft"}}],"placement":[{"id":"piece off tree","for":["house"]}]}}""")]
    [Arguments("""{"teams":[],"destroyables":[{"style":"pillar-1"}]}""", """{"teams":[],"destroyables":[{"style":"pillar-1"}]}""")]
    public async Task The_stored_document_speaks_of_pieces_and_recipes(string stored, string carried)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 160);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect()) artifactId = StoredDocumentRows.Artifact(db, "board", "sketch_layout_json", stored);
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 161);
            await using (var db = TestDb.Connect()) await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(carried);
        }
        finally
        {
            await TestDb.ResetSchemaAsync();
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
