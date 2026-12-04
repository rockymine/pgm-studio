using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>
/// What may be done to a map next, from where it has got to.
///
/// <para><b>A progress is a progress marker, not a lock.</b> <c>flow.md</c>'s one-way flow means nothing reads
/// back up — a later level never writes into an earlier one — not that a configured map may never be drawn
/// again. So this names the moves a driver would reach for from here and nothing refuses on the progress.</para>
///
/// <para><b>The layers decide more than the progress does.</b> A move is offered when the documents it reads are
/// stored rather than when the progress is right — finishing a drawing needs a drawing — and the progress only orders
/// them: it says which move is the one the author was about to make.</para>
/// </summary>
public static class MapMoves
{
    public static IReadOnlyList<MapMove> From(string progress, MapArtifacts layers) =>
    [
        .. Every(progress, layers).OrderByDescending(move => move.Next),
    ];

    private static IEnumerable<MapMove> Every(string progress, MapArtifacts layers)
    {
        if (layers.Sketch)
        {
            yield return new MapMove("draw", "PUT /api/map/{slug}/sketch", Next: progress == MapProgress.Sketch);
            yield return new MapMove("declare the drawing done", "POST /api/map/{slug}/sketch/finish",
                Next: progress == MapProgress.Sketch);
        }

        yield return new MapMove("state what the map is played for", "PUT /api/map/{slug}/intent",
            Next: progress == MapProgress.Configure);

        if (layers.Intent || layers.World)
            yield return new MapMove("export the world", "GET /api/map/{slug}/export",
                Next: progress == MapProgress.Edit);
    }
}
