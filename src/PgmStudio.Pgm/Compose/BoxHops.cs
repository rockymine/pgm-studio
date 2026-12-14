using PgmStudio.Pgm.Boards;
using PgmStudio.Pgm.Derive;
using PgmStudio.Pgm.Evaluate;
using PgmStudio.Pgm.Evaluate.Terms;

namespace PgmStudio.Pgm.Compose;

/// <summary>
/// The void hop (<c>G5</c>) read off the composer's own boxes: every two pieces of different landmasses that a
/// build band bridges along a straight span, and the void between them, held to <see cref="GapHopBand"/>'s
/// band. A sketch reads the hop only between the nearest edges of two landmasses; the composer holds every
/// bridged pair to it, because each pair is a crossing a player can build.
/// </summary>
public static class BoxHops
{
    /// <summary>The first bridged pair whose hop lies outside the band, as a violation of
    /// <paramref name="term"/>; null when every hop is in it.</summary>
    public static Violation? Violation(BoardModel plan, GapHopBand term)
    {
        foreach (var link in ContactGraph.Build(plan).GapLinks)
            if (link.Hop != 0 && (link.Hop < GapHopBand.MinHop || link.Hop > GapHopBand.MaxHop))
                return TermScores.Violated(term,
                    $"gap hop {link.Hop} outside {GapHopBand.MinHop}..{GapHopBand.MaxHop} between '{link.A}' and '{link.B}'",
                    [link.A, link.B]).Violation;
        return null;
    }
}
