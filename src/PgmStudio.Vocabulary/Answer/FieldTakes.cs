using System.Globalization;

namespace PgmStudio.Vocabulary;

/// <summary>A value a field does not take.</summary>
/// <param name="Value">The value at fault, as the document spells it.</param>
/// <param name="Said">What is wrong, as a predicate about the owner of the field.</param>
/// <param name="Measured">The number and its limits, where the field takes a number.</param>
public sealed record FieldMiss(string Value, string Said, Measurement? Measured = null);

/// <summary>What a field takes.</summary>
/// <typeparam name="TValue">The type the field is read as.</typeparam>
public abstract record FieldTakes<TValue>
{
    /// <summary>The fault of a value the field does not take, one of <see cref="FieldFaults"/>.</summary>
    public abstract string Fault { get; }

    /// <summary>Whether a value is answered once, wherever it stands.</summary>
    public virtual bool OncePerValue => false;

    /// <summary>What the field takes, in words.</summary>
    public abstract string Spoken(IReadOnlyCollection<string> ids);

    /// <summary>What is wrong with a stated value, or null.</summary>
    public abstract FieldMiss? Miss(TValue value, FieldRow row, IReadOnlyCollection<string> ids);

    /// <summary>At most 24 words as a sentence lists them.</summary>
    protected static string Listed(IReadOnlyCollection<string> words) =>
        $"one of {string.Join(", ", words.Take(24))}{(words.Count > 24 ? $" and {words.Count - 24} others" : "")}";
}

/// <summary>A word of a list.</summary>
/// <param name="Words">The list.</param>
/// <param name="Reads">Whether a spelling is one of the words, or null.</param>
public sealed record WordOf(IReadOnlyCollection<string> Words, Func<string, bool>? Reads = null) : FieldTakes<string?>
{
    public override string Fault => FieldFaults.Unknown;

    public override string Spoken(IReadOnlyCollection<string> ids) => Listed(Words);

    public override FieldMiss? Miss(string? value, FieldRow row, IReadOnlyCollection<string> ids) =>
        Reads?.Invoke(value!) ?? Words.Contains(value!) ? null
            : new(value!, $"has the {row.Noun} '{value}', which is not {Spoken(ids)}");
}

/// <summary>A text that can be read as what the field holds.</summary>
/// <param name="Expected">What the text has to be, in words.</param>
/// <param name="Reads">Whether a text can be read.</param>
public sealed record TextThat(string Expected, Func<string, bool> Reads) : FieldTakes<string?>
{
    public override string Fault => FieldFaults.Unknown;

    public override string Spoken(IReadOnlyCollection<string> ids) => Expected;

    public override FieldMiss? Miss(string? value, FieldRow row, IReadOnlyCollection<string> ids) =>
        Reads(value!) ? null : new(value!, $"has the {row.Noun} '{value}', which is not {Expected}");
}

/// <summary>A number within limits, or how many entries a list has.</summary>
/// <param name="Unit">What the number counts, in the plural; empty for a bare count.</param>
/// <param name="Least">The least the field takes, or null.</param>
/// <param name="Most">The most the field takes, or null.</param>
/// <param name="Above">Whether the number has to be more than <paramref name="Least"/>.</param>
public sealed record NumberIn(string Unit = "", double? Least = null, double? Most = null, bool Above = false) : FieldTakes<double?>
{
    public override string Fault => FieldFaults.OutOfRange;

    public override string Spoken(IReadOnlyCollection<string> ids) => (Least, Most) switch
    {
        ({ } least, { } most) => $"{Counted(least)} to {Counted(most)}",
        ({ } least, null) => Above ? $"more than {Counted(least)}" : $"at least {Counted(least)}",
        (null, { } most) => $"at most {Counted(most)}",
        _ => "any number",
    };

