using PgmStudio.Geom;

namespace PgmStudio.Minecraft.Movement;

/// <summary>What a player sees of a target from one place of a way.</summary>
/// <param name="Place">Where the player stands.</param>
/// <param name="Along">The share of the way walked so far.</param>
/// <param name="Facing">The yaw of an eye looking where it walks.</param>
/// <param name="Blocker">The first block between the eye and the target, or null.</param>
/// <param name="Ahead">Whether that eye has the target in view.</param>
public readonly record struct Glance(WalkPlace Place, double Along, double Facing, BlockPlace? Blocker, bool Ahead);
