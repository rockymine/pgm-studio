using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that every house is walked into and sits with its floor level in the ground around it.</summary>
public static class HouseCriteria
{
    /// <summary>A house a player can stand in is walked into from a spawn, bridging only where building is granted.</summary>
    public static readonly Criterion HouseEntered = Criterion.Complaint("houseEntered", CriteriaGroups.Pieces,
        "A house a player can stand in is walked into from a spawn, bridging only where building is granted.", Subject.Each(null, StampParts.House), "enteredOnFoot");

    /// <summary>No block of a house's floor shows a side to the air.</summary>
    public static readonly Criterion HouseFloorHidden = Criterion.Complaint("houseFloorHidden", CriteriaGroups.Pieces,
        "No block of a house's floor shows a side to the air.", Subject.Each(null, StampParts.House), "floorHidden");

    /// <summary>Every house criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [HouseEntered, HouseFloorHidden];
}
