using System.Runtime.CompilerServices;
using System.Text.Json;
using PgmStudio.Build;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;

/// <summary>What the checks of the documents and of the walk answered about a built world, kept as long as that world.</summary>
internal static class KeptAnswers
{
    /// <summary>How many sets of documents a world keeps its answers for.</summary>
    public const int DocumentsPerWorld = 1;

    private static readonly ConditionalWeakTable<BuiltWorld, World> Worlds = new();

    /// <summary>What <paramref name="ask"/> answers of the documents <paramref name="built"/> was built from.</summary>
    public static Findings Documents(BuiltWorld built, MapDocuments documents, Func<Findings> ask) =>
        Worlds.GetOrCreateValue(built).Documents.Of(JsonSerializer.SerializeToUtf8Bytes(documents), ask);

    /// <summary>The walk over a built world without its searches, what the map breaks and what it meets, whatever its authors.</summary>
    /// <param name="built">The world walked.</param>
    /// <param name="doc">The map document as the export writes it.</param>
    /// <param name="documents">The stored documents.</param>
    public static (MapWalk Walk, Findings Answers, IReadOnlySet<(string Name, string Subject)> Met) Walk(BuiltWorld built, Dict doc, MapDocuments documents)
    {
        var rules = doc.Where(entry => entry.Key != "authors").ToDictionary();
        var kept = Worlds.GetOrCreateValue(built).Walks.Of(JsonSerializer.SerializeToUtf8Bytes(new { rules, documents }), () =>
        {
            var walk = MapWalk.Built(built, doc, documents);
            var judged = MapCriteria.Judged(walk);
            return new Walked(walk.Ground with { }, walk.Uneditable, walk.Eyes, walk.Unbreakable, MapCriteria.Of(walk, judged),
                judged.Where(judgement => judgement.Met).Select(judgement => (judgement.Criterion.Name, judgement.Named)).ToHashSet());
        });
        return (new MapWalk(doc, kept.Ground with { }, kept.Uneditable, kept.Eyes, built, kept.Unbreakable, documents), kept.Answers, kept.Met);
    }

    private sealed record Walked(WalkGround Ground, Columns? Uneditable, GoalEyes? Eyes, Findings? Unbreakable, Findings Answers,
        IReadOnlySet<(string Name, string Subject)> Met);

    private sealed class World
    {
        public Remembered<Findings> Documents { get; } = new(DocumentsPerWorld);

        public Remembered<Walked> Walks { get; } = new(DocumentsPerWorld);
    }
}
