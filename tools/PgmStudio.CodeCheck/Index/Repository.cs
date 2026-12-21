using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PgmStudio.CodeCheck.Index;

/// <summary>One project file: its name, its folder, and the projects it names as references.</summary>
public sealed record Project(string Name, string Folder, string File, IReadOnlyList<string> References);

/// <summary>The repository read once: its projects, its files, their text and their C# syntax trees.</summary>
public sealed partial class Repository
{
    private static readonly string[] Skipped = ["bin", "obj", "node_modules", ".git", ".tmp"];

    private readonly ConcurrentDictionary<string, string> texts = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, SyntaxTree> trees = new(StringComparer.Ordinal);
    private readonly Lazy<IReadOnlyDictionary<string, string>> namespaces;

    private Repository(string root, IReadOnlyList<Project> projects, IReadOnlyList<string> files)
    {
        Root = root;
        Projects = projects;
        Files = files;
        namespaces = new(() => DeclaredNamespaces());
    }

    /// <summary>The absolute folder the repository stands in.</summary>
    public string Root { get; }

    /// <summary>Every project file under the root, by name.</summary>
    public IReadOnlyList<Project> Projects { get; }

    /// <summary>Every file under the root, relative and with forward slashes, outside build output and packages.</summary>
    public IReadOnlyList<string> Files { get; }

    /// <summary>Each namespace a project's C# declares, with the project that declares it.</summary>
    public IReadOnlyDictionary<string, string> Namespaces => namespaces.Value;

    /// <summary>Reads the repository at the root: the project files and the file list, nothing parsed yet.</summary>
    public static Repository Open(string root)
    {
        root = Path.GetFullPath(root);
        var files = new List<string>();
        Walk(root, root, files);
        files.Sort(StringComparer.Ordinal);
        var projects = files.Where(file => file.EndsWith(".csproj", StringComparison.Ordinal))
            .Select(file => ReadProject(root, file)).OrderBy(project => project.Name, StringComparer.Ordinal).ToList();
        return new Repository(root, projects, files);
    }

    /// <summary>The nearest folder at or above the start that holds the solution file.</summary>
    public static string FindRoot(string start)
    {
        for (var folder = new DirectoryInfo(Path.GetFullPath(start)); folder is not null; folder = folder.Parent)
            if (File.Exists(Path.Combine(folder.FullName, "PgmStudio.slnx"))) return folder.FullName;
        throw new DirectoryNotFoundException($"no PgmStudio.slnx at or above {start}");
    }

    /// <summary>The absolute path of a relative one.</summary>
    public string Full(string relative) => Path.Combine(Root, relative);

    /// <summary>The relative path, with forward slashes, of an absolute one.</summary>
    public string Relative(string full) => Path.GetRelativePath(Root, full).Replace('\\', '/');

    /// <summary>A file's text, read once.</summary>
    public string Text(string relative) => texts.GetOrAdd(relative, path => File.ReadAllText(Full(path)));

    /// <summary>A C# file's syntax tree, parsed once.</summary>
    public SyntaxTree Tree(string relative) => trees.GetOrAdd(relative, path => CSharpSyntaxTree.ParseText(Text(path), path: path));

    /// <summary>A C# file's syntax root.</summary>
    public SyntaxNode Syntax(string relative) => Tree(relative).GetRoot();

    /// <summary>The files under a folder with an extension, relative to the root.</summary>
    public IEnumerable<string> FilesUnder(string folder, string extension)
    {
        var prefix = folder.Length == 0 ? "" : folder.TrimEnd('/') + "/";
        return Files.Where(file => file.StartsWith(prefix, StringComparison.Ordinal) && file.EndsWith(extension, StringComparison.Ordinal));
    }

    /// <summary>The project whose folder holds a file, the deepest when folders nest.</summary>
    public Project? ProjectOf(string relative) => Projects
        .Where(project => relative.StartsWith(project.Folder + "/", StringComparison.Ordinal))
        .MaxBy(project => project.Folder.Length);

    /// <summary>The project that declares a namespace, or the one declaring its longest declared prefix.</summary>
    public string? OwnerOf(string name)
    {
        for (var candidate = name; candidate.Length > 0; candidate = candidate.Contains('.') ? candidate[..candidate.LastIndexOf('.')] : "")
            if (Namespaces.TryGetValue(candidate, out var owner)) return owner;
        return null;
    }

    private static void Walk(string root, string folder, List<string> files)
    {
        foreach (var file in Directory.EnumerateFiles(folder))
            files.Add(Path.GetRelativePath(root, file).Replace('\\', '/'));
        foreach (var child in Directory.EnumerateDirectories(folder))
            if (!Skipped.Contains(Path.GetFileName(child))) Walk(root, child, files);
    }

    private static Project ReadProject(string root, string file)
    {
        var references = XDocument.Load(Path.Combine(root, file)).Descendants("ProjectReference")
            .Select(reference => (string?)reference.Attribute("Include") ?? "")
            .Select(include => Path.GetFileNameWithoutExtension(include.Replace('\\', '/')))
            .Where(name => name.Length > 0).Order(StringComparer.Ordinal).ToList();
        var folder = Path.GetDirectoryName(file)!.Replace('\\', '/');
        return new Project(Path.GetFileNameWithoutExtension(file), folder, file, references);
    }

    private Dictionary<string, string> DeclaredNamespaces()
    {
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var project in Projects)
            foreach (var file in FilesUnder(project.Folder, ".cs").Where(file => ProjectOf(file) == project))
                foreach (Match declared in NamespaceDeclaration().Matches(Text(file)))
                    owners.TryAdd(declared.Groups[1].Value, project.Name);
        return owners;
    }

    [GeneratedRegex(@"^\s*namespace\s+([\w.]+)", RegexOptions.Multiline)]
    private static partial Regex NamespaceDeclaration();
}
