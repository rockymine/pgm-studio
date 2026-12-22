using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Build.Reading;

/// <summary>Reads a map's documents into the list of pieces the builder runs.</summary>
public static class PieceReader
{
    /// <summary>The map with its team images made, its pieces named and listed in build order.</summary>
    public static ReadMap Read(MapIntent intent, BuildOptions options)
    {
        var map = new ReadMap(PieceNames.Assign(SymmetryExpander.Expand(intent with { ScoreBoxes = Faced(intent) })), options);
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
