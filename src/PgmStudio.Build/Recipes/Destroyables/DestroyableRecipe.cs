using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Destroyables;

/// <summary>What a monument is laid from.</summary>
public static class DestroyableRecipe
{
    /// <summary>A monument: its recipe's bedrock as core, the rest as body, a plate where it floats.</summary>
    public static Stamp Build(DestroyableSettings goal)
    {
        var cells = goal.Parts.SelectMany(part => part.Cells).ToList();
        var bedrock = cells.ToLookup(cell => cell.Id == Blocks.Bedrock);
        var stands = goal.Parts.SelectMany(part => part.Stands ?? []).ToList();
        return new([
            .. new[] { (Name: StampParts.Body, Held: bedrock[false]), (Name: StampParts.Core, Held: bedrock[true]) }
                .Where(part => part.Held.Any()).Select(part => StatedRecipe.Part(part.Name, StatedRecipe.Laid(part.Held), goal.Parts.SelectMany(stated => stated.Contents ?? []),
                    bedrock[false].Any() == (part.Name == StampParts.Body) ? stands : null)),
            .. goal.Over is { } over ? [Plate(ObjectiveFootprint.PlateUnder(default, -over).MinY)] : Array.Empty<StampPart>(),
        ]);
    }

    /// <summary>The bedrock plate buried under a goal, on course <paramref name="y"/> of its stamp.</summary>
    public static StampPart Plate(int y) =>
        StampPart.Of(StampParts.Plate, ObjectiveFootprint.Centred(0, 0, ObjectiveFootprint.PlateSize, ObjectiveFootprint.PlateSize).Box(y, y).Blocks(), Blocks.Bedrock);
}
