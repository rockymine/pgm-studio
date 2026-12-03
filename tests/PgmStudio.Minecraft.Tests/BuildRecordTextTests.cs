using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Render;

namespace PgmStudio.Minecraft.Tests;

/// <summary>The build record read as a table, one row per step.</summary>
public sealed class BuildRecordTextTests
{
    [Test]
    public async Task Every_step_is_a_row_with_its_columns_courses_and_reach_and_an_empty_one_says_so()
    {
        var provenance = new WorldProvenance();
        provenance.AddStep("ground", new Dictionary<(int X, int Z), (int Floor, int Top)>
        {
            [(-2, 0)] = (0, 4), [(3, 5)] = (0, 9),
        });
        provenance.AddStep("paint", new Dictionary<(int X, int Z), (int Floor, int Top)>());

        var lines = BuildRecordText.Of("board", provenance).Split('\n', StringSplitOptions.RemoveEmptyEntries);

        await Assert.That(lines[0]).Contains("build record of board: 2 steps");
        await Assert.That(lines[2]).Contains("ground");
        await Assert.That(lines[2]).Contains("0..9");
        await Assert.That(lines[2]).Contains("-2..3");
        await Assert.That(lines[2]).Contains("0..5");
        await Assert.That(lines[3]).Contains("paint");
        await Assert.That(lines[3].TrimEnd()).EndsWith("-");
    }
}
