using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PgmStudio.CodeCheck.Index;

/// <summary>One member that has a body, with the shape of that body once its own names are blanked.</summary>
public sealed record BodiedMember(string File, string Key, int Line, int Tokens, string Shape);

/// <summary>The questions every rule asks of a syntax tree: which member holds a node, and what a body looks like.</summary>
public static class Code
{
    /// <summary>The fewest tokens a body has before two copies of it count as one body twice.</summary>
    public const int BodyTokens = 20;

    /// <summary>The 1-based line a node starts on.</summary>
    public static int LineOf(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

    /// <summary>The type and member that hold a node, as Type.Member, or the type alone.</summary>
    public static string MemberOf(SyntaxNode node)
    {
        var type = node.Ancestors().OfType<BaseTypeDeclarationSyntax>().FirstOrDefault()?.Identifier.Text ?? "-";
        var member = node.AncestorsAndSelf().Select(ancestor => ancestor switch
        {
            MethodDeclarationSyntax method => method.Identifier.Text,
            ConstructorDeclarationSyntax => ".ctor",
            PropertyDeclarationSyntax property => property.Identifier.Text,
            FieldDeclarationSyntax field => field.Declaration.Variables.First().Identifier.Text,
            OperatorDeclarationSyntax => "operator",
            _ => null,
        }).FirstOrDefault(name => name is not null);
        return member is null ? type : $"{type}.{member}";
    }

    /// <summary>A type's name with every type it nests in, outermost first.</summary>
    public static string TypeName(BaseTypeDeclarationSyntax type) =>
        string.Join('.', type.AncestorsAndSelf().OfType<BaseTypeDeclarationSyntax>().Reverse().Select(node => node.Identifier.Text));

    /// <summary>A parameter list as its types, without spaces.</summary>
    public static string Parameters(BaseParameterListSyntax? list) => list is null ? ""
        : string.Join(",", list.Parameters.Select(parameter => Regex.Replace(parameter.Type?.ToString() ?? "?", @"\s+", "")));

    /// <summary>A body as its tokens, with the method's own parameters and locals written as an underscore.</summary>
    public static IReadOnlyList<string> Shape(BaseMethodDeclarationSyntax method, SyntaxNode body)
    {
        var own = method.ParameterList.Parameters.Select(parameter => parameter.Identifier.Text)
            .Concat(body.DescendantNodes().OfType<VariableDeclaratorSyntax>().Select(variable => variable.Identifier.Text))
            .Concat(body.DescendantNodes().OfType<SingleVariableDesignationSyntax>().Select(variable => variable.Identifier.Text))
            .Concat(body.DescendantNodes().OfType<ForEachStatementSyntax>().Select(loop => loop.Identifier.Text))
            .Concat(body.DescendantNodes().OfType<ParameterSyntax>().Select(parameter => parameter.Identifier.Text))
            .ToHashSet();
        return [.. body.DescendantTokens().Select(token => token.IsKind(SyntaxKind.IdentifierToken) && own.Contains(token.Text) ? "_" : token.Text)];
    }

    /// <summary>Every method, constructor and operator of a file that has a body, keyed by type, name and parameters.</summary>
    public static IEnumerable<BodiedMember> Bodies(Repository repository, string file)
    {
        foreach (var method in repository.Syntax(file).DescendantNodes().OfType<BaseMethodDeclarationSyntax>())
        {
            SyntaxNode? body = (SyntaxNode?)method.Body ?? method.ExpressionBody;
            var type = method.Ancestors().OfType<BaseTypeDeclarationSyntax>().FirstOrDefault();
            if (body is null || type is null) continue;
            var name = method switch
            {
                MethodDeclarationSyntax named => named.Identifier.Text,
                ConstructorDeclarationSyntax => ".ctor",
                OperatorDeclarationSyntax op => $"operator{op.OperatorToken.Text}",
                ConversionOperatorDeclarationSyntax conversion => conversion.ImplicitOrExplicitKeyword.Text,
                _ => "~",
            };
            var tokens = Shape(method, body);
            yield return new BodiedMember(file, $"{TypeName(type)}.{name}({Parameters(method.ParameterList)})", LineOf(method), tokens.Count,
                string.Join(' ', tokens));
        }
    }

    /// <summary>Whether a member is reached from outside its type.</summary>
    public static bool Public(MemberDeclarationSyntax member) => member.Modifiers.Any(SyntaxKind.PublicKeyword)
        || member.Parent is InterfaceDeclarationSyntax || member is EnumMemberDeclarationSyntax;

    /// <summary>Whether a type and every type it nests in are public.</summary>
    public static bool Visible(BaseTypeDeclarationSyntax type) =>
        type.AncestorsAndSelf().OfType<BaseTypeDeclarationSyntax>().All(Public);

    /// <summary>The first sentence of a declaration's summary, or nothing where it states none.</summary>
    public static string Purpose(SyntaxNode node)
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

    /// <summary>A node's text on one line, cut to a readable length.</summary>
    public static string Excerpt(string text)
    {
        text = Regex.Replace(text, @"\s+", " ").Trim();
        return text.Length <= 100 ? text : text[..97] + "...";
    }
}
