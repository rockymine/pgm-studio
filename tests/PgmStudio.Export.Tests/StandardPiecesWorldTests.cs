using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

/// <summary>A map's own recipe takes the place of its goal markers and spawn pads.</summary>
public sealed class StandardPiecesWorldTests
{
    private const int Ground = 8;

    private static TestBoard Board(string mirror = "rot_180", double pointX = 15.5, double pointZ = -26.5) => new TestBoard(mirror, "Standard Pieces")
        .Land(-40, -45, 40, -5, Ground)
        .Build(new Rectangle(-40, -5, 40, 5))
        .Spawn(new Rectangle(8, -34, 23, -17), new Pt(pointX, Ground, pointZ), 0, Side.South)
        .Monument(new DestroyableIntent { Anchor = new Pt(-16, 0, -26), Recipe = "pillar-1", Materials = "obsidian" });

    private static readonly BlocksRecipe Arrow = new() { Parts = [new StatedPart("tip", [[0, 0, 0, Blocks.Wool, 0]]), new StatedPart("shaft", [[0, 1, 0, Blocks.Planks, 0], [0, 2, 0, Blocks.Planks, 0]])] };

    private static readonly BlocksRecipe Mat = new() { Parts = [new StatedPart("mat", [[0, 0, 0, Blocks.Planks, 0], [1, 0, 0, Blocks.Planks, 0], [1, 1, 0, Blocks.Planks, 0]])] };

    private static ObjectPiece Own(string word, BlocksRecipe recipe, string id = "own") => (ObjectPiece)RecipedPiece.Of(PieceKinds.Object, recipe) with { Id = id, For = word };

    private static MapExportResult Export(params PlacedPiece[] placements) => Export(new DressingDoc { Pieces = [.. placements], Recipes = [] });

    private static MapExportResult Export(DressingDoc dressing) => Export(Board(), dressing);

    private static MapExportResult Export(TestBoard board, DressingDoc dressing)
    {
        var layout = board.Layout();
        layout.Dressing = JsonDocument.Parse(DressingJson.Serialize(dressing)).RootElement;
        return MapExport.BuildAndWrite(new Dictionary<string, object?> { ["name"] = "Standard Pieces", ["version"] = "1.0.0" }, layout.ToJson(), board.Intent(), overrideRefusals: true);
    }

    private static List<(int Id, int Data, int Y)> BlocksOf(MapExportResult result, string kind) =>
        [.. from piece in result.World!.Provenance.Pieces
            where piece.Id.Kind == kind
            from column in result.World.Provenance.BlocksOf(piece.Id)
            from y in column.Value.Courses()
            let block = BlockRead.Of(result.World.World, column.Key.X, y, column.Key.Z).Block
            select (block.Id, block.Data, y)];

    [Test]
    public async Task A_recipe_takes_the_marker_of_every_goal_copy()
    {
        var standard = BlocksOf(Export(), PieceKinds.Marker);
        var own = BlocksOf(Export(Own(StandardPieces.GoalMarker, Arrow)), PieceKinds.Marker);

        await Assert.That(standard.Count(block => block.Id == Blocks.Planks)).IsEqualTo(0);
        await Assert.That(own.Count(block => block.Id == Blocks.Planks)).IsEqualTo(4);
        await Assert.That(own.Count).IsEqualTo(6);
        await Assert.That(own.Min(block => block.Y)).IsEqualTo(standard.Min(block => block.Y));
    }

    [Test]
    public async Task A_recipe_takes_the_spawn_pad_and_leaves_the_point_on_its_course()
    {
        var standard = Export();
        var own = Export(Own(StandardPieces.SpawnPoint, Mat));

        await Assert.That(BlocksOf(own, PieceKinds.SpawnPoint).Count(block => block.Id == Blocks.Planks)).IsEqualTo(6);
        await Assert.That(own.World!.SpawnY).IsEqualTo(standard.World!.SpawnY);
    }

    private static TestBoard Wooled(string mirror) => Board(mirror).Wool(new Rectangle(-30, -38, -14, -22), new Pt(-22, Ground, -30), Side.South);

    private static readonly BlocksRecipe Disc = new() { Parts = [new StatedPart("pad", [[0, 0, 0, Blocks.Wool, 0], [1, 0, 0, Blocks.Wool, 0]])] };

