using PgmStudio.CodeCheck.Rules;
using PgmStudio.Vocabulary;

namespace PgmStudio.CodeCheck.Tests;

/// <summary>The table of homes refuses a reference the contract forbids, in a project file and in code, and a file outside its layout.</summary>
public sealed class HomesTests
{
    private static Fixture PgmUsingBuild() => Fixture.Of(
        Fixture.Project("Build"),
        ("src/PgmStudio.Build/Reading/Sketch.cs", "namespace PgmStudio.Build.Sketch;\npublic sealed class SketchDocument { }\n"),
        Fixture.Project("Pgm", "Build", "Geom"),
        ("src/PgmStudio.Geom/Atoms/Span.cs", "namespace PgmStudio.Geom;\npublic readonly record struct Span(int Min, int Max);\n"),
        Fixture.Project("Geom"),
        ("src/PgmStudio.Pgm/Write/Writer.cs",
         "using PgmStudio.Build.Sketch;\nusing PgmStudio.Geom;\nnamespace PgmStudio.Pgm;\n"
         + "public static class Writer { public static object Read() => new PgmStudio.Build.Sketch.SketchDocument(); public static Span Whole => new(0, 1); }\n"),
        ("src/PgmStudio.Pgm/Loose.cs", "namespace PgmStudio.Pgm;\npublic static class Loose { }\n"));

    [Test]
    public async Task A_reference_the_table_forbids_is_a_hit_in_the_project_file_and_at_every_use()
    {
        using var fixture = PgmUsingBuild();
        var hits = new Homes().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.HomeReference).ToList();

