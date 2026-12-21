using PgmStudio.CodeCheck.Index;

namespace PgmStudio.CodeCheck.Tests;

/// <summary>A small repository written to a scratch folder, so a rule can be shown breaking on code made to break it.</summary>
public sealed class Fixture : IDisposable
{
    private Fixture(string root) => Root = root;

    /// <summary>The scratch folder the repository stands in.</summary>
    public string Root { get; }

    /// <summary>Writes each file, by its path relative to the root, and answers the repository they make.</summary>
    public static Fixture Of(params (string Path, string Text)[] files)
    {
        var fixture = new Fixture(Path.Combine(Path.GetTempPath(), "codecheck-fixture-" + Guid.NewGuid().ToString("N")));
        foreach (var (path, text) in files) fixture.Write(path, text);
        return fixture;
    }

    /// <summary>A project file that references the named studio projects.</summary>
    public static (string, string) Project(string name, params string[] references) =>
        ($"src/PgmStudio.{name}/PgmStudio.{name}.csproj",
         "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <ItemGroup>\n"
         + string.Concat(references.Select(reference => $"    <ProjectReference Include=\"..\\PgmStudio.{reference}\\PgmStudio.{reference}.csproj\" />\n"))
         + "  </ItemGroup>\n</Project>\n");

    /// <summary>Writes one more file, replacing one of the same path.</summary>
    public void Write(string path, string text)
    {
        var full = Path.Combine(Root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    /// <summary>The repository as it stands now, read afresh.</summary>
    public Repository Read() => Repository.Open(Root);

    /// <summary>Runs the command line against the fixture and answers its exit code and what it printed.</summary>
    public (int Code, string Output) Run(params string[] args)
    {
        var output = new StringWriter();
        var code = Cli.Run([.. args, "--root", Root], output);
        return (code, output.ToString());
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(Root)) Directory.Delete(Root, true);
    }
}
