using PgmStudio.Build.Stamping;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria that every house is walked into and sits with its floor level in the ground around it.</summary>
public static class HouseCriteria
{
    /// <summary>A house a player can stand in is walked into from a spawn, bridging only where building is granted.</summary>
    public const string HouseEntered = "houseEntered";

    /// <summary>No block of a house's floor shows a side to the air.</summary>
    public const string HouseFloorHidden = "houseFloorHidden";

    /// <summary>The most blocks over a place a house's own roof may sit for the place to be inside it.</summary>
    public const int RoofReach = 12;

    /// <summary>Every house criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<string> All = [HouseEntered, HouseFloorHidden];

    /// <summary>Every house at fault in the built world.</summary>
    /// <param name="reached">The places reached from a spawn.</param>
    public static IReadOnlyList<PieceJudgement> Judge(VoxelWorld world, WorldProvenance record, WalkGround ground,
        IReadOnlySet<WalkPlace> reached)
    {
        var faults = new List<PieceJudgement>();
        foreach (var house in Inside(record, ground).OrderBy(house => house.Key.ToString()))
        {
            var floor = house.Select(place => (place.X, place.Y - 1, place.Z)).ToList();
            if (!house.Any(reached.Contains))
                faults.Add(new PieceJudgement(HouseEntered, house.Key.ToString(), null, floor));
            var level = floor.Min(block => block.Item2);
            var shown = FloorShown(world, record, house.Key, level);
            if (shown.Count > 0) faults.Add(new PieceJudgement(HouseFloorHidden, house.Key.ToString(), null, shown));
        }
        return faults;
    }

    private static IEnumerable<IGrouping<StampId, WalkPlace>> Inside(WorldProvenance record, WalkGround ground) =>
        ground.Passable
            .Select(place => (Place: place, Owner: record.ClaimAt(place.X, place.Y - 1, place.Z) is { } claim && IsHouse(claim) ? claim.Owner : null))
            .Where(standing => standing.Owner is { } owner && Enumerable.Range(standing.Place.Y + Walk.Headroom, RoofReach)
                .Any(y => record.ClaimAt(standing.Place.X, y, standing.Place.Z)?.Owner == owner))
            .GroupBy(standing => standing.Owner!.Value, standing => standing.Place);

    private static bool IsHouse(ColumnClaim claim) => claim.Owner?.Kind == ThingKinds.House || claim.Part == HouseRecipe.HousePart;

    private static List<(int X, int Y, int Z)> FloorShown(VoxelWorld world, WorldProvenance record, StampId house, int level)
    {
        var shown = new List<(int X, int Y, int Z)>();
        foreach (var (x, z) in record.BlocksOf(house).Keys)
            if (record.ClaimAt(x, level, z) is { } claim && claim.Owner == house && IsHouse(claim)
                && Sides.Any(side => world.GetBlock(x + side.X, level, z + side.Z).Id == Blocks.Air))
                shown.Add((x, level, z));
        return shown;
    }

    private static readonly (int X, int Z)[] Sides = [(1, 0), (-1, 0), (0, 1), (0, -1)];
}
