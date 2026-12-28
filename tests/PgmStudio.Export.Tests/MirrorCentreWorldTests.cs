using PgmStudio.Build.Place;
using PgmStudio.World;
using PgmStudio.Build.Builder;
using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Export;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

using PgmStudio.Tests;

namespace PgmStudio.Export.Tests;

/// <summary>
/// Where a goal's two orbit images land relative to the ground they stand on. A board whose extent is even
/// turns about a <b>cell boundary</b>, so the image of block <c>x</c> is <c>-1-x</c> and a pair of images
/// straddles that boundary. Reflecting the anchor as a position instead puts the pair one block apart from
/// its own mirror — the terrain keeps the boundary and the stamp does not, which is a goal a block off the
/// ground it is measured against and invisible to every test that only counts blocks.
/// </summary>
public sealed class MirrorCentreWorldTests
{
    private static readonly Pt Anchor = new(15, 12, 0);

    private static BuiltWorld Build(TestBoard board) => WorldBuilder.Build(board.Layout().ToJson(), board.Intent());

    private static TestBoard Destroyables =>
        new TestBoard(name: "Mirror Probe").Land(5, -10, 25, 10, 12).Monument(new DestroyableIntent { Anchor = Anchor });

    private static TestBoard Cores =>
        new TestBoard(name: "Mirror Probe").Land(5, -10, 25, 10, 12).Core(new CoreIntent { Anchor = Anchor });

    /// <summary>Two inclusive spans are images of each other about the boundary at 0 when each one's low end
    /// pairs with the other's high end — <c>a.min + b.max == -1</c> both ways round.</summary>
    private static bool Mirrored(int aMin, int aMax, int bMin, int bMax)
        => aMin + bMax == -1 && aMax + bMin == -1;

    [Test]
    public async Task Two_destroyables_straddle_the_boundary_the_board_turns_about()
    {
        var built = Build(Destroyables);
        var goals = built.Intent.Destroyables!;
        await Assert.That(goals.Count).IsEqualTo(2);

        var (first, second) = (built.Standing.BoxOf(goals[0])!.Value, built.Standing.BoxOf(goals[1])!.Value);
        await Assert.That(Mirrored(first.MinX, first.LastX, second.MinX, second.LastX)).IsTrue();
        await Assert.That(Mirrored(first.MinZ, first.LastZ, second.MinZ, second.LastZ)).IsTrue();
    }

    [Test]
    public async Task Two_cores_straddle_the_boundary_the_board_turns_about()
    {
        var built = Build(Cores);
        var goals = built.Intent.Cores!;
        await Assert.That(goals.Count).IsEqualTo(2);

        var (first, second) = (built.Standing.BoxOf(goals[0])!.Value, built.Standing.BoxOf(goals[1])!.Value);
        await Assert.That(Mirrored(first.MinX, first.LastX, second.MinX, second.LastX)).IsTrue();
        await Assert.That(Mirrored(first.MinZ, first.LastZ, second.MinZ, second.LastZ)).IsTrue();
    }

    [Test]
    public async Task The_blocks_a_goal_stamps_stand_at_the_image_of_the_other_goal_s()
    {
        // The boxes agreeing is not the same claim as the world agreeing, so this reads the built voxels:
        // every column one goal occupies must be occupied, to the same heights, at its mirror.
        var built = Build(Destroyables);
        var goals = built.Intent.Destroyables!;
        var box = built.Standing.BoxOf(goals[0])!.Value;

        var columns = WorldColumns.Of(built.World)
            .ToDictionary(column => (column.X, column.Z), column => column.Runs);

        var compared = 0;
        for (var z = box.MinZ; z < box.MaxZ; z++)
        for (var x = box.MinX; x < box.MaxX; x++)
        {
            var here = columns.GetValueOrDefault((x, z));
            var image = columns.GetValueOrDefault((-1 - x, -1 - z));
            await Assert.That(image).IsNotNull();
            await Assert.That(image!.Select(run => (run.YTopCourse, run.YBottom)))
                        .IsEquivalentTo(here!.Select(run => (run.YTopCourse, run.YBottom)));
            compared++;
        }

        await Assert.That(compared).IsGreaterThan(0);
    }

