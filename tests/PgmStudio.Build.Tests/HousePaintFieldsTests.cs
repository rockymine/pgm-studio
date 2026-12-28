using System.Text.Json;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>What a house is answered where its paint states what the paint of a house cannot.</summary>
public sealed class HousePaintFieldsTests
{
    private static List<Finding> Found(string rule) =>
        [.. HousePaintFields.Check(Rules($"[{rule}]"))];

    private static List<PaintRuleJson> Rules(string json) => JsonSerializer.Deserialize<List<PaintRuleJson>>(json)!;

    private static string Rule(string masks, string more = "") =>
        $$"""{"id":"one","material":{"kind":"solid","id":4},"masks":[{{masks}}]{{more}}}""";

    [Test]
    [Arguments("")]
    [Arguments("""{"kind":"blocks","parts":["wall","roof"],"not":true}""")]
    [Arguments("""{"kind":"height","from":1,"to":2}""")]
    [Arguments("""{"kind":"blocks","blocks":["sand"]}""")]
    public async Task A_rule_that_reads_its_own_house_is_answered_nothing(string mask) =>
        await Assert.That(Found(Rule(mask))).IsEmpty();

    [Test]
    [Arguments("""{"kind":"blocks","of":"mill"}""")]
    [Arguments("""{"kind":"blocks","blocks":["water"],"side":"around"}""")]
    [Arguments("""{"kind":"blocks","parts":["chimney"]}""")]
    [Arguments("""{"kind":"blocks","parts":[]}""")]
    [Arguments("""{"kind":"slope","to":30}""")]
    [Arguments("""{"kind":"depth","to":1}""")]
    [Arguments("null")]
    public async Task A_mask_a_house_cannot_read_is_refused(string mask) =>
        await Assert.That(Found(Rule(mask)).Any(finding => finding.Severity == Severity.Refusal)).IsTrue();

    [Test]
    [Arguments(""","label":"path" """)]
    [Arguments(""","patchFloor":4""")]
    [Arguments(""","outline":{"type":"rectangle","min_x":0,"min_z":0,"max_x":2,"max_z":2}""")]
    public async Task A_field_a_house_rule_has_no_use_for_is_refused(string field) =>
        await Assert.That(Found(Rule("", field)).Any(finding => finding.Severity == Severity.Refusal)).IsTrue();

    [Test]
    public async Task A_rule_without_a_material_is_refused_and_two_rules_of_one_id_too()
    {
        await Assert.That(Found("""{"id":"bare","masks":[]}""")).IsNotEmpty();
        await Assert.That(Found($"{Rule("")},{Rule("")}")).IsNotEmpty();
    }

    [Test]
    [Arguments("""{"stack":{"bands":[]},"extent":1}""")]
    [Arguments("null")]
    [Arguments("2.5")]
    [Arguments("\"brick\"")]
    public async Task A_material_that_is_none_is_refused_by_its_field(string material) =>
        await Assert.That(Found($$"""{"id":"one","material":{{material}},"masks":[]}""").Where(finding => finding.Severity == Severity.Refusal).Any(finding => finding.Field!.StartsWith("paint[0].material", StringComparison.Ordinal))).IsTrue();

    [Test]
    public async Task The_bans_of_a_house_judge_its_rules()
    {
        var ore = """{"id":"ore","material":{"kind":"solid","id":14},"masks":[{"kind":"blocks","parts":["wall"]}]}""";

        await Assert.That(Found(ore).Select(finding => finding.Rule)).Contains(HouseStyleRules.OreMaterial);
    }

    [Test]
    public async Task The_read_of_a_rule_says_the_parts_and_the_courses() =>
        await Assert.That(HousePaintFields.PaintsOf(Rules($"[{Rule("""{"kind":"blocks","parts":["wall"]},{"kind":"height","from":1,"to":2}""")}]")[0]))
            .IsEqualTo("house: wall, courses 1 to 2 over the floor");
}