    [Test]
    [Arguments("rot_180", 2)]
    [Arguments("rot_90", 4)]
    public async Task One_recipe_takes_the_spawn_the_wool_and_the_observer_pad(string mirror, int sides)
    {
        var dressing = new DressingDoc
        {
            Pieces = [Own(StandardPieces.SpawnPoint, Disc, "spawn") with { PaintKey = "tint" },
                Own(StandardPieces.WoolSpawn, Disc, "wool") with { PaintKey = "tint" }, Own(StandardPieces.Observer, Disc, "observer")],
            Recipes = [],
            Paints = new Dictionary<string, IReadOnlyList<PaintRuleJson>> { ["tint"] = StandardForms.All.First(form => form.For == StandardPieces.WoolSpawn).Paint },
        };

        var result = Export(Wooled(mirror), dressing);

        var spawns = BlocksOf(result, PieceKinds.SpawnPoint);
        var wools = BlocksOf(result, PieceKinds.WoolSpawn).Where(block => block.Id == Blocks.Wool).ToList();
        await Assert.That(spawns.Count).IsEqualTo(2 * sides);
        await Assert.That(wools.Count).IsEqualTo(2 * sides);
        await Assert.That(BlocksOf(result, PieceKinds.Observer).Count(block => block.Id == Blocks.Wool)).IsEqualTo(2);
        await Assert.That(wools.All(block => block.Data != 0)).IsTrue();
    }

    [Test]
    [Arguments("rot_180")]
    [Arguments("rot_90")]
    public async Task A_wool_keeps_its_chests_and_its_colour_on_a_recipe_of_its_own(string mirror)
    {
        var wide = new BlocksRecipe { Parts = [new StatedPart("mat", [.. from x in Enumerable.Range(-9, 19) from z in Enumerable.Range(-9, 19) select new[] { x, 0, z, Blocks.Planks, 0 }])] };

        var standard = Export(Wooled(mirror), new DressingDoc { Pieces = [], Recipes = [] });
        var own = Export(Wooled(mirror), new DressingDoc { Pieces = [Own(StandardPieces.WoolSpawn, wide)], Recipes = [] });

        var chests = BlocksOf(standard, PieceKinds.WoolSpawn).Where(block => block.Id == Blocks.Chest).ToList();
        await Assert.That(chests.Count).IsGreaterThan(0);
        await Assert.That(BlocksOf(own, PieceKinds.WoolSpawn).Where(block => block.Id == Blocks.Chest)).IsEquivalentTo(chests);
    }

    [Test]
    public async Task A_wool_pad_without_a_full_block_under_the_wool_is_refused_as_a_spawn_pad_is()
    {
        var slab = new BlocksRecipe { Parts = [new StatedPart("mat", [[0, 0, 0, 44, 0]])] };

        var spawn = await Assert.That(() => Export(Own(StandardPieces.SpawnPoint, slab))).Throws<DressingParseException>();
        var wool = await Assert.That(() => Export(Wooled("rot_180"), new DressingDoc { Pieces = [Own(StandardPieces.WoolSpawn, slab)], Recipes = [] })).Throws<DressingParseException>();

        await Assert.That(wool!.Finding.Message).IsEqualTo(spawn!.Finding.Message);
    }

    [Test]
    public async Task A_wool_pad_with_a_hole_under_a_chest_is_refused()
    {
        var holed = new BlocksRecipe { Parts = [new StatedPart("mat", [[0, 0, 0, Blocks.Planks, 0], [-9, 0, -9, Blocks.Planks, 0], [9, 0, 9, Blocks.Planks, 0]])] };

        var refused = await Assert.That(() => Export(Wooled("rot_180"), new DressingDoc { Pieces = [Own(StandardPieces.WoolSpawn, holed)], Recipes = [] })).Throws<DressingParseException>();

        await Assert.That(refused!.Field).IsEqualTo("recipe");
        await Assert.That(refused.Finding.Message).Contains("where a chest stands");
    }

    private static readonly BlocksRecipe Uneven = new() { Parts = [new StatedPart("pad", [[0, -1, 0, Blocks.Planks, 0], [0, 0, 0, Blocks.Planks, 0], [5, 0, 0, Blocks.Planks, 0]])] };

