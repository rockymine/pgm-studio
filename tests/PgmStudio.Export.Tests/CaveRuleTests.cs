using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>What paint rules naming a carve lay: its floor, the ore in its walls, and what hangs from its roof.</summary>
public sealed class CaveRuleTests
{
    private const int Wall = 139, Coal = 16, Iron = 15, Gravel = 13, Clay = 82;
    private const int Top = 24, Floor = 8, Height = 3;

    private const string Air = """{"kind":"blocks","blocks":["air"]}""";
    private const string OfCave = """{"kind":"blocks","of":"carve"}""";

    private const string Map = """
        {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-30,"min_z":-30,"max_x":30,"max_z":30,"height":24}],"groups":[]}}],
         "modifiers":[{"id":"den","op":"chamber","floor":8,"height":HEIGHT,"cover":3,
            "mask":{"areas":[{"type":"rectangle","min_x":-12,"min_z":-12,"max_x":12,"max_z":12}],"mirror":false}}],
         "paint":[RULES]}
        """;

    private static string Rule(string id, string material, params string[] masks) =>
        $$"""{"id":"{{id}}","material":{{material}},"masks":[{{string.Join(',', masks)}}]}""";

    private static string Solid(int id) => $$"""{"kind":"solid","id":{{id}},"data":0}""";

    private static string Cells(uint seed, double to) => $$"""{"kind":"cell","seed":{{seed}},"cellSize":1,"jitter":0,"rise":1,"to":{{to.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}""";

    private static string Mix(uint seed, params int[] ids) =>
        $$"""{"kind":"cell","seed":{{seed}},"cellSize":1,"jitter":0,"warp":0,"rise":1,"palette":[{{string.Join(',', ids.Select(Solid))}}]}""";

    private static readonly string Rules = string.Join(',',
        Rule("cave-ore", Mix(3, Coal, Coal, Coal, Iron, Iron), """{"kind":"blocks","of":"carve","side":"around"}""",
            """{"kind":"blocks","blocks":["stone"]}""", Cells(4, 0.02)),
        Rule("cave-floor", Mix(5, Gravel, Clay), """{"kind":"blocks","blocks":["air"],"of":"carve","side":"above"}"""),
        Rule("cave-mushrooms", Solid(39), Air, OfCave, """{"kind":"blocks","of":"ground","side":"below"}""",
            """{"kind":"blocks","of":"ground","side":"above","within":16}""", Cells(7, 0.015)),
        Rule("cave-stones", Solid(1), Air, OfCave, """{"kind":"blocks","of":"ground","side":"above"}""",
            """{"kind":"blocks","of":"ground","side":"below","within":4,"not":true}""", Cells(8, 0.04)),
        Rule("cave-tips", Solid(Wall), Air, OfCave, """{"kind":"blocks","of":"cave-stones","side":"above"}"""),
        Rule("cave-short-tips", Solid(Wall), Air, OfCave, """{"kind":"blocks","of":"ground","side":"above"}""",
            """{"kind":"blocks","of":"ground","side":"below","within":3,"not":true}""", Cells(9, 0.02)));

    private static BuiltWorld Built(int height, string rules) =>
        BuiltWorlds.Of(Map.Replace("HEIGHT", $"{height}").Replace("RULES", rules), new MapIntent(), pastRefusals: true);

    private static List<BlockPlace> Places(BuiltWorld map, params int[] ids) =>
        [.. from x in Enumerable.Range(-32, 64) from z in Enumerable.Range(-32, 64) from y in Enumerable.Range(0, 30)
            where ids.Contains(map.World.GetBlock(x, y, z).Id) select new BlockPlace(x, y, z)];

    [Test]
    [Arguments("carve")]
    [Arguments("den")]
    public async Task A_rule_on_the_floor_of_a_cave_leaves_the_ground_over_it_alone(string named)
    {
        var map = Built(8, Rules.Replace("\"of\":\"carve\"", $"\"of\":\"{named}\""));
        var floored = Places(map, Gravel, Clay);

        await Assert.That(floored.Count).IsGreaterThan(200);
        await Assert.That(floored.All(at => at.Y < Floor && map.World.GetBlock(at.X, at.Y + 1, at.Z).Id != Blocks.Stone)).IsTrue();
        await Assert.That(Places(map, Coal, Iron).Count).IsGreaterThan(0);
        await Assert.That(Places(map, Coal, Iron).All(at => at.Y < Top - 1)).IsTrue();
    }

    [Test]
    public async Task Mushrooms_and_stones_grow_in_the_cave_and_stones_leave_headroom()
    {
        var map = Built(8, Rules);
        var mushrooms = Places(map, 39);
        var hung = Places(map, Wall);

        await Assert.That(mushrooms.Count).IsGreaterThan(0);
        await Assert.That(mushrooms.All(at => at.Y == Floor)).IsTrue();
        await Assert.That(hung.Count).IsGreaterThan(0);
        await Assert.That(hung.All(at => Enumerable.Range(1, Walk.Headroom).All(down => map.World.GetBlock(at.X, at.Y - down, at.Z).Id is 0 or 39))).IsTrue();
    }

    [Test]
    public async Task In_a_cave_three_high_nothing_hangs()
    {
        var map = Built(Height, Rules);

        await Assert.That(Places(map, 39).Count + Places(map, Gravel, Clay).Count).IsGreaterThan(0);
        await Assert.That(Places(map, Wall)).IsEmpty();
    }
}
