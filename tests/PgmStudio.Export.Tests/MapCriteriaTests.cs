using System.Text.RegularExpressions;
using PgmStudio.Build.Builder;
using PgmStudio.Criteria;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>The criteria catalogue judged as one check of the built map, and each rule it stands for raised there alone.</summary>
public sealed class MapCriteriaTests
{
    private static readonly string[] Naming =
    [
        "PgmStudio.Vocabulary/Answer/LayoutRules.cs", "PgmStudio.Build/Composition/Boards/BoardRules.cs", "PgmStudio.Api/MeasuredRules.cs",
        "PgmStudio.Client/Features/Sketch/SketchTool.razor.cs",
    ];

    private static readonly string[] Pinned = 
    [
        "PgmStudio.Build/Place/HouseOperations.cs", "PgmStudio.Build/Place/HouseSite.cs", "PgmStudio.Build/Place/PropOperations.cs", "PgmStudio.Build/Place/PropSeating.cs", "PgmStudio.Build/Dressing/GroundClaims.cs",
        "PgmStudio.Export/ClaimRaster.cs", "PgmStudio.Analysis/Playability/Traversability.cs", "PgmStudio.Analysis/Playability/KitReach.cs",
        "PgmStudio.Analysis/Playability/DeadGround.cs", "PgmStudio.Analysis/Scan/ImportedWalk.cs",
    ];

    [Test]
    public async Task The_criteria_are_asked_at_the_walk_station()
    {
        await Assert.That(Checks.At(CheckStation.Walk)).Contains($"{nameof(MapCriteria)}.{nameof(MapCriteria.Failing)}");
    }

    [Test]
    public async Task A_failing_criterion_names_itself_and_cites_the_rule_it_stands_for_where_it_has_one()
    {
        var cited = WoolRoomCriteria.WoolRoomInCorner.Fails(Subject.Region("red"), [(1, 2, 3), (4, 5, 6)], "1 face on the void").Raised();
        var uncited = SpawnCriteria.SpawnFacesWayOut.Fails(Subject.Region("red"), []).Raised();

        await Assert.That(cited.Rule).IsEqualTo(LayoutRules.WoolRoomOnGround);
        await Assert.That(cited.Message).Contains("wool room in corner fails red, 2 blocks from (1, 2, 3) to (4, 5, 6): 1 face on the void");
        await Assert.That(cited.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That((cited.Name, cited.Group, cited.Blocks!.Count)).IsEqualTo(("wool room in corner", WoolRoomCriteria.WoolRoomInCorner.Group, 2));
        await Assert.That((uncited.Rule, uncited.Name, uncited.Blocks)).IsEqualTo(((string?)null, "spawn faces way out", (FoundBlocks?)null));
    }

    [Test]
    public async Task A_rule_a_criterion_cites_is_raised_by_no_other_check()
    {
        var src = Src();
        var cited = CriteriaCatalogue.All.Select(criterion => criterion.Alias).OfType<string>().ToHashSet();
        var constants = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(file => !Ignored(file))
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), @"const string (\w+) = ""([A-Z]{1,3}[0-9]+|(?:DR|PC)-[A-Z]+)"";")
                .Select(match => (Name: $"{Path.GetFileNameWithoutExtension(file)}.{match.Groups[1].Value}", Rule: match.Groups[2].Value)))
            .Where(constant => cited.Contains(constant.Rule))
            .Select(constant => constant.Name)
            .ToHashSet();

        var raised = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(file => !Ignored(file) && !file.Contains($"{Path.DirectorySeparatorChar}PgmStudio.Criteria{Path.DirectorySeparatorChar}")
                           && !Naming.Concat(Pinned).Any(named => file.EndsWith(named.Replace('/', Path.DirectorySeparatorChar), StringComparison.Ordinal)))
            .SelectMany(file => File.ReadLines(file).Select((line, index) => (file, line, index)))
            .Where(entry => !entry.line.TrimStart().StartsWith("//", StringComparison.Ordinal)
                            && constants.Any(constant => Regex.IsMatch(entry.line, $@"\b{Regex.Escape(constant)}\b")))
            .Select(entry => $"{Path.GetRelativePath(src, entry.file)}:{entry.index + 1}")
            .ToList();

        await Assert.That(cited.Count).IsGreaterThan(0);
        await Assert.That(constants.Count).IsEqualTo(cited.Count);
        await Assert.That(raised).IsEmpty();
    }

    private static bool Ignored(string file) =>
        file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
        || file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
        || file.Contains($"{Path.DirectorySeparatorChar}PgmStudio.Migrations{Path.DirectorySeparatorChar}");

    private static string Src()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "PgmStudio.Criteria")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "src");
    }
}
