namespace PgmStudio.Vocabulary;

/// <summary>Which findings of a list a reader asks for; a word left out asks for every one.</summary>
/// <param name="Pieces">Every name of the piece the findings are about, or null.</param>
/// <param name="Column">The column the findings touch, or null.</param>
/// <param name="Standing">Every piece with a block in that column.</param>
/// <param name="Verdict">The verdict as <see cref="Finding.Verdict"/> spells it, or null.</param>
public sealed record FindingFilter(IReadOnlyList<PieceWord>? Pieces = null, (int X, int Z)? Column = null, IReadOnlyList<PieceWord>? Standing = null, string? Verdict = null)
{
    /// <summary>Whether a word was stated.</summary>
    public bool Narrows => this is not { Pieces: null, Column: null, Verdict: null };

    /// <summary>Whether <paramref name="finding"/> is asked for.</summary>
    public bool Takes(Finding finding) =>
        (Verdict is null || finding.Verdict == Verdict)
        && (Pieces is null || finding.SubjectIds.Any(subject => Pieces.Any(PieceWord.Of(subject).Meets)))
        && (Column is not { } column || Touches(finding, column));

    /// <summary>The findings asked for, in the order of <see cref="Findings.InOrder"/>.</summary>
    public IReadOnlyList<Finding> Of(IEnumerable<Finding> findings) => [.. Findings.InOrder(findings.Where(Takes))];

    private bool Touches(Finding finding, (int X, int Z) column) =>
        finding.Blocks?.Columns.Contains(column) is true
        || finding.SubjectIds.Any(subject => subject == $"{column.X},{column.Z}" || Stands(PieceWord.Of(subject), finding.Blocks is not null));

    private bool Stands(PieceWord subject, bool placed) =>
        !(placed && Array.IndexOf(PieceKinds.OfTheGround, subject.Kind) >= 0) && (Standing ?? []).Any(subject.Meets);
}
