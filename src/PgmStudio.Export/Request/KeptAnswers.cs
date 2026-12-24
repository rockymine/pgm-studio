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

using Asked = IReadOnlyList<(string Gate, Findings Findings)>;
using Dict = Dictionary<string, object?>;

/// <summary>What the checks of the documents and of the walk answered about a built world, kept as long as that world.</summary>
internal static class KeptAnswers
{
    /// <summary>How many sets of documents a world keeps its answers for.</summary>
    public const int DocumentsPerWorld = 1;

    private static readonly ConditionalWeakTable<BuiltWorld, World> Worlds = new();

    /// <summary>What <paramref name="ask"/> answers of the documents <paramref name="built"/> was built from.</summary>
    public static Asked Documents(BuiltWorld built, MapDocuments documents, Func<Asked> ask) =>
        Worlds.GetOrCreateValue(built).Documents.Of(JsonSerializer.SerializeToUtf8Bytes(documents), ask);

    /// <summary>The walk over a built world, without the searches of its checks, and their answers; the authors make no difference.</summary>
    /// <param name="built">The world walked.</param>
    /// <param name="doc">The map document as the export writes it.</param>
    /// <param name="documents">The stored documents.</param>
    public static (MapWalk Walk, Asked Answers) Walk(BuiltWorld built, Dict doc, MapDocuments documents)
    {
        var rules = doc.Where(entry => entry.Key != "authors").ToDictionary();
        var kept = Worlds.GetOrCreateValue(built).Walks.Of(JsonSerializer.SerializeToUtf8Bytes(new { rules, documents }), () =>
        {
            var walk = MapWalk.Built(built, doc, documents);
            var answers = Checks.Each(CheckStation.Walk, walk);
            return new Walked(walk.Ground with { }, walk.Uneditable, walk.Eyes, walk.Unbreakable, answers);
        });
        return (new MapWalk(doc, kept.Ground with { }, kept.Uneditable, kept.Eyes, built, kept.Unbreakable, documents), kept.Answers);
    }

    private sealed record Walked(WalkGround Ground, Columns? Uneditable, GoalEyes? Eyes, Findings? Unbreakable, Asked Answers);

    private sealed class World
    {
        public Remembered<Asked> Documents { get; } = new(DocumentsPerWorld);

        public Remembered<Walked> Walks { get; } = new(DocumentsPerWorld);
    }
}
