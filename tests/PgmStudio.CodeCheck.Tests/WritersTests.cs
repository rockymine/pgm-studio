using PgmStudio.CodeCheck.Rules;
using PgmStudio.Vocabulary;

namespace PgmStudio.CodeCheck.Tests;

/// <summary>The writer rules find a block set in code, skip one in a comment, and hold a file allowed by design to its text.</summary>
public sealed class WritersTests
{
    [Test]
    public async Task A_block_set_in_code_is_a_hit_and_one_in_a_comment_is_not()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/Lay/Pond.cs",
             "namespace PgmStudio.Build;\npublic static class Pond\n{\n    // world.SetBlock(0, 0, 0, 9) is how a pond would be laid by hand\n"
             + "    public static void Fill(dynamic world) => world.SetBlock(1, 2, 3, 9);\n}\n"));
        var hits = new Writers().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.SetsBlock).ToList();

        await Assert.That(hits.Select(hit => (hit.File, hit.Line, hit.Member))).IsEquivalentTo(new[] { ("src/PgmStudio.Build/Lay/Pond.cs", 5, "Pond.Fill") });
    }

    [Test]
    public async Task A_file_allowed_by_design_that_no_longer_holds_its_text_fails()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Measures/Space/Space.cs", "namespace PgmStudio.Measures;\npublic static class Space { }\n"),
            ("src/PgmStudio.Criteria/Spawns.cs", "namespace PgmStudio.Criteria;\npublic static class Spawns { public static object Seat(dynamic ground) => ground.Nearest(1); }\n"));
        var run = new Writers().Find(fixture.Read());

        await Assert.That(run.Hits.Where(hit => hit.Rule == CodeShape.SeatsPoint).Select(hit => hit.File)).IsEquivalentTo(new[] { "src/PgmStudio.Criteria/Spawns.cs" });
        await Assert.That(run.Failures).Contains(failure => failure.StartsWith("src/PgmStudio.Measures/Space/Space.cs: allowed to break writers-seat-point", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_criterion_moved_into_a_subject_folder_is_still_read()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Criteria/Goals/Spawns.cs", "namespace PgmStudio.Criteria;\npublic static class Spawns { public static object Seat(dynamic ground) => ground.Nearest(1); }\n"));
        var hits = new Writers().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.SeatsPoint).Select(hit => hit.File);

        await Assert.That(hits).IsEquivalentTo(new[] { "src/PgmStudio.Criteria/Goals/Spawns.cs" });
    }

    [Test]
    public async Task Naming_the_sketch_document_outside_its_files_is_a_hit()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/Reading/SketchLayout.cs", "namespace PgmStudio.Build;\npublic sealed class SketchLayout { }\n"),
            ("src/PgmStudio.Pgm/Write/Writer.cs", "namespace PgmStudio.Pgm;\npublic static class Writer { public static int Count(SketchLayout layout) => 0; }\n"));
        var hits = new Writers().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.ReadsSketch).Select(hit => hit.Member);

        await Assert.That(hits).IsEquivalentTo(new[] { "Writer.Count" });
    }

    [Test]
    public async Task The_reader_names_the_sketch_document_and_the_builder_beside_it_does_not()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/Reading/Ground.cs", "namespace PgmStudio.Build;\npublic static class Ground { public static int Count(SketchLayout layout) => 0; }\n"),
            ("src/PgmStudio.Build/Builder/Loop.cs", "namespace PgmStudio.Build;\npublic static class Loop { public static int Count(SketchLayout layout) => 0; }\n"));
        var hits = new Writers().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.ReadsSketch).Select(hit => hit.Member);

        await Assert.That(hits).IsEquivalentTo(new[] { "Loop.Count" });
    }

    [Test]
    public async Task A_stamp_built_outside_its_folder_is_a_hit()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/Place/Pads.cs", "namespace PgmStudio.Build;\npublic static class Pads { public static object Pad() => new Stamp([]); }\n"),
            ("src/PgmStudio.Export/Staging.cs", "namespace PgmStudio.Export;\npublic static class Staging { public static object Pad() => new Stamp([]); }\n"));
        var hits = new Writers().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.BuildsStamp).Select(hit => hit.File);

        await Assert.That(hits).IsEquivalentTo(new[] { "src/PgmStudio.Export/Staging.cs" });
    }

    [Test]
    public async Task A_piece_kind_named_in_a_measure_is_a_hit_and_one_named_where_the_space_is_read_is_not()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Measures/Space/Space.cs", "namespace PgmStudio.Measures;\npublic static class Space { public static string Start => PieceKinds.Spawn; }\n"),
            ("src/PgmStudio.Measures/Distance/Ways.cs", "namespace PgmStudio.Measures;\npublic static class Ways { public static string Room => PieceKinds.Spawn; }\n"));
        var hits = new Writers().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.NamesKind).Select(hit => hit.Member);

        await Assert.That(hits).IsEquivalentTo(new[] { "Ways.Room" });
    }

    [Test]
    public async Task An_image_made_through_the_frames_of_a_fold_is_a_hit_outside_the_reader_and_the_solved_half()
    {
        const string Body = "(dynamic fold) => fold.Copies; }\n";
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/Reading/Images.cs", "namespace PgmStudio.Build;\npublic static class Images { public static object Of" + Body),
            ("src/PgmStudio.Build/Lay/SolvedHalf.cs", "namespace PgmStudio.Build;\npublic static class SolvedHalf { public static object Of" + Body),
            ("src/PgmStudio.Build/Sketch/Raster.cs", "namespace PgmStudio.Build;\npublic static class Raster { public static object Of" + Body));
        var hits = new Writers().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.MakesImages).Select(hit => hit.File);

        await Assert.That(hits).IsEquivalentTo(new[] { "src/PgmStudio.Build/Sketch/Raster.cs" });
    }

    [Test]
    public async Task The_images_of_a_sketch_made_outside_the_reader_are_a_hit()
    {
        const string Body = "(object layout) => new SketchImages(layout); }\n";
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/Reading/Theme.cs", "namespace PgmStudio.Build;\npublic static class Theme { public static object Of" + Body),
            ("src/PgmStudio.Build/Sketch/Raster.cs", "namespace PgmStudio.Build;\npublic static class Raster { public static object Of" + Body));
        var hits = new Writers().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.ImagesOnce).Select(hit => hit.Member);

        await Assert.That(hits).IsEquivalentTo(new[] { "Raster.Of" });
    }

    [Test]
    public async Task The_text_of_a_sketch_opened_outside_the_reader_is_a_hit()
    {
        const string Body = "(string text) => SketchImages.Parse(text); public static object Maybe(string text) => SketchImages.Stated(text); }\n";
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/Reading/Theme.cs", "namespace PgmStudio.Build;\npublic static class Theme { public static object Of" + Body),
            ("src/PgmStudio.Build/Sketch/Raster.cs", "namespace PgmStudio.Build;\npublic static class Raster { public static object Of" + Body));
        var hits = new Writers().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.OpensSketch).Select(hit => hit.Member);

        await Assert.That(hits).IsEquivalentTo(new[] { "Raster.Of", "Raster.Maybe" });
    }
}
