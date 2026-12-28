using PgmStudio.Build.Reading;

namespace PgmStudio.Build.Tests;

/// <summary>What the read of the rules says each one paints.</summary>
public sealed class PaintRulePaintsTests
{
    private const string Layout = """
        {"dressing":{"pieces":[{"kind":"house","id":"mill","wings":[{"corners":[[10,4],[18,12]]}]}]},
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"keep","type":"rectangle","operation":"enclose","min_x":0,"min_z":0,"max_x":9,"max_z":9,"height":6}],"groups":[]}}],
         "paint":[RULES]}
        """;

    private static string Rule(string id, string masks) =>
        $$"""{"id":"{{id}}","material":{"kind":"solid","id":1},"masks":[{{masks}}]}""";

    [Test]
    public async Task Each_rule_says_what_it_paints()
    {
        var rules = PaintRuleReader.Of(SketchLayout.Stated(Layout.Replace("RULES", string.Join(",",
            Rule("ground", ""),
            Rule("yard", """{"kind":"blocks","of":"mill","side":"around","within":3}"""),
            Rule("wall", """{"kind":"blocks","of":"mill","parts":["wall","gable"]}"""),
            Rule("rest", """{"kind":"blocks","of":"mill"},{"kind":"blocks","of":"mill","parts":["roof"],"not":true}"""),
            Rule("floor", """{"kind":"blocks","of":"keep","parts":["floor"]}""")))));

        await Assert.That(rules.Select(rule => rule.Paints)).IsEquivalentTo(new[]
        {
            "ground, houses left out", "ground, houses left out", "house mill: wall, gable", "house mill, roof left out", "hall keep: floor",
        });
    }
}
