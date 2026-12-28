using PgmStudio.World;
using PgmStudio.Build.Reading;
using System.Globalization;
using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>The words every read that answers findings takes to list fewer of them.</summary>
internal static class FindingQuery
{
    /// <summary>The words as the schema publishes them.</summary>
    public static readonly QueryWord[] Words =
    [
        .. StepWords.Words,
        new("at", "List only the findings that touch one column, as two whole numbers `x,z`: those that name a block in it, and those about a "
            + "piece or a zone that covers it."),
        new("verdict", "List only the findings of one verdict.", Verdicts.All),
    ];

    private static readonly string[] OfTheRecord = ["stage", "from", "to", "masks"];

    /// <summary>The words of a read that builds no record.</summary>
    public static readonly QueryWord[] DrawnWords = [.. Words.Where(word => !OfTheRecord.Contains(word.Name))];

    /// <summary>The filter the request states, or null once refused.</summary>
    /// <param name="http">The request, answered here where a word does not read.</param>
    /// <param name="intent">What the map is played for, read only for a piece.</param>
    /// <param name="built">The built map, or null; read for record words.</param>
    /// <param name="layoutJson">The sketch layout, or null; read with the built map.</param>
    /// <param name="ct">Cancels the read.</param>
    /// <param name="drawn">Whether the findings are of the drawn board, which have no step.</param>
    public static async Task<FindingFilter?> ReadAsync(
        HttpContext http, Func<Task<MapIntent>> intent, Func<Task<BuiltWorld?>> built, Func<Task<string?>> layoutJson, CancellationToken ct,
        bool drawn = false)
    {
        if (drawn && OfTheRecord.FirstOrDefault(word => Stated(http, word) is not null) is { } unread)
        {
            await Refusals.UnreadableAsync(http, "word of another read",
                $"`{unread}` is not a word of `/findings`, `GET /map/{{slug}}/preflight` takes it", ct, field: unread);
            return null;
        }

        var (at, verdict) = (Stated(http, "at"), Stated(http, "verdict"));
        if (verdict is not null && Array.IndexOf(Verdicts.All, verdict) < 0)
        {
            await Refusals.UnreadableAsync(http, "no such verdict", $"the verdict '{verdict}' is not one of {string.Join(", ", Verdicts.All)}", ct, field: "verdict");
            return null;
        }
        Column? column = null;
        if (at is not null)
        {
            if (Column(at) is not { } read)
            {
                await Refusals.UnreadableAsync(http, "unreadable column", Unreadable(at), ct, field: "at");
                return null;
            }
            column = read;
        }

        var needsRecord = column is not null || Stated(http, "from") is not null || Stated(http, "to") is not null || Stated(http, "masks") is not null
            || StepWords.Listed(Stated(http, "piece") ?? "").Any(word => PieceKinds.All.Contains(word) || word.StartsWith(PieceKinds.Fix + ":", StringComparison.Ordinal));
        var world = needsRecord ? await built() : null;
        var layout = world is null ? null : await layoutJson();
        var names = layout is null ? [] : StagedWorld.StagesOf(layout);
        var stages = new Lazy<IReadOnlyDictionary<string, int>>(() => RecordStages.Through(world!.Provenance, layout!));
        if (await StepWords.ReadAsync(http, intent, world?.Provenance, stages, names, layout, refusesUnknown: false, ct) is not { } words) return null;

        var filter = new FindingFilter(words.Pieces?.Names.SelectMany(piece => piece).ToList(), column is { } stood ? (stood.X, stood.Z) : null,
            column is { } held ? (world is null ? [] : Standing(world, held)) : null, verdict)
        {
            OfKind = words.Pieces is { Kinds.Count: > 0 } pieces ? subject => OfKind(world, pieces.Kinds, subject) : null,
            Runs = words.Pieces is { Runs.Count: > 0 } runs && world is not null
                ? world.Provenance.Steps.Where(step => step.Move is { } move && runs.Runs.Contains(move)).Select(step => step.Index + 1).ToHashSet() : null,
            Stages = words.Stages, After = Stated(http, "from") is null ? null : words.After, Through = words.Through,
            Block = Blocks(words, world, layout),
        };
        return filter;
    }

    private static bool OfKind(BuiltWorld? built, IReadOnlyList<string> kinds, string subject)
    {
        var word = PieceWord.Of(subject);
        if (word.Kind is not { } kind) return false;
        return kinds.Contains(kind) || (built is not null && kinds.Any(named => built.Provenance.Is(new PieceId(kind, word.Unit, word.Image ?? 0), named)));
    }

    private static Func<int, int, int, bool>? Blocks(StepWords words, BuiltWorld? built, string? layoutJson)
    {
        var box = words.Box;
        var holds = words.Masks.Count > 0 && built is not null && layoutJson is not null
            ? RecordMoments.Holding(new RecordSource(built.Provenance, built.Intent.Symmetry ?? Fold.None, built.Enclosures ?? [],
                DressingScope.StackWaterOf(layoutJson), built.Regions), built.World, words.Masks)
            : null;
        if (box is null && words.Masks.Count == 0) return null;
        return (x, y, z) => (box is not { } volume || (volume.Footprint.Contains(new Column(x, z)) && y >= volume.MinY && y <= volume.LastY))
            && (words.Masks.Count == 0 || holds?.Invoke(x, y, z) is true);
    }

    private static IReadOnlyList<PieceWord> Standing(BuiltWorld built, Column column) => PieceNames.Called(built.Intent,
    [
        .. built.Provenance.StackAt(column.X, column.Z).SelectMany(held => new[] { held.Piece, built.Provenance.WholePieceOf(held.Piece) }).Distinct()
            .Select(held => PieceWord.Of(held.ToString())),
        .. PlayPieces.Of(built.Intent).Where(piece => piece.Holds(column)).Select(piece => new PieceWord(piece.Kind, piece.Id, null)),
    ]);

    /// <summary>The column <paramref name="at"/> states as <c>x,z</c>, or null.</summary>
    public static (int X, int Z)? Column(string? at) =>
        (at ?? "").Split(',', StringSplitOptions.TrimEntries) is [var first, var second]
        && int.TryParse(first, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var x)
        && int.TryParse(second, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var z) ? (x, z) : null;

    /// <summary>What a column that does not read is refused with.</summary>
    public static string Unreadable(string? at) => $"the request's `at` '{at}' is not two whole numbers x,z";

    /// <summary>The value of the query word <paramref name="word"/>, or null where it is absent or empty.</summary>
    public static string? Stated(HttpContext http, string word) => http.Request.Query[word].ToString() is { Length: > 0 } stated ? stated : null;
}
