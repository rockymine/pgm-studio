using PgmStudio.Measures;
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
    public static readonly Criterion HouseEntered = Criterion.Complaint("houseEntered",
        "A house a player can stand in is walked into from a spawn, bridging only where building is granted.", ThingKinds.House, "distance walked", new Limit(nameof(RoofReach), RoofReach, "blocks"));

    /// <summary>No block of a house's floor shows a side to the air.</summary>
    public static readonly Criterion HouseFloorHidden = Criterion.Complaint("houseFloorHidden",
        "No block of a house's floor shows a side to the air.", ThingKinds.House, "cover faces");

    /// <summary>Ground rising over the course above a house's lowest floor runs along at most a quarter of its walls.</summary>
    public static readonly Criterion HouseStoreyAboveGround = Criterion.Complaint("houseStoreyAboveGround",
        "Ground rising over the course above a house's lowest floor runs along at most a quarter of its walls.", ThingKinds.House, null, new Limit(nameof(Banked), Banked, "courses"), new Limit(nameof(BankedShare), BankedShare, "share"));

    /// <summary>The most courses the ground beside a house may rise over its lowest floor.</summary>
    public const int Banked = 1;

    /// <summary>The share of the columns round a house the ground may rise over <see cref="Banked"/> in.</summary>
    public const double BankedShare = 0.25;

    /// <summary>The most blocks over a place a house's own roof may sit for the place to be inside it.</summary>
    public const int RoofReach = 12;

    /// <summary>Every house criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [HouseEntered, HouseFloorHidden, HouseStoreyAboveGround];

    /// <summary>Every house at fault in the built world.</summary>
    /// <param name="reached">The places reached from a spawn.</param>
    public static IReadOnlyList<Judgement> Judge(VoxelWorld world, WorldProvenance record, WalkGround ground,
        IReadOnlySet<WalkPlace> reached)
    {
        var faults = new List<Judgement>();
        foreach (var house in Inside(record, ground).OrderBy(house => house.Key.ToString()))
        {
            var floor = house.Select(place => (place.X, place.Y - 1, place.Z)).ToList();
            if (!house.Any(reached.Contains))
                faults.Add(HouseEntered.Fails(house.Key.ToString(), floor));
            var level = floor.Min(block => block.Item2);
            var shown = FloorShown(world, record, house.Key, level);
            if (shown.Count > 0) faults.Add(HouseFloorHidden.Fails(house.Key.ToString(), shown));
            var banked = house.Key.Kind == ThingKinds.House ? BankedUp(record, house.Key, level) : [];
            if (banked.Count > 0) faults.Add(HouseStoreyAboveGround.Fails(house.Key.ToString(), banked));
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
                && Cover.Faces(world, x, level, z, id => id == Blocks.Air).Any(face => face.Y == 0))
                shown.Add((x, level, z));
        return shown;
    }

    private static List<(int X, int Y, int Z)> BankedUp(WorldProvenance record, StampId house, int level)
    {
        var footprint = record.BlocksOf(house).Keys.ToHashSet();
        var ring = footprint.SelectMany(cell => Sides.Select(side => (X: cell.X + side.X, Z: cell.Z + side.Z)))
            .Distinct().Where(cell => !footprint.Contains(cell)).ToList();
        var banked = new List<(int X, int Y, int Z)>();
        foreach (var (x, z) in ring)
            if (HeightDifference.GroundAt(record, x, z) is { } top && top - 1 > level + Banked)
                banked.Add((x, top - 1, z));
        return banked.Count > ring.Count * BankedShare ? [.. banked.OrderBy(block => block.X).ThenBy(block => block.Z)] : [];
    }

    private static readonly (int X, int Z)[] Sides = [(1, 0), (-1, 0), (0, 1), (0, -1)];
}
