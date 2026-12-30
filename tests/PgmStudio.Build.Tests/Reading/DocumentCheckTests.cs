using PgmStudio.Measures;
using PgmStudio.Criteria;
using PgmStudio.Build.Place;
using System.Text.Json;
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
    [Arguments("""{"id":"site not level","for":["house plan"],"most":2}""", null)]
    [Arguments("""{"id":"site not level","for":["house plan"]}""", null)]
    [Arguments("""{"id":"site not level","for":["house plan"],"measure":null,"least":null,"verdict":"report"}""", null)]
    [Arguments("""{"id":"site not level","for":["house plan"],"measure":"distance","most":2}""", "measure")]
    [Arguments("""{"id":"site not level","for":["house plan"],"to":[],"most":2}""", "to")]
    [Arguments("""{"id":"site not level","for":["house plan"],"least":3,"most":2}""", "least")]
    [Arguments("""{"id":"site not level","for":["house plan"],"most":2,"verdict":"refusal"}""", "verdict")]
    [Arguments("""{"id":"site not level","for":["house"],"most":2}""", "for")]
    [Arguments("""{"id":"goal far from my pond","for":["goal"],"least":10}""", "measure")]
    [Arguments("""{"id":"wool from spawm","for":["woolRoom"],"least":60}""", "id")]
    [Arguments("""{"id":"my low ladder","for":["carve"],"measure":"cover","way":"underneath","parts":["ladder"],"least":1}""", "measure")]
    [Arguments("""{"id":"my wool walk","for":["woolRoom"],"measure":"distance","way":"fewestBlocksWalk","to":["own spawn"],"least":60}""", null)]
    [Arguments("""{"id":"my wool walk","for":["woolRoom"],"measure":"distance","way":"fewestBlocksWalk","to":["own spawn"],"least":60,"verdict":"decline"}""", "verdict")]
    [Arguments("""{"id":"my wool walk","for":["woolRoom"],"measure":"distance","way":"fewestBlocksWalk","to":["own spawn"]}""", "least")]
    [Arguments("""{"id":"my wool walk","for":["woolRoom"],"measure":"sight","way":"ahead","to":["own spawn"],"least":60}""", "measure")]
    [Arguments("""{"id":"my wool walk","for":["woolRoom"],"measure":"distance","way":"fewestBlocksWalk","to":["enemy spawn"],"least":60}""", null)]
    [Arguments("""{"id":"my wool walk","for":["woolRoom"],"measure":"distance","way":"fewestBlocksWalk","to":["banana"],"least":60}""", "to")]
    [Arguments("""{"id":"my wool walk","for":["woolRoom"],"measure":"distance","way":"fewestBlocksWalk","to":["own spawn"],"only":["house"],"least":60}""", "only")]
    [Arguments("""{"id":"my road","for":["map"],"measure":"extent","way":"count","at":"missing","to":["fluid"],"only":["path"],"most":3}""", null)]
    [Arguments("""{"id":"my road","for":["map"],"measure":"extent","way":"count","at":"missing","to":["fluid"],"only":["banana"],"most":3}""", "only")]
    [Arguments("""{"id":"my road","for":["map"],"measure":"extent","way":"count","at":"missing","to":["fluid"],"without":["banana"],"most":3}""", "without")]
    [Arguments("""{"id":"my far goal","for":["goal"],"measure":"distance","way":"fewestBlocksWalk","to":["own spawn"],"least":60}""", null)]
    [Arguments("""{"id":"my far goal","for":["goal"],"measure":"distance","way":"fewestBlocksWalk","to":["own spawn"],"without":["house"],"least":60}""", "without")]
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

    /// <summary>A refused own line gets one message, naming what it stated.</summary>
    [Test]
    public async Task A_refused_own_line_is_told_once()
    {
        var layout = """
            {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":1}],"groups":[]}}],
             "dressing":{"placement":[{"id":"far trees","for":["tree"],"measure":"distance","way":"fewestBlocksWalk","to":["own spawn"],"least":60}]}}
            """;

        var told = DocumentCheck.Statements(new MapDocuments(null, layout)).Refusals.ToList();

        await Assert.That(told.Count).IsEqualTo(1);
        await Assert.That(told[0].Message).Contains("distance fewestBlocksWalk for tree");
    }

    /// <summary>What the studio prints for a rule is accepted when a map sends it back, whole or as a lift.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Every_printed_line_is_accepted_sent_back(bool lift)
    {
        var refused = new List<string>();
        foreach (var rule in CriteriaCatalogue.All.Where(rule => !PlacementRules.SaidByMasks(rule.Name) && (!lift || rule.Verdict != Severity.Refusal)))
        {
            var line = lift ? new PlacementRuleJson { Id = rule.Name, For = [.. PlacementRules.ForOf(rule)] } : PlacementRules.MeasureLineOf(rule);
            if (line is null) continue;
            var layout = """
                {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":1}],"groups":[]}}],
                 "dressing":{"placement":[LINE]}}
                """.Replace("LINE", JsonSerializer.Serialize(line, DressingJson.Options));
            refused.AddRange(DocumentCheck.Statements(new MapDocuments(null, layout)).Refusals.Select(finding => finding.Message));
        }

        await Assert.That(refused).IsEmpty();
    }

    [Test]
    public async Task A_rule_that_declines_without_a_number_may_be_turned_to_a_report()
    {
        const string layout = """
            {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":1}],"groups":[]}}],
             "dressing":{"placement":[{"id":"trees apart","for":["tree"],"verdict":"report"}]}}
            """;

        await Assert.That(DocumentCheck.Statements(new MapDocuments(null, layout)).Refusals).IsEmpty();
    }

    [Test]
    [Arguments("oak", true)]
    [Arguments("elm", false)]
    public async Task A_narrowed_line_counts_by_recipe_as_by_id(string word, bool covered)
    {
        var rule = new StatedRule("trees apart", [word]);

        await Assert.That(rule.Covers(PieceKinds.Tree, null, "t1", "oak")).IsEqualTo(covered);
        await Assert.That(StatedRule.About([rule], PieceKinds.Tree, null, "t1", "oak")!.Count).IsEqualTo(covered ? 1 : 0);
    }
}
