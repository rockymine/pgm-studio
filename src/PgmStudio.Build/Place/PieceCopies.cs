using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Build.Place;

/// <summary>One placed piece with its copies, which stand together or not at all.</summary>
/// <param name="Piece">The piece as its document states it.</param>
/// <param name="Pieces">The authored piece, then its copies in the order of the symmetry.</param>
public sealed record PieceCopies<T>(T Piece, IReadOnlyList<Piece> Pieces) where T : PlacedPiece
{
    /// <summary>The id of the authored piece.</summary>
    public PieceId Id => Pieces[0].Id;

    /// <summary>For each piece, the frame that carries the map as its author drew it onto that copy.</summary>
    public IReadOnlyList<Frame> Carries { get; } =
        [.. Pieces.Select(piece => Pieces[0].Placement.Frame.Inverse().Then(piece.Placement.Frame))];
}

/// <summary>Finds the copies of a statement in the piece list.</summary>
public static class PieceCopies
{
    /// <summary>The pieces in runs of one statement and one operation, the pieces of a ground being one run.</summary>
    public static IEnumerable<IReadOnlyList<Piece>> Runs(IEnumerable<Piece> pieces, Func<Piece, object> operation)
    {
        List<Piece> run = [];
        foreach (var piece in pieces)
        {
            if (run.Count > 0 && (!operation(run[0]).Equals(operation(piece)) || !OneStatement(run[0], piece)))
            {
                yield return run;
                run = [];
            }
            run.Add(piece);
        }
        if (run.Count > 0) yield return run;
    }

    private static bool OneStatement(Piece one, Piece other) =>
        ReferenceEquals(one.Settings, other.Settings) || one.Settings is GroundSettings && other.Settings is GroundSettings;

    /// <summary>The pieces of one kind among <paramref name="pieces"/>, each with its copies.</summary>
    public static IEnumerable<PieceCopies<T>> Among<T>(IEnumerable<Piece> pieces) where T : PlacedPiece =>
        Runs(pieces, piece => piece.Id.Kind).Where(run => run[0].Settings is T).Select(run => new PieceCopies<T>((T)run[0].Settings!, run));
}
