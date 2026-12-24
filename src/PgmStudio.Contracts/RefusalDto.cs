
using PgmStudio.Vocabulary;

namespace PgmStudio.Contracts;

/// <summary>A refusal as a route answers it.</summary>
/// <param name="Error">The labels of the gates that refused.</param>
/// <param name="Message">The findings' sentences in one line.</param>
/// <param name="Findings">Every finding, as its gate raised it.</param>
public sealed record RefusalDto(string Error, string Message, IReadOnlyList<Finding> Findings);
