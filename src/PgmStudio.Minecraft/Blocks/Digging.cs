namespace PgmStudio.Minecraft.Palette;

/// <summary>What breaking a block asks, as Minecraft 1.8 states it.</summary>
/// <param name="Hardness">The block's hardness, or null where no player breaks it.</param>
/// <param name="Matter">What the block is to a tool.</param>
/// <param name="DropsFrom">The weakest tier that drops it; null for the hand.</param>
public readonly record struct Digging(double? Hardness, Matter Matter, ToolTier? DropsFrom = null)
{
    /// <summary>The tool that breaks it fast, or null where none does.</summary>
    public ToolKind? Tool => Matter switch
    {
        Matter.Rock => ToolKind.Pickaxe,
        Matter.Wood or Matter.Plant => ToolKind.Axe,
        Matter.Earth => ToolKind.Shovel,
        Matter.Gourd or Matter.Web => ToolKind.Sword,
        Matter.Leaves or Matter.Wool => ToolKind.Shears,
        _ => null,
    };
}

/// <summary>What a block is to a tool.</summary>
public enum Matter { Other, Rock, Wood, Earth, Plant, Gourd, Leaves, Web, Wool }

/// <summary>The tools that break blocks.</summary>
public enum ToolKind { Pickaxe, Shovel, Axe, Sword, Shears }

/// <summary>What a tool is made of.</summary>
public enum ToolTier { Wood, Stone, Iron, Diamond, Gold }