    [Test]
    [Arguments("rot_180", 2)]
    [Arguments("rot_90", 4)]
    public async Task An_uneven_recipe_leaves_the_spawn_and_the_wool_on_its_point(string mirror, int sides)
    {
        var result = Export(Wooled(mirror), new DressingDoc { Pieces = [Own(StandardPieces.SpawnPoint, Uneven, "spawn"), Own(StandardPieces.WoolSpawn, Uneven, "wool")], Recipes = [] });
        var xml = XDocument.Parse(result.Xml!);
        var spawns = xml.Descendants("point").Where(point => ((string?)point.Attribute("id"))?.EndsWith("-spawn-point", StringComparison.Ordinal) == true).Select(point => point.Value);
        var wools = xml.Descendants("wool").Select(wool => wool.Attribute("location")?.Value).OfType<string>().Distinct();

        var standard = XDocument.Parse(Export(Wooled(mirror), new DressingDoc { Pieces = [], Recipes = [] }).Xml!);
        var heights = standard.Descendants("point").Where(point => ((string?)point.Attribute("id"))?.EndsWith("-spawn-point", StringComparison.Ordinal) == true)
            .Select(point => Blocks3(point.Value)[1]).Distinct().ToList();

        var spawned = spawns.Select(Blocks3).ToList();
        var placed = wools.Select(Blocks3).ToList();
        await Assert.That(spawned.Count).IsEqualTo(sides);
        await Assert.That(placed.Count).IsEqualTo(sides);
        await Assert.That(spawned.Select(at => at[1]).Distinct()).IsEquivalentTo(heights);
        foreach (var at in spawned)
        {
            await Assert.That(BlockRead.Of(result.World!.World, at[0], at[1] - 1, at[2]).Block.Id).IsEqualTo(Blocks.Planks);
            await Assert.That(BlockRead.Of(result.World!.World, at[0], at[1], at[2]).Block.Id).IsEqualTo(Blocks.Air);
        }
        foreach (var at in placed)
            await Assert.That(BlockRead.Of(result.World!.World, at[0], at[1], at[2]).Block.Id).IsEqualTo(Blocks.Planks);
    }

    private static int[] Blocks3(string point) => [.. point.Split(',').Select(part => (int)Math.Floor(double.Parse(part, CultureInfo.InvariantCulture)))];

    [Test]
    public async Task A_paint_of_the_recipe_takes_the_colour_of_the_team()
    {
        var piece = Own(StandardPieces.GoalMarker, Arrow) with { PaintKey = "tint" };
        var rules = JsonSerializer.Deserialize<List<PaintRuleJson>>(
            """[{"id":"wool","masks":[],"material":{"kind":"teamTint","blockId":35,"neutral":{"kind":"solid","id":1}}}]""",
            TerrainThemeJson.Options)!;

        var painted = BlocksOf(Export(new DressingDoc { Pieces = [piece], Recipes = [], Paints = new Dictionary<string, IReadOnlyList<PaintRuleJson>> { ["tint"] = rules } }), PieceKinds.Marker);

        await Assert.That(painted.Count(block => block.Id == Blocks.Planks)).IsEqualTo(0);
        await Assert.That(painted.Where(block => block.Id == Blocks.Wool).Select(block => block.Data).Distinct().Count()).IsEqualTo(2);
    }

    [Test]
    public async Task The_standard_forms_copied_build_what_the_standard_pieces_build()
    {
        var copied = StandardForms.All.Select((form, index) => Own(form.For, (BlocksRecipe)form.Recipe, $"copy-{index}") with { PaintKey = form.Paint.Count > 0 ? "tint" : null });

        var result = Export(new DressingDoc { Pieces = [.. copied], Recipes = [], Paints = new Dictionary<string, IReadOnlyList<PaintRuleJson>> { ["tint"] = StandardForms.All.First(form => form.Paint.Count > 0).Paint } });
        var standard = Export();

        foreach (var kind in new[] { PieceKinds.Marker, PieceKinds.SpawnPoint })
            await Assert.That(BlocksOf(result, kind)).IsEquivalentTo(BlocksOf(standard, kind));
        await Assert.That(BlocksOf(result, PieceKinds.Observer).Count(block => block.Id == Blocks.Bedrock))
            .IsEqualTo(BlocksOf(standard, PieceKinds.Observer).Count(block => block.Id == Blocks.Bedrock));
    }

