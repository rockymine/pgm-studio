using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Intent;

/// <summary>A <see cref="Side"/> in its wire word (<see cref="EdgeWords"/>), for a document that carries which
/// side a door, a porch or a facing is on.</summary>
public static class SideWords
{
    /// <summary>The side's wire word.</summary>
    public static string Word(this Side side) => side switch
    {
        Side.North => EdgeWords.North,
        Side.South => EdgeWords.South,
        Side.West => EdgeWords.West,
        _ => EdgeWords.East,
    };

    /// <summary>A side back from <see cref="Word"/>, or null where the word names none.</summary>
    public static Side? OfWord(string? word) => word switch
    {
        EdgeWords.North => Side.North,
        EdgeWords.South => Side.South,
        EdgeWords.West => Side.West,
        EdgeWords.East => Side.East,
        _ => null,
    };
}
