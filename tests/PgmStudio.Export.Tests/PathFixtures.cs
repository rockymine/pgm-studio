using System.Text.Json;
using PgmStudio.Build.Reading;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

internal static class PathFixtures
{
    /// <summary>A paint rule marked as a path, straight between two points.</summary>
    public static SketchPaintRuleJson Road(double[] from, double[] to, double radius, int block = Blocks.Gravel) => new SketchPaintRuleJson
    {
        Id = "road", Label = PaintLabels.Path, Material = JsonSerializer.SerializeToElement(new { kind = "solid", id = block }),
        Outline = new PaintOutlineJson { Type = OutlineKinds.Polyline, Vertices = [from, to], Radius = radius },
    };
}
