using PgmStudio.Build.Builder;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

/// <summary>What a paint rule that names a placed piece or parts of the ground colours, on every copy, and what it leaves alone.</summary>
public sealed class PiecePaintWorldTests
{
    private const int Sandstone = 24, Gravel = 13, Quartz = 155;

    private const string Board = """
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
         "dressing":{"pieces":[{"kind":"house","id":"mill","wings":[{"corners":[[10,4],[18,12]]}]}]},
         "paint":[RULES],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[{"id":"plate","type":"rectangle","operation":"add","min_x":-30,"min_z":-30,"max_x":30,"max_z":30,"height":6}],"groups":[]}}]}
        """;

    private static string Rule(string id, int block, string masks) =>
        $$"""{"id":"{{id}}","material":{"kind":"solid","id":{{block}}},"masks":[{{masks}}]}""";

    private static string Mill(string parts = "") => $$"""{"kind":"blocks","of":"mill"{{(parts.Length > 0 ? $",\"parts\":[{parts}]" : "")}}}""";

    private static BuiltWorld Built(params string[] rules) =>
        BuiltWorlds.Of(Board.Replace("RULES", string.Join(",", rules)), new MapIntent { Symmetry = new Geom.Fold(Geom.FoldMode.Rot180) }, pastRefusals: true);

    private static Dictionary<(int X, int Y, int Z), (int Id, int Data)> Blocks(BuiltWorld map)
    {
        var blocks = new Dictionary<(int, int, int), (int, int)>();
        foreach (var cell in map.Surface.Keys)
            for (var y = 0; y < 40; y++)
                if (map.World.GetBlock(cell.X, y, cell.Z) is { Id: not 0 } block) blocks[(cell.X, y, cell.Z)] = (block.Id, block.Data);
        return blocks;
    }

    private static IReadOnlyList<(int X, int Y, int Z)> Changed(BuiltWorld before, BuiltWorld after)
    {
        var (was, now) = (Blocks(before), Blocks(after));
        return [.. was.Keys.Union(now.Keys).Where(at => was.GetValueOrDefault(at) != now.GetValueOrDefault(at))];
    }

    private static HashSet<(int X, int Y, int Z)> Part(BuiltWorld map, string part) =>
        [.. map.Provenance.Every.Where(held => held.Held.Piece.Kind == PieceKinds.House && StampParts.Within(held.Held.Part, $"house/{part}"))
            .SelectMany(held => held.Held.Courses.Courses().Select(y => (held.Cell.X, y, held.Cell.Z)))];

    private static HashSet<(int X, int Y, int Z)> House(BuiltWorld map) =>
        [.. map.Provenance.Every.Where(held => held.Held.Piece.Kind == PieceKinds.House)
            .SelectMany(held => held.Held.Courses.Courses().Select(y => (held.Cell.X, y, held.Cell.Z)))];

    private static List<string> Said(BuiltWorld map) => [.. map.Declines.Select(finding => finding.Message)];

    private static BuiltWorld Styled(params string[] rules) =>
        BuiltWorlds.Of(Board.Replace("RULES", "")
                .Replace("\"dressing\":{", "\"dressing\":{\"recipes\":{\"painted\":{\"kind\":\"house\",\"shell\":{}}},\"paints\":{\"painted\":[" + string.Join(",", rules) + "]},", StringComparison.Ordinal)
                .Replace("\"id\":\"mill\",", "\"id\":\"mill\",\"style\":\"painted\",\"paint\":\"painted\",", StringComparison.Ordinal),
            new MapIntent { Symmetry = new Geom.Fold(Geom.FoldMode.Rot180) }, pastRefusals: true);

    private const string Lodge = """
        {"recipes":{"lodge":{"kind":"blocks","parts":[{"name":"cloth","blocks":[[0,0,0,35,0],[0,1,0,35,0]]},{"name":"wall","blocks":[[1,0,0,1,0]]}]}},
        """;

    private static BuiltWorld OfBlocks(params string[] rules) =>
        BuiltWorlds.Of(Board.Replace("RULES", string.Join(",", rules))
                .Replace("{\"pieces\":", Lodge.Trim() + "\"pieces\":", StringComparison.Ordinal)
                .Replace("\"kind\":\"house\",\"id\":\"mill\",\"wings\":[{\"corners\":[[10,4],[18,12]]}]", "\"kind\":\"house\",\"id\":\"hotel\",\"recipe\":\"lodge\",\"x\":12,\"z\":8", StringComparison.Ordinal),
            new MapIntent { Symmetry = new Geom.Fold(Geom.FoldMode.Rot180) }, pastRefusals: true);

