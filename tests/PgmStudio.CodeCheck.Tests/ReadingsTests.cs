using PgmStudio.CodeCheck.Rules;
using PgmStudio.Vocabulary;

namespace PgmStudio.CodeCheck.Tests;

/// <summary>A block is read only by a reading, a reading is public, the gate names the readings there are, and a debt line names its owner.</summary>
public sealed class ReadingsTests
{
    private const string List = "tools/debts/readings-block.tsv";

    private static readonly (string, string)[] Standing =
    [
        ("src/PgmStudio.Measures/Cover/BlockRead.cs",
         "namespace PgmStudio.Measures;\npublic static class BlockRead\n{\n    /// <summary>What stands at x, y, z. Air outside.</summary>\n"
         + "    public static int Of(IBlockSource world, int x, int y, int z) => world.GetBlock(x, y, z).Id;\n}\n"),
        ("src/PgmStudio.Measures/Extent/Contents.cs", "namespace PgmStudio.Measures;\npublic static class Contents { private static int Count(dynamic map) => map.Chunks.Count; }\n"),
        ("src/PgmStudio.Build/Stamping/Laying.cs", "namespace PgmStudio.Build;\npublic sealed class Laying { public int GetBlock(int x, int y, int z) => 0; }\n"),
    ];

    private static (string, string) Pond(string read) =>
        ("src/PgmStudio.Build/Lay/Pond.cs", $"namespace PgmStudio.Build;\npublic static class Pond {{ public static object Fill(Laying laying) => {read}; }}\n");

    private static IEnumerable<string> Hits(Fixture fixture, CheckRule rule) =>
        new Readings().Find(fixture.Read()).Hits.Where(hit => hit.Rule == rule).Select(hit => hit.Member);

    [Test]
    [Arguments("laying.GetBlock(1, 2, 3)")]
    [Arguments("Every(laying.GetBlock)")]
    [Arguments("laying.World.Chunks.Values")]
    [Arguments("AnvilRegion.Sections(chunk)")]
    [Arguments("chunks.Select(AnvilRegion.FullVolume)")]
    [Arguments("RegionScan.Read(chunks, box)")]
    public async Task A_block_read_by_hand_in_a_builder_is_a_hit(string read)
    {
        using var fixture = Fixture.Of([.. Standing, Pond(read)]);

        await Assert.That(Hits(fixture, CodeShape.BlockByHand)).IsEquivalentTo(new[] { "Pond.Fill" });
    }

    [Test]
    [Arguments("BlockRead.Of(laying, 1, 2, 3)")]
    [Arguments("laying.World.Chunks.Keys")]
    public async Task A_reading_asked_and_the_places_of_the_chunks_are_no_hit(string read)
    {
        using var fixture = Fixture.Of([.. Standing, Pond(read)]);

        await Assert.That(new Readings().Find(fixture.Read()).Hits).IsEmpty();
    }

    [Test]
    public async Task A_function_that_takes_the_world_or_the_record_is_a_hit_unless_it_is_public()
    {
        using var fixture = Fixture.Of([.. Standing,
            ("src/PgmStudio.Measures/Cover/Roofs.cs",
             "namespace PgmStudio.Measures;\npublic static class Roofs\n{\n    /// <summary>How high.</summary>\n    public static int Shown(VoxelWorld world) => 0;\n"
             + "    private static int Hidden(VoxelWorld? world) => 0;\n    static int Unsaid(World.WorldProvenance record) => 0;\n"
             + "    private static int Plain(int x) { return Inner(null); int Inner(IBlockSource source) => x; }\n}\n"
             + "internal static class Inside { public static int Within(WorldProvenance record) => 0; }\n"),
            ("src/PgmStudio.Build/Lay/Own.cs", "namespace PgmStudio.Build;\npublic static class Own { private static int Hidden(VoxelWorld world) => 0; }\n")]);

        await Assert.That(Hits(fixture, CodeShape.HiddenReading)).IsEquivalentTo(new[] { "Roofs.Hidden", "Roofs.Unsaid", "Roofs.Plain", "Inside.Within" });
    }

    [Test]
    public async Task The_gate_prints_the_readings_with_their_questions_when_a_block_is_read_by_hand()
    {
        using var clean = Fixture.Of(Standing);
        await Assert.That(clean.Run("gate", "readings").Output).DoesNotContain("What stands at x, y, z.");

        using var fixture = Fixture.Of([.. Standing, Pond("laying.GetBlock(1, 2, 3)")]);
        var (code, output) = fixture.Run("gate", "readings");

        await Assert.That(code).IsEqualTo(1);
        await Assert.That(output).Contains("src/PgmStudio.Build/Lay/Pond.cs: 1 readings-block in Pond.Fill");
        await Assert.That(output).Contains("BlockRead.Of(world, x, y, z)");
        await Assert.That(output).Contains("What stands at x, y, z.");
    }

    [Test]
    public async Task A_reading_without_a_question_fails()
    {
        using var fixture = Fixture.Of([.. Standing,
            ("src/PgmStudio.Measures/Cover/Mute.cs", "namespace PgmStudio.Measures;\npublic static class Mute { public static int Of(Space space) => 0; }\n")]);

        await Assert.That(new Readings().Find(fixture.Read()).Failures).Contains(failure => failure.Contains("Mute.Of(space) states no question", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_debt_line_fails_until_it_names_an_owner_and_a_rewrite_keeps_the_owner()
    {
        using var fixture = Fixture.Of([.. Standing, Pond("(laying.GetBlock(1, 2, 3), laying.GetBlock(1, 3, 3))")]);
        fixture.Run("debts", "readings");
        var (code, output) = fixture.Run("gate", "readings");
        await Assert.That(code).IsEqualTo(1);
        await Assert.That(output).Contains("src/PgmStudio.Build/Lay/Pond.cs Pond.Fill names no owner");

        fixture.Write(List, "src/PgmStudio.Build/Lay/Pond.cs\tPond.Fill\t2\twater\n");
        await Assert.That(fixture.Run("gate", "readings").Code).IsEqualTo(0);

        fixture.Write("src/PgmStudio.Build/Lay/Pond.cs", Pond("laying.GetBlock(1, 2, 3)").Item2);
        fixture.Run("debts", "readings");
        await Assert.That(await File.ReadAllTextAsync(Path.Combine(fixture.Root, List))).Contains("Pond.Fill\t1\twater");
    }
}
