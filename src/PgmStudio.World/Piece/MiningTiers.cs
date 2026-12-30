using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.World;

/// <summary>The weakest pickaxe that drops a goal material as an item, as the block list states it.</summary>
public static class MiningTiers
{
    /// <summary>Pickaxe tiers, weakest first: the index is the mining level.</summary>
    public static readonly string[] Order = ["wood", "stone", "iron", "diamond"];

    /// <summary>Where a tier sits in <see cref="Order"/>, or -1 for a word that names none.</summary>
    public static int Rank(string tier) => Array.IndexOf(Order, tier.Trim().ToLowerInvariant());

    /// <summary>The stronger of two tiers.</summary>
    public static string Higher(string a, string b) => Rank(a) >= Rank(b) ? a : b;

    /// <summary>The hardest tier any pattern of a material match needs, or null where no pickaxe is asked.</summary>
    public static string? Required(string materials)
    {
        string? hardest = null;
        foreach (var (id, _) in Blocks.Matching(materials))
        {
            if (Blocks.DiggingOf(id) is not { Tool: ToolKind.Pickaxe, DropsFrom: { } asked }) continue;
            var tier = Order[Dig.MiningLevel(asked)];
            hardest = hardest is null ? tier : Higher(hardest, tier);
        }
        return hardest;
    }

    /// <summary>The tier a pickaxe item (as <c>diamond pickaxe</c>) mines at, or null for any other item.</summary>
    public static string? TierOfPickaxe(string itemMaterial) =>
        Dig.ToolOf(itemMaterial) is { Kind: ToolKind.Pickaxe } tool ? Order[Dig.MiningLevel(tool.Tier)] : null;
}