    /// <summary>The columns of each copy's blocks of <paramref name="id"/>, in copy order.</summary>
    private static List<Columns> CopiesOf(MapExportResult result, string kind, int id) =>
        [.. from piece in result.World!.Provenance.Pieces
            where piece.Id.Kind == kind
            orderby piece.Id.Image
            select Columns.Of(result.World.Provenance.BlocksOf(piece.Id).Where(column => column.Value.Courses()
                .Any(y => BlockRead.Of(result.World.World, column.Key.X, y, column.Key.Z).Block.Id == id)).Select(column => column.Key))];

    private static readonly BlocksRecipe Lopsided = new() { Parts = [new StatedPart("mat", [[0, 0, 0, Blocks.Planks, 0], [1, 0, 0, Blocks.Planks, 0], [2, 0, 0, Blocks.Planks, 0], [0, 0, 1, Blocks.Planks, 0]])] };

    [Test]
    [Arguments("rot_180")]
    [Arguments("mirror_z")]
    public async Task Every_copy_of_a_recipe_is_the_exact_image_of_the_first(string mirror)
    {
        var fold = new Fold(FoldModes.Asked(mirror), 0, 0);

        var copies = CopiesOf(Export(Board(mirror, 16, -26), new DressingDoc { Pieces = [Own(StandardPieces.SpawnPoint, Lopsided)], Recipes = [] }), PieceKinds.SpawnPoint, Blocks.Planks);

        await Assert.That(copies.Count).IsEqualTo(2);
        await Assert.That(fold.Carries(copies[0], copies[1], 1)).IsTrue();
    }

    [Test]
    public async Task A_wide_spawn_recipe_yields_above_its_floor_to_what_stands_there()
    {
        var wide = new BlocksRecipe { Parts = [new StatedPart("mat", [.. from x in Enumerable.Range(-9, 19) from z in Enumerable.Range(-9, 19) from y in new[] { 0, 1 } where y == 0 || x != 0 || z != 0 select new[] { x, y, z, Blocks.Planks, 0 }])] };

        var standard = BlocksOf(Export(), PieceKinds.House);
        var own = BlocksOf(Export(Own(StandardPieces.SpawnPoint, wide)), PieceKinds.House);

        await Assert.That(own.Where(block => block.Y >= Ground)).IsEquivalentTo(standard.Where(block => block.Y >= Ground));
    }

    [Test]
    public async Task A_recipe_takes_the_floor_of_the_observer_stand_and_its_signs_stay()
    {
        var terrace = new BlocksRecipe { Parts = [new StatedPart("terrace", [.. from x in Enumerable.Range(-2, 4) from z in Enumerable.Range(-2, 4) select new[] { x, 0, z, Blocks.Planks, 0 }])] };

        var standard = BlocksOf(Export(), PieceKinds.Observer);
        var own = BlocksOf(Export(Own(StandardPieces.Observer, terrace)), PieceKinds.Observer);

        await Assert.That(own.Count(block => block.Id == Blocks.Planks)).IsEqualTo(16);
        await Assert.That(own.Count(block => block.Id == Blocks.WallSign)).IsEqualTo(standard.Count(block => block.Id == Blocks.WallSign));
        await Assert.That(own.Min(block => block.Y)).IsEqualTo(standard.Min(block => block.Y));
    }

    [Test]
    public async Task An_observer_recipe_leaves_stone_only_under_holders_it_does_not_floor_and_loses_to_them()
    {
        var post = new BlocksRecipe { Parts = [new StatedPart("floor", [.. Enumerable.Range(-6, 12).SelectMany(x => Enumerable.Range(-6, 12).Select(z => new[] { x, 0, z, Blocks.Planks, 0 }))]),
            new StatedPart("roof", [.. Enumerable.Range(-6, 12).SelectMany(x => Enumerable.Range(-6, 12).Where(z => x != 0 || z != 0).Select(z => new[] { x, 1, z, Blocks.Planks, 0 }))])] };

        var floored = Export(Own(StandardPieces.Observer, post));
        var bare = Export(Own(StandardPieces.Observer, Mat));

        await Assert.That(BlocksOf(floored, PieceKinds.Observer).Count(block => block.Id == Blocks.Stone)).IsEqualTo(0);
        await Assert.That(BlocksOf(bare, PieceKinds.Observer).Count(block => block.Id == Blocks.Stone)).IsGreaterThan(0).And.IsLessThan(BlocksOf(Export(), PieceKinds.Observer).Count(block => block.Id == Blocks.Stone));
        await Assert.That((floored.Remarks ?? []).Count(finding => finding.Rule == DressingRules.UnderSign && finding.Message.StartsWith("observer recipe loses"))).IsEqualTo(1);
    }

