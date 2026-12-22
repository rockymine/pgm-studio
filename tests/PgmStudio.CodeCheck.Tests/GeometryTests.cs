using PgmStudio.CodeCheck.Rules;
using PgmStudio.Vocabulary;

namespace PgmStudio.CodeCheck.Tests;

/// <summary>An image of a team's side is asked of the fold by the reader, and every other place that asks is caught.</summary>
public sealed class GeometryTests
{
    [Test]
    public async Task A_team_image_asked_of_the_fold_outside_Geom_is_a_hit()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Geom/Atoms/Fold.cs", "namespace PgmStudio.Geom;\npublic static class Folding { public static object Of(dynamic fold) => fold.Image(1, 1); }\n"),
            ("src/PgmStudio.Build/Paint/Painter.cs", "namespace PgmStudio.Build;\npublic static class Painter { public static object Copy(dynamic fold) => fold.ImageCell(1, 2, 1); }\n"),
            ("src/PgmStudio.Build/Paint/Turner.cs", "namespace PgmStudio.Build;\npublic static class Turner { public static object Copy(dynamic context) => context.Symmetry.Point(1, 2, 1); }\n"));
        var hits = new Geometry().Find(fixture.Read()).Hits.Where(hit => hit.Rule == GeometryLayer.Symmetry).Select(hit => hit.File);

        await Assert.That(hits).IsEquivalentTo(new[] { "src/PgmStudio.Build/Paint/Painter.cs", "src/PgmStudio.Build/Paint/Turner.cs" });
    }
}
