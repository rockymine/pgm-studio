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
    public async Task A_house_built_into_the_world_itself_is_a_hit()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/Place/Village.cs",
             "namespace PgmStudio.Build;\npublic static class Village\n{\n    public static void Lay(dynamic world, dynamic scratch)\n    {\n"
             + "        HouseStamper.Stamp(scratch, 1);\n        HouseStamper.Stamp(world, 1);\n    }\n}\n"));
        var hits = new Writers().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.HouseScratch).Select(hit => hit.Line).ToList();

        await Assert.That(hits).IsEquivalentTo(new[] { 7 });
    }

    [Test]
    public async Task A_file_allowed_by_design_that_no_longer_holds_its_text_fails()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Criteria/OnFoot.cs", "namespace PgmStudio.Criteria;\npublic static class OnFoot { }\n"),
            ("src/PgmStudio.Criteria/Spawns.cs", "namespace PgmStudio.Criteria;\npublic static class Spawns { public static object Seat(dynamic ground) => ground.Nearest(1); }\n"));
        var run = new Writers().Find(fixture.Read());

        await Assert.That(run.Hits.Where(hit => hit.Rule == CodeShape.SeatsPoint).Select(hit => hit.File)).IsEquivalentTo(new[] { "src/PgmStudio.Criteria/Spawns.cs" });
        await Assert.That(run.Failures).Contains(failure => failure.StartsWith("src/PgmStudio.Criteria/OnFoot.cs: allowed to break writers-seat-point", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_criterion_moved_into_a_subject_folder_is_still_read()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Criteria/Goals/Spawns.cs", "namespace PgmStudio.Criteria;\npublic static class Spawns { public static object Seat(dynamic ground) => ground.Nearest(1); }\n"));
        var hits = new Writers().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.SeatsPoint).Select(hit => hit.File);

        await Assert.That(hits).IsEquivalentTo(new[] { "src/PgmStudio.Criteria/Goals/Spawns.cs" });
    }
}
