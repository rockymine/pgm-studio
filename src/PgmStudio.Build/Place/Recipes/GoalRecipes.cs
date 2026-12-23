using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build;

/// <summary>What the goals of a match are built of: monuments, cores, control points, and what is laid with them.</summary>
public static class GoalRecipes
{
    /// <summary>The most courses a control point's skirt follows falling ground down.</summary>
    public const int MaxSkirt = 8;

    /// <summary>The edge of a goal marker, in blocks.</summary>
    public const int MarkerSize = 3;

    /// <summary>The edge of the plate under a goal, in blocks.</summary>
    public const int PlateSize = 5;

    /// <summary>How many courses of ground lie over the plate under a goal.</summary>
    public const int PlateDepth = 3;

    /// <summary>A monument: its box of <paramref name="material"/> round the bedrock centre it has.</summary>
    public static Stamp Destroyable(DestroyableIntent goal, BlockState? material)
    {
        var box = ObjectiveFootprint.Centred(0, 0, goal.Extent.Width, goal.Extent.Depth).Box(0, goal.Extent.Height - 1);
        var centre = goal.BedrockCore is { } bedrock && bedrock.Within(box.Size) ? box.Centred(bedrock) : (BlockCuboid?)null;
        return new Stamp([
            StampPart.Of(StampParts.Body, box.Blocks().Where(at => centre?.Contains(at.X, at.Y, at.Z) != true), material!.Value),
            StampPart.Of(StampParts.Core, centre?.Blocks() ?? [], Blocks.Bedrock),
        ]);
    }

    /// <summary>A core: an obsidian casing round lava, open over it where the core states so.</summary>
    public static Stamp Core(CoreIntent core)
    {
        var box = ObjectiveFootprint.Centred(0, 0, core.Size, core.Size).Box(0, core.Height - 1);
        var lava = box.Expand(-core.Shell);
        if (core.OpenTop) lava = lava with { MaxY = box.MaxY };
        var inside = lava.Size.IsSolid;
        return new Stamp([
            StampPart.Of(StampParts.Casing, box.Blocks().Where(at => !inside || !lava.Contains(at.X, at.Y, at.Z)), Blocks.Obsidian),
            StampPart.Of(StampParts.Lava, inside ? lava.Blocks() : [], Blocks.StationaryLava),
        ]);
    }

    /// <summary>A control point's level clay pad, square or round, and the air a player captures it in.</summary>
    public static Stamp ControlPoint(ControlPointIntent point)
    {
        var square = ObjectiveFootprint.Centred(0, 0, point.PadSize, point.PadSize);
        var pad = square.Cells().Select(cell => (Column)cell).Where(cell => point.Shape != ControlPointShapes.Disc
            || Disc.Holds(square.Width / 2.0, cell.Centre[0] - square.CenterX, cell.Centre[1] - square.CenterZ)).ToList();
        return new Stamp([
            StampPart.Of(StampParts.Pad, pad.Select(cell => (cell.X, 0, cell.Z)), TeamColours.Dyed(Blocks.StainedClay, ObjectiveDefaults.ControlPointColor)),
            StampPart.Of(StampParts.Air, pad.SelectMany(cell => Enumerable.Range(1, ObjectiveDefaults.ControlPointCaptureHeight - 1).Select(y => (cell.X, y, cell.Z))), Blocks.Air),
        ]);
    }

    /// <summary>The clay under a control point's pad, <c>Fall</c> courses in each of its columns and at most <see cref="MaxSkirt"/>.</summary>
    public static Stamp Skirt(IEnumerable<(Column At, int Fall)> columns) =>
        new([StampPart.Of(StampParts.Skirt, columns.SelectMany(column => Enumerable.Range(1, Math.Clamp(column.Fall, 0, MaxSkirt)).Select(y => (column.At.X, -y, column.At.Z))),
            TeamColours.Dyed(Blocks.StainedClay, ObjectiveDefaults.ControlPointColor))]);

    /// <summary>A goal's marker in the sky, a cube of wool.</summary>
    public static Stamp Marker(MarkerSettings marker) =>
        new([StampPart.Of(StampParts.Marker, ObjectiveFootprint.Centred(0, 0, MarkerSize, MarkerSize).Box(0, MarkerSize - 1).Blocks(), TeamColours.Dyed(Blocks.Wool, marker.Color))]);

    /// <summary>The bedrock plate buried under a goal.</summary>
    public static Stamp Plate() => new([StampPart.Of(StampParts.Plate, ObjectiveFootprint.Centred(0, 0, PlateSize, PlateSize).Box(0, 0).Blocks(), Blocks.Bedrock)]);

    /// <summary>The columns and the course of the plate under a goal over <paramref name="at"/>, its ground open from <paramref name="groundTop"/> up.</summary>
    public static BlockCuboid PlateUnder(Column at, int groundTop) =>
        ObjectiveFootprint.Centred(at.X, at.Z, PlateSize, PlateSize).Box(groundTop - 1 - PlateDepth, groundTop - 1 - PlateDepth);
}
