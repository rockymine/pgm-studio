namespace PgmStudio.Vocabulary;

/// <summary>What a gate answers where it stops an operation, for the layer that speaks HTTP to render.</summary>
/// <param name="Status">The HTTP status: 400, 404, 409 or 422.</param>
/// <param name="Error">The short label of the gate, such as <c>unknown gamemode</c>.</param>
/// <param name="Findings">Every finding that refused, in the order raised.</param>
public sealed record Refusal(int Status, string Error, IReadOnlyList<Finding> Findings)
{
    /// <summary>A refusal of the findings given.</summary>
    public static Refusal At(int status, string error, params Finding[] findings) => new(status, error, findings);

    /// <summary>The findings' sentences in one line.</summary>
    public string Message => Finding.Summarize(Findings);
}
