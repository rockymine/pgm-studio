using PgmStudio.World;
using PgmStudio.Build.Builder;
using System.Text.Json;
using PgmStudio.Geom;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Tests;

namespace PgmStudio.Export.Tests;

/// <summary>A board both teams spawn on, painted with the colour of a team.</summary>
public sealed class TeamTintWorldTests
{
    private static SampleTheme Tinted => SampleTheme.Stone with
    {
        Surface = new Cap(new TeamTintedMaterial(Blocks.StainedClay, new SolidMaterial(Blocks.Grass)), 1),
    };

    private static string Board(SampleTheme theme, params SketchShape[] shapes) => new SketchLayout
    {
        Layers = [SketchLayer.Ground([.. shapes], [])],
        Themes = new Dictionary<string, JsonElement>
        {
            ["map"] = theme.Element,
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
            new SpawnIntent { Team = "red", X = -25, Z = 0, Height = new Height.Absolute(4), Turn = 0 },
            new SpawnIntent { Team = "blue", X = 25, Z = 0, Height = new Height.Absolute(4), Turn = 180 },
        ],
        Wools = [],
        Observer = new ObserverIntent { X = 0, Z = 0, Height = new Height.Absolute(30), Turn = 0 },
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
        var layout = SketchLayout.Parse(Board(SampleTheme.Stone, Slab("a", -40, 40)));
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
