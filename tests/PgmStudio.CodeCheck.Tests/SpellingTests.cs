using PgmStudio.CodeCheck.Rules;
using PgmStudio.Vocabulary;

namespace PgmStudio.CodeCheck.Tests;

/// <summary>An answer record outside Vocabulary, a block named by its number and a word set spelled twice are each caught.</summary>
public sealed class SpellingTests
{
    [Test]
    public async Task An_answer_record_outside_Vocabulary_is_a_hit_and_a_static_helper_is_not()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Vocabulary/Finding.cs", "namespace PgmStudio.Vocabulary;\npublic sealed record Finding(string Rule);\n"),
            ("src/PgmStudio.Pgm/Check/Checks.cs",
             "namespace PgmStudio.Pgm;\npublic sealed record LayoutFinding(string Rule);\npublic static class LayoutFindings { }\n"));
        var hits = new Spelling().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.AnswerShape).Select(hit => (hit.File, hit.Line));

        await Assert.That(hits).IsEquivalentTo(new[] { ("src/PgmStudio.Pgm/Check/Checks.cs", 2) });
    }

    [Test]
    public async Task A_block_named_by_its_number_is_a_hit_and_one_named_from_the_catalogue_is_not()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/Paint/Tops.cs",
             "namespace PgmStudio.Build;\npublic static class Tops\n{\n    public static bool Grass(int id, int data) => (id, data) is (2, 0);\n"
             + "    public static bool Wool(int blockId) => blockId == Blocks.Wool;\n}\n"),
            ("src/PgmStudio.Minecraft/Palette/Blocks.cs", "namespace PgmStudio.Minecraft;\npublic static class Blocks { public static bool Air(int blockId) => blockId == 0; }\n"));
        var hits = new Spelling().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.BlockNumber).Select(hit => (hit.File, hit.Line));

        await Assert.That(hits).IsEquivalentTo(new[] { ("src/PgmStudio.Build/Paint/Tops.cs", 4) });
    }

    [Test]
    public async Task Three_words_spelled_in_two_files_are_a_hit_and_in_one_file_or_as_two_words_are_not()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Vocabulary/Roofs.cs", "namespace PgmStudio.Vocabulary;\npublic static class Roofs { public static readonly string[] All = [\"gable\", \"hip\", \"flat\"]; }\n"),
            ("src/PgmStudio.Client/Pick.cs",
             "namespace PgmStudio.Client;\npublic static class Pick\n{\n    public static readonly string[] Roofs = new[] { \"flat\", \"gable\", \"hip\" };\n"
             + "    public static readonly string[] Two = [\"gable\", \"hip\"];\n}\n"));
        var hits = new Spelling().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.WordsTwice).Select(hit => hit.File);

        await Assert.That(hits).IsEquivalentTo(new[] { "src/PgmStudio.Vocabulary/Roofs.cs", "src/PgmStudio.Client/Pick.cs" });
    }

    [Test]
    public async Task A_list_of_numbered_blocks_or_a_material_of_one_is_a_hit_and_a_list_of_offsets_is_not()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/Paint/Palette.cs",
             "namespace PgmStudio.Build;\npublic static class Palette\n{\n    public static readonly (int Id, int Data)[] Warm = [(159, 5), (2, 0)];\n"
             + "    public static readonly (int X, int Z)[] Sides = [(-1, 0), (1, 0)];\n    public static object Grass() => new SolidMaterial(2, 0);\n}\n"));
        var hits = new Spelling().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.BlockNumber).Select(hit => hit.Line);

        await Assert.That(hits).IsEquivalentTo(new[] { 4, 6 });
    }
}
