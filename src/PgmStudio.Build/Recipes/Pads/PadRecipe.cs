using PgmStudio.Build.Place;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using fNbt;

namespace PgmStudio.Build.Recipes.Pads;

/// <summary>What a pad is laid from, at a spawn point or a spawner.</summary>
public static class PadRecipe
{
    /// <summary>A pad of one course, in its material or else in wool of its colour.</summary>
    public static Stamp Build(PadSettings pad, BlockState? material) =>
        pad.Form is { } form ? form.Build(StampParts.Pad, top: 0) : new([PadOf(StampParts.Pad, pad.Size, material ?? TeamColours.Dyed(Blocks.Wool, pad.Color!))]);

    /// <summary>One course of <paramref name="block"/>, <paramref name="size"/> blocks square, as the part <paramref name="name"/>.</summary>
    public static StampPart PadOf(string name, int size, BlockState block) =>
        StampPart.Of(name, ObjectiveFootprint.Centred(0, 0, size, size).Box(0, 0).Blocks(), block);
}
