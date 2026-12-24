using PgmStudio.Build.Reading;
using System.Text.Json;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Painting;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>A shape of one material paints the courses it adds, and the ground under it keeps its own paint.</summary>
public sealed class ShapeMaterialCoursesTests
{
    private const int Planks = 5;
    private const int Bricks = 45;
    private const int Glass = 20;
    private const int Clay = 172;
    private const int Stone = 1;
    private const int GroundTop = 10;

    private static JsonElement Solid(int id) => JsonSerializer.Deserialize<JsonElement>($$"""{"kind":"solid","id":{{id}}}""");

    private static SketchShape Box(string id, double floor, double height, int material, (double From, double To) x) => new()
    {
        Id = id, Type = "box", Operation = "add", MinX = x.From, MaxX = x.To, MinZ = 10, MaxZ = 14,
        Floor = floor, Height = height, Material = Solid(material),
    };

    private static SketchShape Standing(string? mode, double height) => new()
    {
        Id = "standing", Type = "rectangle", Operation = "add", MinX = 10, MaxX = 14, MinZ = 10, MaxZ = 14,
        HeightMode = mode, Height = height, Material = Solid(Planks),
    };

    private static VoxelWorld Built(params SketchShape[] shapes)
    {
        List<SketchShape> all =
        [
            new() { Id = "land", Type = "rectangle", Operation = "add", MinX = 2, MaxX = 30, MinZ = 2, MaxZ = 30, Height = GroundTop, Theme = "clay" },
            .. shapes,
        ];
        var layout = new SketchLayout
        {
            Themes = new() { ["clay"] = JsonSerializer.Deserialize<JsonElement>(TerrainThemeJson.Serialize(new TerrainTheme { Surface = new BucketSetting(new SolidMaterial(Clay), Depth: 1) })) },
            Symmetry = new Fold(FoldMode.Rot180, 0, 0),
            Layers = [SketchLayer.Ground(all, [new SketchGroup { Id = "all", Mirrors = false, ShapeIds = [.. all.Select(shape => shape.Id)] }])],
        };
        return WorldBuilder.Build(layout.ToJson(), new MapIntent()).World;
    }

    private static int[] Column(VoxelWorld world, int x, int z, int from, int to) =>
        [.. Enumerable.Range(from, to - from + 1).Select(y => world.GetBlock(x, y, z).Id)];

    [Test]
    [Arguments(HeightModes.Drape)]
    [Arguments(HeightModes.Raise)]
    public async Task A_shape_over_the_ground_paints_the_courses_it_adds(string mode)
    {
        var world = Built(Standing(mode, 2));
        await Assert.That(Column(world, 12, 12, GroundTop - 3, GroundTop + 2)).IsEquivalentTo(
            new[] { Stone, Stone, Stone, Planks, Planks, 0 }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_shape_sunk_into_the_ground_paints_its_top_course()
    {
        var world = Built(Standing(HeightModes.Sink, 3));
        await Assert.That(Column(world, 12, 12, GroundTop - 6, GroundTop - 3)).IsEquivalentTo(
            new[] { Stone, Stone, Planks, 0 }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task An_override_paints_its_whole_column()
    {
        var plinth = Standing(HeightModes.Level, GroundTop + 2);
        plinth.Override = true;
        var world = Built(plinth);
        await Assert.That(Column(world, 12, 12, 1, GroundTop + 1).Distinct()).IsEquivalentTo(new[] { Planks });
    }

    [Test]
    public async Task A_solid_that_stands_on_another_leaves_it_its_material()
    {
        var world = Built(Box("pillar", GroundTop, 3, Bricks, (10, 12)), Box("lintel", GroundTop + 3, 1, Glass, (10, 14)));
        await Assert.That(Column(world, 11, 12, GroundTop - 2, GroundTop + 4)).IsEquivalentTo(
            new[] { Stone, Stone, Bricks, Bricks, Bricks, Glass, 0 }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_ground_under_a_free_solid_is_painted_as_open_ground()
    {
        var beside = Built(Box("lintel", GroundTop + 3, 1, Glass, (10, 14)));
        await Assert.That(beside.GetBlock(12, GroundTop - 1, 12).Id).IsEqualTo(Clay);
        await Assert.That(beside.GetBlock(12, GroundTop + 3, 12).Id).IsEqualTo(Glass);
    }
}
