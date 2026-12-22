using PgmStudio.Measures;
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
        "A house a player can stand in is walked into from a spawn, bridging only where building is granted.", PieceKinds.House, "distance walked", Limit.Most(nameof(RoofReach), RoofReach, "blocks"));

    /// <summary>No block of a house's floor shows a side to the air.</summary>
    public static readonly Criterion HouseFloorHidden = Criterion.Complaint("houseFloorHidden",
        "No block of a house's floor shows a side to the air.", PieceKinds.House, "cover faces");

    /// <summary>The most blocks over a place a house's own roof may sit for the place to be inside it.</summary>
    public const int RoofReach = 12;

    /// <summary>Every house criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [HouseEntered, HouseFloorHidden];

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
        }
        return faults;
    }

    private static IEnumerable<IGrouping<PieceId, WalkPlace>> Inside(WorldProvenance record, WalkGround ground) =>
        ground.Passable
            .Select(place => (Place: place, Owner: record.BlockAt(place.X, place.Y - 1, place.Z) is { } block && IsHouse(block) ? block.Piece : (PieceId?)null))
            .Where(standing => standing.Owner is { } owner && Enumerable.Range(standing.Place.Y + Walk.Headroom, RoofReach)
                .Any(y => record.BlockAt(standing.Place.X, y, standing.Place.Z)?.Piece == owner))
            .GroupBy(standing => standing.Owner!.Value, standing => standing.Place);

    private static bool IsHouse(RecordedBlock block) => block.Piece.Kind == PieceKinds.House || block.Part == StampParts.House;

    private static List<(int X, int Y, int Z)> FloorShown(VoxelWorld world, WorldProvenance record, PieceId house, int level)
    {
        var shown = new List<(int X, int Y, int Z)>();
        foreach (var (x, z) in record.BlocksOf(house).Keys)
            if (record.BlockAt(x, level, z) is { } block && block.Piece == house && IsHouse(block)
                && Cover.Faces(world, x, level, z, id => id == Blocks.Air).Any(face => face.Y == 0))
                shown.Add((x, level, z));
        return shown;
    }
}
