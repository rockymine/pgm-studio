using PgmStudio.World;
using System.Xml.Linq;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Export.Tests;

/// <summary>A rule of the match that is stated and then taken back is gone from the map.</summary>
public sealed class MatchTakenBackTests
{
    private static XElement Root(MapIntent intent, Dictionary<string, object?> doc)
    {
        IntentGenerator.Apply(doc, intent);
        return XDocument.Parse(MapXmlFile.Write(doc, isIntent: true, intent, worldBlocks: null, resources: [])).Root!;
    }

    [Test]
    public async Task A_time_limit_a_respawn_lives_and_rage_can_be_taken_back()
    {
        var spawns = new List<SpawnIntent> { new() { Team = "red", X = 0, Z = 0, Height = new Height.Absolute(8) } };
        var doc = new Dictionary<string, object?>();
        var stated = Root(new MapIntent
        {
            Spawns = spawns, TimeLimit = new TimeLimitIntent { Duration = "10m" }, Respawn = new RespawnIntent { Delay = "5s" },
            Lives = 2, Rage = true,
        }, doc);
        var back = Root(new MapIntent
        {
            Spawns = spawns, TimeLimit = new TimeLimitIntent { Duration = "" }, Respawn = new RespawnIntent(), Lives = 0, Rage = false,
        }, doc);

        foreach (var tag in (string[])["time", "respawn", "blitz", "rage"])
        {
            await Assert.That(stated.Element(tag)).IsNotNull().Because(tag);
            await Assert.That(back.Element(tag)).IsNull().Because(tag);
        }
    }
}
