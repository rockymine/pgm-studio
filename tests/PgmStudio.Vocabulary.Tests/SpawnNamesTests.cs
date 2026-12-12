namespace PgmStudio.Vocabulary.Tests;

/// <summary>
/// The ids a team's spawns are written under. The generator writes them, the XML writer orders by them and the
/// Configure steps key their markers on them, so a second spawn of one team has to be told apart by all three.
/// </summary>
public class SpawnNamesTests
{
    [Test]
    public async Task A_teams_spawns_are_numbered_from_its_second_in_the_order_stated()
    {
        await Assert.That(SpawnNames.Stems(["red", "blue", "red", "red"]))
            .IsEquivalentTo(new[] { "red-spawn", "blue-spawn", "red-spawn2", "red-spawn3" });
    }

    [Test]
    [Arguments("red-spawn-point", "red-spawn")]
    [Arguments("red-spawn2-point", "red-spawn2")]
    [Arguments("dark-blue-spawn12-point", "dark-blue-spawn12")]
    public async Task Every_spawn_point_reads_back_to_its_stem(string pointId, string stem)
    {
        await Assert.That(SpawnNames.StemOf(pointId)).IsEqualTo(stem);
        await Assert.That(SpawnNames.Point(stem)).IsEqualTo(pointId);
    }

    [Test]
    [Arguments("red-spawn")]
    [Arguments("red-spawn-1")]
    [Arguments("red-wool")]
    [Arguments("red-spawnx-point")]
    public async Task An_id_that_names_no_spawn_point_is_not_one(string id)
        => await Assert.That(SpawnNames.IsPoint(id)).IsFalse();

    [Test]
    public async Task A_stem_belongs_to_its_own_team_only()
    {
        await Assert.That(SpawnNames.IsStem("red", "red-spawn2")).IsTrue();
        await Assert.That(SpawnNames.IsStem("red", "red-spawn-1")).IsFalse().Because("that names a rectangle of the first spawn's protection");
        await Assert.That(SpawnNames.IsStem("red", "red-blue-spawn")).IsFalse();
    }
}
