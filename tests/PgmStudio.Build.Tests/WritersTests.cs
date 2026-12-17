using System.Text.RegularExpressions;

namespace PgmStudio.Build.Tests;

/// <summary>A block enters a built world through the ground writer or the placer; a new file setting blocks fails here until it is named.</summary>
public class WritersTests
{
    private static readonly string[] Named =
    [
        "PgmStudio.Build/Houses/HouseStamper.cs",
        "PgmStudio.Build/Houses/HouseWindows.cs",
        "PgmStudio.Build/Render/StructurePicture.cs",
        "PgmStudio.Build/Scan/WorldLayer.cs",
        "PgmStudio.Build/Stamping/GroundWriter.cs",
        "PgmStudio.Build/Stamping/Stamp.cs",
        "PgmStudio.Export/StageWool.cs",
        "PgmStudio.Minecraft/Anvil/VoxelWorld.cs",
    ];

    private static readonly Regex SetsBlock = new(@"\.SetBlock\(", RegexOptions.Compiled);

    [Test]
    public async Task Only_the_named_files_set_a_block()
    {
        var src = Src();
        var found = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                           && !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(file => SetsBlock.IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(src, file).Replace(Path.DirectorySeparatorChar, '/'))
            .Order(StringComparer.Ordinal).ToList();

        await Assert.That(found).IsEquivalentTo(Named.Order(StringComparer.Ordinal).ToList());
    }

    [Test]
    public async Task The_house_builders_write_only_into_a_recorded_scratch_world()
    {
        var src = Src();
        var callers = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), @"HouseStamper\.Stamp\(\s*(\w+)").Select(match => match.Groups[1].Value))
            .Distinct().ToList();

        await Assert.That(callers).IsEquivalentTo(new[] { "scratch" });
    }

    private static string Src()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "PgmStudio.Build")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "src");
    }
}
