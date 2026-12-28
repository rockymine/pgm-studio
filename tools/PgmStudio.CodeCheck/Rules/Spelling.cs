using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using PgmStudio.CodeCheck.Index;
using PgmStudio.Vocabulary;

namespace PgmStudio.CodeCheck.Rules;

/// <summary>The rules on words three parties spell: one answer record, the ground of a refusal, block names, symmetry modes, and each word set once.</summary>
public sealed partial class Spelling : IDebtFamily
{
    /// <summary>The fewest words a set holds before it counts.</summary>
    public const int SetWords = 3;

    /// <summary>Every pattern the family looks for.</summary>
    public static readonly IReadOnlyList<Pattern> Patterns =
    [
        new(CodeShape.AnswerShape, ["src"], [".cs", ".razor"],
            new(@"^(?![^\n]*\bstatic\b)[^\n]*\b(record|class|struct)\s+\w*(Finding|Refusal|Violation|Complaint|Fault)\b", RegexOptions.Multiline), [],
            ["src/PgmStudio.Vocabulary", "src/PgmStudio.Migrations"]),
        new(CodeShape.BlockNumber, ["src"], [".cs", ".razor"],
            new(@"\b\w*[Bb]lock(Id)?\s*(==|!=)\s*[0-9]+\b|\b(blockId|id|Id|BlockId)\s+is\s+(not\s+)?\(?[0-9]+|\(\s*\w*[Ii]d\s*,\s*\w*([Dd]ata|[Dd]amage)\s*\)\s*(is|==)\s*\(\s*[0-9]+|\b(Solid|SolidMaterial)\(\s*[0-9]+|\bblock\s+is\s+(not\s+)?\(?[0-9]+\s*(or\b|\)|&|\|)|\b((Rail|Fill|Host)Block|(Roof)?(Stair|Slab))\s*[:=]\s+[1-9][0-9]*\b"), [],
            [Catalogue, "src/PgmStudio.Migrations"]),
        new(CodeShape.SymmetryWord, ["src"], [".cs", ".razor"], new(@"""(mirror_(x|z|d1|d2)|rot_(90|180|270))"""),
            ["src/PgmStudio.Geom/Frame/FoldMode.cs", "src/PgmStudio.Vocabulary/Words/SymmetryModes.cs"], ["src/PgmStudio.Migrations"]),
    ];

    /// <summary>The folder of the one block catalogue, the only place a block is a number.</summary>
    private const string Catalogue = "src/PgmStudio.Minecraft/Blocks";

    /// <inheritdoc/>
    public string Name => "words";

    /// <inheritdoc/>
    public IReadOnlyList<CheckRule> Rules { get; } = [CodeShape.AnswerShape, CodeShape.BlockNumber, CodeShape.WordsTwice, CodeShape.SymmetryWord, CodeShape.RefusalGround, CodeShape.RetiredType];

    /// <inheritdoc/>
    public Run Find(Repository repository)
    {
        var run = Writers.Scan(repository, Patterns);
        return run with { Hits = [.. run.Hits, .. BlockLists(repository), .. Twice(repository), .. Groundless(repository), .. RetiredTypes(repository)] };
    }

    /// <summary>Every list of two or more block and data pairs written as numbers outside Minecraft.</summary>
    public static IEnumerable<Hit> BlockLists(Repository repository)
    {
        static bool Pair(ExpressionSyntax element) => element is TupleExpressionSyntax { Arguments.Count: 2 } tuple
            && tuple.Arguments[0].Expression is LiteralExpressionSyntax { Token.Value: int id } && id is > 0 and < 256
            && tuple.Arguments[1].Expression is LiteralExpressionSyntax { Token.Value: int data } && data is >= 0 and < 16;
        foreach (var file in repository.FilesUnder("src", ".cs").Where(file => !file.StartsWith(Catalogue + "/", StringComparison.Ordinal)
                     && !file.StartsWith("src/PgmStudio.Migrations/", StringComparison.Ordinal)))
            foreach (var list in repository.Syntax(file).DescendantNodes().Where(node => node is InitializerExpressionSyntax or CollectionExpressionSyntax))
            {
                var elements = list is InitializerExpressionSyntax initializer ? initializer.Expressions.ToList()
                    : ((CollectionExpressionSyntax)list).Elements.OfType<ExpressionElementSyntax>().Select(element => element.Expression).ToList();
                if (elements.Count < 2 || !elements.All(Pair)) continue;
                yield return new Hit(CodeShape.BlockNumber, file, Code.LineOf(list), Code.MemberOf(list), Code.Excerpt(list.ToString()));
            }
    }

