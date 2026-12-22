using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using PgmStudio.CodeCheck.Index;
using PgmStudio.Vocabulary;

namespace PgmStudio.CodeCheck.Rules;

/// <summary>Holds Geom to its kernel: every public member has a line in tools/geom-api.tsv with its home and purpose.</summary>
public static class Kernel
{
    sealed record Member(string Key, string Type, string Name, string File, string Signature, string Purpose, bool Static = true);
    sealed record Line(string Key, string Home, string Purpose, HashSet<string> Debt);

    static readonly HashSet<string> ObjectMembers = ["Equals", "GetHashCode", "ToString", "CompareTo", "Deconstruct"];
    /// <summary>The manifest of Geom's public members, relative to the root.</summary>
    public const string ManifestPath = "tools/geom-api.tsv";

    private const string GeomFolder = "src/PgmStudio.Geom";
    private const int BodyTokens = Code.BodyTokens;

    /// <summary>Holds Geom to its manifest, or with writeManifest rewrites the manifest, and answers whether a gate fails.</summary>
    public static bool Run(Repository repository, bool writeManifest, bool takeDebts, TextWriter output)
    {
        var studioRoot = repository.Root;
        var manifestPath = Path.Combine(studioRoot, ManifestPath);
        var trees = repository.FilesUnder(GeomFolder, ".cs").Order(StringComparer.Ordinal)
            .Select(file => (File: file[(GeomFolder.Length + 1)..], Root: repository.Syntax(file)))
            .ToList();
        var members = trees.SelectMany(tree => Members(tree.File, tree.Root)).ToList();
        var lines = File.Exists(manifestPath) ? Read(manifestPath) : [];

        if (writeManifest)
        {
            var first = lines.Count == 0 || takeDebts;
            var known = lines.ToDictionary(line => line.Key);
            var written = members.Select(member => known.TryGetValue(member.Key, out var line) ? line
                    : new Line(member.Key, "?", member.Purpose, []))
                .DistinctBy(line => line.Key).ToList();
            var faults = Faults(trees, members, written.ToDictionary(line => line.Key));
            if (first)
                written = written.Select(line => line with { Debt = [.. line.Debt.Union(faults.Where(fault => fault.Key == line.Key).Select(fault => fault.Rule.Id))
                    .Union(line.Purpose.Length == 0 ? [GeometryLayer.Manifest.Id] : [])] }).ToList();
            Write(manifestPath, written);
            output.WriteLine($"{written.Count} line(s) written to {Path.GetRelativePath(studioRoot, manifestPath)}, {written.Count(line => line.Home == "?")} without a home");
            return false;
        }

        var byKey = lines.ToDictionary(line => line.Key);
        var failures = new List<string>();
        foreach (var member in members.Where(member => !byKey.ContainsKey(member.Key)))
            failures.Add($"{member.File}: {member.Key} has no line in tools/geom-api.tsv ({GeometryLayer.Manifest.Id})");
        var present = members.Select(member => member.Key).ToHashSet();
        foreach (var line in lines.Where(line => !present.Contains(line.Key)))
            failures.Add($"tools/geom-api.tsv: {line.Key} names no member of Geom; delete the line ({GeometryLayer.Manifest.Id})");
        foreach (var line in lines.Where(line => line.Home == "?" || !Regex.IsMatch(line.Home, @"^(A[1-9]|O([1-9]|1[0-3])|out)$")))
            failures.Add($"tools/geom-api.tsv: {line.Key} has home '{line.Home}', not an atom, an operation or out ({GeometryLayer.Manifest.Id})");
        foreach (var line in lines.Where(line => line.Purpose.Length == 0 && !line.Debt.Contains(GeometryLayer.Manifest.Id)))
            failures.Add($"tools/geom-api.tsv: {line.Key} states no purpose ({GeometryLayer.Manifest.Id})");

        var found = Faults(trees, members, byKey);
        foreach (var fault in found.Where(fault => byKey.TryGetValue(fault.Key, out var line) && !line.Debt.Contains(fault.Rule.Id)))
            failures.Add($"{fault.Key}: {fault.Rule.Id}: {fault.Says}");
        var owed = found.Select(fault => (fault.Key, fault.Rule.Id)).ToHashSet();
        foreach (var line in lines)
            foreach (var debt in line.Debt)
                if (debt == GeometryLayer.Manifest.Id ? line.Purpose.Length > 0 : !owed.Contains((line.Key, debt)))
                    failures.Add($"tools/geom-api.tsv: {line.Key} owes no {debt} any more; take it off the line");

        foreach (var failure in failures) output.WriteLine(failure);
        var homes = lines.GroupBy(line => line.Home).OrderBy(group => group.Key, StringComparer.Ordinal).Select(group => $"{group.Key} {group.Count()}");
        var debts = lines.SelectMany(line => line.Debt).GroupBy(debt => debt).Select(group => $"{group.Key} {group.Count()}");
        output.WriteLine();
        output.WriteLine($"{members.Count} public member(s) of Geom; homes: {string.Join(", ", homes)}");
        output.WriteLine($"debts: {string.Join(", ", debts)}; {failures.Count} failure(s)");
        return failures.Count > 0;
    }

