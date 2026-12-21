using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using PgmStudio.CodeCheck.Index;
using PgmStudio.Vocabulary;

namespace PgmStudio.CodeCheck.Rules;

/// <summary>One home of the architecture contract: its project, the projects it may reference, and its folders.</summary>
/// <param name="Project">The project's name without the PgmStudio prefix.</param>
/// <param name="MayReference">What it may reference; a star allows every project.</param>
/// <param name="Folders">Its folders: empty where it ends empty, null where unset.</param>
public sealed record Home(string Project, IReadOnlyList<string> MayReference, IReadOnlyList<string>? Folders);

/// <summary>Holds every project under src to the table of homes: what it references, and where its files sit.</summary>
public sealed partial class Homes : IDebtFamily
{
    private const string Prefix = "PgmStudio.";

    /// <summary>The table of homes of the architecture contract, then the projects outside it with their references frozen.</summary>
    public static readonly IReadOnlyList<Home> Table =
    [
        new("Vocabulary", [], ["Words", "Answer", "Writing"]),
        new("Fields", [], ["Noise", "Cells", "Grids", "Random"]),
        new("Geom", [], ["Atoms", "Shapes", "Raster", "Relation", "Alignment", "Frame"]),
        new("Minecraft", ["Geom"], ["Blocks", "Anvil", "Movement", "Textures"]),
        new("World", ["Geom", "Minecraft", "Vocabulary"], ["Piece", "Commit", "Log", "File"]),
        new("Intent", ["Geom", "World", "Vocabulary"], ["Teams", "Objectives", "Regions", "Symmetry", "Match"]),
        new("Measures", ["Geom", "Minecraft", "World", "Vocabulary"], ["Distance", "Extent", "HeightDifference", "Cover", "Sight", "Relations", "Space"]),
        new("Criteria", ["Measures", "Intent", "World", "Geom", "Minecraft", "Vocabulary"], ["Judging", "Ground", "Zones", "Goals", "Pieces", "Layout", "Blocks"]),
        new("Build", ["Criteria", "Measures", "Intent", "World", "Minecraft", "Geom", "Fields", "Vocabulary"],
            ["Reading", "Lay", "Change", "Solve", "Paint", "Overlay", "Place", "Brushes", "Composition", "Builder"]),
        new("Pgm", ["Intent", "World", "Geom", "Vocabulary"], ["Write", "Read", "Edit", "Check"]),
        new("Export", ["Build", "Pgm", "Criteria", "Measures", "Intent", "World", "Minecraft", "Geom", "Fields", "Vocabulary"], ["Authors", "Request", "Files"]),
        new("Render", ["World", "Minecraft", "Geom", "Vocabulary"], ["Debug", "Cut", "Eye"]),
        new("Analysis", ["Geom", "Minecraft", "World", "Vocabulary"], ["Scan", "Suggest"]),
        new("Domain", ["Geom", "Vocabulary"], []),
        new("Contracts", ["Vocabulary"], null),
        new("Client", ["Contracts", "Geom", "Vocabulary"], null),
        new("Api", ["*"], null),
        new("Import", ["Data", "Pgm", "Contracts", "Migrations", "Export", "Build", "Geom", "Vocabulary"], null),
        new("Data", ["Contracts", "Build", "Analysis", "Intent", "Geom", "Minecraft", "Vocabulary"], null),
        new("Migrations", ["Build", "Intent", "Geom", "Vocabulary", "World"], null),
    ];

    /// <inheritdoc/>
    public string Name => "homes";

    /// <inheritdoc/>
    public IReadOnlyList<CheckRule> Rules { get; } = [CodeShape.HomeReference, CodeShape.HomeFolder, CodeShape.HomeNamespace];

    /// <inheritdoc/>
    public IReadOnlySet<string> Gated { get; } = new HashSet<string> { CodeShape.HomeReference.Id, CodeShape.HomeFolder.Id, CodeShape.HomeNamespace.Id };