    /// <summary>A board with a wool room, an even sized monument and a core.</summary>
    private static TestBoard Furnished(string mirror, double centreX, double centreZ, Rectangle room) =>
        new TestBoard(mirror, "Mirror Probe", centreX: centreX, centreZ: centreZ)
            .Land(20, 4, 70, 40, 12)
            .Wool(room, new Pt((room.MinX + room.MaxX) / 2, 12, (room.MinZ + room.MaxZ) / 2), Side.North)
            .Monument(new DestroyableIntent { Name = "Monument", Style = "cube-4", Materials = "obsidian", Anchor = new Pt(48, 12, 14), Height = new Height.Area(4) })
            .Core(new CoreIntent { Anchor = new Pt(60, 12, 30), Lava = 3, LavaHeight = 3, Height = new Height.Area(6), Leak = 9 });

    [Test]
    [Arguments("rot_180", 0, 0)]
    [Arguments("rot_180", 0.5, 0.5)]
    [Arguments("rot_180", 0, 0.5)]
    [Arguments("mirror_x", 0, 0)]
    [Arguments("mirror_x", 0, 0.5)]
    [Arguments("mirror_z", 0.5, 0.5)]
    [Arguments("mirror_z", 0, 0.5)]
    [Arguments("mirror_d1", 0, 0)]
    [Arguments("mirror_d1", 0.5, 0.5)]
    [Arguments("mirror_d2", 0, 0)]
    [Arguments("mirror_d2", 0.5, 0.5)]
    [Arguments("rot_90", 0, 0)]
    [Arguments("rot_90", 0.5, 0.5)]
    public async Task Every_block_a_copy_stands_on_is_the_block_of_its_original(string mirror, double centreX, double centreZ) =>
        await CopiesMatch(Furnished(mirror, centreX, centreZ, new Rectangle(24, 8, 40, 20)), mirror,
            SeedFolder.House("spruce-roofed-stone-cottage"), new AuthoredWing([[44, 26], [50, 35]]));

    [Test]
    [Arguments("rot_90", null)]
    [Arguments("rot_90", Side.West)]
    [Arguments("mirror_d1", null)]
    [Arguments("mirror_d1", Side.West)]
    [Arguments("mirror_d2", null)]
    [Arguments("mirror_d2", Side.West)]
    public async Task A_square_house_turns_its_roof_and_its_porch_with_its_copy(string mirror, Side? porch)
    {
        var cottage = SeedFolder.House("spruce-roofed-stone-cottage");
        var style = porch is null ? cottage : cottage with { Porch = new PorchStyle { Edge = porch } };
        await CopiesMatch(Furnished(mirror, 0, 0, new Rectangle(24, 8, 38, 22)), mirror, style, new AuthoredWing([[44, 26], [50, 32]]));
    }

    private const string HayFloor = """
        { "paint": [{ "id": "surface", "material": { "kind": "solid", "id": 170, "data": 4 }, "masks": [{ "kind": "depth", "to": 1 }] }] }
        """;

    /// <summary>An object holding a door with its hinge right, a vine on one side, a lever, a trapdoor, a rail and a bed's head.</summary>
    private const string Furniture = """
        { "id": "furniture", "kind": "recipe", "x": 30, "z": 26, "style": "furniture" }
        """;

    private const string FurnitureStyle = """
        { "kind": "recipe", "label": "object", "parts": [{ "name": "body", "blocks": [
            [-4, 0, 0, 1, 0], [-4, 1, 0, 64, 1], [-4, 2, 0, 64, 9],
            [-2, 0, 0, 1, 0], [-2, 1, 0, 1, 0], [-1, 1, 0, 106, 2],
            [0, 0, 0, 96, 6], [1, 0, 0, 1, 0], [1, 1, 0, 69, 5], [3, 0, 0, 1, 0], [3, 1, 0, 66, 6], [5, 0, 0, 1, 0], [5, 1, 0, 26, 9] ] }] }
        """;

    private const string QuartzRoad = """
        { "id": "road", "label": "path", "outline": { "type": "polyline", "vertices": [[44, 38], [66, 38]], "radius": 1 },
          "material": { "kind": "solid", "id": 155, "data": 3 } }
        """;

    private const string PumpkinPond = """
        { "id": "pond", "kind": "fluid", "shape": "pool", "outline":{"type":"polygon","vertices":[[56, 8], [62, 8], [62, 13], [56, 13]]},
          "shallows": 3, "depth": 2 }
        """;

    private const string PumpkinShore = """
        { "id": "shore", "material": { "kind": "solid", "id": 86, "data": 0 },
          "masks": [{ "kind": "depth", "to": 1 }, { "kind": "blocks", "blocks": ["water"], "of": "pond", "side": "around", "within": 2 }] }
        """;

