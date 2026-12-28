using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>What the rules of a theme may not state, and where a fault in one is named.</summary>
public sealed class ThemeFieldsTests
{
    private const string Stone = """
        "material": {"kind": "solid", "id": 1}
        """;

    private static Findings Checked(string rules) => ThemeFields.Check(TerrainThemeJson.Deserialize($$"""{"paint": [{{rules}}]}""").Paint);

    [Test]
    [Arguments("""{"kind": "depth", "to": 3}""")]
    [Arguments("""{"kind": "slope", "from": 45}""")]
    [Arguments("""{"kind": "blocks", "blocks": ["air"], "side": "beside", "within": 1.5, "not": true}""")]
    [Arguments("""{"kind": "blocks", "of": "void", "side": "beside"}""")]
    [Arguments("""{"kind": "noise", "scale": 8, "from": 0.6}""")]
    public async Task The_masks_of_ground_are_taken(string mask)
        => await Assert.That(Checked($$"""{"id": "a", "masks": [{{mask}}], {{Stone}} }""").Select(finding => finding.Message)).IsEmpty();

    [Test]
    [Arguments("""{"id": "a", "masks": [{"kind": "blocks", "of": "road", "blocks": ["dirt"]}], STONE}""", "paint[0].masks[0].of")]
    [Arguments("""{"id": "a", "masks": [{"kind": "blocks", "of": "void", "side": "beside", "parts": ["roof"]}], STONE}""", "paint[0].masks[0].parts")]
    [Arguments("""{"id": "a", "masks": [{"kind": "blocks", "blocks": ["air"]}], STONE}""", "paint[0].masks")]
    [Arguments("""{"id": "a", "label": "Road", STONE}""", "paint[0].label")]
    [Arguments("""{"id": "a", "patchFloor": 4, STONE}""", "paint[0].patchFloor")]
    [Arguments("""{"id": "a", "outline": {"type": "rectangle", "min_x": 0, "max_x": 4, "min_z": 0, "max_z": 4}, STONE}""", "paint[0].outline")]
    public async Task What_a_theme_cannot_say_is_refused_where_it_stands(string rule, string field)
    {
        var findings = Checked(rule.Replace("STONE", Stone));

        await Assert.That(findings.Refuses).IsTrue();
        await Assert.That(findings.Select(finding => finding.Field)).Contains(field);
    }

    [Test]
    public async Task Two_rules_with_one_id_are_refused()
        => await Assert.That(Checked($$"""{"id": "a", {{Stone}} }, {"id": "a", {{Stone}} }""").Refuses).IsTrue();

    [Test]
    public async Task A_pattern_without_a_rise_is_named_on_a_face_and_not_on_a_top()
    {
        const string field = """
            "material": {"kind": "noise", "seed": 1, "scale": 8, "octaves": 2, "stops": [{"kind": "solid", "id": 1}, {"kind": "solid", "id": 4}]}
            """;
        var findings = Checked($$"""{"id": "face", {{field}} }, {"id": "top", "masks": [{"kind": "depth", "to": 1}], {{field}} }""");

        await Assert.That(findings.Single().Rule).IsEqualTo(TerrainThemeRules.FlatFieldOnAFace);
        await Assert.That(findings.Single().Field).IsEqualTo("paint[0].material.rise");
    }
}
