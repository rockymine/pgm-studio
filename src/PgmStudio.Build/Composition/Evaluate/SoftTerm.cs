using PgmStudio.Criteria;
using PgmStudio.Vocabulary;
namespace PgmStudio.Build.Composition.Evaluate;

/// <summary>A term measuring one value on a board and scoring how far it lies outside the limit the term states.</summary>
public abstract class SoftTerm : ILayoutTerm
{
    public abstract string Id { get; }
    public abstract string RuleId { get; }
    public TermKind Kind => TermKind.Soft;

    /// <inheritdoc cref="ILayoutTerm.Verdict"/>
    public virtual Severity? Verdict => Severity.Complaint;

    /// <summary>The range the value is held to.</summary>
    public abstract Limit Limit { get; }

    /// <summary>The measured value, or null where the board has nothing to measure it on.</summary>
    public abstract double? Value(EvalContext ctx);

    /// <summary>What <see cref="Value"/> is counted in, which is how the message and the rule state it.</summary>
    public abstract MeasureUnit Unit { get; }

    /// <summary>The finding's message up to its limit: the thing the value was measured on, by kind and id, and
    /// the value itself, already written in <see cref="Unit"/> — "wool 'w-left' has a walking distance of 18
    /// blocks to the crossing". The base adds the edge it broke.</summary>
    protected abstract string Reads(EvalContext ctx, string value);

    /// <summary>The piece/zone ids the metric implicates (for editor highlight); empty by default.</summary>
    protected virtual IReadOnlyList<string> Subjects(EvalContext ctx) => [];

    /// <summary>Drawable evidence for a violation, the metric drawn against its limit; none by default.</summary>
    protected virtual IReadOnlyList<Evidence> Evidence(EvalContext ctx, double value, Limit limit) => [];

    /// <summary>The term's own limit from <paramref name="low"/> to <paramref name="high"/>, both met.</summary>
    protected Limit Held(double low, double high) => new(Id, low, high, Measures.Word(Unit));

    public TermScore Measure(EvalContext ctx) => Measure(ctx, Limit);

    /// <summary>The term scored against <paramref name="limit"/> in place of its own.</summary>
    public TermScore Measure(EvalContext ctx, Limit limit)
    {
        if (Value(ctx) is not { } value || limit.Outside(value) is not (> 0 and var distance)) return TermScores.Clean(this);
        var edge = value > limit.High ? $"more than {Measures.Bound(limit.High.Value, Unit)}" : $"less than {Measures.Bound(limit.Low!.Value, Unit)}";
        return TermScores.Soft(this, distance, $"{Reads(ctx, Measures.Value(value, Unit))}, {edge}", Subjects(ctx), Evidence(ctx, value, limit),
            new Measurement(value, limit.Low, limit.High));
    }
}
