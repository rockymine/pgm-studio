using PgmStudio.Build.Builder;
using PgmStudio.Build.Lay;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>How far into a build record each name <c>stage=</c> takes reaches.</summary>
public static class RecordStages
{
    /// <summary>For each stage name of the layout, how many steps of <paramref name="record"/> it covers.</summary>
    /// <param name="record">The build record.</param>
    /// <param name="layoutJson">The sketch layout it was built from.</param>
    public static IReadOnlyDictionary<string, int> Through(WorldProvenance record, string layoutJson)
    {
        var moves = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var step in record.Steps)
            if (step.Move is { } move) moves[move] = step.Index + 1;

        var through = new Dictionary<string, int>(StringComparer.Ordinal);
        var position = 0;
        foreach (var name in StagedWorld.StagesOf(layoutJson))
            through[name] = position = Math.Max(position, ProducedThrough(record, moves, name));
        return through;
    }

    private static int ProducedThrough(WorldProvenance record, Dictionary<string, int> moves, string name)
    {
        var stage = Array.IndexOf(BuildStages.All, name);
        var steps = stage >= 0
            ? record.Steps.Where(step => Array.IndexOf(BuildStages.All, step.Stage) <= stage)
            : record.Steps.Where(step => GroundMove.NameOf(step.Piece.Kind, step.Piece.Unit) == name && step.Piece.Kind == PieceKinds.Carve);
        return Math.Max(moves.GetValueOrDefault(name), steps.Select(step => step.Index + 1).DefaultIfEmpty().Max());
    }
}
