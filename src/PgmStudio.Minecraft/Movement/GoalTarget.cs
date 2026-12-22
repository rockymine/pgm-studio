using PgmStudio.Geom;

namespace PgmStudio.Minecraft.Movement;

/// <summary>A goal a player looks for and walks to.</summary>
/// <param name="Kind">The word for what it is.</param>
/// <param name="Name">Its name.</param>
/// <param name="Owner">The defending team.</param>
/// <param name="Box">The blocks an eye has to reach.</param>
public sealed record GoalTarget(string Kind, string Name, string Owner, BlockCuboid Box);
