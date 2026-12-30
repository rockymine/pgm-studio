using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>What a layout's pieces must say of the map before they are stored.</summary>
public static class StoredPieces
{
    /// <summary>The refusal of a piece whose <c>for</c> names nothing of the map, or a holed wool pad, else null.</summary>
    /// <param name="layoutJson">The layout about to be stored.</param>
    /// <param name="intent">The game settings it is played for.</param>
    public static DressingParseException? Refused(string layoutJson, MapIntent intent)
    {
        IReadOnlyList<PlacedPiece> pieces;
        try { pieces = DressingScope.PiecesOf(layoutJson); }
        catch (DressingParseException fault) { return fault.Field == "for" ? fault : null; }

        var named = pieces.Where(piece => piece is HousePiece { Blocks: not null, For: not null } or ObjectPiece { For: StandardPieces.WoolSpawn })
            .Select(piece => $"piece '{piece.Id}'").ToHashSet();
        if (named.Count == 0) return null;
        try { PieceReader.Read(layoutJson, intent); return null; }
        catch (DressingParseException fault) { return named.Contains(fault.Subject) ? fault : null; }
    }
}
