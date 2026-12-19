using System.Text.RegularExpressions;

namespace PgmStudio.Geom.Tests;

/// <summary>The one fold: which member stands for an orbit, and which code may still ask the symmetry leaf directly.</summary>
public sealed class FoldTests
{
    [Test]
    [Arguments("rot_180")]
    [Arguments("rot_90")]
    [Arguments("mirror_x")]
    [Arguments("mirror_d2")]
    public async Task Every_image_of_a_point_answers_the_same_canonical_member(string mode)
    {
        var fold = new Fold(mode, 0.5, 0.5);
        var canonical = fold.Canonical(7.3, -2.6);
        for (var k = 1; k < fold.Order; k++)
        {
            var (x, z) = fold.Point(7.3, -2.6, k);
            await Assert.That(fold.Canonical(x, z)).IsEqualTo(canonical);
        }
    }

    [Test]
    [Arguments("rot_180")]
    [Arguments("rot_90")]
    [Arguments("mirror_z")]
    [Arguments("mirror_d1")]
    public async Task A_cell_and_its_middle_choose_the_same_member(string mode)
    {
        var fold = new Fold(mode, 0, 0);
        for (var z = -6; z <= 6; z++)
        for (var x = -6; x <= 6; x++)
        {
            var cell = fold.Canonical(x, z);
            var (middleX, middleZ) = fold.Canonical(x + 0.5, z + 0.5);
            await Assert.That(((int)Math.Floor(middleX), (int)Math.Floor(middleZ))).IsEqualTo(cell);
            for (var k = 1; k < fold.Order; k++)
            {
                var (imageX, imageZ) = fold.ImageCell(x, z, k);
                await Assert.That(fold.Canonical(imageX, imageZ)).IsEqualTo(cell);
            }
        }
    }

    private static readonly string[] StillAskingTheLeaf =
    [
        "PgmStudio.Analysis/Footprint/SymmetryDetector.cs",
        "PgmStudio.Analysis/Region/RegionGeometry2d.cs",
        "PgmStudio.Build/Dressing/Decorator.cs",
        "PgmStudio.Build/Render/MirrorReport.cs",
        "PgmStudio.Build/Sketch/GroundFixes.cs",
        "PgmStudio.Build/Sketch/ShapeEdges.cs",
        "PgmStudio.Build/Sketch/ShapeLoft.cs",
        "PgmStudio.Build/Sketch/SketchGeometryEdit.cs",
        "PgmStudio.Build/Sketch/SketchLayout.cs",
        "PgmStudio.Build/Sketch/SketchRasterizer.cs",
        "PgmStudio.Build/Sketch/SketchSolids.cs",
        "PgmStudio.Build/Stamping/ObserverStandStamper.cs",
        "PgmStudio.Criteria/StatementCriteria.cs",
        "PgmStudio.Criteria/SymmetryCriteria.cs",
        "PgmStudio.Domain/ObjectiveFootprint.cs",
        "PgmStudio.Geom/Columns.cs",
        "PgmStudio.Geom/Relief/MaskArea.cs",
        "PgmStudio.Pgm/Authoring/IntentCheck.cs",
        "PgmStudio.Pgm/Authoring/MapIntent.cs",
        "PgmStudio.Pgm/Authoring/PlayPieceAdd.cs",
        "PgmStudio.Pgm/Authoring/PlayPieceHouse.cs",
        "PgmStudio.Pgm/Authoring/PlayPieceMove.cs",
        "PgmStudio.Pgm/Authoring/SymmetryExpander.cs",
        "PgmStudio.Pgm/Boards/Refinement.cs",
        "PgmStudio.Pgm/Editing/SymmetryAuthoring.cs",
        "PgmStudio.Pgm/MapParser.cs",
        "PgmStudio.Pgm/RegionBoundsDeriver.cs",
        "PgmStudio.Pgm/Sketch/SketchGround.cs",
        "PgmStudio.Pgm/Sketch/SketchLayoutCheck.cs",
    ];

    private static bool Exempt(string path) =>
        path is "PgmStudio.Geom/Symmetry.cs" or "PgmStudio.Geom/Fold.cs"
        || path.StartsWith("PgmStudio.Client/", StringComparison.Ordinal)
        || path.StartsWith("PgmStudio.Migrations/", StringComparison.Ordinal);

    private static readonly Regex AsksTheLeaf = new(
        @"\bSymmetry\.(Point|Cell|ApplyCell|Apply|ApplyRect|Rect|CellRect|Image|SelfImage|ImageEdge|Reverses|RotatePoint|ReflectPoint|OrbitAxes|Order|Reflects|Inverse|Normal)\(");

    [Test]
    public async Task Only_the_fold_and_the_pinned_files_ask_the_symmetry_leaf()
    {
        var asking = Sources().Where(source => !Exempt(source.Path) && AsksTheLeaf.IsMatch(source.Text))
            .Select(source => source.Path).Order(StringComparer.Ordinal).ToList();
        await Assert.That(asking.Except(StillAskingTheLeaf)).IsEmpty();
        await Assert.That(StillAskingTheLeaf.Except(asking)).IsEmpty();
    }

    private static IEnumerable<(string Path, string Text)> Sources()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "PgmStudio.Geom")))
            dir = dir.Parent;
        var src = Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("no src above the test output"), "src");
        return Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(src, file).Replace('\\', '/'))
            .Where(path => !path.Contains("/obj/", StringComparison.Ordinal) && !path.Contains("/bin/", StringComparison.Ordinal))
            .Select(path => (path, File.ReadAllText(Path.Combine(src, path))));
    }
}
