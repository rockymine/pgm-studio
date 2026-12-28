namespace PgmStudio.Vocabulary;

/// <summary>Which findings of a list a reader asks for; a word left out asks for every one.</summary>
/// <param name="Pieces">Every name of the piece the findings are about, or null.</param>
/// <param name="Column">The column the findings touch, or null.</param>
/// <param name="Standing">Every piece with a block in that column.</param>
/// <param name="Verdict">The verdict as <see cref="Finding.Verdict"/> spells it, or null.</param>
public sealed record FindingFilter(IReadOnlyList<PieceWord>? Pieces = null, (int X, int Z)? Column = null, IReadOnlyList<PieceWord>? Standing = null, string? Verdict = null)
{
    /// <summary>Whether a subject is of a kind or a house use <c>piece=</c> named, or null where it named none.</summary>
    public Func<string, bool>? OfKind { get; init; }

    /// <summary>The numbers of the steps of the fix runs <c>piece=</c> named, or null.</summary>
    public IReadOnlySet<int>? Runs { get; init; }

    /// <summary>The stages <c>stage=</c> names, or null.</summary>
    public IReadOnlySet<string>? Stages { get; init; }

    /// <summary>The position <c>from=</c> states.</summary>
    public int? After { get; init; }

    /// <summary>The position <c>to=</c> states, or null.</summary>
    public int? Through { get; init; }

    /// <summary>Whether a block passes <c>box=</c> and <c>masks=</c>, or null where neither was stated.</summary>
    public Func<int, int, int, bool>? Block { get; init; }

    /// <summary>Whether a word was stated.</summary>
    public bool Narrows => Pieces is not null || Column is not null || Verdict is not null || OfKind is not null || Runs is not null
        || Stages is not null || After is not null || Through is not null || Block is not null;

    /// <summary>Whether <paramref name="finding"/> is asked for.</summary>
    public bool Takes(Finding finding) =>
        (Verdict is null || finding.Verdict == Verdict)
        && Named(finding)
        && (Stages is null || (finding.Stage is { } stage && Stages.Contains(stage)))
        && (After is null && Through is null || (finding.Step is { } step && step > (After ?? 0) && step <= (Through ?? int.MaxValue)))
        && (Block is null || finding.Blocks?.All.Any(block => Block(block.X, block.Y, block.Z)) is true)
        && (Column is not { } column || Touches(finding, column));

    /// <summary>The findings asked for, in the order of <see cref="Findings.InOrder"/>.</summary>
    public IReadOnlyList<Finding> Of(IEnumerable<Finding> findings) => [.. Findings.InOrder(findings.Where(Takes))];

    private bool Named(Finding finding) =>
        Pieces is null && OfKind is null && Runs is null
        || finding.SubjectIds.Any(subject => Pieces?.Any(PieceWord.Of(subject).Meets) is true || OfKind?.Invoke(subject) is true)
        || (finding.Step is { } step && Runs?.Contains(step) is true);

    private bool Touches(Finding finding, (int X, int Z) column) =>
        finding.Blocks?.Columns.Contains(column) is true
        || finding.SubjectIds.Any(subject => subject == $"{column.X},{column.Z}" || Stands(PieceWord.Of(subject), finding.Blocks is not null));

    private bool Stands(PieceWord subject, bool placed) =>
        !(placed && Array.IndexOf(PieceKinds.OfTheGround, subject.Kind) >= 0) && (Standing ?? []).Any(subject.Meets);
}
