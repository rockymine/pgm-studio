using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>What a criterion judges, the relation it reads, and its verdict.</summary>
/// <param name="Name">The criterion's name.</param>
/// <param name="Kind">The kind it judges, or null for every thing but the ground.</param>
/// <param name="Part">The part it judges, or null for the whole thing.</param>
/// <param name="Relation">The name of the relation it reads.</param>
/// <param name="Must">What the relation must answer.</param>
/// <param name="Verdict">The verdict where the relation answers the other way.</param>
public sealed record Criterion(string Name, string? Kind, string? Part, string Relation, bool Must, Severity Verdict);

/// <summary>One criterion judged on one subject.</summary>
/// <param name="Criterion">The criterion judged.</param>
/// <param name="Subject">The thing or part it was judged on.</param>
/// <param name="Met">Whether the relation answered what the criterion asks.</param>
public sealed record Judgement(Criterion Criterion, Subject Subject, bool Met);
