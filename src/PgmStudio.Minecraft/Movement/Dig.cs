using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Movement;

/// <summary>A tool a player holds: its kind, and its tier where it has one.</summary>
public readonly record struct Tool(ToolKind Kind, ToolTier Tier = ToolTier.Wood);

/// <summary>How long a 1.8 player takes to break a block.</summary>
public static class Dig
{
    private const int TicksASecond = 20;

    /// <summary>The tool an item material names, as <c>iron_pickaxe</c>, or null for any other item.</summary>
    public static Tool? ToolOf(string material)
    {
        var words = material.Split(':')[0].Trim().ToLowerInvariant().Split(['_', ' '], StringSplitOptions.RemoveEmptyEntries);
        if (words is ["shears"]) return new Tool(ToolKind.Shears);
        if (words is not [var made, var held]) return null;
        ToolTier? tier = made switch
        {
            "wood" or "wooden" => ToolTier.Wood,
            "stone" => ToolTier.Stone,
            "iron" => ToolTier.Iron,
            "diamond" => ToolTier.Diamond,
            "gold" or "golden" => ToolTier.Gold,
            _ => null,
        };
        ToolKind? kind = held switch
        {
            "pickaxe" => ToolKind.Pickaxe,
            "spade" or "shovel" => ToolKind.Shovel,
            "axe" => ToolKind.Axe,
            "sword" => ToolKind.Sword,
            _ => null,
        };
        return tier is { } of && kind is { } shape ? new Tool(shape, of) : null;
    }

    /// <summary>How hard a tier mines: a block drops for a tier at or above the one it asks.</summary>
    public static int MiningLevel(ToolTier tier) => tier == ToolTier.Gold ? 0 : (int)tier;

    /// <summary>The seconds one block takes, or null where no player breaks it.</summary>
    /// <param name="id">The block's numeric id.</param>
    /// <param name="tool">What is held; null is the bare hand.</param>
    /// <param name="efficiency">The tool's efficiency level.</param>
    public static double? Seconds(int id, Tool? tool = null, int efficiency = 0)
    {
        var digging = Blocks.DiggingOf(id);
        if (digging.Hardness is not { } hardness) return null;

        var speed = tool is { } held ? Speed(held, digging) : 1;
        if (speed > 1 && efficiency > 0) speed += efficiency * efficiency + 1;
        var drops = digging.DropsFrom is not { } asked
            || (tool is { } with && Harvests(with.Kind, digging) && MiningLevel(with.Tier) >= MiningLevel(asked));
        var ticks = Math.Ceiling(hardness * (drops ? 30 : 100) / speed - 1e-9);
        return ticks / TicksASecond;
    }

    private static bool Harvests(ToolKind kind, Digging digging) =>
        kind == digging.Tool || (digging.Matter == Matter.Web && kind == ToolKind.Shears);

    private static double Speed(Tool tool, Digging digging) => (tool.Kind, digging.Matter) switch
    {
        (ToolKind.Shears, Matter.Leaves or Matter.Web) => 15,
        (ToolKind.Shears, Matter.Wool) => 5,
        (ToolKind.Sword, Matter.Web) => 15,
        (ToolKind.Sword, Matter.Plant or Matter.Leaves or Matter.Gourd) => 1.5,
        (ToolKind.Sword or ToolKind.Shears, _) => 1,
        var (kind, _) when kind == digging.Tool => tool.Tier switch
        {
            ToolTier.Wood => 2,
            ToolTier.Stone => 4,
            ToolTier.Iron => 6,
            ToolTier.Diamond => 8,
            _ => 12,
        },
        _ => 1,
    };
}
