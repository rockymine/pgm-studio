using System.Reflection;
using System.Text.RegularExpressions;
using PgmStudio.Vocabulary;

namespace PgmStudio.Vocabulary.Tests;

/// <summary>What a thing is has one closed set: every kind word is declared once, in <see cref="PieceKinds"/>, and
/// every narrower list of kinds is drawn from it.</summary>
public sealed partial class PieceKindsTests
{
    /// <summary>Words of the set that a word set of another subject spells the same, each named with its subject.</summary>
    private static readonly Dictionary<string, string> OtherSubjects = new(StringComparer.Ordinal)
    {
        ["TerrainVocabulary.Wall"] = "a theme band and a house's wall course",
        ["PlaceKinds.Room"] = "a place a sketch names",
        ["CarveBrushes.Boulder"] = "a carve's brush",
        ["PieceRoles.Spawn"] = "a stored plan piece's role, read by the plan migration",
        ["EditZone.Ground"] = "the edit zone of ground",
        ["PieceSettings.Shape"] = "a piece's setting",
    };

    [Test]
    public async Task Every_kind_is_in_the_set_once()
    {
        var declared = typeof(PieceKinds).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral).Select(field => (string)field.GetRawConstantValue()!)
            .Except([PieceKinds.Void, PieceKinds.OtherPieces, PieceKinds.Whole]).ToList();

        await Assert.That(PieceKinds.All.Distinct().Count()).IsEqualTo(PieceKinds.All.Length);
        await Assert.That(PieceKinds.All).IsEquivalentTo(declared);
    }

    [Test]
    public async Task Every_narrower_list_is_drawn_from_the_set()
    {
        foreach (var subset in (string[][])[PieceKinds.HouseUses, PieceKinds.PlayPieces, PieceKinds.Placed, PieceKinds.OfTheGround, PieceKinds.Grown])
            await Assert.That(subset.Except(PieceKinds.All)).IsEmpty();
    }

    [Test]
    public async Task No_other_word_set_spells_a_kind_of_its_own()
    {
        var kinds = PieceKinds.All.ToHashSet(StringComparer.Ordinal);
        var copies = new List<string>();
        foreach (var file in Directory.GetFiles(VocabularySource(), "*.cs"))
        {
            if (Path.GetFileName(file) == "PieceKinds.cs") continue;
            var set = Path.GetFileNameWithoutExtension(file);
            foreach (Match declaration in Literal().Matches(File.ReadAllText(file)))
                if (kinds.Contains(declaration.Groups["word"].Value) && !OtherSubjects.ContainsKey($"{set}.{declaration.Groups["name"].Value}"))
                    copies.Add($"{set}.{declaration.Groups["name"].Value} = \"{declaration.Groups["word"].Value}\"");
        }

        await Assert.That(copies).IsEmpty().Because("a kind word is spelled once, in PieceKinds, and a set naming it aliases it");
    }

    [GeneratedRegex("""const string (?<name>\w+) = "(?<word>[^"]*)";""")]
    private static partial Regex Literal();

    private static string VocabularySource()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "PgmStudio.Vocabulary")))
            dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("no src/PgmStudio.Vocabulary above the test output"),
                            "src", "PgmStudio.Vocabulary");
    }
}
