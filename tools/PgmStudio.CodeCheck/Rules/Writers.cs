using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using PgmStudio.CodeCheck.Index;
using PgmStudio.Vocabulary;

namespace PgmStudio.CodeCheck.Rules;

/// <summary>One text a rule looks for in code, where it looks, and the files that may hold it by design.</summary>
/// <param name="Rule">The rule a match breaks.</param>
/// <param name="Folders">The folders read, relative to the root.</param>
/// <param name="Extensions">The file kinds read.</param>
/// <param name="Match">What a hit looks like, in code with its comments blanked.</param>
/// <param name="Allowed">Files holding the text by design; each must still hold it.</param>
/// <param name="Except">Folders under the read folders that are left out.</param>
public sealed record Pattern(CheckRule Rule, string[] Folders, string[] Extensions, Regex Match, string[] Allowed, string[]? Except = null);

/// <summary>The rules on who sets a block and who reads what, held over the code with comments left out.</summary>
public sealed class Writers : IDebtFamily
{
    private const string Criteria = "src/PgmStudio.Criteria";
    private const string Measures = "src/PgmStudio.Measures";

    /// <summary>Every pattern the family looks for.</summary>
    public static readonly IReadOnlyList<Pattern> Patterns =
    [
        new(CodeShape.SetsBlock, ["src"], [".cs"], new(@"\.SetBlock\("),
            ["src/PgmStudio.World/Commit/Commit.cs", "src/PgmStudio.Minecraft/Anvil/VoxelWorld.cs"]),
        new(CodeShape.AppendsStep, ["src"], [".cs"], new(@"\.AddStep\("),
            ["src/PgmStudio.World/Commit/Commit.cs", "src/PgmStudio.World/Log/WorldProvenance.cs", "src/PgmStudio.World/File/WorldProvenanceFile.cs"]),
        new(CodeShape.HouseScratch, ["src"], [".cs"], new(@"HouseStamper\.Stamp\(\s*(?!scratch\b)\w+"), []),
        new(CodeShape.FloorsPoint, ["src"], [".cs", ".razor"], new(@"Math\.Floor\([A-Za-z_][A-Za-z0-9_.]*\.(X|Y|Z)\)"), []),
        new(CodeShape.SweepsClaims, [Criteria], [".cs"], new(@"\.Every"),
            [$"{Criteria}/Blocks/BlockCriteria.cs", $"{Criteria}/Pieces/ObserverCriteria.cs", $"{Criteria}/Layout/SymmetryCriteria.cs"]),
        new(CodeShape.SeatsPoint, [Criteria, Measures], [".cs"], new(@"\.Nearest\("), [$"{Measures}/Space/Space.cs"]),
        new(CodeShape.ReadsBlocks, [Criteria, Measures], [".cs"], new(@"Math\.Floor\(|Math\.Ceiling\(|0\.5|\.Protection|GetBlock\([^,()]+, 0,"), []),
        new(CodeShape.ReadsBlocks, [Criteria, Measures], [".cs"], new(@"RegionSpan\."), [$"{Measures}/Space/ZoneStatements.cs"]),
        new(CodeShape.ReadsSketch, ["src"], [".cs", ".razor"],
            new(@"\bSketch(Layout|Setup|Layer|Thing|RoomStyles|PaintRuleJson|ModifierJson)\b|\bRoomGround\b"),
            ["src/PgmStudio.Build/Sketch/SketchLayout.cs", "src/PgmStudio.Build/Sketch/SketchPaint.cs",
             "src/PgmStudio.Build/Sketch/SketchModifiers.cs", "src/PgmStudio.Build/Sketch/RoomGround.cs"], ["src/PgmStudio.Migrations"]),
        new(CodeShape.BuildsStamp, ["src"], [".cs"], new(@"\bnew\s+Stamp\(|\bStamp\s+\w+\s*=\s*new\s*\("), [], ["src/PgmStudio.Build/Stamping"]),
        new(CodeShape.MakesImages, ["src/PgmStudio.Build"], [".cs"], new(@"\.(ImageCell|Images|Image)\(|\bSymmetryExpander\.|\bMaskArea\.Fanned\("), [],
            ["src/PgmStudio.Build/Reading", "src/PgmStudio.Build/Composition", "src/PgmStudio.Build/Render"]),
        new(CodeShape.ReadsScan, ["src/PgmStudio.Api"], [".cs"],
            new(@"db\.(Segments|FloorMarks|DoorRuns)\b|LoadAsync\([^;]*ArtifactKind\.(SurfaceParquet|IslandsJson|MapConfigJson)|ScanConfig\.LoadAsync|MapBounds\.ResolveAsync"),
            ["src/PgmStudio.Api/Services/FeatureData.cs", "src/PgmStudio.Api/Services/MapBounds.cs", "src/PgmStudio.Api/Services/SketchFinish.cs",
             "src/PgmStudio.Api/Endpoints/ConfigureEndpoints.cs"]),
    ];

