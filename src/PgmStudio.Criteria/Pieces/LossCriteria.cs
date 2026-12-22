using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a prop keeps most of the blocks it laid when later pieces are built.</summary>
public static class LossCriteria
{
    /// <summary>The percent of its blocks a prop may lose to other pieces.</summary>
    public const int PropLoss = 33;

    /// <summary>A tree, boulder, house, schematic or cloud loses at most <see cref="PropLoss"/> percent of its blocks to other pieces.</summary>
    public static readonly Criterion PropKeepsItsBlocks = Criterion.Complaint("propKeepsItsBlocks", CriteriaGroups.Pieces,
        "A tree, boulder, house, schematic or cloud loses at most PropLoss percent of its blocks to other pieces.", Subject.Map, "extent share lost by a prop",
        Limit.Most(nameof(PropLoss), PropLoss, "percent"));

    /// <summary>A tree keeps a block of its foot.</summary>
    public static readonly Criterion TreeKeepsItsFoot = Criterion.Complaint("treeKeepsItsFoot", CriteriaGroups.Pieces,
        "Other pieces leave a tree at least one block of its foot.", Subject.Map, "extent share lost by a prop",
        Limit.Most("foot lost", 99, "percent")) with { Against = StampParts.Foot };

    /// <summary>Every criterion on what props lost, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [PropKeepsItsBlocks, TreeKeepsItsFoot];
}
