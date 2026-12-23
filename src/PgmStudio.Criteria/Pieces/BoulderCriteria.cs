using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria a boulder is held to over the ground it lies on.</summary>
public static class BoulderCriteria
{
    /// <summary>The largest share a boulder's tones may have in those of the ground round it.</summary>
    public const double TonesAlikeMost = 0.65;

    /// <summary>A boulder shows other tones than the ground it lies on.</summary>
    public static readonly Criterion BoulderStandsOut = Criterion.Complaint("boulder stands out", CriteriaGroups.Pieces,
        "A boulder shares at most the limit of its tones with the ground round it.", Subject.Each(PieceKinds.Boulder),
        new MeasureAsked(MeasureName.Cover, MeasureWay.Overlap, MeasureValue.Ratio), Limit.Most(nameof(TonesAlikeMost), TonesAlikeMost, MeasureUnit.Share))
        with { Alias = DressingRules.BoulderInTheGroundsTone };

    /// <summary>Every boulder criterion.</summary>
    public static readonly IReadOnlyList<Criterion> All = [BoulderStandsOut];
}
