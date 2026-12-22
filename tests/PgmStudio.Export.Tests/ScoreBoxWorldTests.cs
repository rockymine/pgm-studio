using PgmStudio.Build.Builder;
using System.Text.Json;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;

using PgmStudio.Tests;

namespace PgmStudio.Export.Tests;

/// <summary>
/// A score box is walked into, so every block of every box — the authored one and its images under the board's
/// symmetry — is air in the world built, and the map names each box the world cleared.
/// </summary>
public sealed class ScoreBoxWorldTests
{
    private static readonly TestBoard Board = new TestBoard(name: "Box Probe").Land(-20, -20, 0, 0, 12);

    private static readonly string Field = Board.Layout().ToJson();

    private static readonly MapIntent Probe = Board.Intent();

    // Sunk into the field, so the ground under the surface is what it has to clear.
    private static readonly BlockCuboid Sunk = BlockCuboid.FromLast(10, 9, -2, 13, 13, 1);

    private static BuiltWorld Build()
    {
        var team = Probe.Teams![0].Id;
        return WorldBuilder.Build(Field,
            Probe with { ScoreBoxes = [new ScoreBoxIntent { Team = team, Box = Sunk }] });
    }

    [Test]
    public async Task Every_box_and_its_image_is_air()
    {
        var built = Build();
        var boxes = built.Intent.ScoreBoxes!;

        await Assert.That(boxes.Count).IsEqualTo(2).Because("rot_180 gives the other team the box's image");
        await Assert.That(boxes.Select(box => box.Team).Distinct().Count()).IsEqualTo(2);
        foreach (var box in boxes.Select(score => score.Box))
            for (var x = box.MinX; x < box.MaxX; x++)
            for (var z = box.MinZ; z < box.MaxZ; z++)
            for (var y = box.MinY; y < box.MaxY; y++)
                await Assert.That(built.World.GetBlock(x, y, z).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task The_map_names_every_box_the_world_cleared()
    {
        var built = Build();
        var doc = new Dictionary<string, object?>();
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        var map = MapParser.ParseXmlString(XmlWriter.ToXml(Deserializer.FromDict(doc)));

        await Assert.That(map.Score!.Boxes.Count).IsEqualTo(2).Because("the map fans nothing the world did not");
    }
}
