using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a monument or core over the void is held by the land beside it.</summary>
public static class VoidGoalCriteria
{
    /// <summary>The most blocks of void between a goal and the land on each of two sides.</summary>
    public const int LandWithin = 5;

    /// <summary>The fewest blocks of void between a goal and any land.</summary>
    public const int OffTheEdge = 1;

    /// <summary>Land lies on two sides of a goal over the void.</summary>
    public static readonly Criterion GoalBesideLand = Criterion.Complaint("goal beside land", CriteriaGroups.Goals,
        "Land lies on at least two sides of a goal over the void, at most 5 blocks off.", Subject.Region(PlayRegions.Goal), new MeasureAsked(MeasureName.Distance, MeasureWay.Gap, MeasureValue.Least, MeasuredPlaces.SecondLand),
        Limit.Most(nameof(LandWithin), LandWithin, MeasureUnit.Blocks)) with { Fix = "For example, add land within 5 blocks on a second side of the goal." };

    /// <summary>A goal over the void touches no land and lies over none.</summary>
    public static readonly Criterion GoalClearOfEdge = Criterion.Complaint("goal clear of edge", CriteriaGroups.Goals,
        "A goal over the void keeps 1 block to the land beside it.", Subject.Region(PlayRegions.Goal), new MeasureAsked(MeasureName.Distance, MeasureWay.Gap, MeasureValue.Least, MeasuredPlaces.LandBeside),
        Limit.Least(nameof(OffTheEdge), OffTheEdge, MeasureUnit.Blocks)) with { Fix = "For example, move the goal until one block of void lies between it and the land." };

    /// <summary>A goal over the void floats a few blocks over the land beside it.</summary>
    public static readonly Criterion GoalOverLandBeside = Criterion.Complaint("goal over land beside", CriteriaGroups.Goals,
        "A goal over the void floats 2 to 6 blocks over the land beside it.", Subject.Region(PlayRegions.Goal), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Least, MeasuredPlaces.LandBeside),
        new Limit("float over land", 2, 6, MeasureUnit.Blocks)) with { Fix = "For example, set the goal's height between 2 and 6 blocks over the land beside it." };

    /// <summary>Every criterion on a goal over the void, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [GoalBesideLand, GoalClearOfEdge, GoalOverLandBeside];
}
