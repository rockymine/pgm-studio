using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using PgmStudio.CodeCheck.Index;
using PgmStudio.CodeCheck.Rules;

namespace PgmStudio.CodeCheck.Tracing;

/// <summary>One row of a trace: the file, the line, the member that holds it and what stands there.</summary>
public sealed record Row(string File, int Line, string Member, string Text);

/// <summary>The questions the index answers as a table, changing nothing; a trace asked twice becomes a rule.</summary>
public static class Traces
{
    /// <summary>Each trace by its name, what it answers, and how it reads its one argument.</summary>
    public static readonly IReadOnlyList<(string Name, string Answers, Func<Repository, string, string, IEnumerable<Row>> Ask)> All =
    [
        ("references", "every studio project a project names or its code uses, and whether its home allows it", (repository, _, _) => References(repository)),
        ("calls", "every call of a method or property by its name", Calls),
        ("names", "every place an identifier is named", Names),
        ("literals", "every string or number literal whose text matches a pattern", Literals),
        ("members", "every declared member whose key matches a pattern", Members),
    ];

    /// <summary>Runs a trace by name over the C# under a folder and prints its table and count.</summary>
    public static bool Print(Repository repository, string name, string argument, string folder, TextWriter output)
    {
        var trace = All.FirstOrDefault(entry => entry.Name == name);
        if (trace.Name is null)
        {
            output.WriteLine($"no trace named {name}; the traces are {string.Join(", ", All.Select(entry => entry.Name))}");
            return false;
        }
        var rows = trace.Ask(repository, argument, folder).ToList();
        output.WriteLine("file\tline\tmember\ttext");
        foreach (var row in rows) output.WriteLine($"{row.File}\t{row.Line}\t{row.Member}\t{row.Text}");
        output.WriteLine();
        output.WriteLine($"{rows.Count} row(s) in {rows.Select(row => row.File).Distinct().Count()} file(s)");
        return true;
    }

    private static IEnumerable<string> CSharp(Repository repository, string folder) => repository.FilesUnder(folder, ".cs");

    private static IEnumerable<Row> References(Repository repository)
    {
        foreach (var project in repository.Projects.Where(project => project.Folder.StartsWith("src/", StringComparison.Ordinal)))
        {
            var name = project.Name.Replace("PgmStudio.", "");
            var home = Homes.Table.FirstOrDefault(entry => entry.Project == name);
            string Verdict(string target) => home is null ? "no home" : target == name || home.MayReference.Contains("*") || home.MayReference.Contains(target) ? "allowed" : "debt";
            foreach (var (target, line) in Homes.ProjectReferences(repository, project))
                yield return new Row(project.File, line, project.Name, $"references {target}: {Verdict(target)}");
            var used = repository.Files.Where(file => repository.ProjectOf(file) == project && file.EndsWith(".cs", StringComparison.Ordinal))
                .SelectMany(file => Homes.CSharpUses(repository, file).Select(use => (File: file, Owner: repository.OwnerOf(use.Name))))
                .Where(use => use.Owner is not null && use.Owner != project.Name)
                .GroupBy(use => use.Owner!);
            foreach (var group in used.OrderBy(group => group.Key, StringComparer.Ordinal))
                yield return new Row(project.Folder, 0, project.Name,
                    $"uses {group.Key.Replace("PgmStudio.", "")} in {group.Select(use => use.File).Distinct().Count()} file(s): {Verdict(group.Key.Replace("PgmStudio.", ""))}");
        }
    }

    private static IEnumerable<Row> Calls(Repository repository, string name, string folder) =>
        CSharp(repository, folder).SelectMany(file => repository.Syntax(file).DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Where(call => call.Expression switch
            {
                MemberAccessExpressionSyntax access => access.Name.Identifier.Text == name,
                IdentifierNameSyntax identifier => identifier.Identifier.Text == name,
                GenericNameSyntax generic => generic.Identifier.Text == name,
                _ => false,
            })
            .Select(call => new Row(file, Index.Code.LineOf(call), Index.Code.MemberOf(call), Index.Code.Excerpt(call.ToString()))));

    private static IEnumerable<Row> Names(Repository repository, string name, string folder) =>
        CSharp(repository, folder).SelectMany(file => repository.Syntax(file).DescendantNodes().OfType<SimpleNameSyntax>()
            .Where(simple => simple.Identifier.Text == name)
            .Select(simple => new Row(file, Index.Code.LineOf(simple), Index.Code.MemberOf(simple),
                Index.Code.Excerpt((simple.Parent ?? simple).ToString()))));

    private static IEnumerable<Row> Literals(Repository repository, string pattern, string folder)
    {
        var match = new Regex(pattern);
        return CSharp(repository, folder).SelectMany(file => repository.Syntax(file).DescendantNodes().OfType<LiteralExpressionSyntax>()
            .Where(literal => literal.IsKind(SyntaxKind.StringLiteralExpression) || literal.IsKind(SyntaxKind.NumericLiteralExpression))
            .Where(literal => match.IsMatch(literal.Token.ValueText))
            .Select(literal => new Row(file, Index.Code.LineOf(literal), Index.Code.MemberOf(literal),
                Index.Code.Excerpt((literal.Parent?.Parent ?? literal).ToString()))));
    }

    private static IEnumerable<Row> Members(Repository repository, string pattern, string folder)
    {
        var match = new Regex(pattern);
        return CSharp(repository, folder).SelectMany(file => Index.Code.Bodies(repository, file)
            .Where(body => match.IsMatch(body.Key))
            .Select(body => new Row(file, body.Line, body.Key, $"{body.Tokens} tokens")));
    }
}