    static List<Line> Read(string path) => File.ReadAllLines(path)
        .Where(line => line.Length > 0 && !line.StartsWith('#'))
        .Select(line => line.Split('\t'))
        .Select(parts => new Line(parts[0], parts[1], parts.Length > 2 ? parts[2] : "",
            parts.Length > 3 && parts[3].Length > 0 ? [.. parts[3].Split(',')] : []))
        .ToList();

    static void Write(string path, IEnumerable<Line> lines) => File.WriteAllLines(path,
        new[] { "# member\thome\tpurpose\tdebt: home is an atom A1-A9, an operation O1-O13 or out; debt lists the rules a member may still break (docs: architecture doc, tab Geometry kernel)" }
            .Concat(lines.OrderBy(line => line.Key, StringComparer.Ordinal)
                .Select(line => $"{line.Key}\t{line.Home}\t{line.Purpose}\t{string.Join(',', line.Debt.Order(StringComparer.Ordinal))}")));

    static bool Public(MemberDeclarationSyntax member) => member.Modifiers.Any(SyntaxKind.PublicKeyword)
        || member.Parent is InterfaceDeclarationSyntax || member is EnumMemberDeclarationSyntax;

    static bool Visible(BaseTypeDeclarationSyntax type) =>
        type.AncestorsAndSelf().OfType<BaseTypeDeclarationSyntax>().All(Public);

    static string Compact(string type) => Regex.Replace(type, @"\s+", "");

    static string Purpose(SyntaxNode node)
    {
        var doc = node.GetLeadingTrivia().Select(trivia => trivia.GetStructure()).OfType<DocumentationCommentTriviaSyntax>().FirstOrDefault();
        var summary = doc?.Content.OfType<XmlElementSyntax>().FirstOrDefault(element => element.StartTag.Name.ToString() == "summary");
        if (summary is null) return "";
        var text = Regex.Replace(summary.Content.ToString(), @"<\w+\s+(?:cref|name|langword)=""([^""]+)""\s*/>", "$1");
        text = Regex.Replace(Regex.Replace(text, @"<[^>]+>", ""), @"\s*///\s*", " ");
        text = Regex.Replace(System.Net.WebUtility.HtmlDecode(text), @"\s+", " ").Trim();
        var end = text.IndexOf(". ", StringComparison.Ordinal);
        return (end > 0 ? text[..(end + 1)] : text).Replace('\t', ' ');
    }

    static IEnumerable<Member> Members(string file, SyntaxNode root)
    {
        foreach (var type in root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>().Where(Visible))
        {
            var owner = Code.TypeName(type);
            var primary = type is TypeDeclarationSyntax { ParameterList: { } list } ? $"({Code.Parameters(list)})" : "";
            yield return new Member(owner, owner, owner, file, primary, Purpose(type));
            var body = type switch
            {
                TypeDeclarationSyntax declared => declared.Members.Cast<SyntaxNode>(),
                EnumDeclarationSyntax enumeration => enumeration.Members,
                _ => [],
            };
            foreach (var node in body.OfType<MemberDeclarationSyntax>().Where(Public))
            {
                var (name, signature) = node switch
                {
                    MethodDeclarationSyntax method => (method.Identifier.Text, $"({Code.Parameters(method.ParameterList)})->{Compact(method.ReturnType.ToString())}"),
                    ConstructorDeclarationSyntax constructor => (".ctor", $"({Code.Parameters(constructor.ParameterList)})"),
                    PropertyDeclarationSyntax property => (property.Identifier.Text, $"->{Compact(property.Type.ToString())}"),
                    FieldDeclarationSyntax field => (field.Declaration.Variables.First().Identifier.Text, $"->{Compact(field.Declaration.Type.ToString())}"),
                    OperatorDeclarationSyntax op => ($"operator{op.OperatorToken.Text}", $"({Code.Parameters(op.ParameterList)})->{Compact(op.ReturnType.ToString())}"),
                    ConversionOperatorDeclarationSyntax conversion => ($"{conversion.ImplicitOrExplicitKeyword.Text}", $"({Code.Parameters(conversion.ParameterList)})->{Compact(conversion.Type.ToString())}"),
                    EnumMemberDeclarationSyntax value => (value.Identifier.Text, ""),
                    _ => (null, ""),
                };
                if (name is null || ObjectMembers.Contains(name)) continue;
                var key = node is MethodDeclarationSyntax or ConstructorDeclarationSyntax or OperatorDeclarationSyntax or ConversionOperatorDeclarationSyntax
                    ? $"{owner}.{name}({Code.Parameters(node switch { BaseMethodDeclarationSyntax method => method.ParameterList, _ => null })})" : $"{owner}.{name}";
                yield return new Member(key, owner, name, file, signature, Purpose(node),
                    node.Modifiers.Any(SyntaxKind.StaticKeyword) || node.Modifiers.Any(SyntaxKind.ConstKeyword) || node is OperatorDeclarationSyntax or ConversionOperatorDeclarationSyntax);
            }
        }
    }