        await Assert.That(hits.Select(hit => (hit.File, hit.Member, hit.Line))).IsEquivalentTo(new[]
        {
            ("src/PgmStudio.Pgm/PgmStudio.Pgm.csproj", "PgmStudio.Build", 3),
            ("src/PgmStudio.Pgm/Write/Writer.cs", "PgmStudio.Build", 1),
            ("src/PgmStudio.Pgm/Write/Writer.cs", "PgmStudio.Build", 4),
        });
    }

    [Test]
    public async Task A_file_outside_its_projects_folders_is_a_hit_and_one_inside_is_not()
    {
        using var fixture = PgmUsingBuild();
        var hits = new Homes().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.HomeFolder).Select(hit => hit.File).ToList();

        await Assert.That(hits).IsEquivalentTo(new[] { "src/PgmStudio.Pgm/Loose.cs" });
    }

    [Test]
    public async Task A_project_with_no_row_in_the_table_fails()
    {
        using var fixture = Fixture.Of(Fixture.Project("Sundry"));
        var run = new Homes().Find(fixture.Read());

        await Assert.That(run.Failures.Single()).Contains("PgmStudio.Sundry has no row in the table of homes");
    }

    [Test]
    public async Task The_gate_passes_on_the_written_debts_and_fails_on_one_more_and_on_one_paid()
    {
        using var fixture = PgmUsingBuild();
        await Assert.That(fixture.Run("gate", "homes").Code).IsEqualTo(1);

        fixture.Run("debts", "homes");
        await Assert.That(fixture.Run("gate", "homes").Code).IsEqualTo(0);

        fixture.Write("src/PgmStudio.Pgm/Write/Writer.cs",
            "using PgmStudio.Build.Sketch;\nusing PgmStudio.Geom;\nnamespace PgmStudio.Pgm;\npublic static class Writer { public static Span Whole => new(0, 1); }\n");
        var paid = fixture.Run("gate", "homes");
        await Assert.That(paid.Code).IsEqualTo(1);
        await Assert.That(paid.Output).Contains("allows 2 and the code has 1; lower the line");

        fixture.Run("debts", "homes");
        fixture.Write("src/PgmStudio.Pgm/Write/Second.cs", "using PgmStudio.Build.Sketch;\nnamespace PgmStudio.Pgm;\npublic static class Second { }\n");
        var grown = fixture.Run("gate", "homes");
        await Assert.That(grown.Code).IsEqualTo(1);
        await Assert.That(grown.Output).Contains("src/PgmStudio.Pgm/Write/Second.cs: 1 homes-reference in PgmStudio.Build");
    }

    [Test]
    public async Task Every_project_of_the_studio_has_a_row_and_no_row_names_a_project_twice()
    {
        var projects = Homes.Table.Select(home => home.Project).ToList();
        await Assert.That(projects.Distinct().Count()).IsEqualTo(projects.Count);

        var studio = Index.Repository.Open(Index.Repository.FindRoot(AppContext.BaseDirectory));
        var unhomed = studio.Projects.Where(project => project.Folder.StartsWith("src/", StringComparison.Ordinal))
            .Select(project => project.Name.Replace("PgmStudio.", "")).Except(projects).ToList();
        await Assert.That(unhomed).IsEmpty();
    }

    [Test]
    public async Task A_name_spelled_from_global_is_a_use_and_a_file_declaring_another_projects_namespace_is_a_hit()
    {
        using var fixture = Fixture.Of(
            Fixture.Project("Build"),
            ("src/PgmStudio.Build/Reading/Sketch.cs", "namespace PgmStudio.Build;\npublic sealed class SketchDocument { }\n"),
            Fixture.Project("Pgm"),
            ("src/PgmStudio.Pgm/Write/Writer.cs",
             "namespace PgmStudio.Pgm;\npublic static class Writer { public static object Read() => new global::PgmStudio.Build.SketchDocument(); }\n"),
            ("src/PgmStudio.Pgm/Write/Stray.cs", "namespace PgmStudio.Build.Stray;\npublic static class Stray { }\n"));
        var hits = new Homes().Find(fixture.Read()).Hits;

        await Assert.That(hits.Where(hit => hit.Rule == CodeShape.HomeReference).Select(hit => (hit.File, hit.Line)))
            .IsEquivalentTo(new[] { ("src/PgmStudio.Pgm/Write/Writer.cs", 2) });
        await Assert.That(hits.Where(hit => hit.Rule == CodeShape.HomeNamespace).Select(hit => hit.Member))
            .IsEquivalentTo(new[] { "PgmStudio.Build.Stray" });
    }

    [Test]
    public async Task A_file_of_Build_whose_namespace_is_not_its_folder_is_refused_and_one_elsewhere_is_not()
    {
        using var fixture = Fixture.Of(
            Fixture.Project("Build"), Fixture.Project("Pgm"),
            ("src/PgmStudio.Build/Place/Houses/Right.cs", "namespace PgmStudio.Build.Place.Houses;\npublic static class Right { }\n"),
            ("src/PgmStudio.Build/Place/Wrong.cs", "namespace PgmStudio.Build;\npublic static class Wrong { }\n"),
            ("src/PgmStudio.Pgm/Write/Free.cs", "namespace PgmStudio.Pgm;\npublic static class Free { }\n"));
        var hits = new Homes().Find(fixture.Read()).Hits;

        await Assert.That(hits.Where(hit => hit.Rule == CodeShape.NamespaceFolder).Select(hit => hit.File))
            .IsEquivalentTo(new[] { "src/PgmStudio.Build/Place/Wrong.cs" });
    }

    [Test]
    public async Task A_kind_of_mask_outside_the_masks_folder_is_found()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/PgmStudio.Build.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />"),
            ("src/PgmStudio.Build/Masks/Kept.cs", "namespace PgmStudio.Build.Masks;\npublic sealed record Kept : Mask;\n"),
            ("src/PgmStudio.Build/Overlay/Strayed.cs", "namespace PgmStudio.Build.Overlay;\npublic sealed record Strayed : Mask;\n"));
        var hits = new Homes().Find(fixture.Read()).Hits;

        await Assert.That(hits.Where(hit => hit.Rule == CodeShape.MaskFolder).Select(hit => hit.File))
            .IsEquivalentTo(new[] { "src/PgmStudio.Build/Overlay/Strayed.cs" });
    }

    [Test]
    public async Task A_catalogue_row_built_or_read_outside_its_folder_is_refused_and_the_shared_readings_are_not()
    {
        static string Type(string folder, string name) => $"namespace PgmStudio.Build.Recipes.{folder};\npublic static class {name} {{ }}\n";
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/PgmStudio.Build.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />"),
            ("src/PgmStudio.Build/Recipes/Walls/WallRecipe.cs", Type("Walls", "WallRecipe")),
            ("src/PgmStudio.Build/Recipes/Walls/WallSite.cs", Type("Walls", "WallSite")),
            ("src/PgmStudio.Build/Recipes/Trees/TreeRecipe.cs", Type("Trees", "TreeRecipe")),
            ("src/PgmStudio.Build/Place/RecipeCatalogue.cs", """
                namespace PgmStudio.Build.Place;
                public static class RecipeCatalogue
                {
                    static readonly object[] Built =
                    [
                        new(PieceKinds.Wall, Build: RecipeBuild.By<W>(WallRecipe.Build), Reads: WallSite.Read),
                        new(PieceKinds.Marker, Build: RecipeBuild.By<W>(WallRecipe.Build), Reads: SiteReadings.OnRoomFloor),
                        new(PieceKinds.Tree, Build: RecipeBuild.By<T>(TreeRecipe.Build), Reads: WallSite.Read),
                    ];
                }
                """));
        var hits = new Homes().Find(fixture.Read()).Hits;

        await Assert.That(hits.Where(hit => hit.Rule == CodeShape.RecipeFolder).Select(hit => hit.Member))
            .IsEquivalentTo(new[] { "Marker", "Tree" });
    }
}