    [Test]
    public async Task A_house_built_from_blocks_is_painted_by_a_part_of_its_recipe()
    {
        var (plain, painted) = (OfBlocks(), OfBlocks(Rule("cloth", Quartz, """{"kind":"blocks","of":"hotel","parts":["cloth"]}""")));
        var changed = Changed(plain, painted);

        await Assert.That(changed.Count).IsEqualTo(4);
        await Assert.That(changed.Select(at => Blocks(plain)[at].Id).Distinct()).IsEquivalentTo([35]);
        await Assert.That(changed.Select(at => Blocks(painted)[at].Id).Distinct()).IsEquivalentTo([Quartz]);
    }

    [Test]
    public async Task A_rule_of_a_paint_and_the_same_rule_on_the_map_give_the_same_blocks()
    {
        const string band = """{"kind":"height","from":1,"to":2}""";
        const string noise = """{"kind":"noise","from":0.5,"seed":7,"cellSize":3}""";
        var named = Built(Rule("band", Sandstone, $"{Mill("\"wall\"")},{band},{noise}"), Rule("roof", Quartz, Mill("\"roof\"")));
        var styled = Styled(Rule("band", Sandstone, $$"""{"kind":"blocks","parts":["wall"]},{{band}},{{noise}}"""), Rule("roof", Quartz, """{"kind":"blocks","parts":["roof"]}"""));

        await Assert.That(Changed(Built(), named).Count).IsGreaterThan(0);
        await Assert.That(Changed(named, styled)).IsEmpty();
    }

    [Test]
    public async Task Of_two_rules_of_a_paint_on_one_block_the_later_wins()
    {
        const string wall = """{"kind":"blocks","parts":["wall"]}""";
        var (plain, twice) = (Built(), Styled(Rule("first", Gravel, wall), Rule("second", Sandstone, wall)));
        var changed = Changed(plain, twice);

        await Assert.That(changed.Count).IsGreaterThan(0);
        await Assert.That(changed.Select(at => Blocks(twice)[at].Id).Distinct()).IsEquivalentTo([Sandstone]);
    }

    [Test]
    public async Task A_material_that_goes_by_height_counts_from_the_floor_of_the_house()
    {
        const string bands = """
            {"id":"strata","material":{"kind":"banded","axis":"height","stack":{"bands":[{"material":{"kind":"solid","id":24},"thickness":3},{"material":{"kind":"solid","id":155},"thickness":20}]}},"masks":[{"kind":"blocks","parts":["wall"]}]}
            """;
        var (plain, painted) = (Built(), Styled(bands));
        var floor = House(plain).Min(at => at.Y);

        await Assert.That(floor).IsGreaterThan(3);
        await Assert.That(Changed(plain, painted).Where(at => Blocks(painted)[at].Id == Sandstone)).IsNotEmpty();
    }

    [Test]
    public async Task A_rule_that_names_no_house_changes_no_block_of_one()
    {
        var plain = Built();
        var gravel = Built(Rule("yard", Gravel, ""));

        await Assert.That(Changed(plain, gravel).Count).IsGreaterThan(0);
        await Assert.That(Changed(plain, gravel).Where(House(plain).Contains)).IsEmpty();
    }

    [Test]
    public async Task A_rule_on_the_wall_changes_wall_blocks_only()
    {
        var (plain, painted) = (Built(), Built(Rule("moss", Sandstone, Mill("\"wall\""))));
        var changed = Changed(plain, painted);

        await Assert.That(changed.Count).IsGreaterThan(0);
        await Assert.That(changed.Where(at => !Part(plain, "wall").Contains(at))).IsEmpty();
    }

    [Test]
    public async Task A_rule_on_the_roof_keeps_every_stair_a_stair_and_every_slab_a_slab()
    {
        var (plain, painted) = (Built(), Built(Rule("slate", Quartz, Mill("\"roof\""))));
        var changed = Changed(plain, painted);
        var (was, now) = (Blocks(plain), Blocks(painted));

        await Assert.That(changed.Count).IsGreaterThan(0);
        await Assert.That(changed.Where(at => !Part(plain, "roof").Contains(at))).IsEmpty();
        foreach (var at in Part(plain, "roof"))
        {
            await Assert.That(Minecraft.Palette.Blocks.Is(now.GetValueOrDefault(at).Id, BlockTag.Stair))
                .IsEqualTo(Minecraft.Palette.Blocks.Is(was[at].Id, BlockTag.Stair));
            await Assert.That(Minecraft.Palette.Blocks.Is(now.GetValueOrDefault(at).Id, BlockTag.Slab))
                .IsEqualTo(Minecraft.Palette.Blocks.Is(was[at].Id, BlockTag.Slab));
        }
    }

    [Test]
    public async Task Both_copies_get_the_same_blocks()
    {
        var painted = Built(Rule("moss", Sandstone, Mill() + """,{"kind":"noise","from":0.4,"to":1,"scale":3,"seed":7}"""));
        var blocks = Blocks(painted);

        foreach (var at in House(painted))
            await Assert.That(blocks.GetValueOrDefault((-1 - at.X, at.Y, -1 - at.Z)).Id).IsEqualTo(blocks.GetValueOrDefault(at).Id);
    }

    [Test]
    public async Task Air_takes_a_roof_block_and_nothing_is_said_about_the_house_standing_whole()
    {
        var (plain, open) = (Built(), Built(Rule("hole", 0, Mill("\"roof\""))));
        var changed = Changed(plain, open);

        await Assert.That(changed.Count).IsGreaterThan(0);
        await Assert.That(changed.Where(at => !Part(plain, "roof").Contains(at))).IsEmpty();
        await Assert.That(Said(open)).IsEquivalentTo(Said(plain));
    }

    [Test]
    public async Task A_painted_house_still_stands_whole()
    {
        var (plain, painted) = (Built(), Built(Rule("all", Sandstone, Mill())));

        await Assert.That(Changed(plain, painted).Count).IsGreaterThan(0);
        await Assert.That(Said(painted)).IsEquivalentTo(Said(plain));
    }

    [Test]
    public async Task A_later_rule_lies_over_an_earlier_one_on_both_sides_of_the_houses()
    {
        var map = Built(Rule("first", Gravel, ""), Rule("all", Sandstone, Mill()), Rule("over", Quartz, Mill("\"wall\"")), Rule("ground", Sandstone, ""));
        var blocks = Blocks(map);
        var wall = Part(map, "wall");

        await Assert.That(wall.Count).IsGreaterThan(0);
        await Assert.That(wall.Select(at => blocks[at].Id).Where(id => id == Sandstone)).IsEmpty();
        await Assert.That(blocks[(-20, 5, -20)].Id).IsEqualTo(Sandstone);
    }

    [Test]
    public async Task A_rule_named_not_leaves_the_part_out()
    {
        var (plain, painted) = (Built(), Built(Rule("rest", Sandstone, Mill() + ",{\"kind\":\"blocks\",\"of\":\"mill\",\"parts\":[\"roof\"],\"not\":true}")));

        await Assert.That(Changed(plain, painted).Count).IsGreaterThan(0);
        await Assert.That(Changed(plain, painted).Where(Part(plain, "roof").Contains)).IsEmpty();
    }

    [Test]
    public async Task A_yard_round_a_house_paints_the_ground_and_not_the_house()
    {
        var (plain, painted) = (Built(), Built(Rule("yard", Gravel, """{"kind":"blocks","of":"mill","side":"around","within":3},{"kind":"depth","to":1}""")));
        var changed = Changed(plain, painted);

        await Assert.That(changed.Count).IsGreaterThan(0);
        await Assert.That(changed.Where(House(plain).Contains)).IsEmpty();
    }

    [Test]
    public async Task A_yard_round_the_kind_takes_the_ground_round_a_room_too()
    {
        var intent = new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
            Spawns = [new SpawnIntent { Team = "red", X = -18, Z = -18, Height = new Height.Absolute(6), Turn = 0 }],
            Symmetry = new Geom.Fold(Geom.FoldMode.Rot180),
        };
        BuiltWorld With(string rules) => BuiltWorlds.Of(Board.Replace("RULES", rules), intent, pastRefusals: true);
        var plain = With("");
        var room = House(plain).Where(at => at.X < -8 && at.Z < -8).ToList();
        var yard = With(Rule("yard", Gravel, """{"kind":"blocks","of":"house","side":"around","within":2},{"kind":"depth","to":1}"""));

        await Assert.That(room).IsNotEmpty();
        await Assert.That(Changed(plain, yard).Any(at => room.Any(wall => Math.Abs(wall.X - at.X) <= 2 && Math.Abs(wall.Z - at.Z) <= 2))).IsTrue();
    }

    [Test]
    public async Task A_rule_round_a_path_finds_the_columns_the_path_painted()
    {
        const string way = """{"id":"way","label":"path","material":{"kind":"solid","id":24},"outline":{"type":"polyline","vertices":[[-20,0],[0,0]],"radius":2}}""";
        var plain = Built(way);
        var edged = Built(way, Rule("edge", Gravel, """{"kind":"blocks","of":"path","side":"around","within":2},{"kind":"depth","to":1}"""));

        await Assert.That(Changed(plain, edged).Count).IsGreaterThan(0);
    }

    [Test]
    public async Task A_rule_on_a_house_leaves_every_block_that_is_no_full_block_stair_or_slab()
    {
        var (plain, painted) = (Built(), Built(Rule("all", Sandstone, Mill())));
        var was = Blocks(plain);

        foreach (var at in Changed(plain, painted))
            await Assert.That(Minecraft.Palette.Blocks.Is(was[at].Id, BlockTag.Full)
                || Minecraft.Palette.Blocks.Is(was[at].Id, BlockTag.Stair) || Minecraft.Palette.Blocks.Is(was[at].Id, BlockTag.Slab)).IsTrue();
    }

    [Test]
    public async Task A_log_read_along_the_wall_lies_along_it_on_the_long_wall_and_the_short_one()
    {
        var painted = Built("""{"id":"beam","material":{"kind":"laidLog","id":17,"data":0},"masks":[{"kind":"blocks","of":"mill","parts":["wall"]}]}""");
        var logs = Blocks(painted).Where(block => block.Value.Id == 17 && Part(painted, "wall").Contains(block.Key)).ToList();
        var axes = logs.ToLookup(block => block.Key.Z is 4 or 12, block => block.Value.Data & 12);

        await Assert.That(axes[true]).IsNotEmpty();
        await Assert.That(axes[false]).IsNotEmpty();
        await Assert.That(axes[true].Distinct()).IsNotEquivalentTo(axes[false].Distinct());
    }

    [Test]
    public async Task A_rule_that_only_leaves_a_house_part_out_paints_the_ground_and_no_house()
    {
        var (plain, painted) = (Built(), Built(Rule("yard", Gravel, """{"kind":"blocks","of":"mill","parts":["roof"],"not":true}""")));
        var changed = Changed(plain, painted);

        await Assert.That(changed.Count).IsGreaterThan(0);
        await Assert.That(changed.Where(House(plain).Contains)).IsEmpty();
    }

    [Test]
    public async Task A_rule_on_a_house_that_was_not_placed_says_it_paints_nothing()
    {
        var board = Board.Replace("[[10,4],[18,12]]", "[[100,100],[108,108]]").Replace("RULES", Rule("moss", Sandstone, Mill()));
        var map = BuiltWorlds.Of(board, new MapIntent { Symmetry = new Geom.Fold(Geom.FoldMode.Rot180) }, pastRefusals: true);

        await Assert.That(Said(map).Where(message => message.Contains("paints nothing"))).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Each_copy_on_shared_land_takes_the_colour_of_the_team_of_its_image()
    {
        var intent = new MapIntent
        {
            Symmetry = new Geom.Fold(Geom.FoldMode.Rot180),
            Teams = [new TeamDef { Id = "red", Name = "Red", Color = "red" }, new TeamDef { Id = "blue", Name = "Blue", Color = "blue" }],
            Spawns =
            [
                new SpawnIntent { Team = "red", X = -20, Z = -20, Height = new Height.Absolute(7), Stamp = new PieceId(PieceKinds.Spawn, "spawn", 0) },
                new SpawnIntent { Team = "blue", X = 20, Z = 20, Height = new Height.Absolute(7), Stamp = new PieceId(PieceKinds.Spawn, "spawn", 1) },
            ],
        };
        var board = Board.Replace("RULES", """{"id":"flag","material":{"kind":"teamTint","blockId":159,"neutral":{"kind":"solid","id":1}},"masks":[{"kind":"blocks","of":"mill","parts":["wall"]}]}""");
        var map = BuiltWorlds.Of(board, intent, pastRefusals: true);
        var blocks = Blocks(map);
        var colours = Part(map, "wall").Where(at => blocks[at].Id == 159).ToLookup(at => at.Z > 0, at => blocks[at].Data);

        await Assert.That(colours[true].Distinct()).Count().IsEqualTo(1);
        await Assert.That(colours[false].Distinct()).Count().IsEqualTo(1);
        await Assert.That(colours[true].First()).IsNotEqualTo(colours[false].First());
    }

    [Test]
    public async Task A_rule_on_a_part_no_copy_has_says_it_paints_nothing()
    {
        var map = Built(Rule("up", Sandstone, Mill("\"wayUp\"")));

        await Assert.That(Said(map).Where(message => message.Contains("has no block it can lay"))).Count().IsEqualTo(1);
    }

    private const string Yard = """
        {"mapTheme":"faced","themes":{"faced":{"paint":[{"id":"wall","material":{"kind":"solid","id":1},"masks":[{"kind":"blocks","blocks":["air"],"side":"beside"}]}]}},"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
         "dressing":{"recipes":{"post":{"kind":"blocks","parts":[{"name":"shaft","blocks":[[0,0,0,5,0],[0,1,0,5,0]]},{"name":"cap","blocks":[[0,2,0,1,0]]}]},
                               "oak":{"kind":"tree","species":"oak","height":9},"rock":{"kind":"boulder","form":"cairn","size":4}},
                     "pieces":[{"kind":"tree","id":"oak","x":8,"z":8,"recipe":"oak","seed":4},
                              {"kind":"boulder","id":"rock","x":18,"z":8,"recipe":"rock","seed":11},
                              {"kind":"cloud","id":"puff","x":10,"z":20,"height":{"at":30},"seed":1},
                              {"kind":"object","id":"post","x":22,"z":20,"recipe":"post"},
                              {"kind":"tree","id":"lost","x":200,"z":200,"recipe":"oak","seed":4}]},
         "paint":[RULES],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[{"id":"plate","type":"rectangle","operation":"add","min_x":-30,"min_z":-30,"max_x":30,"max_z":30,"height":6},
           {"id":"step","type":"rectangle","operation":"add","min_x":2,"min_z":22,"max_x":8,"max_z":28,"height":12}],"groups":[]}}]}
        """;

    private static BuiltWorld Yarded(params string[] rules) =>
        BuiltWorlds.Of(Yard.Replace("RULES", string.Join(",", rules)), new MapIntent { Symmetry = new Geom.Fold(Geom.FoldMode.Rot180) }, pastRefusals: true);

    private static Dictionary<(int X, int Y, int Z), (int Id, int Data)> Tall(BuiltWorld map)
    {
        var blocks = new Dictionary<(int, int, int), (int, int)>();
        foreach (var cell in map.World.Columns)
            for (var y = 0; y < 48; y++)
                if (map.World.GetBlock(cell.X, y, cell.Z) is { Id: not 0 } block) blocks[(cell.X, y, cell.Z)] = (block.Id, block.Data);
        return blocks;
    }

    private static List<(int X, int Y, int Z)> Painted(BuiltWorld before, BuiltWorld after)
    {
        var (was, now) = (Tall(before), Tall(after));
        return [.. was.Keys.Union(now.Keys).Where(at => was.GetValueOrDefault(at) != now.GetValueOrDefault(at))];
    }

    private static HashSet<(int X, int Y, int Z)> Owned(BuiltWorld map, string unit, string? part) =>
        [.. map.Provenance.Every.Where(held => held.Held.Piece.Unit == unit && (part is null || StampParts.Within(held.Held.Part, part)))
            .SelectMany(held => held.Held.Courses.Courses().Select(y => (held.Cell.X, y, held.Cell.Z)))];

    private static string Of(string id, string part = "") => $$"""{"kind":"blocks","of":"{{id}}"{{(part.Length > 0 ? $",\"parts\":[\"{part}\"]" : "")}}}""";

    [Test]
    [Arguments("oak", "crown")]
    [Arguments("oak", "trunk")]
    [Arguments("rock", "rock")]
    [Arguments("puff", "lobe")]
    [Arguments("post", "cap")]
    public async Task A_rule_on_a_part_of_a_piece_paints_that_part_on_every_copy(string id, string part)
    {
        var (plain, map) = (Yarded(), Yarded(Rule("p", Quartz, Of(id, part))));
        var changed = Painted(plain, map);
        var owned = Owned(map, id, part);

        await Assert.That(Said(map)).DoesNotContain(line => line.Contains("paints nothing"));
        await Assert.That(changed).IsNotEmpty();
        await Assert.That(changed.Where(at => !owned.Contains(at))).IsEmpty();
        await Assert.That(changed.Select(at => (-at.X - 1, at.Y, -at.Z - 1)).Where(at => !changed.Contains(at))).IsEmpty();
        await Assert.That(changed.Select(at => Tall(map)[at].Id).Distinct()).IsEquivalentTo([Quartz]);
    }

    private const string Air = """{"kind":"blocks","blocks":["air"],"side":"around","within":1}""";

    private static BuiltWorld TwoOaks(params string[] rules) =>
        BuiltWorlds.Of(Yard.Replace("\"x\":200,\"z\":200", "\"x\":-14,\"z\":10").Replace("RULES", string.Join(",", rules)),
            new MapIntent { Symmetry = new Geom.Fold(Geom.FoldMode.Rot180) }, pastRefusals: true);

    [Test]
    public async Task A_rule_on_a_kind_paints_every_piece_of_it()
    {
        var one = TwoOaks(Rule("p", Quartz, $"{Of("tree", "crown")},{Air}"));
        var each = TwoOaks(Rule("p", Quartz, $"{Of("oak", "crown")},{Air}"), Rule("q", Quartz, $"{Of("lost", "crown")},{Air}"));

        await Assert.That(Said(one)).DoesNotContain(line => line.Contains("paints nothing"));
        await Assert.That(Painted(TwoOaks(), one)).IsNotEmpty();
        await Assert.That(Painted(each, one)).IsEmpty();
    }

    [Test]
    public async Task The_layer_behind_the_outer_one_touches_no_air()
    {
        var plain = TwoOaks();
        var blocks = Tall(plain);
        var changed = Painted(plain, TwoOaks(Rule("p", Quartz, $"{Of("tree", "crown")},{Air.Replace("\"within\":1", "\"within\":2")},{Air.Replace("\"within\":1", "\"within\":1,\"not\":true")}")));

        await Assert.That(changed).IsNotEmpty();
        await Assert.That(changed.Where(at => Geom.BlockStep.Faces.Any(face => face.From(at) is var beside && !blocks.ContainsKey((beside.X, beside.Y, beside.Z))))).IsEmpty();
    }

    [Test]
    public async Task A_rule_round_a_kind_paints_the_ground_beside_every_piece_of_it()
    {
        var plain = TwoOaks();
        var changed = Painted(plain, TwoOaks(Rule("p", Quartz, """{"kind":"blocks","of":"tree","side":"across","within":1}""")));

        await Assert.That(changed.Select(at => plain.Provenance.BlockAt(at.X, at.Y, at.Z)?.Piece.OfTheGround).Distinct()).IsEquivalentTo([(bool?)true]);
        await Assert.That(changed.Any(at => at is { X: > 0, Z: > 0 }) && changed.Any(at => at is { X: < 0, Z: > 0 })).IsTrue();
    }

    [Test]
    public async Task A_rule_on_a_kind_the_map_has_none_of_says_so() =>
        await Assert.That(Said(Yarded(Rule("p", Quartz, Of("house", "roof"))))).Contains("paint rule 'p' paints nothing: no house was placed");

    [Test]
    public async Task A_rule_on_a_tree_that_was_not_placed_says_so()
    {
        var map = Yarded(Rule("p", Quartz, Of("lost")));

        await Assert.That(Said(map)).Contains("paint rule 'p' paints nothing: tree 'lost' was not placed");
    }

    [Test]
    public async Task A_rule_on_the_wall_of_the_ground_reaches_the_whole_face_and_no_piece()
    {
        var (plain, map) = (Yarded(), Yarded(Rule("cliffs", Quartz, $$"""{"kind":"blocks","of":"ground","parts":["wall"]}""")));
        var changed = Painted(plain, map);

        await Assert.That(changed.Count(at => at.X == 2 && at.Z == 25)).IsGreaterThan(1);
        await Assert.That(changed.Where(at => at.X == 5 && at.Z == 25)).IsEmpty();
        await Assert.That(changed.Where(at => Owned(map, "oak", null).Contains(at))).IsEmpty();
    }

    [Test]
    [Arguments("oak")]
    [Arguments("puff")]
    public async Task A_rule_with_only_a_biome_that_names_a_piece_changes_no_block(string id)
    {
        var map = Yarded($$"""{"id":"p","biome":{"kind":"solid","id":4},"masks":[{{Of(id)}}]}""");

        await Assert.That(Painted(Yarded(), map)).IsEmpty();
    }

    [Test]
    public async Task A_rule_with_only_a_biome_that_names_a_house_changes_no_block()
    {
        var map = Built($$"""{"id":"p","biome":{"kind":"solid","id":4},"masks":[{{Mill()}}]}""");

        await Assert.That(Changed(Built(), map)).IsEmpty();
    }
}
