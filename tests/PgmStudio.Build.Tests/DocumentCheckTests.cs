using PgmStudio.World;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>What the reader finds in the documents a map holds, and that a missing one is asked nothing.</summary>
public sealed class DocumentCheckTests
{
    private const string Layout = """
        {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":1}],"groups":[]}}],
         "paint":[{"id":"p","outline":{"of":"nowhere"},"material":{"kind":"block","block":"minecraft:stone"}}]}
        """;

    private static MapIntent Intent() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }],
        Spawns = [new SpawnIntent { Id = "spawn-red", Team = "red", X = 500, Z = 500, Height = new Height.Absolute(1) }],
    };

    [Test]
    public async Task A_map_without_documents_is_asked_nothing()
    {
        var none = new MapDocuments(null, null);
        await Assert.That(DocumentCheck.Play(none)).IsEmpty();
        await Assert.That(DocumentCheck.Statements(none)).IsEmpty();
    }

    [Test]
    public async Task A_layout_alone_is_asked_for_its_drawing_and_its_paint()
    {
        var found = DocumentCheck.Statements(new MapDocuments(null, Layout)).Select(finding => finding.Rule).ToList();
        await Assert.That(found).Contains(TerrainThemeRules.HeldToNothing);
        await Assert.That(DocumentCheck.Play(new MapDocuments(null, Layout))).IsEmpty();
    }

    [Test]
    public async Task A_layout_and_an_intent_are_asked_the_play_rules_of_the_board()
    {
        var documents = new MapDocuments(Intent(), Layout);
        await Assert.That(DocumentCheck.Play(documents).Select(finding => finding.Message))
            .IsEquivalentTo(SketchPlayCheck.Check(Layout, Intent()).Select(finding => finding.Message));
        await Assert.That(DocumentCheck.Play(documents)).IsNotEmpty();
    }

    [Test]
    public async Task A_line_that_states_a_measure_is_refused_until_a_map_can_change_one()
    {
        const string layout = """
            {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":1}],"groups":[]}}],
             "dressing":{"placement":[{"id":"goal near own spawn","for":["goal"],"measure":"distance","way":"fewestBlocksWalk","to":["own spawn"],"least":10}]}}
            """;

        var found = DocumentCheck.Statements(new MapDocuments(null, layout)).Where(finding => finding.Field == "dressing.placement[0].measure");

        await Assert.That(found.Count()).IsEqualTo(1);
    }
}
