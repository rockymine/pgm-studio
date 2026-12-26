using PgmStudio.Build.Builder;
using PgmStudio.Build.Lay;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>How the steps of a build record answer to the names <c>stage=</c> takes.</summary>
/// <param name="Named">The ground move of each ground step, by index.</param>
/// <param name="Through">For each stage name, how many steps it covers.</param>
public sealed record RecordStages(IReadOnlyDictionary<int, string> Named, IReadOnlyDictionary<string, int> Through)
{
    /// <summary>The names of <paramref name="record"/>, built from these documents.</summary>
    /// <param name="record">The build record.</param>
    /// <param name="layoutJson">The sketch layout it was built from.</param>
    /// <param name="intent">What the map is played for.</param>
    /// <param name="placesJson">The named places, or null.</param>
    public static RecordStages Of(WorldProvenance record, string layoutJson, MapIntent intent, string? placesJson = null)
    {
        var moves = PieceReader.Read(layoutJson, intent, placesJson).Pieces.Select(piece => piece.Settings).OfType<ILaysGround>()
            .SelectMany(piece => piece.Moves)
            .Where(move => move.Courses.Count > 0 || move.Removed.Count > 0).OrderBy(move => move.Turn).ToList();

        var (named, last, next) = (new Dictionary<int, string>(), new Dictionary<string, int>(StringComparer.Ordinal), 0);
        foreach (var step in record.Steps.Where(step => step.Stage == BuildStages.Ground))
        {
            var at = moves.FindIndex(next, move => move.Piece == step.Piece);
            if (at < 0) continue;
            next = at + 1;
            if (moves[at].Of?.Name is not { } name) continue;
            named[step.Index] = name;
            last[name] = step.Index + 1;
        }

        var through = new Dictionary<string, int>(StringComparer.Ordinal);
        var position = 0;
        foreach (var name in StagedWorld.StagesOf(layoutJson))
            through[name] = position = Math.Max(position, ProducedThrough(record, last, name));
        return new RecordStages(named, through);
    }

    private static int ProducedThrough(WorldProvenance record, Dictionary<string, int> moves, string name)
    {
        var stage = Array.IndexOf(BuildStages.All, name);
        var steps = stage >= 0
            ? record.Steps.Where(step => Array.IndexOf(BuildStages.All, step.Stage) <= stage)
            : record.Steps.Where(step => GroundMove.NameOf(step.Piece.Kind, step.Piece.Unit) == name && step.Piece.Kind == PieceKinds.Carve);
        return Math.Max(moves.GetValueOrDefault(name), steps.Select(step => step.Index + 1).DefaultIfEmpty().Max());
    }

    /// <summary>The counted name of <paramref name="step"/> where its fix ran before, else null.</summary>
    public string? RepeatOf(BuildStep step) =>
        step.Piece.Kind == PieceKinds.Fix && Named.TryGetValue(step.Index, out var name) && name.Contains(" #", StringComparison.Ordinal) ? name : null;
}
