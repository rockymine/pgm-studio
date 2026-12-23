using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criterion that the built blocks fold onto their symmetry image.</summary>
public static class SymmetryCriteria
{
    /// <summary>No patch of columns differs from its symmetry image in air, fluid or solid block, flora and observers aside.</summary>
    public static readonly Criterion SymmetryHeld = Criterion.Complaint("symmetry held", CriteriaGroups.Layout,
        "No patch of columns differs from its symmetry image in air, fluid or solid block, flora and observers aside.", Subject.Map with { Without = [PieceKinds.Observer, PieceKinds.Flora] }, new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.UnlikeItsImage), Limit.Most(nameof(Patch), Patch - 1, MeasureUnit.Columns));

    /// <summary>A drawn shape stands at each of its images too; a report only.</summary>
    public static readonly Criterion ShapeMirrored = new("shape mirrored", CriteriaGroups.Layout,
        "At most a tenth of the columns of a drawn shape lack a copy of it or equal ground at their image.", Subject.Each(PieceKinds.Shape),
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.UnlikeItsImage), null,
        [Limit.Most(nameof(AloneMost), AloneMost, MeasureUnit.Share)], Alias: SketchRules.ShapeInNoGroup);

    /// <summary>Every symmetry criterion.</summary>
    public static readonly IReadOnlyList<Criterion> All = [SymmetryHeld, ShapeMirrored];

    /// <summary>The largest share of a shape's columns that may lack their image.</summary>
    public const double AloneMost = 0.1;

    /// <summary>The fewest touching columns that differ from their image for the patch to be a fault.</summary>
    public const int Patch = 9;
}
