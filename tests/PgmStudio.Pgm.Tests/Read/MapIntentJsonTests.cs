using PgmStudio.World;
using System.Text.Json;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Geom;

namespace PgmStudio.Pgm.Tests;

/// <summary>A region of the intent is a list of rings on the wire, and an absent one is an empty list.</summary>
public sealed class MapIntentJsonTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Test]
    public async Task A_region_of_two_rings_reads_as_both()
    {
        const string json = """
        {
          "spawns": [
            { "team": "red-team", "x": 0, "z": 0, "point": { "x": 0, "y": 8, "z": 0 },
              "protection": [ { "points": [[0, 0], [10, 0], [10, 10], [0, 10]] }, { "points": [[10, 0], [20, 0], [20, 5], [10, 5]] } ] }
          ],
          "wools": [
            { "owner": "red-team", "color": "red", "spawn": { "x": 5, "y": 10, "z": 5 },
              "protection": [ { "points": [[0, 0], [10, 0], [10, 10], [0, 10]] }, { "points": [[10, 0], [16, 0], [16, 6], [10, 6]] } ] }
          ]
        }
        """;
        var intent = JsonSerializer.Deserialize<MapIntent>(json, Web)!;

        var prot = intent.Spawns.Single().Protection;
        await Assert.That(prot.Count).IsEqualTo(2);
        await Assert.That(prot[0]).IsEqualTo((RegionRing)new Rectangle(0, 0, 10, 10));
        await Assert.That(prot[1]).IsEqualTo((RegionRing)new Rectangle(10, 0, 20, 5));

        var room = intent.Wools!.Single().Protection;
        await Assert.That(room.Count).IsEqualTo(2);
        await Assert.That(room[1]).IsEqualTo((RegionRing)new Rectangle(10, 0, 16, 6));
    }

    [Test]
    public async Task Absent_protection_and_room_default_to_empty_lists()
    {
        const string json = """
        {
          "spawns": [ { "team": "red-team", "x": 0, "z": 0, "point": { "x": 0, "y": 8, "z": 0 } } ],
          "wools": [ { "owner": "red-team", "color": "red", "spawn": { "x": 5, "y": 10, "z": 5 } } ]
        }
        """;
        var intent = JsonSerializer.Deserialize<MapIntent>(json, Web)!;

        await Assert.That(intent.Spawns.Single().Protection.Count).IsEqualTo(0);
        await Assert.That(intent.Wools!.Single().Protection.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Roundtrips_through_the_web_serializer_as_camelcase_arrays()
    {
        var intent = new MapIntent
        {
            Spawns = [new SpawnIntent { Team = "red-team", X = 0, Z = 0, Height = new Height.Absolute(8), Protection = [new Rectangle(0, 0, 10, 10), new Rectangle(10, 0, 20, 5)] }],
        };
        var json = JsonSerializer.Serialize(intent, Web);
        await Assert.That(json).Contains("\"protection\":[{\"points\":[[0,0],[10,0],[10,10],[0,10]]}");

        var back = JsonSerializer.Deserialize<MapIntent>(json, Web)!;
        await Assert.That(back.Spawns.Single().Protection.Count).IsEqualTo(2);
    }
}
