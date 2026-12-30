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
/// <param name="Folders">Its folders, or null where unset.</param>
/// <param name="NamespaceByFolder">Whether a file declares the namespace of the folder it sits in.</param>
public sealed record Home(string Project, IReadOnlyList<string> MayReference, IReadOnlyList<string>? Folders, bool NamespaceByFolder = false);

/// <summary>Holds every project under src to the table of homes: what it references, and where its files sit.</summary>
public sealed partial class Homes : IDebtFamily
{
    private const string Prefix = "PgmStudio.";
    private const string Masks = "src/PgmStudio.Build/Masks/";
    private const string Recipes = "src/PgmStudio.Build/Recipes/";
    private const string Catalogue = "src/PgmStudio.Build/Place/RecipeCatalogue.cs";

    /// <summary>The folders whose rows share one, by the word of the folder.</summary>
    private static readonly string[] SharedFolders = ["Pads", "Caves"];

    /// <summary>The table of homes of the architecture contract, then the projects outside it with their references frozen.</summary>
    public static readonly IReadOnlyList<Home> Table =
    [
        new("Vocabulary", [], ["Words", "Answer", "Writing"]),
        new("Fields", [], ["Noise", "Cells", "Grids", "Random"]),
        new("Geom", [], ["Atoms", "Combined", "Shapes", "Raster", "Relation", "Alignment", "Frame"]),
        new("Minecraft", ["Geom", "Vocabulary"], ["Blocks", "Anvil", "Movement"]),
        new("World", ["Geom", "Minecraft", "Vocabulary"], ["Piece", "Commit", "Log", "File"]),
        new("Intent", ["Geom", "World", "Vocabulary"], ["Teams", "Objectives", "Regions", "Symmetry", "Match"]),
        new("Measures", ["Intent", "World", "Geom", "Minecraft", "Vocabulary"], ["Distance", "Extent", "HeightDifference", "Cover", "Sight", "Relations", "Space"]),
        new("Criteria", ["Measures", "Intent", "World", "Geom", "Minecraft", "Vocabulary"], ["Judging", "Ground", "Zones", "Goals", "Pieces", "Layout", "Blocks"]),
        new("Build", ["Criteria", "Measures", "Intent", "World", "Minecraft", "Geom", "Fields", "Vocabulary"],
            ["Reading", "Lay", "Change", "Solve", "Paint", "Overlay", "Place", "Brushes", "Composition", "Builder", "Recipes", "Masks"], NamespaceByFolder: true),
        new("Pgm", ["Intent", "World", "Geom", "Vocabulary"], ["Write", "Read", "Edit", "Check"]),
        new("Export", ["Build", "Pgm", "Criteria", "Measures", "Intent", "World", "Minecraft", "Geom", "Fields", "Vocabulary"], ["Authors", "Request", "Files"]),
        new("Render", ["World", "Minecraft", "Geom", "Fields", "Vocabulary"], ["Debug", "Eye", "Isometric", "Colour", "Grid", "Image"]),
        new("Analysis", ["Geom", "Minecraft", "World", "Vocabulary"], ["Scan", "Suggest"]),
        new("Contracts", ["Vocabulary"], null),
        new("Client", ["Contracts", "Geom", "Vocabulary"], null),
        new("Api", ["*"], null),
        new("Import", ["Data", "Pgm", "Contracts", "Migrations", "Export", "Build", "Geom", "Vocabulary"], null),
        new("Data", ["Contracts", "Build", "Render", "Analysis", "Intent", "Geom", "Minecraft", "Vocabulary"], null),
        new("Migrations", ["Build", "Intent", "Geom", "Minecraft", "Vocabulary", "World"], null),
    ];

    /// <inheritdoc/>
    public string Name => "homes";

