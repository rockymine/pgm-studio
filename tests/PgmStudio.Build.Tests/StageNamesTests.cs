using PgmStudio.World;

namespace PgmStudio.Build.Tests;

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

    [Test]
    public async Task A_name_is_its_word_then_its_id_and_is_read_by_its_word_alone()
    {
        var name = StageNames.Of(StageNames.Enclose, "hall treads");
        await Assert.That(name).IsEqualTo("enclose hall treads");
        await Assert.That(StageNames.IdOf(name)).IsEqualTo("hall treads");
        await Assert.That(StageNames.Is(name, StageNames.Enclose)).IsTrue();
        await Assert.That(StageNames.Is("enclosed hall", StageNames.Enclose)).IsFalse();
        await Assert.That(StageNames.Is(StageNames.Shape, StageNames.Shape)).IsFalse();
    }
}
