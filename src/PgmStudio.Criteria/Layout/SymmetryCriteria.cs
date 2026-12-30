using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criterion that the built blocks fold onto their symmetry image.</summary>
public static class SymmetryCriteria
{
    private static readonly string[] Goals = [PieceKinds.Destroyable, PieceKinds.Core, PieceKinds.ControlPoint, PieceKinds.FlagPost, PieceKinds.WoolMonument, PieceKinds.ScoreBox];

    /// <summary>No patch of columns differs from its symmetry image in air, fluid or solid block, flora and observers aside.</summary>
    public static readonly Criterion SymmetryHeld = Criterion.Complaint("symmetry held", CriteriaGroups.Layout,
        "No patch of columns differs from its symmetry image in air, fluid or solid block, flora, observers, goals and what carries the observer stand where no player reaches aside.", Subject.Map with { Without = [PieceKinds.Observer, PieceKinds.Flora, .. Goals], Apart = PieceKinds.Observer }, new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.UnlikeItsImage), Limit.Most(nameof(Patch), Patch - 1, MeasureUnit.Columns)) with { Fix = "For example, draw the piece that differs at its symmetry image too." };

    /// <summary>A drawn shape stands at each of its images too; a report only.</summary>
    public static readonly Criterion ShapeMirrored = new("shape mirrored", CriteriaGroups.Layout,
        "At most a tenth of the columns of a drawn shape lack a copy of it or equal ground at their image.", Subject.Each(PieceKinds.Shape),
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Ratio, MeasuredPlaces.UnlikeItsImage), null,
        [Limit.Most(nameof(AloneMost), AloneMost, MeasureUnit.Share)], Alias: SketchRules.ShapeInNoGroup);

    /// <summary>Every column of a monument, a core, a capture point, a flag or a score box has a copy.</summary>
    public static readonly Criterion GoalMirrored = Criterion.Complaint("goal mirrored", CriteriaGroups.Layout,
        "Every column of a monument, a core, a control point, a flag or a score box has a copy at its image.", Subject.EachOf(Goals),
        new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Copy), Limit.Most(nameof(GoalColumns), GoalColumns, MeasureUnit.Columns)) with
        {
            Fix = "Move it or its partner onto the image. Where the middle of the map is a block edge, a goal on it needs an even side and an anchor one block before that edge. A wool's monument in a spawn moves with that spawn.",
        };

    /// <summary>Every symmetry criterion.</summary>
    public static readonly IReadOnlyList<Criterion> All = [SymmetryHeld, ShapeMirrored, GoalMirrored];

    /// <summary>The most columns of a goal that may lack their copy.</summary>
    public const int GoalColumns = 0;

    /// <summary>The largest share of a shape's columns that may lack their image.</summary>
    public const double AloneMost = 0.1;

    /// <summary>The fewest touching columns that differ from their image for the patch to be a fault.</summary>
    public const int Patch = 9;
}
