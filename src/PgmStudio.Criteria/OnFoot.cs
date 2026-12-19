using PgmStudio.Minecraft.Movement;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Criteria;

/// <summary>Where players walk to from the spawns placing no block.</summary>
public static class OnFoot
{
    /// <summary>Every place walked to from the place nearest each spawn point, placing no block.</summary>
    public static IReadOnlySet<WalkPlace> FromSpawns(IEnumerable<Pt> spawns, WalkGround ground) =>
        new HashSet<WalkPlace>(spawns
            .Select(spawn => ground.Nearest(((int)Math.Floor(spawn.X), (int)Math.Floor(spawn.Z)), (int)Math.Floor(spawn.Y)))
            .OfType<WalkPlace>().Distinct()
            .SelectMany(seat => Walk.Field(seat, ground).Where(reached => reached.Value.Blocks == 0).Select(reached => reached.Key)));
}
