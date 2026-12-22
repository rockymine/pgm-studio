using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that an approach wall is crossed, never walked round, and stands apart from the wool room it guards.</summary>
public static class WallCriteria
{
    /// <summary>No ground a player stands on runs past either end of an approach wall.</summary>
    public static readonly Criterion WallNotRounded = Criterion.Complaint("wallNotRounded", CriteriaGroups.Zones,
        "No ground a player stands on runs past either end of an approach wall.", Subject.Each(PieceKinds.Wall), "notRounded") with { Alias = BoardRules.WallAtJunction };

    /// <summary>An approach wall shares no face with a wool room.</summary>
    public static readonly Criterion WallApartFromWoolRoom = new("wallApartFromWoolRoom", CriteriaGroups.Zones,
        "An approach wall shares no face with a wool room.", Subject.Each(PieceKinds.Wall), "standsApartFrom", Severity.Refusal, [],
        Against: PieceKinds.WoolRoom, Alias: BoardRules.WallOnWoolRoom);

    /// <summary>Every wall criterion: a wall rounded is a complaint, a wall against a wool room a refusal.</summary>
    public static readonly IReadOnlyList<Criterion> All = [WallNotRounded, WallApartFromWoolRoom];
}
