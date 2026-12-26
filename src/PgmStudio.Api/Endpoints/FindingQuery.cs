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
        new("piece", "List only the findings about one piece: its id as the column read names it, `house:kiosk#0`, or the id the author "
            + "gave it, `kiosk`, for every image of it. A name no finding holds answers an empty list."),
        new("at", "List only the findings that touch one column, as two whole numbers `x,z`: those that name a block in it, and those about a "
            + "piece or a zone that covers it."),
        new("verdict", "List only the findings of one verdict.", Verdicts.All),
    ];

    /// <summary>The filter the request states, or null where it was refused.</summary>
    /// <param name="http">The request, answered here where a word does not read.</param>
    /// <param name="intent">What the map is played for, read only for a piece.</param>
    /// <param name="built">The built map, or null; read only for a column.</param>
    /// <param name="ct">Cancels the read.</param>
    public static async Task<FindingFilter?> ReadAsync(
        HttpContext http, Func<Task<MapIntent>> intent, Func<Task<BuiltWorld?>> built, CancellationToken ct)
    {
        var (piece, at, verdict) = (Stated(http, "piece"), Stated(http, "at"), Stated(http, "verdict"));
        if (verdict is not null && Array.IndexOf(Verdicts.All, verdict) < 0)
        {
            await Refusals.UnreadableAsync(http, "no such verdict", $"the verdict '{verdict}' is not one of {string.Join(", ", Verdicts.All)}", ct, field: "verdict");
            return null;
        }
        var called = piece is null ? null : PieceNames.Called(await intent(), [PieceWord.Of(piece)]);
        if (at is null) return new FindingFilter(called, Verdict: verdict);
        if (Column(at) is not { } column)
        {
            await Refusals.UnreadableAsync(http, "unreadable column", Unreadable(at), ct, field: "at");
            return null;
        }
        return new FindingFilter(called, column, await built() is { } world ? Standing(world, column) : [], verdict);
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
