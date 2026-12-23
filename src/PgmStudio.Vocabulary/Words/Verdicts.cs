namespace PgmStudio.Vocabulary;

/// <summary>The words a verdict is said in: a <see cref="Severity"/>, or a report where there is none.</summary>
public static class Verdicts
{
    /// <summary>The work stops.</summary>
    public const string Refusal = "refusal";

    /// <summary>One piece is left out.</summary>
    public const string Decline = "decline";

    /// <summary>The work goes ahead with a remark.</summary>
    public const string Complaint = "complaint";

    /// <summary>A reading without a judgement.</summary>
    public const string Report = "report";

    /// <summary>Every verdict, worst first.</summary>
    public static readonly string[] All = [Refusal, Decline, Complaint, Report];

    /// <summary>The word for <paramref name="severity"/>.</summary>
    public static string Of(Severity? severity) => severity switch
    {
        Severity.Refusal => Refusal,
        Severity.Decline => Decline,
        Severity.Complaint => Complaint,
        _ => Report,
    };
}
