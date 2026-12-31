using System.Text.Json;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Render;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using TUnit.Assertions.Enums;

namespace PgmStudio.Export.Tests;

/// <summary>What the rules of the <c>snow</c> example lay on a plate with a step, a path, plants, a house and a hut drawn from blocks.</summary>
public sealed class SnowRuleTests
{
    private const int Low = 44, High = 46, Grass = 2, Tuft = 31;

    private const string Map = """
        {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-30,"min_z":-30,"max_x":30,"max_z":30,"height":44},
           {"id":"step","type":"rectangle","operation":"add","min_x":10,"min_z":-30,"max_x":30,"max_z":30,"height":46}],"groups":[]}},
           {"id":"deck","base_y":54,"layout":{"shapes":[
           {"id":"bridge","type":"rectangle","operation":"add","min_x":-28,"min_z":20,"max_x":-18,"max_z":28,"height":2}],"groups":[]}}],
         "modifiers":[
           {"id":"hill","op":"level","top":54,"inner":1,"outer":1,
            "mask":{"areas":[{"type":"polygon","vertices":[[-4,-30],[8,-30],[8,-14],[-4,-14]]}],"mirror":false}},
           {"id":"bore","op":"tunnel","seed":3,
            "mask":{"areas":[{"type":"polyline","vertices":[[-10.5,-22.5],[14.5,-22.5]],"radius":2.5}],"mirror":false}}],
         "dressing":{"recipes":{"hut":{"kind":"blocks","parts":[{"name":"body","blocks":[HUT]}]}},
           "pieces":[{"id":"mill","kind":"house","wings":[{"corners":[[-16,-10],[-6,0]]}]},
                     {"id":"hut","kind":"house","recipe":"hut","x":-24,"z":-27}]},
         "paint":[RULES]}
        """;

    private static readonly string Ground = $$$"""
        {"id":"green","material":{"kind":"solid","id":{{{Grass}}},"data":0},"masks":[]},
        {"id":"road","label":"path","material":{"kind":"solid","id":{{{Blocks.Gravel}}},"data":0},"masks":[],
         "outline":{"type":"polyline","vertices":[[-28,16],[6,16]],"radius":2}},
        {"id":"tufts","material":{"kind":"solid","id":{{{Tuft}}},"data":1},"masks":[{"kind":"blocks","blocks":["air"]},
         {"kind":"blocks","of":"ground","side":"below"},{"kind":"cell","seed":2,"cellSize":1,"jitter":0,"rise":1,"to":0.1}]}
        """;

    /// <summary>Walls three high round a room of five by five, a doorway two high in one side, and a roof one
    /// block wider than the walls.</summary>
    private static readonly string Hut = string.Join(',',
        (from x in Enumerable.Range(0, 7) from z in Enumerable.Range(0, 7) from y in Enumerable.Range(0, 3)
         where (x is 0 or 6 || z is 0 or 6) && !(x == 3 && z == 0 && y < 2)
         select $"[{x},{y},{z},5,0]")
        .Concat(from x in Enumerable.Range(-1, 9) from z in Enumerable.Range(-1, 9) select $"[{x},3,{z},5,1]"));

