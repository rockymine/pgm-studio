using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using PgmStudio.CodeCheck.Index;
using PgmStudio.Vocabulary;

namespace PgmStudio.CodeCheck.Rules;

/// <summary>Holds C# and JavaScript under src to <see cref="GeometryLayer"/>: a geometric answer is asked of Geom.</summary>
public sealed class Geometry : IDebtFamily
{
    private static readonly HashSet<string> TrigNames = ["Sin", "Cos", "Tan", "Asin", "Acos", "Atan", "Atan2", "Sqrt", "Hypot", "SinCos"];
    private static readonly HashSet<string> ImageMembers = ["ImageCell", "ImageCellRect", "ImageRing", "ImageTurn"];
    private static readonly Regex FoldImage = new(@"(fold|symmetry|board)\w*\.(Point|Image|Images)$", RegexOptions.IgnoreCase);
    private static readonly HashSet<string> ObjectMembers = ["Equals", "GetHashCode", "ToString", "CompareTo", "Deconstruct"];
    private static readonly Regex Axis = new(@"^(d?[xzuv]|[XZ]|D[xz]|d[XZ]|[\w.]*\.(X|Z|Dx|Dz))$");
    private static readonly Regex AxisWord = new(@"\b([xz]|[XZ]|[Mm]in[XZ]|[Mm]ax[XZ]|Last[XZ]|\w?[xz][01])\b");
    private static readonly Regex Coordinate = new(@"^(?:[\w.]*\.)?(x|z|dx|dz|X|Z|Dx|Dz|MinX|MaxX|MinZ|MaxZ|LastX|LastZ|minX|maxX|minZ|maxZ|\w?[xzXZ][012]|cx|cz|U|V|u|v)$");
    private static readonly HashSet<SyntaxKind> Arithmetic =
        [SyntaxKind.AddExpression, SyntaxKind.SubtractExpression, SyntaxKind.MultiplyExpression, SyntaxKind.DivideExpression,
         SyntaxKind.ModuloExpression, SyntaxKind.LessThanExpression, SyntaxKind.LessThanOrEqualExpression,
         SyntaxKind.GreaterThanExpression, SyntaxKind.GreaterThanOrEqualExpression];

    /// <inheritdoc/>
    public string Name => "geometry";

    /// <inheritdoc/>
    public IReadOnlyList<CheckRule> Rules => GeometryLayer.Rules;

