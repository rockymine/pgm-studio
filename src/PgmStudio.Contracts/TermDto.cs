namespace PgmStudio.Contracts;

/// <summary>One evaluator term, as <c>GET /api/rules/terms</c> answers it.</summary>
/// <param name="Term">The term's id, as a violation names it.</param>
/// <param name="Rule">The layout rule it scores.</param>
/// <param name="Kind"><c>hard</c> where it refuses a board, <c>soft</c> where it scores one.</param>
/// <param name="Limit">The range it scores against, or null for a hard term.</param>
public sealed record TermDto(string Term, string Rule, string Kind, LimitDto? Limit);
