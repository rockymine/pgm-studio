using PgmStudio.Build.Composition.Evaluate;
using PgmStudio.Geom;

namespace PgmStudio.Build.Composition;

/// <summary>One rejected compose attempt: its request, the stage and term that rejected it, and the pieces named.</summary>
public sealed record RejectRecord(
    ulong Seed, int Players, int Teams, FoldMode Symmetry, int Attempt, string Stage,
    string TermId, string? RuleId, IReadOnlyList<string> Subjects);

/// <summary>An optional sink the composer appends a <see cref="RejectRecord"/> to whenever the acceptance gate
/// rejects an attempt. Null by default (the pure compose path emits nothing); a tool passes a JSONL writer to
/// capture the reject stream.</summary>
public interface IComposeRejectSink
{
    void Reject(RejectRecord record);
}