    sealed record Fault(string Key, CheckRule Rule, string Says);
    static string OneForm(string signature)
    {
        var text = Regex.Replace(signature, @"\(int\w*,int\w*,int\w*,int\w*\)", "ColumnRect");
        text = Regex.Replace(text, @"\(double\w*,double\w*,double\w*,double\w*\)", "Rectangle");
        text = Regex.Replace(text, @"\(int\w*,int\w*,int\w*\)", "Block");
        text = Regex.Replace(text, @"\(int\w*,int\w*\)", "Column");
        text = Regex.Replace(text, @"\(double\w*,double\w*\)|double\[\]", "Point");
        return text;
    }

    static List<Fault> Faults(List<(string File, SyntaxNode Root)> trees, List<Member> members, IReadOnlyDictionary<string, Line> lines)
    {
        var faults = new List<Fault>();
        string HomeOf(string type) => lines.TryGetValue(type, out var line) ? line.Home : "?";

        foreach (var group in members.Where(member => member.Signature.StartsWith('(') && member.Name != ".ctor")
                     .GroupBy(member => $"{member.Name}{OneForm(member.Static ? member.Signature : $"{member.Type.Split('.')[^1]}:{member.Signature}")}")
                     .Where(group => group.Count() > 1))
            foreach (var member in group)
                faults.Add(new(member.Key, GeometryLayer.Twin,
                    $"reads as {string.Join(", ", group.Where(other => other != member).Select(other => other.Key))}"));

        var bodies = new List<(string Key, string Hash)>();
        foreach (var (_, root) in trees)
            foreach (var method in root.DescendantNodes().OfType<BaseMethodDeclarationSyntax>())
            {
                SyntaxNode? body = (SyntaxNode?)method.Body ?? method.ExpressionBody;
                if (body is null) continue;
                var tokens = Code.Shape(method, body);
                if (tokens.Count < BodyTokens) continue;
                var type = method.Ancestors().OfType<BaseTypeDeclarationSyntax>().First();
                var key = members.FirstOrDefault(member => member.Type == Code.TypeName(type)
                    && member.Key.StartsWith($"{Code.TypeName(type)}.{(method as MethodDeclarationSyntax)?.Identifier.Text ?? ".ctor"}(", StringComparison.Ordinal)
                    && member.Signature.StartsWith($"({Code.Parameters(method.ParameterList)})", StringComparison.Ordinal))?.Key ?? Code.TypeName(type);
                bodies.Add((key, string.Join(' ', tokens)));
            }
        foreach (var group in bodies.GroupBy(body => body.Hash).Where(group => group.Select(body => body.Key).Distinct().Count() > 1))
            foreach (var key in group.Select(body => body.Key).Distinct())
                faults.Add(new(key, GeometryLayer.BodyTwin, $"holds the body of {string.Join(", ", group.Select(body => body.Key).Where(other => other != key).Distinct())}"));

        var typeNames = members.Where(member => member.Key == member.Type).Select(member => member.Type.Split('.')[^1]).ToHashSet();
        foreach (var (_, root) in trees)
            foreach (var type in root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>().Where(Visible).Where(type => type.Parent is not BaseTypeDeclarationSyntax))
            {
                var home = HomeOf(Code.TypeName(type));
                if (home == "out" || home == "?") continue;
                var named = type.DescendantNodes().OfType<IdentifierNameSyntax>().Select(name => name.Identifier.Text)
                    .Where(typeNames.Contains).Distinct()
                    .Select(name => (Name: name, Home: HomeOf(members.First(member => member.Key == member.Type && member.Type.Split('.')[^1] == name).Type)))
                    .Where(other => other.Home == "out" || (home.StartsWith('A') && other.Home.StartsWith('O')))
                    .Select(other => $"{other.Name} ({other.Home})").ToList();
                if (named.Count > 0) faults.Add(new(Code.TypeName(type), GeometryLayer.Direction, $"names {string.Join(", ", named)}"));
            }

        foreach (var member in members.Where(member => HomeOf(member.Type) is var home && home != "out" && home != "?")
                     .Where(member => Regex.IsMatch(member.Signature.Split("->")[0], @"\bstring\??[,)]")))
            faults.Add(new(member.Key, GeometryLayer.Word, "takes a string"));
        return faults;
    }
}
