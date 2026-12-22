using PgmStudio.Geom;

namespace PgmStudio.Minecraft.Movement;

/// <summary>A goal a player looks for and walks to.</summary>
/// <param name="Kind">What it is, as a player meets it.</param>
/// <param name="Name">The goal's own name.</param>
/// <param name="Owner">The team that defends it.</param>
/// <param name="Box">The blocks an eye has to reach.</param>
public sealed record GoalTarget(string Kind, string Name, string Owner, BlockCuboid Box);