    /// <inheritdoc/>
    public IReadOnlyList<CheckRule> Rules { get; } = [CodeShape.HomeReference, CodeShape.HomeFolder, CodeShape.HomeNamespace, CodeShape.NamespaceFolder, CodeShape.MaskFolder, CodeShape.RecipeFolder];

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
                if (!file.StartsWith(Masks, StringComparison.Ordinal))
                    hits.AddRange(repository.Syntax(file).DescendantNodes().OfType<TypeDeclarationSyntax>()
                        .Where(type => type.BaseList?.Types.Any(of => of.Type.ToString() == "Mask") == true)
                        .Select(type => new Hit(CodeShape.MaskFolder, file, Code.LineOf(type), type.Identifier.Text, $"{type.Identifier.Text} is a kind of mask outside {Masks}")));
                foreach (var space in repository.Syntax(file).DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>())
                {
                    var declared = space.Name.ToString();
                    if (declared != project.Name && !declared.StartsWith(project.Name + ".", StringComparison.Ordinal))
                        hits.Add(new Hit(CodeShape.HomeNamespace, file, Code.LineOf(space), declared, $"declares {declared} inside {project.Name}"));
                    else if (home.NamespaceByFolder && declared != FolderNamespace(project, file))
                        hits.Add(new Hit(CodeShape.NamespaceFolder, file, Code.LineOf(space), "-", $"declares {declared}, not {FolderNamespace(project, file)}"));
                }
                if (home.Folders is null) continue;
                var inProject = file[(project.Folder.Length + 1)..];
                var folder = inProject.Contains('/') ? inProject[..inProject.IndexOf('/')] : null;
                if (folder is null || !home.Folders.Contains(folder))
                    hits.Add(new Hit(CodeShape.HomeFolder, file, 1, "-",
                        $"sits in {folder ?? "the project's root"}, not in {string.Join(", ", home.Folders)}"));
            }
        }
        hits.AddRange(RecipeRows(repository));
        return new Run(hits, read, failures);
    }

    private static IEnumerable<Hit> RecipeRows(Repository repository)
    {
        if (!repository.Files.Contains(Catalogue)) yield break;
        var folderOf = repository.Files.Where(file => file.StartsWith(Recipes, StringComparison.Ordinal) && file.EndsWith(".cs", StringComparison.Ordinal))
            .SelectMany(file => repository.Syntax(file).DescendantNodes().OfType<TypeDeclarationSyntax>()
                .Select(type => (type.Identifier.Text, Folder: file[Recipes.Length..].Split('/')[0])))
            .GroupBy(type => type.Text).ToDictionary(group => group.Key, group => group.First().Folder);
        var served = new Dictionary<string, string>();
        foreach (var row in repository.Syntax(Catalogue).DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>())
        {
            var arguments = row.ArgumentList?.Arguments ?? default;
            var build = arguments.FirstOrDefault(argument => argument.NameColon?.Name.Identifier.Text == "Build")?.Expression;
            if (build is not InvocationExpressionSyntax made || made.ArgumentList.Arguments is not [var method]) continue;
            var word = arguments[0].Expression.ToString().Split('.')[^1];
            var line = Code.LineOf(row);
            Hit Wrong(string why) => new(CodeShape.RecipeFolder, Catalogue, line, word, $"the row of {word} {why}");

            var recipe = method.Expression.ToString().Split('.')[0];
            if (!recipe.EndsWith("Recipe", StringComparison.Ordinal) || !folderOf.TryGetValue(recipe, out var folder))
            {
                yield return Wrong($"builds in {recipe}, not in a Recipe under {Recipes}");
                continue;
            }
            if (served.TryGetValue(folder, out var other) && !SharedFolders.Contains(folder))
                yield return Wrong($"shares the folder {folder} with {other}");
            served[folder] = word;

            var reads = arguments.FirstOrDefault(argument => argument.NameColon?.Name.Identifier.Text == "Reads")?.Expression.ToString().Split('.')[0];
            if (reads is null or "SiteReadings") continue;
            if (!reads.EndsWith("Site", StringComparison.Ordinal) || folderOf.GetValueOrDefault(reads) != folder)
                yield return Wrong($"reads in {reads}, not in a Site of {folder}");
        }
    }

    private static string FolderNamespace(Project project, string file) =>
        string.Join('.', file[(project.Folder.Length + 1)..].Split('/')[..^1].Prepend(project.Name));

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
