using PgmStudio.Pgm.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>A stage's name: a repeated id takes its count, and the id is read back without it.</summary>
public sealed class StageNamesTests
{
    [Test]
    public async Task A_name_stated_again_takes_its_count_and_every_name_is_its_own()
    {
        var names = StageNames.Counted(["fix single blocks", "fix contours", "fix single blocks", "fix single blocks"]);
        await Assert.That(names).IsEquivalentTo(["fix single blocks", "fix contours", "fix single blocks #2", "fix single blocks #3"]);
        await Assert.That(names.Distinct().Count()).IsEqualTo(names.Count);
    }

    [Test]
    public async Task The_id_is_the_name_after_its_word_without_the_count()
    {
        await Assert.That(StageNames.IdOf("shape wall #2")).IsEqualTo("wall");
        await Assert.That(StageNames.IdOf("fix single blocks #3")).IsEqualTo("single blocks");
        await Assert.That(StageNames.IdOf("modifier rough")).IsEqualTo("rough");
    }
}
