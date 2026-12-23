namespace PgmStudio.Vocabulary;

/// <summary>One place in a document a field stands at.</summary>
/// <param name="Field">The path of the field.</param>
/// <param name="Value">What it states; null or an empty word where it states nothing.</param>
/// <param name="Owner">What the field belongs to, as a message names it.</param>
/// <param name="Subjects">The ids the fault is about.</param>
public sealed record FieldPlace<TValue>(string Field, TValue Value, string Owner, IReadOnlyList<string>? Subjects = null);

/// <summary>One field of a document that is checked, whatever type it is read as.</summary>
/// <param name="Document">The document, as a message names it.</param>
/// <param name="Field">The field, with <c>[]</c> for each entry of a list.</param>
/// <param name="Noun">What the field holds, in words.</param>
/// <param name="Rule">The id of the rule a fault cites.</param>
/// <param name="Verdict">The verdict of a fault, or null for a report.</param>
/// <param name="MustState">Whether the field has to be stated.</param>
public abstract record FieldRow(string Document, string Field, string Noun, string Rule, Severity? Verdict, bool MustState)
{
    /// <summary>The kinds of fault the row can answer.</summary>
    public abstract IReadOnlyList<string> Faults { get; }

    /// <summary>What the field takes, in words.</summary>
    public abstract string Taken { get; }
}

/// <summary>One field of a document of one type.</summary>
public abstract record FieldRow<TDocument>(string Document, string Field, string Noun, string Rule, Severity? Verdict, bool MustState)
    : FieldRow(Document, Field, Noun, Rule, Verdict, MustState)
{
    /// <summary>Every fault of the field in a document, one for each path and value.</summary>
    public abstract IEnumerable<Finding> Of(TDocument document);
}

/// <summary>One field of a document, what it takes and how it is read.</summary>
/// <param name="Document">The document, as a message names it.</param>
/// <param name="Field">The field, with <c>[]</c> for each entry of a list.</param>
/// <param name="Noun">What the field holds, in words.</param>
/// <param name="Rule">The id of the rule a fault cites.</param>
/// <param name="Verdict">The verdict of a fault, or null for a report.</param>
/// <param name="Takes">What the field takes.</param>
/// <param name="Places">Every place the field stands at in a document.</param>
/// <param name="MustState">Whether the field has to be stated.</param>
/// <param name="Ids">The ids a <see cref="StatedId"/> or an <see cref="OwnId"/> is held to.</param>
/// <param name="Reason">What a fault leads to, added to its message.</param>
public sealed record FieldRow<TDocument, TValue>(
    string Document, string Field, string Noun, string Rule, Severity? Verdict,
    FieldTakes<TValue> Takes, Func<TDocument, IEnumerable<FieldPlace<TValue>>> Places,
    bool MustState = false, Func<TDocument, IReadOnlyCollection<string>>? Ids = null,
    string? Reason = null)
    : FieldRow<TDocument>(Document, Field, Noun, Rule, Verdict, MustState)
{
    public override IReadOnlyList<string> Faults =>
        MustState && Takes.Fault != FieldFaults.Required ? [FieldFaults.Required, Takes.Fault] : [Takes.Fault];

    public override string Taken => Takes.Spoken([]);

    public override IEnumerable<Finding> Of(TDocument document)
    {
        var ids = Ids?.Invoke(document) ?? [];
        return Places(document)
            .Select(place => (Place: place, Fault: FaultOf(place.Value, ids)))
            .Where(found => found.Fault is not null)
            .GroupBy(found => (Takes.OncePerValue && found.Fault!.Value.Value is not null ? null : found.Place.Field,
                found.Fault!.Value.Kind, found.Fault.Value.Value))
            .Select(same => Said([.. same.Select(found => found.Place)], same.First().Fault!.Value, ids));
    }

    private (string Kind, string? Value, string Said, Measurement? Measured)? FaultOf(TValue value, IReadOnlyCollection<string> ids)
    {
        if (value is null or "") return MustState ? (FieldFaults.Required, null, $"has no {Noun}", null) : null;
        return Takes.Miss(value, this, ids) is { } miss ? (Takes.Fault, miss.Value, miss.Said, miss.Measured) : null;
    }

    private Finding Said(IReadOnlyList<FieldPlace<TValue>> places,
        (string Kind, string? Value, string Said, Measurement? Measured) fault, IReadOnlyCollection<string> ids)
    {
        var subjects = places.SelectMany(place => place.Subjects ?? []).Distinct(StringComparer.Ordinal).ToList();
        var others = places.Count - 1;
        var owners = places.Select(place => place.Owner).Distinct(StringComparer.Ordinal).Skip(1).ToList();
        var more = Takes.OncePerValue ? owners.Count == 0 ? "" : $", also by {string.Join(" and ", owners)}"
            : others == 0 ? "" : $", as {(others == 1 ? "does 1 other" : $"do {others} others")}";
        return new Finding(Rule, $"{places[0].Owner} {fault.Said}{more}{(Reason is null ? "" : $": {Reason}")}", Verdict, places[^1].Field,
            subjects.Count == 0 ? null : subjects, Measured: fault.Measured,
            Fault: new FieldFault(fault.Kind, Document, fault.Value, Takes.Spoken(ids)));
    }
}

/// <summary>The one check of the fields of a document.</summary>
public static class FieldCheck
{
    /// <summary>Every fault the rows find in a document, in the order of the rows.</summary>
    public static Findings Of<TDocument>(IEnumerable<FieldRow<TDocument>> rows, TDocument document) =>
        new(rows.SelectMany(row => row.Of(document)));
}
