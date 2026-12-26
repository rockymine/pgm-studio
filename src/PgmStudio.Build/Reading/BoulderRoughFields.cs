using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The <c>rough</c> of a boulder recipe and how a message names the recipe.</summary>
/// <param name="Rough">The stated edge.</param>
/// <param name="Named">The recipe, in words.</param>
public sealed record BoulderRough(StatedRough Rough, string Named);

/// <summary>The checked fields of the <c>rough</c> of a boulder recipe, which states a share and nothing else.</summary>
public static class BoulderRoughFields
{
    private const string Dressing = "dressing", Field = "styles.*.rough";

    /// <summary>Every checked field.</summary>
    public static IReadOnlyList<FieldRow<BoulderRough>> Rows { get; } =
    [
        new FieldRow<BoulderRough, double?>(Dressing, $"{Field}.share", "share", DressingRules.UnreadableField, Severity.Refusal,
            new NumberIn("", Least: 0, Most: OutlineFields.RoughShareMost), stated => [Place(stated, "share", stated.Rough.Share)], MustState: true),
        LeftOut("cell", "the bumps are as wide as the triangles of the rock", rough => rough.Cell),
        LeftOut("seed", "each placement has its own", rough => rough.Seed),
    ];

    /// <summary>What is wrong with the <c>rough</c> of the recipe a message calls <paramref name="named"/>.</summary>
    public static Findings Check(StatedRough rough, string named) => FieldCheck.Of(Rows, new BoulderRough(rough, named));

    private static FieldRow<BoulderRough> LeftOut(string field, string reason, Func<StatedRough, double?> read) =>
        new FieldRow<BoulderRough, string?>(Dressing, $"{Field}.{field}", field, DressingRules.UnreadableField, Severity.Refusal,
            new TextThat($"left out: {reason}", _ => false),
            stated => [Place(stated, field, read(stated.Rough)?.ToString(System.Globalization.CultureInfo.InvariantCulture))]);

    private static FieldPlace<TValue> Place<TValue>(BoulderRough stated, string field, TValue value) =>
        new($"rough.{field}", value, stated.Named, [stated.Named]);
}
