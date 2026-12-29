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
        Spawns = [new SpawnIntent { Id = "spawn-red", Team = "red", Point = new Pt(500, 1, 500) }],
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
    [Arguments("""{"id":"site not level","for":["house plan"],"most":2}""", null)]
    [Arguments("""{"id":"site not level","for":["house plan"]}""", null)]
    [Arguments("""{"id":"site not level","for":["house plan"],"measure":null,"least":null,"verdict":"report"}""", null)]
    [Arguments("""{"id":"site not level","for":["house plan"],"measure":"distance","most":2}""", "measure")]
    [Arguments("""{"id":"site not level","for":["house plan"],"to":[],"most":2}""", "to")]
    [Arguments("""{"id":"site not level","for":["house plan"],"least":3,"most":2}""", "least")]
    [Arguments("""{"id":"site not level","for":["house plan"],"most":2,"verdict":"refusal"}""", "verdict")]
    [Arguments("""{"id":"site not level","for":["house"],"most":2}""", "for")]
    [Arguments("""{"id":"goal far from my pond","for":["goal"],"least":10}""", "measure")]
    [Arguments("""{"id":"way stays open","for":["house"],"most":20,"verdict":"complaint"}""", null)]
    public async Task A_line_on_a_numbered_rule_states_only_what_a_map_may_change(string line, string? refused)
    {
        var layout = """
            {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":1}],"groups":[]}}],
             "dressing":{"placement":[LINE]}}
            """.Replace("LINE", line);

        var fields = DocumentCheck.Statements(new MapDocuments(null, layout)).Refusals
            .Select(finding => finding.Field!.Split('.').Last()).Distinct().ToList();

        if (refused is null) await Assert.That(fields).IsEmpty();
        else await Assert.That(fields).Contains(refused);
    }
}
