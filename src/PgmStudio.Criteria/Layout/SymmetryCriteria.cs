using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criterion that the built blocks fold onto their symmetry image.</summary>
public static class SymmetryCriteria
{
    /// <summary>No patch of columns differs from its symmetry image in air, fluid or solid block, flora and observers aside.</summary>
    public static readonly Criterion SymmetryHeld = Criterion.Complaint("symmetryHeld", CriteriaGroups.Layout,
        "No patch of columns differs from its symmetry image in air, fluid or solid block, flora and observers aside.", Subject.Map, "extent unlike its image", Limit.Most(nameof(Patch), Patch - 1, "columns"));

    /// <summary>Every symmetry criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [SymmetryHeld];

    /// <summary>The fewest touching columns that differ from their image for the patch to be a fault.</summary>
    public const int Patch = 9;
}
