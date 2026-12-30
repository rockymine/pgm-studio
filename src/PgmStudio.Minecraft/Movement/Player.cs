namespace PgmStudio.Minecraft.Movement;

/// <summary>The player's numbers: how big a player is and what a player can do, in blocks.</summary>
public static class Player
{
    /// <summary>The clear blocks a player needs to stand or walk.</summary>
    public const int Height = 2;

    /// <summary>A player's width.</summary>
    public const double Width = 0.6;

    /// <summary>The tallest move walked without placing a block.</summary>
    public const int Step = 1;

    /// <summary>The longest fall that does no damage.</summary>
    public const int SafeFall = 3;

    /// <summary>The open air a jump needs over its take-off.</summary>
    public const int JumpHeadroom = 3;

    /// <summary>How far over the feet the eye is.</summary>
    public const double EyeHeight = 1.62;

    /// <summary>How far from the eye a player breaks or places a block.</summary>
    public const double Reach = 4.5;
}
