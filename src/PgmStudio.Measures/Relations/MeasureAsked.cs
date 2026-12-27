using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>What is asked of the build: a measure, the way it is taken and how its readings become one number.</summary>
/// <param name="Measure">What is measured.</param>
/// <param name="Way">How it is measured.</param>
/// <param name="Value">How many readings become one number.</param>
/// <param name="Found">What the measure looks for by itself, a <see cref="MeasuredPlaces"/> word, or null.</param>
public sealed record MeasureAsked(MeasureName Measure, MeasureWay Way, MeasureValue Value, string? Found = null)
{
    /// <summary>The parts in words, joined by commas: "distance, straight line, least".</summary>
    public override string ToString() => $"{Measure.Spoken()}, {Way.Spoken()}, {Value.Spoken()}{(Found is null ? "" : $", {Found}")}";
}

/// <summary>The other piece a subject is measured to.</summary>
/// <param name="Word">The piece kind, use of a house, part, stage or region.</param>
/// <param name="Whose">Whose it is, or null where that makes no difference.</param>
/// <param name="Several">The pieces meant where they are more than one, or null.</param>
public sealed record Other(string Word, Whose? Whose = null, IReadOnlyList<Subject>? Several = null)
{
    /// <summary>Any one of <paramref name="subjects"/>, their words joined by commas.</summary>
    public static Other AnyOf(params IReadOnlyList<Subject> subjects) =>
        new(string.Join(", ", subjects.Select(subject => subject.Part is { } part ? $"{subject.Word} {part}" : subject.Word)), Several: subjects);

    /// <summary>Any piece of one of <paramref name="kinds"/>.</summary>
    public static Other AnyOf(IEnumerable<string> kinds) => AnyOf([.. kinds.Select(kind => Subject.Each(kind))]);

    /// <summary>What <paramref name="word"/> names: a word of <see cref="ThingWords"/>, else an id or a recipe.</summary>
    public static Other Called(string word) =>
        ThingWords.Listed(word) ? new(word) : new(word, Several: [new Subject(SubjectKind.Piece, Called: word)]);

    /// <summary>Each piece meant, the word alone where it is one.</summary>
    public IReadOnlyList<Subject> Subjects => Several ?? [Subject.Each(Word)];

    /// <summary>Whether one of the pieces meant is <paramref name="piece"/> of <paramref name="record"/>, in the part of it given.</summary>
    public bool Names(WorldProvenance record, PieceId piece, string? part = null) => Subjects.Any(subject => subject.Names(record, piece, part));

    /// <summary>The other piece called <paramref name="word"/>, whoever it belongs to.</summary>
    public static implicit operator Other(string word) => new(word);

    /// <summary>The word, with whose it is before it.</summary>
    public override string ToString() => Whose is { } whose ? $"{whose.Spoken()} {Word}" : Word;
}
