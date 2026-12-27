using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>Paint rules along a line, on a plateau whose ground a test states only as its tops.</summary>
internal static class PaintedRoads
{
    /// <summary>Gravel along a line, marked as a path where <paramref name="label"/> stands.</summary>
    public static PaintRule Road(string id, double[][] points, double radius = 2, string? label = PaintLabels.Path)
    {
        var drawn = Centreline.Of(points);
        var line = Shape.Line([.. drawn.Select(point => Column.Holding(point[0], point[1]))], radius);
        var ground = Columns.Of(Shape.Line(drawn, radius).Cells());
        return new PaintRule(new SolidMaterial(Blocks.Gravel), [new CellsMask(ground.ToHashSet())], id)
            { Outlined = true, Label = label, Areas = [new PaintedArea(ground, line)] };
    }

    /// <summary>Lays the rules and places the props on ground the record holds from its first course.</summary>
    public static DressingPlacement Decorate(VoxelWorld world, DressingContext context, IReadOnlyList<PaintRule> rules, WorldProvenance? record = null) =>
        Decorator.Decorate(world, context, (record ?? new WorldProvenance()).Grounded(context.SurfaceTop), rules);
}
