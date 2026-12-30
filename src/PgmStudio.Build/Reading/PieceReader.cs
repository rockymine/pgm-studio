using PgmStudio.Build.Place;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>Reads a map's documents into the list of pieces the builder runs.</summary>
public static class PieceReader
{
    /// <summary>The map a layout, an intent and the places its paint rules name state.</summary>
    public static ReadMap Read(string layoutJson, MapIntent intent, string? placesJson = null)
    {
        var woolStyle = RoomStyleScope.StylesOf(layoutJson).Wool;
        intent = GoalRecipes.Resolved(intent, layoutJson);
        layoutJson = ProjectedLayout.Of(layoutJson, intent, wool => RoomFraming.ShellClearance(wool, woolStyle?.Style));
        return Read(intent, BuildOptions.OfSketch(layoutJson, placesJson) with { DoorsOf = WoolDoors.Over(layoutJson, intent) }, BuildGround.OfSketch(layoutJson));
    }

    /// <summary>The map with its team images made, its pieces named and listed in build order.</summary>
    public static ReadMap Read(MapIntent intent, BuildOptions options, BuildGround ground)
    {
        var map = new ReadMap((intent with { ScoreBoxes = Faced(intent) }).Played(), options, ground);
        return map with
        {
            Pieces = [.. ReaderTable.Rows.SelectMany(row => row.Pieces(map)).Select(RecipeCatalogue.Checked)],
            Answers = [.. ground.Raised.Select(said => said with { Stage = BuildStages.Ground }), .. RoomPieces.Raised(map).Select(said => said with { Stage = BuildStages.GamePieces }),
                .. FieldCheck.Of(GoalFields.Rows, map.Intent), .. map.Intent.Observer is null ? [] : IntentFields.Author.Of(map.Intent)],
        };
    }

    private static List<ScoreBoxIntent>? Faced(MapIntent intent)
    {
        var spawns = intent.Played().Spawns;
        return intent.ScoreBoxes?.Select(score => SideWords.OfWord(score.Door) is null
            && spawns.FirstOrDefault(spawn => IntentNaming.TeamId(spawn.Team) == IntentNaming.TeamId(score.Team)) is { } home
                ? score with { Door = Sides.Toward((score.Box.CentreX, score.Box.CentreZ), (home.Point.X, home.Point.Z)).Word() }
                : score).ToList();
    }
}
