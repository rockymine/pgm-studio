using PgmStudio.Build.Builder;
using System.Text.Json;
using PgmStudio.Geom;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;

namespace PgmStudio.Export.Tests;

/// <summary>A board both teams spawn on, painted with the colour of a team.</summary>
public sealed class TeamTintWorldTests
{
    private static TerrainTheme Tinted => TerrainTheme.Default with
    {
        Surface = new BucketSetting(new TeamTintedMaterial(Blocks.StainedClay, new SolidMaterial(Blocks.Grass)), 1),
    };

    private static string Board(TerrainTheme theme, params SketchShape[] shapes) => new SketchLayout
    {
        Layers = [SketchLayer.Ground([.. shapes], [])],
        Themes = new Dictionary<string, JsonElement>
        {
            ["map"] = JsonSerializer.Deserialize<JsonElement>(TerrainThemeJson.Serialize(theme)),
        },
        MapTheme = "map",
    }.ToJson();

    private static SketchShape Slab(string id, int minX, int maxX) => new()
    {
        Id = id, Type = "rectangle", Operation = "add",
        MinX = minX, MinZ = -30, MaxX = maxX, MaxZ = 30, Height = 4,
    };

    private static MapIntent TwoTeams => new()
    {
        Symmetry = new Fold(FoldMode.Rot180),
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent { Team = "red", Point = new Pt(-25, 4, 0), Yaw = 0 },
            new SpawnIntent { Team = "blue", Point = new Pt(25, 4, 0), Yaw = 180 },
        ],
        Wools = [],
        Observer = new ObserverIntent { Point = new Pt(0, 30, 0), Yaw = 0 },
        Meta = new MetaIntent { Name = "Tint", Authors = [] },
    };

    [Test]
    public async Task A_tint_over_one_island_both_teams_enter_colours_each_half_for_its_team()
    {
        var built = WorldBuilder.Build(Board(Tinted, Slab("a", -40, 40)), TwoTeams);

        await Assert.That(built.World.GetBlock(-30, 3, 0).Data).IsEqualTo((byte)14);
        await Assert.That(built.World.GetBlock(29, 3, -1).Data).IsEqualTo((byte)11);
    }

    [Test]
    public async Task A_paint_rule_with_a_tint_colours_each_half_of_shared_ground_for_its_team()
    {
        var layout = SketchLayout.Parse(Board(TerrainTheme.Default, Slab("a", -40, 40)));
        layout!.Paint = [new PaintRuleJson
        {
            Id = "tint",
            Material = JsonSerializer.SerializeToElement<TerrainMaterial>(new TeamTintedMaterial(Blocks.StainedClay, new SolidMaterial(Blocks.Grass)), TerrainThemeJson.Options),
        }];

        var built = WorldBuilder.Build(layout.ToJson(), TwoTeams);

        await Assert.That(built.World.GetBlock(-30, 3, 0).Data).IsEqualTo((byte)14);
        await Assert.That(built.World.GetBlock(29, 3, -1).Data).IsEqualTo((byte)11);
    }
}
