using PgmStudio.Vocabulary;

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

/// <summary>The other thing a subject is measured to.</summary>
/// <param name="Word">The piece kind, part, stage or region.</param>
/// <param name="Whose">Whose it is, or null where that makes no difference.</param>
public sealed record Other(string Word, Whose? Whose = null)
{
    /// <summary>The other thing called <paramref name="word"/>, whoever it belongs to.</summary>
    public static implicit operator Other(string word) => new(word);

    /// <summary>The word, with whose it is before it.</summary>
    public override string ToString() => Whose is { } whose ? $"{whose.Spoken()} {Word}" : Word;
}
