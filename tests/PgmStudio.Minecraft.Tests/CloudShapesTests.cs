using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Dressing;

namespace PgmStudio.Minecraft.Tests;

/// <summary>The lobes a cloud is filled from (docs/world-export/decoration.md §8b): domes on one flat base, four
/// puffs, each lying one of eight ways by its seed.</summary>
public sealed class CloudShapesTests
{
    private static HashSet<(int X, int Y, int Z)> Cells(CloudForm form, double size, uint seed)
    {
        var lobes = CloudShapes.Of(form, size, seed);
        var (min, max) = Blob.Bounds(lobes);
        var cells = new HashSet<(int X, int Y, int Z)>();
        for (var y = 0; y <= (int)Math.Ceiling(max.Y); y++)
        for (var z = (int)Math.Floor(min.Z); z <= (int)Math.Ceiling(max.Z); z++)
        for (var x = (int)Math.Floor(min.X); x <= (int)Math.Ceiling(max.X); x++)
            if (Blob.Contains(lobes, new Vec3(x, y, z), seed)) cells.Add((x, y, z));
        return cells;
    }

    [Test]
    public async Task One_seed_builds_one_cloud()
    {
        foreach (var form in Enum.GetValues<CloudForm>())
            await Assert.That(CloudShapes.Of(form, 9, 5).SequenceEqual(CloudShapes.Of(form, 9, 5))).IsTrue();
    }

    /// <summary>Every column of a cloud is filled from its base up without a gap, so the base is flat and
    /// whole and nothing hangs under it.</summary>
    [Test]
    public async Task Every_column_stands_on_the_flat_base()
    {
        foreach (var form in Enum.GetValues<CloudForm>())
        foreach (var seed in new uint[] { 0, 3, 6 })
        {
            var cells = Cells(form, 9, seed);
            foreach (var column in cells.GroupBy(cell => (cell.X, cell.Z)))
            {
                var courses = column.Select(cell => cell.Y).Order().ToList();
                await Assert.That(courses[0]).IsEqualTo(0);
                await Assert.That(courses[^1] - courses[0] + 1).IsEqualTo(courses.Count);
            }
        }
    }

    /// <summary>A cloud is wider than it is tall, and its main lobe spans what its size says.</summary>
    [Test]
    public async Task A_cloud_lies_flat_and_spans_its_size()
    {
        foreach (var form in Enum.GetValues<CloudForm>())
        {
            var cells = Cells(form, 9, 0);
            var across = cells.Max(cell => cell.X) - cells.Min(cell => cell.X) + 1;
            var tall = cells.Max(cell => cell.Y) + 1;
            await Assert.That(across).IsGreaterThanOrEqualTo(18);
            await Assert.That(tall * 2).IsLessThan(across);
        }
    }

    /// <summary>The seed turns the puff, so two clouds of one form are not one cloud stamped twice, and no form
    /// answers itself across a mirror.</summary>
    [Test]
    public async Task The_seed_turns_the_puff_and_no_puff_is_its_own_mirror()
    {
        foreach (var form in Enum.GetValues<CloudForm>())
        {
            var lying = new HashSet<string>();
            for (var seed = 0u; seed < 8; seed++)
                lying.Add(string.Join(";", Cells(form, 9, seed).Order()));
            await Assert.That(lying.Count).IsEqualTo(8);
        }
    }
}
