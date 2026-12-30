using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria a house is held to where it stands: walked into, its floor in the ground and its blocks other than the ground's.</summary>
public static class HouseCriteria
{
    /// <summary>A house a player can stand in is walked into from a spawn, bridging only where building is granted.</summary>
    public static readonly Criterion HouseEntered = Criterion.Complaint("house entered", CriteriaGroups.Pieces,
        "A house a player can stand in is walked into from a spawn, bridging only where building is granted.", Subject.Each(null, StampParts.House), "enteredFromASpawn") with { Fix = "For example, add a stair from the walked ground to the door of the house." };

    /// <summary>No block of a house's floor shows a side to the air.</summary>
    public static readonly Criterion HouseFloorHidden = Criterion.Complaint("house floor hidden", CriteriaGroups.Pieces,
        "No block of a house's floor shows a side to the air.", Subject.Each(null, StampParts.House), "floorHidden") with { Fix = "For example, raise the ground beside the house to the height of its floor." };

    /// <summary>The most of its tones a house may have in common with its ground.</summary>
    public const double TonesAlikeMost = 0.65;

    /// <summary>A house is built of other blocks than the ground it stands on.</summary>
    public static readonly Criterion HouseStandsOut = Criterion.Complaint("house stands out", CriteriaGroups.Pieces,
        "A house shares at most the limit of its tones with the ground round it, planks counted apart from earth; a room without a building is not asked.", Subject.Each(PieceKinds.House),
        new MeasureAsked(MeasureName.Cover, MeasureWay.Overlap, MeasureValue.Ratio), Limit.Most(nameof(TonesAlikeMost), TonesAlikeMost, MeasureUnit.Share)) with { Fix = "For example, change the wall material of the house to blocks with other tones than the ground round it." };

    /// <summary>Every house criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [HouseEntered, HouseFloorHidden, HouseStandsOut];
}