    private const string PumpkinPaint = """
        [{ "id": "wall", "masks": [{ "kind": "blocks", "parts": ["wall"] }], "material": { "kind": "solid", "id": 86, "data": 1 } }]
        """;

    [Test]
    [Arguments("rot_90")]
    [Arguments("rot_180")]
    [Arguments("mirror_x")]
    [Arguments("mirror_z")]
    [Arguments("mirror_d1")]
    [Arguments("mirror_d2")]
    public async Task Every_block_with_a_direction_is_turned_on_the_copy(string mirror)
    {
        var cottage = SeedFolder.House("spruce-roofed-stone-cottage");
        var windows = new WindowStyle { Form = WindowForm.Pane, Sill = 1, Width = 1, Height = 1, Spacing = 1 };
        var house = cottage with { Storeys = [.. cottage.Storeys.Select(storey => storey with { Windows = windows })] };
        var world = await CopiesMatch(Furnished(mirror, 0, 0, new Rectangle(24, 8, 40, 20)), mirror, house, new AuthoredWing([[44, 26], [50, 35]]), PumpkinPaint,
            layout =>
            {
                layout.Themes = new() { ["hay"] = JsonSerializer.Deserialize<JsonElement>(HayFloor) };
                layout.MapTheme = "hay";
                layout.Paint = [.. new[] { PumpkinShore, QuartzRoad }.Select(rule => JsonSerializer.Deserialize<PaintRuleJson>(rule, SketchLayout.Json)!)];
                var dressing = JsonNode.Parse(layout.Dressing!.Value.GetRawText())!;
                foreach (var prop in new[] { Furniture, PumpkinPond }) dressing["props"]!.AsArray().Add(JsonNode.Parse(prop));
                dressing["styles"]!["furniture"] = JsonNode.Parse(FurnitureStyle);
                layout.Dressing = JsonSerializer.SerializeToElement(dressing);
            });

        var found = new HashSet<int>();
        for (var x = 20; x < 70; x++)
        for (var z = 4; z < 40; z++)
        for (var y = 0; y < 64; y++)
            found.Add(world.GetBlock(x, y, z).Id);
        await Assert.That(new[] { 26, 64, 66, 69, 86, 96, 106, 155, 170 }.Except(found)).IsEmpty();
    }

    private static async Task<VoxelWorld> CopiesMatch(
        TestBoard board, string mirror, HouseStyle house, AuthoredWing wing, string paint = "[]", Action<SketchLayout>? furnish = null)
    {
        var layout = board.Layout();
        layout.RoomStyles = new SketchRoomStyles { Wool = JsonSerializer.SerializeToElement(JsonNode.Parse($"{{\"style\":{HouseStyleJson.Serialize(house)},\"paint\":{paint}}}")) };
        layout.Dressing = JsonSerializer.SerializeToElement(JsonNode.Parse(DressingJson.Serialize(new DressingDoc
        {
            Props = [new HouseProp { Id = "hut", Seed = 5, Style = house, Paint = JsonSerializer.Deserialize<List<PaintRuleJson>>(paint)!, Wings = [wing] }],
        })));
        furnish?.Invoke(layout);
        var built = WorldBuilder.Build(layout.ToJson(), board.Intent());
        await Assert.That(built.Provenance.Pieces.Count(piece => piece is { Id.Kind: PieceKinds.House, Use: null })).IsEqualTo(FoldModes.Asked(mirror).Order());
        var world = built.World;
        var fold = layout.Fold();

        var laid = 0;
        var strayed = new List<string>();
        for (var x = 20; x < 70; x++)
        for (var z = 4; z < 40; z++)
        for (var y = 0; y < 64; y++)
        {
            var (id, data) = world.GetBlock(x, y, z);
            if (id != 0) laid++;
            for (var k = 1; k < fold.Order; k++)
            {
                var (imageX, imageZ) = fold.ImageCell(x, z, k);
                var (image, imageData) = world.GetBlock(imageX, y, imageZ);
                if ((imageX, imageZ) == (x, z)) continue;
                var turned = BlockGeometry.Turned(id, data, fold.ImageTurn(k));
                if (image != id || turned != data && turned != imageData)
                    strayed.Add($"({x}, {y}, {z}) {id}:{data} against ({imageX}, {y}, {imageZ}) {image}:{imageData}");
            }
        }

        await Assert.That(laid).IsGreaterThan(0);
        await Assert.That(strayed).IsEmpty();
        return world;
    }
}
