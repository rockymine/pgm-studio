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

    [Test]
    public async Task One_more_coordinate_sum_than_the_debt_list_allows_fails_the_gate_and_names_the_kernel()
    {
        const string mover = "namespace PgmStudio.Build;\npublic static class Mover { public static int East(int x) => x + 1; }\n";
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/Paint/Mover.cs", mover),
            ("tools/geom-api.tsv", string.Concat(GeometryLayer.Answers.Values.SelectMany(names => names).Distinct().Select(name => $"{name}(int)\tA4\tAnswers.\t\n"))),
            ("tools/debts/geom-coordinate.tsv", "src/PgmStudio.Build/Paint/Mover.cs\tMover.East\t1\n"));
        var held = fixture.Run("gate", "geometry");
        await Assert.That(held.Code).IsEqualTo(0).Because(held.Output);

        fixture.Write("src/PgmStudio.Build/Paint/Mover.cs", mover.Replace("x + 1", "x + 1 + (x - 2)"));
        var (code, output) = fixture.Run("gate", "geometry");
        await Assert.That(code).IsEqualTo(1);
        await Assert.That(output).Contains("Column.Shifted(int)  Answers.");
    }

    [Test]
    [Arguments("double Far(double x, double z) => x * x + z * z", "geom-distance")]
    [Arguments("void Round() { for (var dx = -1; dx <= 1; dx++) { } }", "geom-neighbourhood")]
    [Arguments("bool In(dynamic r, int x, int z) => x >= r.MinX && x < r.MaxX && z >= r.MinZ && z < r.MaxZ", "geom-inside")]
    [Arguments("(int, int) Left(int x, int z) => (z, -x)", "geom-turn")]
    public async Task Geometry_written_by_hand_fails_the_gate(string member, string rule)
    {
        using var fixture = Fixture.Of(("src/PgmStudio.Build/Paint/Mover.cs",
            $"namespace PgmStudio.Build;\npublic static class Mover {{ public static {member}{(member.EndsWith('}') ? "" : ";")} }}\n"));
        var (code, output) = fixture.Run("gate", "geometry");
        await Assert.That(code).IsEqualTo(1);
        await Assert.That(output).Contains($"{rule} in Mover");
    }

    [Test]
    public async Task The_pixels_of_a_picture_are_no_coordinates_and_the_rest_of_Render_is_held()
    {
        const string text = "namespace PgmStudio.Render;\npublic static class Fill { public static int End(int x, int w) => x + w; }\n";
        using var fixture = Fixture.Of(("src/PgmStudio.Render/Image/Fill.cs", text), ("src/PgmStudio.Render/Eye/Fill.cs", text));
        var hits = new Geometry().Find(fixture.Read()).Hits.Select(hit => hit.File);
        await Assert.That(hits).IsEquivalentTo(new[] { "src/PgmStudio.Render/Eye/Fill.cs" });
    }

    [Test]
    public async Task A_member_the_message_points_to_stands_in_the_manifest()
    {
        using var fixture = Fixture.Of(("tools/geom-api.tsv", "Column.Shifted(int,int)\tA4\tMoved.\t\n"));
        var (code, output) = fixture.Run("gate", "geometry");
        await Assert.That(code).IsEqualTo(1);
        await Assert.That(output).Contains("points to Column.Toward");
    }

    [Test]
    [Arguments("public static int Between(Column one, Column other) => 0", true)]
    [Arguments("public static int Least(Column one) => 0", true)]
    [Arguments("public int RoofAt(Column cell) => 0", false)]
    [Arguments("public int Between(Column one, Column other) => 0", true)]
    public async Task A_member_that_asks_its_own_object_about_one_thing_is_no_twin_of_Geom(string member, bool twin)
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Geom/Atoms/Column.cs", "namespace PgmStudio.Geom;\npublic readonly record struct Column(int X, int Z)\n{\n"
                + "    public static int Steps(Column one, Column other) => 0;\n    public static int Order(Column one) => 0;\n}\n"),
            ("src/PgmStudio.Build/Paint/Roof.cs", $"namespace PgmStudio.Build;\npublic sealed class Roof {{ {member}; }}\n"));
        var hits = new Geometry().Find(fixture.Read()).Hits.Where(hit => hit.Rule == GeometryLayer.Lookalike);
        await Assert.That(hits.Any()).IsEqualTo(twin);
    }
}
