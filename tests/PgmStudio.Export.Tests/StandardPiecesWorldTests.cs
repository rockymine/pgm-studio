using System.Text.Json;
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

    private static TestBoard Board() => new TestBoard(name: "Standard Pieces")
        .Land(-40, -45, 40, -5, Ground)
        .Build(new Rectangle(-40, -5, 40, 5))
        .Spawn(new Rectangle(8, -34, 23, -17), new Pt(15.5, Ground, -26.5), 0, Side.South)
        .Monument(new DestroyableIntent { Anchor = new Pt(-16, 0, -26), Style = "pillar-1", Materials = "obsidian" });

    private static readonly BlocksRecipe Arrow = new() { Parts = [new StatedPart("tip", [[0, 0, 0, Blocks.Wool, 0]]), new StatedPart("shaft", [[0, 1, 0, Blocks.Planks, 0], [0, 2, 0, Blocks.Planks, 0]])] };

    private static readonly BlocksRecipe Mat = new() { Parts = [new StatedPart("mat", [[0, 0, 0, Blocks.Planks, 0], [1, 0, 0, Blocks.Planks, 0], [1, 1, 0, Blocks.Planks, 0]])] };

    private static ObjectPiece Own(string word, BlocksRecipe recipe, string id = "own") => (ObjectPiece)RecipedPiece.Of(PieceKinds.Object, recipe) with { Id = id, For = word };

    private static MapExportResult Export(params PlacedPiece[] placements) => Export(new DressingDoc { Pieces = [.. placements], Recipes = [] });

    private static MapExportResult Export(DressingDoc dressing)
    {
        var board = Board();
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
        var copied = StandardForms.All.Select((form, index) => Own(form.For, (BlocksRecipe)form.Recipe, $"copy-{index}") with { PaintKey = "tint" });

        var result = Export(new DressingDoc { Pieces = [.. copied], Recipes = [], Paints = new Dictionary<string, IReadOnlyList<PaintRuleJson>> { ["tint"] = StandardForms.All[0].Paint } });
        var standard = Export();

        foreach (var kind in new[] { PieceKinds.Marker, PieceKinds.SpawnPoint })
            await Assert.That(BlocksOf(result, kind)).IsEquivalentTo(BlocksOf(standard, kind));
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
