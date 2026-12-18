using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>What a measure reads: the build record, and where a measure needs them, the built blocks and the ground a player walks.</summary>
/// <param name="Record">Who laid each block.</param>
/// <param name="World">The built blocks, or null where no measure reads them.</param>
/// <param name="Ground">The ground a walk runs over, or null where no measure walks.</param>
public sealed record Space(WorldProvenance Record, VoxelWorld? World = null, WalkGround? Ground = null)
{
    /// <summary>Where a player stands to reach the subject, or null where no ground stands near it.</summary>
    public WalkPlace? SeatOf(Subject subject) =>
        Ground is { } ground && Extent.Box(Record, subject) is { } box ? Walk.SeatBy(box, ground) : null;
}