    /// <inheritdoc/>
    public Run Find(Repository repository)
    {
        bool Exempt(string relative) => GeometryLayer.Exempt.Any(prefix => relative.StartsWith(prefix, StringComparison.Ordinal));
        var files = repository.FilesUnder("src", "")
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".js", StringComparison.Ordinal))
            .Where(file => !file.Contains("/vendor/"))
            .Where(file => !Exempt(file)).ToList();

        var signatures = GeomSignatures(repository, out var geomTypes);
        var hits = new List<Hit>();
        foreach (var file in files)
            hits.AddRange(file.EndsWith(".cs", StringComparison.Ordinal)
                ? CSharp(file, repository.Syntax(file), signatures, geomTypes)
                : Script(file, repository.Text(file).Split('\n')));
        hits.RemoveAll(hit => hit.Rule == GeometryLayer.Coordinate && GeometryLayer.Pixels.Any(folder => hit.File.StartsWith(folder, StringComparison.Ordinal)));

        var members = Kernel.Purposes(repository.Root);
        return new Run(hits, files.Count,
            [.. GeometryLayer.Answers.SelectMany(rule => rule.Value.Where(name => members.Count > 0 && !Named(members, name).Any())
                .Select(name => $"{rule.Key} points to {name}, which {Kernel.ManifestPath} does not name"))])
        {
            Instead = GeometryLayer.Answers.ToDictionary(rule => rule.Key, rule => (IReadOnlyList<string>)
            [
                "", $"In place of {rule.Key}, ask Geom ({Kernel.ManifestPath} names every member):",
                .. rule.Value.SelectMany(name => Named(members, name)).Select(member => $"  {member.Key}  {member.Purpose}"),
            ]),
        };
    }

    private static IEnumerable<(string Key, string Purpose)> Named(IReadOnlyList<(string Key, string Purpose)> members, string name) =>
        members.Where(member => member.Key.Split('(')[0] == name);

    private static Dictionary<string, List<string>> GeomSignatures(Repository repository, out HashSet<string> geomTypes)
    {
        var roots = repository.FilesUnder("src/PgmStudio.Geom", ".cs").Select(repository.Syntax).ToList();
        geomTypes = [.. roots.SelectMany(root => root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>()).Select(type => type.Identifier.Text)];
        var types = geomTypes;
        var signatures = new Dictionary<string, List<string>>();
        foreach (var method in roots.SelectMany(root => root.DescendantNodes().OfType<MethodDeclarationSyntax>()))
        {
            if (!method.Modifiers.Any(SyntaxKind.PublicKeyword) && !method.Modifiers.Any(SyntaxKind.InternalKeyword)) continue;
            if (method.ParameterList.Parameters.Count == 0 || ObjectMembers.Contains(method.Identifier.Text)) continue;
            var key = Signature(method);
            if (!NamesGeom(key, types)) continue;
            var owner = (method.Parent as BaseTypeDeclarationSyntax)?.Identifier.Text;
            if (!signatures.TryGetValue(key, out var names)) signatures[key] = names = [];
            names.Add($"{owner}.{method.Identifier.Text}");
        }
        return signatures;
    }

    private static string Signature(MethodDeclarationSyntax method)
    {
        static string Type(TypeSyntax? type) => type is null ? "?" : Regex.Replace(type.ToString(), @"\s+|\?", "");
        var parameters = method.ParameterList.Parameters
            .Select(parameter => Type(parameter.Type)).Order(StringComparer.Ordinal);
        return $"{string.Join(",", parameters)}->{Type(method.ReturnType)}";
    }

    private static bool NamesGeom(string signature, HashSet<string> geomTypes) =>
        Regex.Matches(signature, @"\w+").Any(word => geomTypes.Contains(word.Value));

    private static IEnumerable<Hit> CSharp(string file, SyntaxNode root, Dictionary<string, List<string>> signatures, HashSet<string> geomTypes)
    {
        Hit At(SyntaxNode node, CheckRule rule, string excerpt) =>
            new(rule, file, Code.LineOf(node), Code.MemberOf(node), Regex.Replace(excerpt, @"\s+", " "));

        var symmetryAllowed = GeometryLayer.SymmetryCallers.Any(prefix => file.StartsWith(prefix, StringComparison.Ordinal));

        foreach (var access in root.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
        {
            var target = access.Expression.ToString();
            var name = access.Name.Identifier.Text;
            if (target is "Math" or "MathF" or "double" or "float" && (TrigNames.Contains(name) || name == "PI"))
                yield return At(access, GeometryLayer.Trigonometry, access.ToString());
            if (!symmetryAllowed && access.Parent is InvocationExpressionSyntax && (ImageMembers.Contains(name) || FoldImage.IsMatch(access.ToString())))
                yield return At(access, GeometryLayer.Symmetry, access.ToString());
        }

        foreach (var call in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            var callee = call.Expression.ToString();
            if (callee is not ("Math.Ceiling" or "Math.Floor" or "Math.Round") || call.ArgumentList.Arguments.Count == 0) continue;
            if (Regex.IsMatch(call.ArgumentList.Arguments[0].ToString(), @"[-+] ?0\.5\s*$"))
                yield return At(call, GeometryLayer.CellCentre, call.ToString());
        }

        foreach (var loop in root.DescendantNodes().OfType<WhileStatementSyntax>())
            if (Regex.IsMatch(loop.Condition.ToString(), @"^(\w+)\[(\w+)\] ?!= ?\2$"))
                yield return At(loop, GeometryLayer.Grouping, loop.Condition.ToString());

        foreach (var loop in root.DescendantNodes().OfType<ForStatementSyntax>())
            if (loop.Declaration?.Variables is [var variable] && Regex.IsMatch(variable.Identifier.Text, @"^d[xzyuv]$|^(dx|dz)$", RegexOptions.IgnoreCase)
                && variable.Initializer?.Value is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression })
                yield return At(loop, GeometryLayer.Neighbourhood, $"for {variable}");

        foreach (var binary in root.DescendantNodes().OfType<BinaryExpressionSyntax>())
        {
            if (Arithmetic.Contains(binary.Kind()) && (Coordinate.IsMatch(binary.Left.ToString().Trim()) || Coordinate.IsMatch(binary.Right.ToString().Trim())))
                yield return At(binary, GeometryLayer.Coordinate, binary.ToString());
            if (binary.IsKind(SyntaxKind.AddExpression) && Squared(binary.Left) && Squared(binary.Right))
                yield return At(binary, GeometryLayer.Distance, binary.ToString());
            if (binary.IsKind(SyntaxKind.LogicalAndExpression) || binary.IsKind(SyntaxKind.LogicalOrExpression))
            {
                if (binary.Parent is BinaryExpressionSyntax parent && parent.Kind() == binary.Kind()) continue;
                var comparisons = binary.DescendantNodesAndSelf().OfType<BinaryExpressionSyntax>().Count(node =>
                    node.Kind() is SyntaxKind.LessThanExpression or SyntaxKind.LessThanOrEqualExpression
                        or SyntaxKind.GreaterThanExpression or SyntaxKind.GreaterThanOrEqualExpression);
                if (comparisons >= 4 && AxisWord.IsMatch(binary.ToString()))
                    yield return At(binary, GeometryLayer.Inside, binary.ToString());
            }
            if (binary.IsKind(SyntaxKind.SubtractExpression) && Axis.IsMatch(binary.Right.ToString())
                && Regex.IsMatch(binary.Left.ToString(), @"^2 ?\* ?|- ?1$"))
                yield return At(binary, GeometryLayer.Turn, binary.ToString());
        }

        foreach (var pair in root.DescendantNodes().Where(node => node is TupleExpressionSyntax or ArgumentListSyntax))
        {
            var parts = pair is TupleExpressionSyntax tuple ? tuple.Arguments.Select(argument => argument.Expression).ToList()
                : ((ArgumentListSyntax)pair).Arguments.Select(argument => argument.Expression).ToList();
            if (parts.Count != 2) continue;
            var negated = parts.OfType<PrefixUnaryExpressionSyntax>()
                .Count(part => part.IsKind(SyntaxKind.UnaryMinusExpression) && Axis.IsMatch(part.Operand.ToString()));
            var plain = parts.Count(part => Axis.IsMatch(part.ToString()));
            var bare = parts.Select(part => part.ToString().TrimStart('-').Trim()).ToList();
            if (negated == 1 && plain == 1 && bare[0] != bare[1] && SwapsAxes(bare[0], bare[1]))
                yield return At(pair, GeometryLayer.Turn, pair.ToString());
        }

        foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            if (method.ParameterList.Parameters.Count == 0 || ObjectMembers.Contains(method.Identifier.Text)) continue;
            if (method.Modifiers.Any(SyntaxKind.OverrideKeyword)) continue;
            if (AsksItsOwnObject(method)) continue;
            var key = Signature(method);
            if (!NamesGeom(key, geomTypes) || !signatures.TryGetValue(key, out var same)) continue;
            yield return At(method, GeometryLayer.Lookalike, $"{method.Identifier.Text}({key}) has the signature of {string.Join(", ", same.Take(3))}");
        }
    }

    private static bool AsksItsOwnObject(MethodDeclarationSyntax method) =>
        method.ParameterList.Parameters.Count == 1 && !method.Modifiers.Any(SyntaxKind.StaticKeyword);

    private static bool Squared(ExpressionSyntax expression) =>
        expression is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.MultiplyExpression } product && product.Left.ToString() == product.Right.ToString();

    private static bool SwapsAxes(string first, string second)
    {
        static char? AxisLetter(string part) => Regex.Match(part, @"([xzXZ])\w*$") is { Success: true } match ? char.ToLowerInvariant(match.Groups[1].Value[0]) : null;
        return AxisLetter(first) is { } a && AxisLetter(second) is { } b && a != b;
    }

    private static IEnumerable<Hit> Script(string file, string[] lines)
    {
        string? function = null;
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].TrimEnd('\r');
            var declared = Regex.Match(line, @"(?:function\s+(\w+)|^\s*(?:export\s+)?(?:const|let)\s+(\w+)\s*=\s*(?:\([^)]*\)|\w+)\s*=>|^\s{2,4}(\w+)\s*\([^)]*\)\s*\{)");
            if (declared.Success) function = declared.Groups.Cast<Group>().Skip(1).First(group => group.Success).Value;
            var member = function ?? "-";
            foreach (Match match in Regex.Matches(line, @"Math\.(sin|cos|tan|asin|acos|atan2?|sqrt|hypot|PI)\b"))
                yield return new(GeometryLayer.Trigonometry, file, index + 1, member, match.Value);
            if (Regex.IsMatch(line, @"Math\.(floor|ceil|round)\([^()]*[-+] ?0\.5\)"))
                yield return new(GeometryLayer.CellCentre, file, index + 1, member, line.Trim());
            if (Regex.IsMatch(line, @"\b([\w.]+) ?\* ?\1 ?\+ ?([\w.]+) ?\* ?\2\b"))
                yield return new(GeometryLayer.Distance, file, index + 1, member, line.Trim());
        }
    }
}