    public override FieldMiss? Miss(double? value, FieldRow row, IReadOnlyCollection<string> ids)
    {
        var number = value!.Value;
        var beyond = number < Least ? $"less than {Counted(Least.Value)}"
            : Above && number <= Least ? $"not more than {Counted(Least.Value)}"
            : number > Most ? $"more than {Counted(Most.Value)}"
            : null;
        return beyond is null ? null
            : new(Written(number), $"has {Of(row.Noun)}{Counted(number)}, {beyond}", new Measurement(number, Least, Most));
    }

    private string Of(string noun) =>
        noun == Unit ? "" : $"{("aeiou".Contains(noun[0]) ? "an" : "a")} {noun} of ";

    private string Counted(double number) =>
        Unit.Length == 0 ? Written(number) : $"{Written(number)} {(number == 1 ? Unit.TrimEnd('s') : Unit)}";

    private static string Written(double number) => number.ToString("0.##", CultureInfo.InvariantCulture);
}

/// <summary>A number and the least it may be where it stands.</summary>
/// <param name="Unit">What the number counts, in the plural.</param>
public sealed record NumberOver(string Unit) : FieldTakes<(double Number, double Least)?>
{
    public override string Fault => FieldFaults.OutOfRange;

    public override string Spoken(IReadOnlyCollection<string> ids) => $"a number of {Unit} that grows with the rest of the statement";

    public override FieldMiss? Miss((double Number, double Least)? value, FieldRow row, IReadOnlyCollection<string> ids) =>
        new NumberIn(Unit, Least: Math.Ceiling(Math.Round(value!.Value.Least * 10, 6)) / 10).Miss(value.Value.Number, row, ids);
}

/// <summary>Numbers that all have an end, read as the name of the first field that holds one without, or null.</summary>
public sealed record FiniteNumbers : FieldTakes<string?>
{
    public override string Fault => FieldFaults.OutOfRange;

    public override string Spoken(IReadOnlyCollection<string> ids) => "finite numbers";

    public override FieldMiss? Miss(string? value, FieldRow row, IReadOnlyCollection<string> ids) =>
        new(value!, $"holds a number in `{value}` that is not finite");
}

/// <summary>An id stated elsewhere.</summary>
/// <param name="In">Where the id is stated, if not in the same document.</param>
public sealed record StatedId(string? In = null) : FieldTakes<string?>
{
    public override string Fault => FieldFaults.Unresolved;

    public override string Spoken(IReadOnlyCollection<string> ids) =>
        ids.Count == 0 ? $"an id the {In ?? "document"} states" : Listed(ids);

    public override FieldMiss? Miss(string? value, FieldRow row, IReadOnlyCollection<string> ids) =>
        ids.Contains(value!) ? null
            : new(value!, $"names the {row.Noun} '{value}', which "
                + (ids.Count is > 0 and <= 24 ? $"is not {Listed(ids)}" : $"the {In ?? row.Document} does not have"));
}

/// <summary>An id nothing else in the document has.</summary>
public sealed record OwnId : FieldTakes<string?>
{
    public override string Fault => FieldFaults.Duplicate;

    public override bool OncePerValue => true;

    public override string Spoken(IReadOnlyCollection<string> ids) => "an id stated once";

    public override FieldMiss? Miss(string? value, FieldRow row, IReadOnlyCollection<string> ids) =>
        ids.Count(id => id == value) is > 1 and var times ? new(value!, $"has the {row.Noun} '{value}', stated {times} times") : null;
}

/// <summary>Anything, as long as the field is stated.</summary>
public sealed record AnyValue : FieldTakes<object?>
{
    public override string Fault => FieldFaults.Required;

    public override string Spoken(IReadOnlyCollection<string> ids) => "any value";

    public override FieldMiss? Miss(object? value, FieldRow row, IReadOnlyCollection<string> ids) => null;
}

/// <summary>Nothing, on a map that states starting points.</summary>
public sealed record NothingBesideStarts : FieldTakes<object?>
{
    public override string Fault => FieldFaults.Unknown;

    public override string Spoken(IReadOnlyCollection<string> ids) => "nothing beside starts";

    public override FieldMiss? Miss(object? value, FieldRow row, IReadOnlyCollection<string> ids) =>
        new($"{value}", $"has a {row.Noun}");
}