    private static BuiltWorld Built(bool snow)
    {
        var rules = Ground;
        if (snow)
        {
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(folder!.FullName, "PgmStudio.slnx"))) folder = folder.Parent;
            using var example = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder.FullName, "docs/examples/look/snow.json")));
            rules += "," + string.Join(',', example.RootElement.GetProperty("body").EnumerateArray().Select(rule => rule.GetRawText()));
        }
        return BuiltWorlds.Of(Map.Replace("RULES", rules).Replace("HUT", Hut), new MapIntent(), pastRefusals: true);
    }

    private static List<BlockPlace> Places(BuiltWorld map, int id) =>
        [.. from x in Enumerable.Range(-30, 60) from z in Enumerable.Range(-30, 60) from y in Enumerable.Range(0, 70)
            where map.World.GetBlock(x, y, z).Id == id select new BlockPlace(x, y, z)];

    private static int Layers(BuiltWorld map, int x, int y, int z) =>
        map.World.GetBlock(x, y, z) is (Blocks.SnowLayer, var data) ? data + 1 : 0;

    [Test]
    public async Task Snow_drifts_deeper_beside_a_step()
    {
        var map = Built(snow: true);

        await Assert.That(new[] { 9, 8, 7, 0 }.Select(x => Enumerable.Range(-8, 20).Select(z => Layers(map, x, Low, z)).Max()))
            .IsEquivalentTo([4, 3, 2, 1], CollectionOrdering.Matching);
        await Assert.That(Layers(map, 20, High, 0)).IsEqualTo(1);
    }

    [Test]
    public async Task A_column_takes_one_depth_and_a_path_none()
    {
        var map = Built(snow: true);
        var snow = Places(map, Blocks.SnowLayer);

        await Assert.That(snow.Count).IsGreaterThan(2000);
        await Assert.That(snow.Where(at => at.Y <= High).GroupBy(at => (at.X, at.Z)).All(column => column.Count() == 1)).IsTrue();
        await Assert.That(snow.Where(at => at.Y <= High && snow.Contains(new(at.X, at.Y + 1, at.Z)))).IsEmpty();
        await Assert.That(snow.Where(at => map.World.GetBlock(at.X, at.Y - 1, at.Z).Id == Blocks.Gravel)).IsEmpty();
    }

    [Test]
    public async Task Snow_lies_on_the_roof_and_not_inside_the_house()
    {
        var map = Built(snow: true);
        var overHouse = Places(map, Blocks.SnowLayer).Where(at => at.X is >= -16 and < -6 && at.Z is >= -10 and < 0).ToList();

        await Assert.That(overHouse.Count).IsGreaterThan(50);
        await Assert.That(overHouse.All(at => at.Y > Low + 2)).IsTrue();
    }

    [Test]
    public async Task Snow_lies_on_a_drawn_hut_and_not_in_its_room_or_doorway()
    {
        var map = Built(snow: true);
        var roof = Places(map, Blocks.Planks).Where(at => map.World.GetBlock(at.X, at.Y, at.Z).Data == 1 && at.X < -16 && at.Z < -18).ToList();
        var (west, north, top) = (roof.Min(at => at.X) + 1, roof.Min(at => at.Z) + 1, roof.Max(at => at.Y));
        var room = from x in Enumerable.Range(west + 1, 5) from z in Enumerable.Range(north + 1, 5) select (x, z);

        await Assert.That(room.Append((x: west + 3, z: north)).Where(at => Layers(map, at.x, top - 3, at.z) > 0)).IsEmpty();
        await Assert.That(Layers(map, west - 1, top - 3, north + 3)).IsEqualTo(0);
        await Assert.That(roof.Count(at => Layers(map, at.X, top + 1, at.Z) > 0)).IsEqualTo(roof.Count);
    }

    [Test]
    public async Task No_snow_lies_under_a_deck_or_in_a_tunnel()
    {
        var map = Built(snow: true);
        var snow = Places(map, Blocks.SnowLayer);
        bool Roofed(BlockPlace at) => Enumerable.Range(at.Y + 1, 16).Any(y => map.Provenance.BlockAt(at.X, y, at.Z)?.Piece.OfTheGround == true);

        await Assert.That(map.World.GetBlock(2, 47, -22).Id).IsEqualTo(Blocks.Air);
        await Assert.That(snow.Any(at => at.Y > 54 && at.Z is >= 20 and < 28)).IsTrue();
        await Assert.That(snow.Where(Roofed)).IsEmpty();
    }

    [Test]
    public async Task A_snowed_roof_still_reads_as_a_house()
    {
        var map = Built(snow: true);
        var standing = SampledCells.Standing(map.Provenance);
        var roofs = Places(map, Blocks.SnowLayer).Where(at => at.Y > High + 2 && at.X is >= -16 and < -6 && at.Z is >= -10 and < 0).ToList();

        await Assert.That(roofs.Count).IsGreaterThan(50);
        await Assert.That(roofs.All(at => standing(new(at.X, at.Z)) == 'H')).IsTrue();
    }

    [Test]
    public async Task A_plant_is_not_covered()
    {
        var (bare, snowed) = (Places(Built(snow: false), Tuft), Places(Built(snow: true), Tuft));

        await Assert.That(bare.Count).IsGreaterThan(100);
        await Assert.That(snowed).IsEquivalentTo(bare);
    }
}
