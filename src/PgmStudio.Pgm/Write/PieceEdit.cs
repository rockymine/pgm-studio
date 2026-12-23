using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Authoring;

/// <summary>What an edit of a play piece answers.</summary>
/// <param name="Intent">The changed intent, or null where the edit was refused.</param>
/// <param name="Refused">What stopped it.</param>
public readonly record struct PieceEdit(MapIntent? Intent, Findings Refused)
{
    /// <summary>The answer of an edit from its two halves.</summary>
    public static implicit operator PieceEdit((MapIntent? Intent, Findings Refused) edit) => new(edit.Intent, edit.Refused);
}

/// <summary>What placing a play piece answers.</summary>
/// <param name="Intent">The changed intent, or null where the piece was refused.</param>
/// <param name="Id">The id of the placed piece, empty where it was refused.</param>
/// <param name="Refused">What stopped it.</param>
public readonly record struct PlacedPiece(MapIntent? Intent, string Id, Findings Refused)
{
    /// <summary>The answer of a placement from its three parts.</summary>
    public static implicit operator PlacedPiece((MapIntent? Intent, string Id, Findings Refused) placed) =>
        new(placed.Intent, placed.Id, placed.Refused);
}
