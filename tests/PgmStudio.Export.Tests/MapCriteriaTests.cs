using System.Text.RegularExpressions;
using PgmStudio.Criteria;
using PgmStudio.Domain;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>The criteria catalogue judged as one check of the built map, and each rule it stands for raised there alone.</summary>
public sealed class MapCriteriaTests
{
    /// <summary>Files that name a cited rule's constant without raising it: the declarations, the criteria that
    /// cite them, the tier list and the generator's own scoring and placing, which run before anything is built.</summary>
    private static readonly string[] Naming =
    [
        "PgmStudio.Domain/LayoutRules.cs", "PgmStudio.Pgm/Boards/BoardRules.cs", "PgmStudio.Api/MeasuredRules.cs",
        "PgmStudio.Pgm/Evaluate/Terms/SpawnTerms.cs",
    ];

    /// <summary>Checks that still raise a cited rule, each the composer's layout gate over a board nothing has built.</summary>
    private static readonly string[] Pinned = ["PgmStudio.Pgm/Sketch/SketchBoardCheck.cs"];

    [Test]
    public async Task The_criteria_are_asked_at_the_walk_station()
    {
        await Assert.That(Checks.At(CheckStation.Walk)).Contains($"{nameof(MapCriteria)}.{nameof(MapCriteria.Failing)}");
    }

    [Test]
    public async Task A_failing_criterion_cites_the_rule_it_stands_for_or_the_criteria_rule()
    {
        var cited = MapCriteria.Finding(WoolRoomCriteria.WoolRoomInCorner.Fails("red", [(1, 2, 3), (4, 5, 6)], "1 face on the void"));
        var uncited = MapCriteria.Finding(SpawnCriteria.SpawnFacesWayOut.Fails("red", []));

        await Assert.That(cited.Rule).IsEqualTo(LayoutRules.WoolRoomOnGround);
        await Assert.That(cited.Message).Contains("woolRoomInCorner fails red, 2 blocks from (1, 2, 3) to (4, 5, 6): 1 face on the void");
        await Assert.That(cited.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(uncited.Rule).IsEqualTo(MapCriteria.Unmet);
    }

    [Test]
    public async Task A_rule_a_criterion_cites_is_raised_by_no_other_check()
    {
        var src = Src();
        var cited = CriteriaCatalogue.All.Select(criterion => criterion.Rule).OfType<string>().ToHashSet();
        var constants = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(file => !Ignored(file))
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), @"const string (\w+) = ""([A-Z]{1,3}[0-9]+)"";").Cast<Match>())
            .Where(match => cited.Contains(match.Groups[2].Value))
            .Select(match => match.Groups[1].Value)
            .ToHashSet();

        var raised = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(file => !Ignored(file) && !file.Contains($"{Path.DirectorySeparatorChar}PgmStudio.Criteria{Path.DirectorySeparatorChar}")
                           && !Naming.Concat(Pinned).Any(named => file.EndsWith(named.Replace('/', Path.DirectorySeparatorChar), StringComparison.Ordinal)))
            .SelectMany(file => File.ReadLines(file).Select((line, index) => (file, line, index)))
            .Where(entry => !entry.line.TrimStart().StartsWith("//", StringComparison.Ordinal)
                            && constants.Any(constant => Regex.IsMatch(entry.line, $@"\.{constant}\b")))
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