    /// <inheritdoc/>
    public Run Find(Repository repository)
    {
        var hits = new List<Hit>();
        var failures = new List<string>();
        var read = 0;
        foreach (var project in repository.Projects.Where(project => project.Folder.StartsWith("src/", StringComparison.Ordinal)))
        {
            var name = project.Name.StartsWith(Prefix, StringComparison.Ordinal) ? project.Name[Prefix.Length..] : project.Name;
            var home = Table.FirstOrDefault(entry => entry.Project == name);
            if (home is null)
            {
                failures.Add($"{project.File}: {project.Name} has no row in the table of homes ({CodeShape.HomeReference.Id})");
                continue;
            }
            bool Allowed(string target) => target == name || home.MayReference.Contains("*") || home.MayReference.Contains(target);

            hits.AddRange(ProjectReferences(repository, project).Where(reference => !Allowed(reference.Target))
                .Select(reference => new Hit(CodeShape.HomeReference, project.File, reference.Line, Prefix + reference.Target,
                    $"references {Prefix}{reference.Target}")));

            foreach (var file in repository.Files.Where(file => repository.ProjectOf(file) == project))
            {
                read++;
                IEnumerable<(int Line, string Name)> uses = file.EndsWith(".cs", StringComparison.Ordinal) ? CSharpUses(repository, file)
                    : file.EndsWith(".razor", StringComparison.Ordinal) ? RazorUses(repository.Text(file)) : [];
                foreach (var (line, used) in uses)
                {
                    var owner = repository.OwnerOf(used);
                    if (owner is null || !owner.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                    var target = owner[Prefix.Length..];
                    if (!Allowed(target)) hits.Add(new Hit(CodeShape.HomeReference, file, line, owner, $"uses {used}"));
                }
                if (!file.EndsWith(".cs", StringComparison.Ordinal)) continue;
                foreach (var space in repository.Syntax(file).DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>())
                {
                    var declared = space.Name.ToString();
                    if (declared != project.Name && !declared.StartsWith(project.Name + ".", StringComparison.Ordinal))
                        hits.Add(new Hit(CodeShape.HomeNamespace, file, Code.LineOf(space), declared, $"declares {declared} inside {project.Name}"));
                }
                if (home.Folders is null) continue;
                var inProject = file[(project.Folder.Length + 1)..];
                var folder = inProject.Contains('/') ? inProject[..inProject.IndexOf('/')] : null;
                if (folder is null || !home.Folders.Contains(folder))
                    hits.Add(new Hit(CodeShape.HomeFolder, file, 1, "-", home.Folders.Count == 0
                        ? $"{project.Name} ends empty"
                        : $"sits in {folder ?? "the project's root"}, not in {string.Join(", ", home.Folders)}"));
            }
        }
        return new Run(hits, read, failures);
    }

    /// <summary>The projects a project file references, with the line each reference stands on.</summary>
    public static IEnumerable<(string Target, int Line)> ProjectReferences(Repository repository, Project project)
    {
        var document = XDocument.Parse(repository.Text(project.File), LoadOptions.SetLineInfo);
        foreach (var reference in document.Descendants("ProjectReference"))
        {
            var include = ((string?)reference.Attribute("Include") ?? "").Replace('\\', '/');
            var target = Path.GetFileNameWithoutExtension(include);
            if (target.StartsWith(Prefix, StringComparison.Ordinal))
                yield return (target[Prefix.Length..], ((System.Xml.IXmlLineInfo)reference).LineNumber);
        }
    }

    /// <summary>Every studio name a C# file uses, in a using directive or spelled out, with its line.</summary>
    public static IEnumerable<(int Line, string Name)> CSharpUses(Repository repository, string file)
    {
        foreach (var start in repository.Syntax(file).DescendantNodes().OfType<IdentifierNameSyntax>()
                     .Where(name => name.Identifier.Text == "PgmStudio"))
        {
            if (start.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Any(space => space.Name.Span.Contains(start.Span))) continue;
            SyntaxNode chain = start.Parent is AliasQualifiedNameSyntax alias && alias.Name == start ? alias : start;
            while (chain.Parent is QualifiedNameSyntax qualified && qualified.Left == chain
                   || chain.Parent is MemberAccessExpressionSyntax access && access.Expression == chain)
                chain = chain.Parent!;
            if (chain == start || chain is AliasQualifiedNameSyntax) continue;
            yield return (Code.LineOf(start), chain.ToString().Replace(" ", "").Replace("global::", ""));
        }
    }

    /// <summary>Every studio namespace a Razor file names in a using line, with its line.</summary>
    public static IEnumerable<(int Line, string Name)> RazorUses(string text)
    {
        var lines = text.Split('\n');
        for (var index = 0; index < lines.Length; index++)
            if (RazorUsing().Match(lines[index]) is { Success: true } match) yield return (index + 1, match.Groups[1].Value);
    }

    [GeneratedRegex(@"^\s*@using\s+(?:static\s+)?(?:\w+\s*=\s*)?(PgmStudio[\w.]*)")]
    private static partial Regex RazorUsing();
}