    /// <summary>Every finding built to refuse under a rule whose <c>[Rule]</c> attribute names no <c>Stops</c>. A
    /// finding whose rule or severity is a variable is not read.</summary>
    public static IEnumerable<Hit> Groundless(Repository repository)
    {
        var files = repository.FilesUnder("src", ".cs").ToList();
        var bare = files.Where(file => file.EndsWith(".cs", StringComparison.Ordinal))
            .SelectMany(file => repository.Syntax(file).DescendantNodes().OfType<FieldDeclarationSyntax>())
            .Where(field => field.AttributeLists.SelectMany(list => list.Attributes).Any(attribute =>
                attribute.Name.ToString() == "Rule" && attribute.ArgumentList?.Arguments.Any(argument => argument.NameEquals?.Name.ToString() == "Stops") != true))
            .SelectMany(field => field.Declaration.Variables.Select(rule => $"{(field.Parent as TypeDeclarationSyntax)?.Identifier.Text}.{rule.Identifier.Text}"))
            .ToHashSet(StringComparer.Ordinal);
        foreach (var file in files)
            foreach (var made in repository.Syntax(file).DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>())
            {
                if (made.ArgumentList?.Arguments is not { Count: >= 2 } arguments || !bare.Contains(arguments[0].Expression.ToString())) continue;
                var severity = arguments.FirstOrDefault(argument => argument.NameColon?.Name.ToString() == "Severity")
                    ?? (arguments.Count > 2 && arguments[2].NameColon is null ? arguments[2] : null);
                if (severity is null || severity.ToString().Contains("Severity.Refusal", StringComparison.Ordinal))
                    yield return new Hit(CodeShape.RefusalGround, file, Code.LineOf(made), Code.MemberOf(made), arguments[0].Expression.ToString());
            }
    }

    /// <summary>Every type declared under a name holding thing, prop or schematic, migrations and their tests aside.</summary>
    public static IEnumerable<Hit> RetiredTypes(Repository repository) =>
        new[] { "src", "tools", "tests" }.SelectMany(folder => repository.FilesUnder(folder, ".cs"))
            .Where(file => !file.StartsWith("src/PgmStudio.Migrations/", StringComparison.Ordinal) && !file.EndsWith("MigrationTests.cs", StringComparison.Ordinal))
            .SelectMany(file => repository.Syntax(file).DescendantNodes().OfType<BaseTypeDeclarationSyntax>()
                .Where(type => NameWord().Matches(type.Identifier.Text).Any(word => RetiredInTypes.Contains(word.Value)))
                .Select(type => new Hit(CodeShape.RetiredType, file, Code.LineOf(type), Code.MemberOf(type), type.Identifier.Text)));

    private static readonly HashSet<string> RetiredInTypes = new(StringComparer.Ordinal) { "Thing", "Things", "Prop", "Props", "Schematic", "Schematics" };

    [GeneratedRegex(@"[A-Z]+(?![a-z])|[A-Z]?[a-z]+|[0-9]+")]
    private static partial Regex NameWord();

    /// <summary>Every list of string literals whose words a list in another file of src spells too.</summary>
    public static IEnumerable<Hit> Twice(Repository repository)
    {
        var sets = new List<(string Key, string File, int Line, string Member, string Excerpt)>();
        foreach (var file in repository.FilesUnder("src", ".cs").Where(file => !file.StartsWith("src/PgmStudio.Migrations/", StringComparison.Ordinal)))
            foreach (var list in repository.Syntax(file).DescendantNodes().Where(node => node is InitializerExpressionSyntax or CollectionExpressionSyntax))
            {
                var elements = list is InitializerExpressionSyntax initializer ? initializer.Expressions.ToList()
                    : ((CollectionExpressionSyntax)list).Elements.OfType<ExpressionElementSyntax>().Select(element => element.Expression).ToList();
                if (elements.Count < SetWords || !elements.All(element => element.IsKind(SyntaxKind.StringLiteralExpression))) continue;
                var words = elements.Select(element => ((LiteralExpressionSyntax)element).Token.ValueText).Distinct().Order(StringComparer.Ordinal).ToList();
                if (words.Count < SetWords || !words.All(word => Word().IsMatch(word))) continue;
                sets.Add((string.Join(",", words), file, Code.LineOf(list), Code.MemberOf(list), Code.Excerpt(string.Join(", ", words))));
            }
        return sets.GroupBy(set => set.Key).Where(group => group.Select(set => set.File).Distinct().Count() > 1)
            .SelectMany(group => group.Select(set => new Hit(CodeShape.WordsTwice, set.File, set.Line, set.Member,
                $"{set.Excerpt}, spelled {group.Count()} times")));
    }

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9 _.-]*$")]
    private static partial Regex Word();
}
