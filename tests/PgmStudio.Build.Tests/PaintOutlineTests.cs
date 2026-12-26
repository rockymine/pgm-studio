using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>A paint rule held to an outline of its own, and the blocks it may replace, as a layout states them.</summary>
public sealed class PaintOutlineTests
{
    private static string Ruled(string fields) =>
        $$"""{"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},"layers":[],"paint":[{"id":"plaza","material":{"kind":"solid","id":1},{{fields}}}]}""";

    private static IReadOnlySet<Column> Cells(string outline) =>
        TerrainThemeScope.RulesOf(SketchLayout.Parse(Ruled($"\"outline\":{outline}")))!.Single().Masks.OfType<CellsMask>().Single().Cells;

    [Test]
    [Arguments("""{"type":"rectangle","min_x":10,"min_z":4,"max_x":13,"max_z":6}""", 6)]
    [Arguments("""{"type":"polygon","vertices":[[10,4],[13,4],[13,6],[10,6]]}""", 6)]
    [Arguments("""{"type":"polyline","vertices":[[10,5],[20,5]],"radius":1}""", 20)]
    public async Task A_rule_lays_on_the_columns_of_its_outline_and_of_every_image(string outline, int drawn)
    {
        var cells = Cells(outline);

        await Assert.That(cells.Count).IsEqualTo(2 * drawn);
        await Assert.That(cells.Contains((10, 4))).IsTrue();
        await Assert.That(cells.Contains((-11, -5))).IsTrue().Because("a half turn sets the block there");
    }

    [Test]
    public async Task A_line_curves_through_its_points_as_a_drawn_road_does()
    {
        var cells = Cells("""{"type":"polyline","vertices":[[10,10],[30,40],[50,10]],"radius":1}""");

        await Assert.That(cells.Any(cell => cell.Z > 0 && cell.Z >= 40)).IsTrue().Because("the curve rounds the middle point");
    }

    [Test]
    [Arguments("""{"type":"board"}""", SketchRules.NamesNothing, "type")]
    [Arguments("""{"type":"point","vertices":[[0,0]]}""", SketchRules.NamesNothing, "type")]
    [Arguments("""{"type":"ellipse","center_x":0,"center_z":0}""", SketchRules.DrawsNothing, "radius")]
    [Arguments("""{"type":"polygon","vertices":[[0,0],[9,0],[9,1e999]]}""", SketchRules.DrawsNothing, "vertices")]
    public async Task An_outline_that_draws_nothing_is_refused_by_its_field(string outline, string rule, string field)
    {
        var finding = Refused($"\"outline\":{outline}").Single();

        await Assert.That((finding.Rule, finding.Field)).IsEqualTo((rule, $"paint[0].outline.{field}"));
        await Assert.That(finding.Message).Contains("paint rule 'plaza'");
    }

    [Test]
    [Arguments("""[{"id":2},{"data":1}]""", "paint[0].replaces[1].id")]
    [Arguments("""[{"id":0}]""", "paint[0].replaces[0].id")]
    [Arguments("""[{"id":300}]""", "paint[0].replaces[0].id")]
    public async Task A_replaced_block_without_a_number_a_block_has_is_refused(string blocks, string field) =>
        await Assert.That(Refused($"\"replaces\":{blocks}").Single().Field).IsEqualTo(field);

    [Test]
    public async Task An_empty_list_of_replaced_blocks_is_a_complaint() =>
        await Assert.That(SketchLayoutCheck.Check(Ruled("\"replaces\":[]"), LayoutReading.Document).Single(found => found.Field == "paint[0].replaces").Severity)
            .IsEqualTo(Severity.Complaint);

    private static IEnumerable<Finding> Refused(string fields) =>
        SketchLayoutCheck.Check(Ruled(fields), LayoutReading.Document).Where(found => found.Severity == Severity.Refusal);
}
