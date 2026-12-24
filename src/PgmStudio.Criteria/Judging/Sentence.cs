using System.Text.RegularExpressions;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>Writes the sentence of every judgement from its fields: what, measured, where, cause, suggestion.</summary>
internal static partial class Sentence
{
    /// <summary>The message of <paramref name="judgement"/>.</summary>
    /// <param name="judgement">The judgement.</param>
    /// <param name="verb">"fails" or "holds for".</param>
    /// <param name="blocks">The blocks it names, grouped into places, or null.</param>
    internal static string Of(Judgement judgement, string verb, FoundBlocks? blocks)
    {
        var parts = new List<string> { $"{judgement.Criterion.Name} {verb} {judgement.Subject}{(judgement.Says is { } says ? $": {says}" : "")}." };
        var causes = judgement.Causes ?? [];
        if (blocks is not null && !causes.Any(cause => cause.At is not null)) parts.Add(Where(blocks));
        if (!judgement.Met)
        {
            if (causes.Count > 0) parts.Add($"Cause: {Because(causes)}.");
            else if (blocks is not null && judgement.Causes is not null) parts.Add("No cause found.");
            parts.Add(judgement.Edit is { } edit ? $"Suggested{(edit.Op == DocumentEdit.Move ? "" : ", not measured again")}: {edit.Says}." : judgement.Criterion.Fix ?? "No suggestion.");
        }
        return AsStated().Replace(string.Join(' ', parts), "");
    }

    private static string Where(FoundBlocks blocks) => blocks.Places switch
    {
        [var only] => $"{Wording.Count(blocks.Count, "block")} round {At(only.At)}.",
        { } places => $"{blocks.Count} blocks in {blocks.PlaceCount} places{(blocks.PlaceCount > places.Count ? ", the largest" : "")}: "
            + $"{string.Join(", ", places.Select(place => $"{place.Count} at {At(place.At)}"))}.",
        null => $"{blocks.Words}.",
    };

    private static string Because(IReadOnlyList<FoundCause> causes) => causes[0].At is not null
        ? $"the {(causes[0].Did == CauseDeeds.Sized ? "size" : "position")} of {string.Join(" and of ", causes.Select(cause => $"{cause.Piece} at {At(cause.At!)}"))}"
        : string.Join(", ", causes.Select(cause => $"{cause.Piece} {Deed(cause)}"));

    private static string Deed(FoundCause cause)
    {
        var share = cause.Of == 1 ? "it" : cause.Blocks == cause.Of ? cause.Of == 2 ? "both" : $"all {cause.Of}" : $"{cause.Blocks} of {cause.Of}";
        return cause.Did switch
        {
            CauseDeeds.InTheWay => cause.Of == 1 ? "laid the block in the way" : $"laid {share} blocks in the way",
            CauseDeeds.Ground => cause.Blocks == cause.Of ? "laid the ground there" : $"laid {share} blocks of the ground there",
            CauseDeeds.DugBeside => $"dug beside {share}",
            _ => $"{cause.Did} {share}",
        };
    }

    private static string At(int[] column) => $"({column[0]}, {column[1]})";

    [GeneratedRegex(@"(?<=\w:[^\s,;]+)#0\b")]
    private static partial Regex AsStated();
}
