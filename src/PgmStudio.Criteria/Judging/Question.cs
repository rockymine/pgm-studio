using System.Globalization;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>A question asks one measure of a piece, as a criterion without a limit and without a verdict.</summary>
public static class Question
{
    /// <summary>The rules asking each piece measure, without the reads of a block group.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<Criterion>> Asked = CriteriaCatalogue.All
        .Where(criterion => criterion.Subject.Kind == SubjectKind.Piece && criterion.Over is null && MeasureCatalogue.Row(criterion.Reads)?.Read is not null)
        .GroupBy(criterion => criterion.Reads!.ToString()).OrderBy(of => of.Key, StringComparer.Ordinal)
        .Where(of => !of.All(criterion => criterion.Against is { } other && BlockGroups.Named(other.Word) is not null))
        .ToDictionary(of => of.Key, of => (IReadOnlyList<Criterion>)[.. of]);

    /// <summary>Whether the measure called <paramref name="words"/> needs another thing.</summary>
    public static bool NeedsOther(string words) => Asked[words].All(criterion => criterion.Against is not null);

    /// <summary>What the rules of <paramref name="words"/> measure to, each as <c>against</c> states it.</summary>
    public static IReadOnlyList<string> Others(string words) =>
        [.. Asked[words].Select(criterion => criterion.Against).OfType<Other>().Select(Spelled).Distinct(StringComparer.Ordinal)];

    /// <summary>Whether the rules of <paramref name="words"/> measure to an <c>own</c> or <c>enemy</c> thing.</summary>
    public static bool Sided(string words) => Asked[words].Any(criterion => criterion.Against?.Whose is Whose.Own or Whose.Enemy);

    /// <summary>Whether <paramref name="stated"/> names <c>own</c> or <c>enemy</c> where the measure reads it, and only there.</summary>
    public static bool SideFits(string words, string stated) => Owned(stated).Item1 is null != Sided(words);

    /// <summary>The other thing <paramref name="stated"/> names on the map, or null where a word of it names nothing.</summary>
    /// <param name="space">What the map holds.</param>
    /// <param name="words">The words of the measure asked.</param>
    /// <param name="stated">One word or a comma list, after <c>own</c> or <c>enemy</c>.</param>
    /// <param name="unnamed">The word that names nothing, where the answer is null.</param>
    public static Other? Called(Space space, string words, string stated, out string? unnamed)
    {
        unnamed = null;
        var (whose, rest) = Owned(stated);
        if (!SideFits(words, stated)) { unnamed = stated; return null; }
        var others = Asked[words].Select(criterion => criterion.Against).OfType<Other>().SelectMany(other => other.Subjects).ToList();
        var subjects = new List<Subject>();
        foreach (var item in rest.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var split = item.LastIndexOf(' ');
            var called = new Subject(SubjectKind.Piece, Called: item);
            if (ThingWords.Listed(item) || others.Any(other => other.Word == item)) subjects.Add(Subject.Each(item));
            else if (split > 0 && others.Any(other => other.Part is { } part && $"{other.Word} {part}" == item)) subjects.Add(Subject.Each(item[..split], item[(split + 1)..]));
            else if (space.Pieces.Any(piece => called.Names(space.Record, piece))) subjects.Add(called);
            else { unnamed = item; return null; }
        }
        if (subjects.Count == 0) { unnamed = stated; return null; }
        if (subjects is [{ Part: null } one]) return new Other(one.Word ?? one.Called!, whose, one.Called is null ? null : subjects);
        return Other.AnyOf(subjects) with { Whose = whose };
    }

    /// <summary>The report of the measure called <paramref name="words"/> taken of <paramref name="piece"/>, or null where it cannot be taken of it.</summary>
    public static Finding? Of(Space space, Subject piece, string words, Other? against, int within)
    {
        var row = MeasureCatalogue.Row(Asked[words][0].Reads)!;
        var least = row.Asked.Value == MeasureValue.Least;
        if (row.Read!(space, piece, against, least ? within : 1)?.ToList() is not { } readings) return null;
        var read = least && row.Asked.Found != MeasuredPlaces.ShapeEnd ? readings.MinBy(reading => reading.Value) : readings.MaxBy(reading => reading.Value);
        var nothing = least && row.Asked.Measure == MeasureName.Distance ? $"nothing within {within} blocks" : "none";
        var says = read?.Says
            ?? (read?.Value is { } number ? string.Create(CultureInfo.InvariantCulture, $"{number:0.##} {row.Counts ?? row.Unit.Spoken()}") : nothing);
        var where = read?.Where ?? [];
        var (places, count) = Places.Of(where);
        return new Finding(null, $"{piece.Stated}: {says}", null, Subjects: [piece.ToString()],
            Measured: read?.Value is { } measured ? new Measurement(measured, Measure: row.Asked.Measure, Unit: row.Unit) : null)
        {
            Name = words, Blocks = FoundBlocks.Of([.. where]) is { } found ? found with { Places = places, PlaceCount = count } : null, Against = read?.Against?.ToString(),
        };
    }

    /// <summary><paramref name="other"/> as <c>against</c> states it.</summary>
    public static string Spelled(Other other) =>
        (other.Whose is Whose.Own or Whose.Enemy ? $"{other.Whose.Value.Spoken()} " : "")
        + string.Join(",", other.Subjects.Select(subject => subject.Part is { } part ? $"{subject.Word} {part}" : subject.Word));

    private static (Whose?, string) Owned(string stated)
    {
        foreach (var whose in (ReadOnlySpan<Whose>)[Whose.Own, Whose.Enemy])
            if (stated.StartsWith($"{whose.Spoken()} ", StringComparison.Ordinal)) return (whose, stated[(whose.Spoken().Length + 1)..]);
        return (null, stated);
    }
}
