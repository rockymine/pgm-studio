using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using fNbt;

namespace PgmStudio.Build.Recipes.Pads;

/// <summary>What a pad is laid from, at a spawn point or a spawner.</summary>
public static class PadRecipe
{
    /// <summary>A pad of one course, in its material or else in wool of its colour.</summary>
    public static Stamp Build(PadSettings pad, BlockState? material) =>
        pad.Form is { } form ? form.Build(StampParts.Pad, top: 0)
            : StandardForms.Laid(StandardForms.Pad(pad.Size), pad.Color is { } color ? TeamColours.Dyed(Blocks.Wool, color) : null, material);
}
