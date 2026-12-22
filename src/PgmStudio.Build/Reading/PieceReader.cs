using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Build.Reading;

/// <summary>Reads a map's documents into the list of pieces the builder runs.</summary>
public static class PieceReader
{
    /// <summary>The map with its team images made, its pieces named and listed in build order.</summary>
    public static ReadMap Read(MapIntent intent, BuildOptions options)
    {
        intent = PieceNames.Assign(SymmetryExpander.Expand(intent with { ScoreBoxes = Faced(intent) }));
        var fold = intent.Symmetry ?? options.Symmetry;
        var map = new ReadMap(intent with
        {
            Flags = SymmetryExpander.FillFlags(intent.Flags, intent.Teams ?? [], fold),
            ScoreBoxes = intent.Teams is { Count: > 1 } players ? SymmetryExpander.FillScoreBoxes(intent.ScoreBoxes, players, fold) : intent.ScoreBoxes,
        }, options, fold);
        return map with { Pieces = [.. ReaderTable.Rows.SelectMany(row => row.Pieces(map)).Select(RecipeCatalogue.Checked)] };
    }

    private static List<ScoreBoxIntent>? Faced(MapIntent intent)
    {
        var spawns = SymmetryExpander.Expand(intent).Spawns;
        return intent.ScoreBoxes?.Select(score => SideWords.OfWord(score.Door) is null
            && spawns.FirstOrDefault(spawn => IntentNaming.TeamId(spawn.Team) == IntentNaming.TeamId(score.Team)) is { } home
                ? score with { Door = Sides.Toward((score.Box.CentreX, score.Box.CentreZ), (home.Point.X, home.Point.Z)).Word() }
                : score).ToList();
    }
}
