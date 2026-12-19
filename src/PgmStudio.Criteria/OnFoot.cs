using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Criteria;

/// <summary>Where players walk to from the spawns, with the fewest blocks placed on the way.</summary>
public static class OnFoot
{
    /// <summary>Every place walked to from the place nearest each spawn point, placing no block.</summary>
    public static IReadOnlySet<WalkPlace> FromSpawns(IEnumerable<Pt> spawns, WalkGround ground) =>
        Reached(spawns, ground).Where(reached => reached.Value == 0).Select(reached => reached.Key).ToHashSet();

    /// <summary>Every place reached from a spawn, with the fewest blocks placed to reach it.</summary>
    public static IReadOnlyDictionary<WalkPlace, int> Reached(IEnumerable<Pt> spawns, WalkGround ground)
    {
        var fewest = new Dictionary<WalkPlace, int>();
        foreach (var seat in spawns.Select(spawn => Seat(spawn, ground)).OfType<WalkPlace>().Distinct())
            foreach (var (place, cost) in Walk.Field(seat, ground, WalkAim.Reach))
                fewest[place] = Math.Min(cost.Blocks, fewest.GetValueOrDefault(place, int.MaxValue));
        return fewest;
    }

    /// <summary>The place a player stands at a stated point: the walked place nearest the block holding it, or null.</summary>
    public static WalkPlace? Seat(Pt point, WalkGround ground) =>
        Block(point) is var (x, y, z) ? ground.Nearest((x, z), y) : null;

    /// <summary>The block holding a stated point: its column, and the course its height stands in.</summary>
    public static (int X, int Y, int Z) Block(Pt point) =>
        Column.Holding(point.X, point.Z) is var column ? (column.X, (int)Math.Floor(point.Y), column.Z) : default;
}
