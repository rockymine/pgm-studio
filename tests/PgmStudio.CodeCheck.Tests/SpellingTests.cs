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
            ("src/PgmStudio.Minecraft/Blocks/Blocks.cs", "namespace PgmStudio.Minecraft;\npublic static class Blocks { public static bool Air(int blockId) => blockId == 0; }\n"));
        var hits = new Spelling().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.BlockNumber).Select(hit => (hit.File, hit.Line));

        await Assert.That(hits).IsEquivalentTo(new[] { ("src/PgmStudio.Build/Paint/Tops.cs", 4) });
    }

    [Test]
    public async Task A_refusal_under_a_rule_naming_no_ground_is_a_hit_and_a_complaint_or_a_named_ground_is_not()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Vocabulary/HouseRules.cs",
             "namespace PgmStudio.Vocabulary;\npublic static class HouseRules\n{\n    [Rule(RuleCategory.Conflict)]\n    public const string Low = \"H1\";\n"
             + "    [Rule(RuleCategory.Conflict, Stops = RuleStop.Read)]\n    public const string Unread = \"H2\";\n}\n"),
            ("src/PgmStudio.Build/Check.cs",
             "namespace PgmStudio.Build;\npublic static class Check\n{\n"
             + "    public static Finding Silent() => new(HouseRules.Low, \"low\", Field: \"height\");\n"
             + "    public static Finding Stated() => new Finding(HouseRules.Low, \"low\", Severity.Refusal);\n"
             + "    public static Finding Complained() => new(HouseRules.Low, \"low\", Severity.Complaint);\n"
             + "    public static Finding Reported() => new(HouseRules.Low, \"low\", Severity: null);\n"
             + "    public static Finding Grounded() => new(HouseRules.Unread, \"unread\");\n}\n"));
        var hits = new Spelling().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.RefusalGround).Select(hit => hit.Line);

        await Assert.That(hits).IsEquivalentTo(new[] { 4, 5 });
    }

    [Test]
    public async Task A_type_named_thing_prop_or_schematic_is_a_hit_and_a_property_or_a_migration_is_not()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/Reading/Pieces.cs",
             "namespace PgmStudio.Build;\npublic sealed record ThingWords(string Word);\npublic class PlacedProp { }\npublic enum SchematicKind { One }\n"
             + "public sealed record PropertyRow(string Name);\npublic sealed record PlacedPiece(string Id);\n"),
            ("src/PgmStudio.Migrations/Migrations/M0001_Props.cs", "namespace PgmStudio.Migrations;\npublic class M0001_Props { }\n"));
        var hits = new Spelling().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.RetiredType).Select(hit => hit.Line);

        await Assert.That(hits).IsEquivalentTo(new[] { 2, 3, 4 });
    }

    [Test]
    public async Task A_symmetry_mode_spelled_as_a_word_is_a_hit_and_one_in_its_list_is_not()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Vocabulary/Words/SymmetryModes.cs", "namespace PgmStudio.Vocabulary;\npublic static class SymmetryModes { public const string MirrorX = \"mirror_x\"; }\n"),
            ("src/PgmStudio.Client/Pick.cs",
             "namespace PgmStudio.Client;\npublic static class Pick\n{\n    public static bool Turns(string mode) => mode == \"rot_90\";\n"
             + "    public static bool Mirrors(string mode) => mode == SymmetryModes.MirrorX;\n}\n"));
        var hits = new Spelling().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.SymmetryWord).Select(hit => (hit.File, hit.Line));

        await Assert.That(hits).IsEquivalentTo(new[] { ("src/PgmStudio.Client/Pick.cs", 4) });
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
             + "    public static readonly Column[] Sides = [(-1, 0), (1, 0)];\n    public static object Grass() => new SolidMaterial(2, 0);\n}\n"));
        var hits = new Spelling().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.BlockNumber).Select(hit => hit.Line);

        await Assert.That(hits).IsEquivalentTo(new[] { 4, 6 });
    }

    [Test]
    public async Task Only_the_block_list_writes_a_number_and_the_rest_of_its_project_does_not()
    {
        const string stated = "namespace PgmStudio.Minecraft;\npublic static class Reads { public static bool Air(int blockId) => blockId == 0; }\n";
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Minecraft/Blocks/Reads.cs", stated),
            ("src/PgmStudio.Minecraft/Anvil/Reads.cs", stated));
        var hits = new Spelling().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.BlockNumber).Select(hit => hit.File);

        await Assert.That(hits).IsEquivalentTo(new[] { "src/PgmStudio.Minecraft/Anvil/Reads.cs" });
    }

    [Test]
    public async Task A_named_part_set_to_a_number_is_a_hit_and_one_set_from_the_catalogue_is_not()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/Houses/Parts.cs",
             "namespace PgmStudio.Build;\npublic static class Parts\n{\n    public static object Low() => new Roof(Slab: 44);\n"
             + "    public static object High() => new Roof { Stair = 53 };\n    public static object Named() => new Roof(Slab: Blocks.StoneSlab);\n}\n"));
        var hits = new Spelling().Find(fixture.Read()).Hits.Where(hit => hit.Rule == CodeShape.BlockNumber).Select(hit => hit.Line);

        await Assert.That(hits).IsEquivalentTo(new[] { 4, 5 });
    }
}
