using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>What a layout's pieces must say of the map before a write stores them.</summary>
public static class StoredPieces
{
    /// <summary>What refuses the write, and what only complains.</summary>
    /// <param name="Refused">The fault among the pieces the write brings, or null.</param>
    /// <param name="Kept">The same faults among the other pieces.</param>
    public sealed record Answer(DressingParseException? Refused, IReadOnlyList<Finding> Kept);

    /// <summary>Which pieces of <paramref name="layoutJson"/> name nothing of the map.</summary>
    /// <param name="layoutJson">The layout about to be stored.</param>
    /// <param name="intent">The game settings it is played for.</param>
    /// <param name="brings">Whether this write is the one that states the piece.</param>
    public static Answer Check(string layoutJson, MapIntent intent, Func<PlacedPiece, bool> brings)
    {
        IReadOnlyList<PlacedPiece> pieces;
        try { pieces = DressingScope.PiecesOf(layoutJson); }
        catch (DressingParseException fault) { return new(fault.Field == "for" ? fault : null, []); }

        var named = pieces.Where(Names).ToList();
        var kept = new List<Finding>();
        foreach (var piece in named)
        {
            var subject = $"piece '{piece.Id}'";
            try { PieceReader.Read(Alone(layoutJson, piece, named), intent); }
            catch (DressingParseException fault) when (fault.Subject == subject)
            {
                if (brings(piece)) return new(fault, kept);
                kept.Add(fault.Finding with { Severity = Severity.Complaint });
            }
        }
        return new(null, kept);
    }

    private static bool Names(PlacedPiece piece) => piece is HousePiece { Blocks: not null, For: not null } or ObjectPiece { For: StandardPieces.WoolSpawn };

    private static string Alone(string layoutJson, PlacedPiece piece, List<PlacedPiece> named)
    {
        var others = named.Where(other => other.Id != piece.Id).Select(other => other.Id).ToHashSet();
        if (others.Count == 0) return layoutJson;
        var layout = JsonNode.Parse(layoutJson)!;
        var stated = (JsonArray)layout["dressing"]!["pieces"]!;
        foreach (var other in stated.Where(node => node?["id"] is JsonValue id && id.GetValueKind() == JsonValueKind.String && others.Contains(id.GetValue<string>())).ToList())
            stated.Remove(other);
        return layout.ToJsonString();
    }
}
