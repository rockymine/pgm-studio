using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that every piece of ground and every schematic stands tied by faces to the world's floor.</summary>
public static class PieceCriteria
{
    /// <summary>The fewest places to stand on a shape before its top is judged.</summary>
    public const int StandingPlaces = 9;

    /// <summary>A piece reaches the floor along faces through ground, schematics or an enclosure, or touches what does.</summary>
    public static readonly Criterion PieceHeld = Criterion.Complaint("pieceHeld", CriteriaGroups.Pieces,
        "A piece of ground or schematic reaches the floor along faces through ground, schematics or an enclosure, or touches what does.", Subject.Map, "distance held");

    /// <summary>A piece meets what holds it along a face, never only along an edge or at a corner.</summary>
    public static readonly Criterion PieceMeetsByFace = Criterion.Complaint("pieceMeetsByFace", CriteriaGroups.Pieces,
        "A piece meets what holds it along a face, never only along an edge or at a corner.", Subject.Map, "distance held at corner");

    /// <summary>A drawn shape a player stands on is walked onto from a spawn placing no block; a report only.</summary>
    public static readonly Criterion PieceTopReached = new("pieceTopReached", CriteriaGroups.Pieces,
        "A drawn shape with places to stand on, on land a spawn walks on, is walked onto from a spawn placing no block.",
        Subject.Each(PieceKinds.Shape), "distance unwalked", null, [Limit.Most(nameof(StandingPlaces), StandingPlaces - 1, "places")]);

    /// <summary>Every piece criterion.</summary>
    public static readonly IReadOnlyList<Criterion> All = [PieceHeld, PieceMeetsByFace, PieceTopReached];
}
