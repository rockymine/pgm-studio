using System.Text.RegularExpressions;

namespace PgmStudio.Geom.Tests;

public sealed class ColumnTests
{
    [Test]
    public async Task A_point_is_held_by_the_block_from_its_corner_to_one_past_it()
    {
        await Assert.That(Column.BlockHolding(-0.5, 64.0, 3.999)).IsEqualTo((-1, 64, 3));
        await Assert.That(Column.Holding(-3.0, 2.5)).IsEqualTo(new Column(-3, 2));
        await Assert.That(Column.AxisHolding(-0.0001)).IsEqualTo(-1);
    }

    [Test]
    public async Task No_source_floors_a_point_coordinate_by_hand()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "PgmStudio.Geom")))
            dir = dir.Parent;
        var src = Path.Combine(dir!.FullName, "src");
        var floor = new Regex(@"Math\.Floor\([A-Za-z_][A-Za-z0-9_.]*\.(X|Y|Z)\)");
        var found = Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories)
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".razor", StringComparison.Ordinal))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(file => floor.IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(src, file))
            .ToList();
        await Assert.That(found).IsEmpty();
    }
}
