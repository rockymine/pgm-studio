using PgmStudio.Measures;

namespace PgmStudio.Criteria.Tests;

/// <summary>The judgements that fail, for tests that name faults alone.</summary>
internal static class Failing
{
    public static IReadOnlyList<Judgement> Of(Space space, params IReadOnlyList<Criterion> criteria) =>
        [.. CriteriaCatalogue.Judge(space, criteria).Where(judgement => !judgement.Met)];
}