    [Test]
    public async Task An_observer_recipe_loses_a_block_to_the_head_and_is_told()
    {
        var roofed = new BlocksRecipe { Parts = [new StatedPart("floor", [[0, 0, 0, Blocks.Planks, 0]]),
            new StatedPart("roof", [.. Enumerable.Range(-6, 12).SelectMany(x => Enumerable.Range(-6, 12).Where(z => x != 0 || z != 0).Select(z => new[] { x, 2, z, Blocks.Planks, 0 }))])] };
        var board = Board();
        var intent = board.Intent();
        var layout = board.Layout();
        layout.Dressing = JsonDocument.Parse(DressingJson.Serialize(new DressingDoc { Pieces = [Own(StandardPieces.Observer, roofed)], Recipes = [] })).RootElement;

        var built = MapExport.BuildAndWrite(new Dictionary<string, object?> { ["name"] = "Standard Pieces", ["version"] = "1.0.0" }, layout.ToJson(),
            intent with { Observer = intent.Observer! with { Head = "925c3eb1503bffe5f7437d71e0019a8d78ecdd8eb70227de6936f298ff340cec" } }, overrideRefusals: true);

        await Assert.That((built.Remarks ?? []).Count(finding => finding.Message.StartsWith("observer recipe loses"))).IsEqualTo(1);
    }

    [Test]
    public async Task A_paint_of_an_observer_recipe_leaves_the_signs_and_the_platform()
    {
        var piece = Own(StandardPieces.Observer, Mat) with { PaintKey = "paint" };
        var rules = JsonSerializer.Deserialize<List<PaintRuleJson>>("""[{"id":"all","masks":[],"material":{"kind":"solid","id":35}}]""", TerrainThemeJson.Options)!;

        var painted = BlocksOf(Export(new DressingDoc { Pieces = [piece], Recipes = [], Paints = new Dictionary<string, IReadOnlyList<PaintRuleJson>> { ["paint"] = rules } }), PieceKinds.Observer);
        var plain = BlocksOf(Export(Own(StandardPieces.Observer, Mat)), PieceKinds.Observer);

        await Assert.That(painted.Count).IsEqualTo(plain.Count);
        await Assert.That(painted.Count(block => block.Id == Blocks.Wool)).IsEqualTo(3);
    }

    [Test]
    public async Task A_marker_recipe_below_its_point_hangs_where_the_standard_one_does()
    {
        var hanging = new BlocksRecipe { Parts = [new StatedPart("tail", [[0, -3, 0, Blocks.Planks, 0], [0, -2, 0, Blocks.Planks, 0], [0, 0, 0, Blocks.Wool, 0]])] };

        var standard = BlocksOf(Export(), PieceKinds.Marker);
        var own = BlocksOf(Export(Own(StandardPieces.GoalMarker, hanging)), PieceKinds.Marker);

        await Assert.That(own.Min(block => block.Y)).IsEqualTo(standard.Min(block => block.Y));
    }

    [Test]
    [Arguments("x")]
    [Arguments("height")]
    public async Task A_replacement_states_no_place_of_its_own(string field)
    {
        var piece = field == "x" ? Own(StandardPieces.GoalMarker, Arrow) with { X = 3 } : Own(StandardPieces.GoalMarker, Arrow) with { Height = new Height.Area(1) };

        var refused = await Assert.That(() => Export(piece)).Throws<DressingParseException>();

        await Assert.That(refused!.Field).IsEqualTo(field);
    }

    [Test]
    public async Task A_second_piece_for_one_word_is_refused()
    {
        var refused = await Assert.That(() => Export(Own(StandardPieces.GoalMarker, Arrow), Own(StandardPieces.GoalMarker, Arrow, "other"))).Throws<DressingParseException>();

        await Assert.That(refused!.Field).IsEqualTo("for");
    }

    [Test]
    public async Task A_spawn_recipe_without_a_full_block_under_the_point_is_refused()
    {
        var slab = new BlocksRecipe { Parts = [new StatedPart("mat", [[0, 0, 0, 44, 0]])] };

        var refused = await Assert.That(() => Export(Own(StandardPieces.SpawnPoint, slab))).Throws<DressingParseException>();

        await Assert.That(refused!.Field).IsEqualTo("recipe");
    }
}
