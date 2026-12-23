using PgmStudio.Geom;
using System.Collections.Concurrent;
using PgmStudio.Build.Composition;

namespace PgmStudio.Pgm.Tests.Compose;

/// <summary>The boards the test sweeps read, each composed once for the whole run.</summary>
internal static class ComposedBoards
{
    private static readonly ConcurrentDictionary<(int, int, FoldMode, ulong, int), Lazy<ComposedStages>> Held = new();

    /// <summary>The board <paramref name="request"/> composes, shared by every test that asks for it.</summary>
    public static ComposedStages Of(ComposeRequest request) =>
        Held.GetOrAdd((request.PlayersPerTeam, request.Teams, request.Symmetry, request.Seed, request.Cell),
            _ => new Lazy<ComposedStages>(() => Composer.ComposeStages(request))).Value;

    /// <summary>Whether a rectangle is one of the crossing's stones, by its id.</summary>
    public static bool IsStone(string id) => id.StartsWith(MidCarver.StoneIdPrefix, StringComparison.Ordinal);
}
