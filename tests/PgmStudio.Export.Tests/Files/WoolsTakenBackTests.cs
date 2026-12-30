using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Export.Tests;

/// <summary>A map whose wools are taken back is the map that never stated them.</summary>
public sealed class WoolsTakenBackTests
{
    private static List<TeamDef> Teams => [new() { Id = "red-team", Name = "Red", Color = "red" }, new() { Id = "blue-team", Name = "Blue", Color = "blue" }];
    private static List<SpawnIntent> Spawns => [new() { Team = "red-team", X = 0.5, Z = 0.5, Height = new Height.Absolute(8) }, new() { Team = "blue-team", X = 40.5, Z = 0.5, Height = new Height.Absolute(8) }];

    private static WoolIntent Wool(string owner, string color, double x) => new()
    {
        Owner = owner, Color = color, Spawn = WoolSpawnIntent.At(new Pt(x, 8, 10.5)), Protection = [new Rectangle(Math.Floor(x) - 2, 8, Math.Floor(x) + 3, 12)],
        Monuments = [new() { Team = owner == "red-team" ? "blue-team" : "red-team", Location = new Pt(x, 9, 4.5) }],
    };

    private static List<WoolIntent> Two => [Wool("red-team", "red", 0.5), Wool("blue-team", "blue", 40.5)];

    private static MapIntent Teamed(List<WoolIntent> wools) => new() { Teams = Teams, Spawns = Spawns, Wools = wools };

    private static string Xml(Dictionary<string, object?> doc, MapIntent intent)
    {
        IntentGenerator.Apply(doc, intent);
        return MapXmlFile.Write(doc, isIntent: true, intent, worldBlocks: null, resources: []);
    }

    private static List<string> Lines(string xml) => [.. xml.Split('\n').Select(line => line.Trim()).Order(StringComparer.Ordinal)];

    private static async Task ReadsAsFresh(MapIntent then)
    {
        var doc = new Dictionary<string, object?>();
        Xml(doc, Teamed(Two));
        // Entries keep the place they were first written in, so the two are compared line by line, unordered.
        await Assert.That(Lines(Xml(doc, then))).IsEquivalentTo(Lines(Xml([], then)));
    }

    [Test]
    public async Task Every_wool_taken_back() => await ReadsAsFresh(Teamed([]));

    [Test]
    public async Task One_wool_taken_back() => await ReadsAsFresh(Teamed([Wool("red-team", "red", 0.5)]));

    [Test]
    public async Task Teams_changed_to_starting_points() =>
        await ReadsAsFresh(new MapIntent { Starts = [new() { X = 0.5, Z = 0.5, Height = new Height.Absolute(8) }, new() { X = 40.5, Z = 0.5, Height = new Height.Absolute(8) }] });
}
