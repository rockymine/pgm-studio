using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Destroyables;

/// <summary>What a monument is laid from.</summary>
public static class DestroyableRecipe
{
    /// <summary>A monument: the parts of its recipe as they are stated, over a plate where it floats.</summary>
    public static Stamp Build(DestroyableSettings goal) => new([
        .. goal.Parts.Select(part => StatedRecipe.Part(part.Name, StatedRecipe.Laid(part.Cells))),
        .. goal.Over is { } over ? [Plate(ObjectiveFootprint.PlateUnder(default, -over).MinY)] : Array.Empty<StampPart>(),
    ]);

    /// <summary>The bedrock plate buried under a goal, on course <paramref name="y"/> of its stamp.</summary>
    public static StampPart Plate(int y) =>
        StampPart.Of(StampParts.Plate, ObjectiveFootprint.Centred(0, 0, ObjectiveFootprint.PlateSize, ObjectiveFootprint.PlateSize).Box(y, y).Blocks(), Blocks.Bedrock);
}
