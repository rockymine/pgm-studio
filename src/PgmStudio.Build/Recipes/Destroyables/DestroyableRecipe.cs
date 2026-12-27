using PgmStudio.Build.Place;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Destroyables;

/// <summary>What a monument is laid from.</summary>
public static class DestroyableRecipe
{
    /// <summary>A monument: its box of <paramref name="material"/> round the bedrock centre it has, over a plate where it floats.</summary>
    public static Stamp Build(DestroyableSettings goal, BlockState material)
    {
        var box = ObjectiveFootprint.Centred(0, 0, goal.Size.Width, goal.Size.Depth).Box(0, goal.Size.Height - 1);
        var centre = goal.Core is { } bedrock && bedrock.Within(box.Size) ? box.Centred(bedrock) : (BlockCuboid?)null;
        return new Stamp([
            StampPart.Of(StampParts.Body, box.Blocks().Where(at => centre?.Contains(at.X, at.Y, at.Z) != true), material),
            StampPart.Of(StampParts.Core, centre?.Blocks() ?? [], Blocks.Bedrock),
            .. goal.Over is { } over ? [Plate(ObjectiveFootprint.PlateUnder(default, -over).MinY)] : Array.Empty<StampPart>(),
        ]);
    }

    /// <summary>The bedrock plate buried under a goal, on course <paramref name="y"/> of its stamp.</summary>
    public static StampPart Plate(int y) =>
        StampPart.Of(StampParts.Plate, ObjectiveFootprint.Centred(0, 0, ObjectiveFootprint.PlateSize, ObjectiveFootprint.PlateSize).Box(y, y).Blocks(), Blocks.Bedrock);
}
