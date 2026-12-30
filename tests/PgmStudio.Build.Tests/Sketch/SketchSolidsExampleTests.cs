using PgmStudio.Vocabulary;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>The example <c>every-solid</c>: it parses, the gate names none of its solids, and it builds the ground
/// the sketch document says it does.</summary>
public sealed class SketchSolidsExampleTests
{
    private static string DocumentedBoard()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        var path = Path.Combine("docs", "examples", "sketch", "every-solid.json");
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, path)))
            directory = directory.Parent;
        using var example = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(directory!.FullName, path)));
        return example.RootElement.GetProperty("body").GetRawText();
    }

    [Test]
    public async Task The_documented_board_parses_and_the_gate_names_none_of_its_solids()
    {
        var layout = SketchLayout.Parse(DocumentedBoard())!;

        await Assert.That(layout.Layers!.SelectMany(layer => layer.Shapes).Select(shape => shape.Type).Distinct())
            .IsEquivalentTo(["rectangle", "box", "sphere", "cylinder"]);
        var findings = SketchLayoutCheck.Check(layout.ToJson());
        await Assert.That(findings.Where(finding => finding.Rule is SketchRules.NamesNothing or SketchRules.DrawsNothing
                                                    or SketchRules.DrawsNoArea or SketchRules.UnbuildableHeight)).IsEmpty();
    }

    [Test]
    public async Task The_documented_board_builds_what_the_prose_says()
    {
        var columns = SketchRasterizer.RasterizeColumns(DocumentedBoard());

        var ground = columns.Where(segment => segment.Layer == "ground").ToList();
        await Assert.That(ground.Single(segment => segment.X == 8 && segment.Z == 0).YTop).IsEqualTo(22)
            .Because("the monolith stands from 8 to 22, one mass with the plate under it");
        await Assert.That(ground.Max(segment => segment.YTop)).IsEqualTo(22).Because("the monolith is the tallest body");
    }
}
