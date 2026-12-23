using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using PgmStudio.CodeCheck.Index;
using PgmStudio.Vocabulary;

namespace PgmStudio.CodeCheck.Rules;

/// <summary>One public function that reads a map: what it reads, how it is called and the question it answers.</summary>
public sealed record MapReading(string Reads, string Call, string Question, string File, int Line);

/// <summary>Holds every read of a block to the readings of Measures, and every reading to being public.</summary>
public sealed class Readings : IDebtFamily
{
    /// <summary>A map as its blocks.</summary>
    public const string World = "world";

    /// <summary>A map as who laid what.</summary>
    public const string Record = "record";

    /// <summary>A map as everything a measure may read.</summary>
    public const string Space = "space";

    private const string Measures = "src/PgmStudio.Measures";
    private const string Criteria = "src/PgmStudio.Criteria";

    /// <summary>The reader of whole columns, which stands beside the world it reads.</summary>
    private const string ColumnReader = "src/PgmStudio.Minecraft/Anvil/WorldColumns.cs";

    private static readonly IReadOnlyDictionary<string, string> Sources = new Dictionary<string, string>
    {
        ["IBlockSource"] = World, ["VoxelWorld"] = World, ["Laying"] = World, ["WorldProvenance"] = Record, ["Space"] = Space,
    };

    /// <summary>A block taken from a world, from blocks being laid or from the chunks of a stored world, or a world's chunks opened by hand.</summary>
    private static readonly Pattern ByHand = new(CodeShape.BlockByHand, ["src"], [".cs"], 
        new(@"\bGetBlock\b|\.Chunks\b(?!\.Keys)|\bAnvilRegion\.(?:Sections|Blocks|FullVolume)\b|\bRegionScan\.Read\b"),
        [$"{Measures}/Cover/BlockRead.cs", $"{Measures}/Extent/Contents.cs", "src/PgmStudio.Build/Stamping/Laying.cs"],
        ["src/PgmStudio.Minecraft/Anvil", "src/PgmStudio.World/Commit", "src/PgmStudio.Render"]);

    /// <inheritdoc/>
    public string Name => "readings";

    /// <inheritdoc/>
    public IReadOnlyList<CheckRule> Rules { get; } = [CodeShape.BlockByHand, CodeShape.HiddenReading];

    /// <inheritdoc/>
    public IReadOnlySet<string> Gated => Rules.Select(rule => rule.Id).ToHashSet();

    /// <inheritdoc/>
    public bool Owned => true;

    /// <inheritdoc/>
    public Run Find(Repository repository)
    {
        var byHand = Writers.Scan(repository, [ByHand]);
        var readings = Of(repository).ToList();
        return new Run([.. byHand.Hits, .. Hidden(repository)], byHand.FilesRead,
            [.. byHand.Failures, .. readings.Where(reading => reading.Question.Length == 0)
                .Select(reading => $"{reading.File}:{reading.Line}: {reading.Call} states no question; give it a summary")])
        {
            Instead = new Dictionary<string, IReadOnlyList<string>>
            {
                [CodeShape.BlockByHand.Id] =
                [
                    "", "Ask one of these readings of the world, or add the one that is missing to PgmStudio.Measures:",
                    .. Table(readings.Where(reading => reading.Reads == World)),
                    "", "codecheck readings also lists those of the record and of a space.",
                ],
                [CodeShape.HiddenReading.Id] = ["", "Ask a reading that codecheck readings lists, or make this one public with a sentence that states its question."],
            },
        };
    }

    /// <summary>Every reading as text, under what it reads.</summary>
    public static IEnumerable<string> Listed(Repository repository)
    {
        var readings = Of(repository).ToList();
        foreach (var source in new[] { World, Record, Space })
        {
            var among = readings.Where(reading => reading.Reads == source).ToList();
            yield return $"== readings of the {source} ({among.Count})";
            foreach (var line in Table(among)) yield return line;
            yield return "";
        }
    }

    /// <summary>Every public function of Measures and of the column reader that takes the world, the record or a space, by name.</summary>
    public static IEnumerable<MapReading> Of(Repository repository) =>
        from file in repository.FilesUnder(Measures, ".cs").Concat(repository.Files.Where(file => file == ColumnReader))
        from method in repository.Syntax(file).DescendantNodes().OfType<MethodDeclarationSyntax>()
        where IsPublic(method)
        let reads = Reads(method.ParameterList)
        where reads is not null
        let call = $"{Code.MemberOf(method)}({string.Join(", ", method.ParameterList.Parameters.Select(parameter => parameter.Identifier.Text))})"
        orderby call
        select new MapReading(reads, call, Code.Purpose(method), file, Code.LineOf(method));

    private static IEnumerable<string> Table(IEnumerable<MapReading> readings) =>
        readings.SelectMany(reading => new[] { $"  {reading.Call}", $"      {reading.Question}" });

    private static IEnumerable<Hit> Hidden(Repository repository) =>
        from folder in new[] { Measures, Criteria }
        from file in repository.FilesUnder(folder, ".cs")
        from node in repository.Syntax(file).DescendantNodes()
        let parameters = node switch
        {
            MethodDeclarationSyntax method when !IsPublic(method) => method.ParameterList,
            LocalFunctionStatementSyntax local => local.ParameterList,
            _ => null,
        }
        where parameters is not null && Reads(parameters) is World or Record
        select new Hit(CodeShape.HiddenReading, file, Code.LineOf(node), Code.MemberOf(node), Code.Excerpt(node.ToString()));

    private static bool IsPublic(MethodDeclarationSyntax method) =>
        Code.Public(method) && method.Parent is BaseTypeDeclarationSyntax type && Code.Visible(type);

    /// <summary>What a function reads by its parameters: the world before the record, the record before a space, or null.</summary>
    private static string? Reads(ParameterListSyntax parameters)
    {
        var taken = parameters.Parameters.Select(parameter => Sources.GetValueOrDefault(Regex.Replace(parameter.Type?.ToString() ?? "", @"^.*\.|\?$", ""))).ToHashSet();
        return new[] { World, Record, Space }.FirstOrDefault(taken.Contains);
    }
}
