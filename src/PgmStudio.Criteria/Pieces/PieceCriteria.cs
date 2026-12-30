using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that every piece of ground and every object stands tied by faces to the world's floor.</summary>
public static class PieceCriteria
{
    /// <summary>The fewest places to stand on a shape before its top is judged.</summary>
    public const int StandingPlaces = 9;

    private static readonly Other Carrying = Other.AnyOf([PieceKinds.Object, PieceKinds.Enclosure]);

    /// <summary>A piece reaches the floor along faces through ground, objects or an enclosure, or touches what does.</summary>
    public static readonly Criterion PieceHeld = Criterion.Complaint("piece held", CriteriaGroups.Pieces,
        "A piece of ground or object reaches the floor along faces through ground, objects or an enclosure, or touches what does, or carries the observer stand where no player reaches, and placed objects lying on water or lava are held.", Subject.Map with { Apart = PieceKinds.Observer }, new MeasureAsked(MeasureName.Distance, MeasureWay.Steps, MeasureValue.Count, MeasuredPlaces.LooseBlocks)) with { Against = Carrying, Fix = "For example, add ground under the piece that joins it to the floor along faces." };

    /// <summary>A piece meets what holds it along a face, never only along an edge or at a corner.</summary>
    public static readonly Criterion PieceMeetsByFace = Criterion.Complaint("piece meets by face", CriteriaGroups.Pieces,
        "A piece meets what holds it along a face, never only along an edge or at a corner.", Subject.Map, new MeasureAsked(MeasureName.Distance, MeasureWay.Steps, MeasureValue.Count, MeasuredPlaces.HeldAtCorner)) with { Against = Carrying, Fix = "For example, move the piece by one block so that it shares a face with the ground that holds it." };

    /// <summary>The ladder of a shaft ends where a player on the floor reaches it.</summary>
    public static readonly Criterion LadderReached = Criterion.Complaint("ladder reached", CriteriaGroups.Pieces,
        "Under the lowest rung of a ladder lies at most one block of air.", Subject.Each(PieceKinds.Carve, StampParts.Ladder),
        new MeasureAsked(MeasureName.Cover, MeasureWay.Underneath, MeasureValue.Least), Limit.Most("air under a ladder", 1, MeasureUnit.Blocks)) with { Fix = "For example, raise the floor under the ladder until at most one block of air lies under the lowest rung." };

    /// <summary>A drawn shape a player stands on is walked onto from a spawn placing no block; a report only.</summary>
    public static readonly Criterion PieceTopReached = new("piece top reached", CriteriaGroups.Pieces,
        "A drawn shape with places to stand on, on land a spawn walks on, is walked onto from a spawn placing no block.",
        Subject.Each(PieceKinds.Shape), new MeasureAsked(MeasureName.Distance, MeasureWay.WalkOnFoot, MeasureValue.Count, MeasuredPlaces.StandingPlaces), null, [Limit.Most(nameof(StandingPlaces), StandingPlaces - 1, MeasureUnit.Count, "places")]);

    /// <summary>A piece on the bottom of the world has ground in one of its columns.</summary>
    public static readonly Criterion PieceOnGround = Criterion.Complaint("piece on ground", CriteriaGroups.Pieces,
        "A piece that stands on the bottom of the world has ground in one of its columns.", Subject.Each(null), "offTheBareFloor") with { Alias = SketchRules.SeatedOnNothing };

    /// <summary>Every piece criterion.</summary>
    public static readonly IReadOnlyList<Criterion> All = [LadderReached, PieceHeld, PieceMeetsByFace, PieceTopReached, PieceOnGround];
}
