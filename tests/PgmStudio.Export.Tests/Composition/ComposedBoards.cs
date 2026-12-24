using PgmStudio.Export.Authors.Composition;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Measures;
using System.Collections.Concurrent;

namespace PgmStudio.Export.Tests.Composition;

/// <summary>The boards the test sweeps read, each composed once for the whole run.</summary>
internal static class ComposedBoards
{
    private static readonly ConcurrentDictionary<(int, int, FoldMode, ulong, int), Lazy<ComposedStages>> Held = new();

    /// <summary>The board <paramref name="request"/> composes, shared by every test that asks for it.</summary>
    public static ComposedStages Of(ComposeRequest request) =>
        Held.GetOrAdd((request.PlayersPerTeam, request.Teams, request.Symmetry, request.Seed, request.Cell),
            _ => new Lazy<ComposedStages>(() => Composer.ComposeStages(request))).Value;

    /// <summary>What a criterion reads of a composed board's sketch, at the board's own cell.</summary>
    public static Space SpaceOf(ComposedStages stages)
    {
        var sketch = ComposedSketch.Of(stages);
        return BoardReading.Space(sketch.Layout.ToJson(), sketch.Intent, stages.Plan.Cell)
            ?? throw new InvalidOperationException("the composed board builds no ground");
    }

    /// <summary>Whether a rectangle is one of the crossing's stones, by its id.</summary>
    public static bool IsStone(string id) => id.StartsWith(MidCarver.StoneIdPrefix, StringComparison.Ordinal);
}
