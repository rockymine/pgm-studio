using System.Text.Json;
using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>Writes <see cref="Severity"/> as the lowercase word every caller reads it as, so the enum and the
/// wire spell it once.</summary>
public sealed class SeverityConverter() : JsonStringEnumConverter<Severity>(JsonNamingPolicy.CamelCase);

/// <summary>The verdict of a <see cref="Finding"/>, worst first; a finding with none is a report.</summary>
[JsonConverter(typeof(SeverityConverter))]
public enum Severity
{
    /// <summary>The document is not built, stored or exported. What the author asked for cannot be made, and
    /// making something else instead would hand back a map they did not ask for.</summary>
    Refusal,

    /// <summary>The work happened and this one piece of what the author wrote is not in it. A tree, a
    /// boulder or a building the dressing pass could not seat is <b>not in the world</b> — the map built, and
    /// the thing they drew is gone from it. Not a refusal, because the map is there and is playable; not a
    /// complaint, because there is nothing to ignore: the input did not survive, and a caller reading a 2xx
    /// has no other way to learn that.</summary>
    Decline,

    /// <summary>A complaint the author may ignore. The work proceeds, everything they wrote is in it, and the
    /// finding rides along — which goal a map carries, a goal built in a material its size is wrong for, a
    /// goal topping out over the build ceiling: all real remarks, none of them the tool's to overrule.
    /// A finding that says something was <em>dropped</em> is a <see cref="Decline"/>, not this.</summary>
    Complaint,
}

/// <summary>One thing wrong with something an author wrote, in the one shape every gate answers in and the wire carries.</summary>
/// <param name="Rule">The id of its rule, or null where it has none.</param>
/// <param name="Message">What is wrong, in the author's terms, with the measured numbers.</param>
/// <param name="Severity">The verdict, or null for a report; a refusal unless stated.</param>
/// <param name="Field">The document field at fault, where one is nameable.</param>
/// <param name="Subjects">The ids the fault is about, for an editor to highlight.</param>
/// <param name="Cites">The open task that resolves it, where there is one.</param>
/// <param name="Suggestions">Changes that each settle it, the smallest first; absent without one.</param>
/// <param name="Measured">The number measured and the range it is held to.</param>
/// <param name="Fault">What is wrong with the field, where one is at fault.</param>
public sealed record Finding(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Rule,
    string Message,
    Severity? Severity = Severity.Refusal,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Field = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Subjects = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Cites = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<DocumentEdit>? Suggestions = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Measurement? Measured = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] FieldFault? Fault = null)
{
    /// <summary>A finding read from JSON, where an absent severity is a report.</summary>
    [JsonConstructor]
    public Finding(string? Rule, string Message, Severity? Severity) : this(Rule, Message, Severity, Field: null) { }

    /// <summary>The verdict as <see cref="RulePolicy"/> answers it, absent on the wire for a report.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Severity? Severity { get; init; } = RulePolicy.Apply(Rule, Severity);

    /// <summary>The name of the rule or the criterion, in words.</summary>
    public string Name { get; init; } = RuleNames.NameOf(Rule);

    /// <summary>What it is about, one word.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull), WordSet(typeof(CriteriaGroups))]
    public string? Group { get; init; } = RuleNames.GroupOf(Rule);

    /// <summary>The stage of the build that brought it in; absent for a fault of a document and for one about the whole map.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull), WordSet(typeof(BuildStages))]
    public string? Stage { get; init; }

    /// <summary>The step of the build record that brought it in, numbered as the record read numbers them; absent where
    /// none did.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Step { get; init; }

    /// <summary>The blocks it is about; absent where it names none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FoundBlocks? Blocks { get; init; }

    /// <summary>What the subject was measured to; absent where it is measured alone.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Against { get; init; }

    /// <summary>The pieces that caused it, the largest share first; absent where the build log names none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<FoundCause>? Causes { get; init; }

    /// <summary>What tells its rule from another: the id, or the name where it has none.</summary>
    [JsonIgnore]
    public string Key => Rule ?? Name;

    /// <summary>The verdict in one word, "report" where there is none.</summary>
    [JsonIgnore]
    public string Verdict => Verdicts.Of(Severity);

    /// <summary>The finding on one line: the verdict, the name with the id after it, the message and the field.</summary>
    [JsonIgnore]
    public string Line => $"{Verdict} {Name}{(Rule is null || Rule == Name ? "" : $" ({Rule})")}: {Told}{(Field is null ? "" : $" ({Field})")}{Introduced}";

    private string Introduced => (Step, Stage) switch
    {
        ({ } step, var stage) => $" [{stage}, step {step}]",
        (null, { } stage) => $" [{stage}]",
        _ => "",
    };

    private string Told => Message.StartsWith($"{Name} fails ", StringComparison.Ordinal) ? Message[(Name.Length + 1)..] : Message;

    /// <summary>The implicated ids, never null. A reader of the wire takes <see cref="Subjects"/>, which is
    /// absent rather than empty when the gate indicted nothing.</summary>
    [JsonIgnore]
    public IReadOnlyList<string> SubjectIds => Subjects ?? [];

    /// <summary>Whether this finding stops the work.</summary>
    [JsonIgnore]
    public bool Refuses => Severity == Vocabulary.Severity.Refusal;

    /// <summary>Whether what it names is missing from the world.</summary>
    [JsonIgnore]
    public bool Declines => Severity == Vocabulary.Severity.Decline;

    /// <summary>The report that checks did not answer, its <paramref name="subjects"/> the checks in words.</summary>
    public static Finding NotAsked(string message, params IEnumerable<string> subjects) =>
        new(ExportRules.NotAsked, message, Severity: null, Subjects: [.. subjects]);

    /// <summary>The same finding, a refusal turned into a complaint.</summary>
    public Finding AsComplaint() =>
        Refuses ? this with { Severity = Vocabulary.Severity.Complaint } : this;

    /// <summary>One sentence for a whole list, for the <c>message</c> beside the findings on the wire. A caller
    /// with nothing to say gets an empty string rather than a sentence about having nothing to say.</summary>
    public static string Summarize(IEnumerable<Finding> findings) =>
        string.Join("; ", findings.Select(finding => finding.Message));
}