    /// <inheritdoc/>
    public string Name => "writers";

    /// <inheritdoc/>
    public IReadOnlyList<CheckRule> Rules { get; } = [.. Patterns.Select(pattern => pattern.Rule).Distinct()];

    /// <inheritdoc/>
    public IReadOnlySet<string> Gated => Rules.Select(rule => rule.Id).ToHashSet();

    /// <inheritdoc/>
    public Run Find(Repository repository) => Scan(repository, Patterns);

    /// <summary>Every hit of the patterns, and every allowed file that holds none of its text.</summary>
    public static Run Scan(Repository repository, IReadOnlyList<Pattern> patterns)
    {
        var hits = new List<Hit>();
        var failures = new List<string>();
        var read = new HashSet<string>();
        foreach (var pattern in patterns)
        {
            var matched = new HashSet<string>();
            foreach (var file in Scope(repository, pattern))
            {
                read.Add(file);
                var found = Matches(repository, file, pattern.Match).ToList();
                if (found.Count > 0) matched.Add(file);
                if (pattern.Allowed.Contains(file)) continue;
                hits.AddRange(found.Select(match => new Hit(pattern.Rule, file, match.Line, match.Member, match.Excerpt)));
            }
            foreach (var allowed in pattern.Allowed.Where(allowed => !matched.Contains(allowed)))
                failures.Add($"{allowed}: allowed to break {pattern.Rule.Id} by design and holds no {pattern.Match}; take it off the pattern");
        }
        return new Run(hits, read.Count, failures);
    }

    /// <summary>The files a pattern reads.</summary>
    public static IEnumerable<string> Scope(Repository repository, Pattern pattern) =>
        pattern.Folders.SelectMany(folder => pattern.Extensions.SelectMany(extension => repository.FilesUnder(folder, extension)))
                .Where(file => pattern.Except?.Any(except => file.StartsWith(except + "/", StringComparison.Ordinal)) != true)
            .Distinct().Order(StringComparer.Ordinal);

    /// <summary>Every match of a text in a file's code, its comments blanked, with the line and member it falls in.</summary>
    public static IEnumerable<(int Line, string Member, string Excerpt)> Matches(Repository repository, string file, Regex match)
    {
        var code = file.EndsWith(".cs", StringComparison.Ordinal) ? WithoutComments(repository, file) : repository.Text(file);
        var root = file.EndsWith(".cs", StringComparison.Ordinal) ? repository.Syntax(file) : null;
        foreach (Match found in match.Matches(code))
        {
            var line = code.AsSpan(0, found.Index).Count('\n') + 1;
            var member = root?.FindToken(found.Index).Parent is { } node ? Code.MemberOf(node) : "-";
            var lineText = code.Split('\n')[line - 1];
            yield return (line, member, Code.Excerpt(lineText));
        }
    }

    /// <summary>A C# file's text with every comment written over in spaces, so positions and lines stay.</summary>
    public static string WithoutComments(Repository repository, string file)
    {
        var text = new StringBuilder(repository.Text(file));
        foreach (var trivia in repository.Syntax(file).DescendantTrivia(descendIntoTrivia: true))
            if (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
                || trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
                for (var index = trivia.FullSpan.Start; index < trivia.FullSpan.End; index++)
                    if (text[index] != '\n') text[index] = ' ';
        return text.ToString();
    }
}
