using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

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
        "A piece meets what holds it along a face, never only along an edge or at a corner.", Subject.Map, "distance held");

    /// <summary>A drawn shape a player stands on is walked onto from a spawn placing no block; a report only.</summary>
    public static readonly Criterion PieceTopReached = new("pieceTopReached", CriteriaGroups.Pieces,
        "A drawn shape with places to stand on, on land a spawn walks on, is walked onto from a spawn placing no block.",
        Subject.Each(PieceKinds.Shape), "distance walked", null, [Limit.Most(nameof(StandingPlaces), StandingPlaces - 1, "places")]);

    /// <summary>Every piece criterion.</summary>
    public static readonly IReadOnlyList<Criterion> All = [PieceHeld, PieceMeetsByFace, PieceTopReached];

    /// <summary>Whether this block carries what lies on it: ground, a schematic or an enclosure.</summary>
    public static bool Carries(RecordedBlock? block) =>
        block is { Piece.OfTheGround: true } or { Piece.Kind: PieceKinds.Schematic or PieceKinds.Enclosure };

    /// <summary>Every piece at fault in the built world, largest first.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space) => [.. Held(space), .. Unreached(space)];

    private static IEnumerable<Judgement> Held(Space space) =>
        space is not { World: { } world, Record: var record } ? []
            : Distance.Unheld(world, record, Carries)
            .OrderByDescending(piece => piece.Blocks.Count)
            .Select(piece => (piece.Touches ? PieceMeetsByFace : PieceHeld).Fails(
                Most(piece.Blocks.Select(block => record.BlockAt(block.X, block.Y, block.Z)?.Piece)) ?? Subject.Map,
                piece.Blocks,
                step: Most(piece.Blocks.Select(block => record.BlockAt(block.X, block.Y, block.Z)?.Laid.Name))));

    private static IReadOnlyList<Judgement> Unreached(Space space)
    {
        if (space is not { Ground: { } ground, Record: var record, Walked: var walked }) return [];
        var land = Land(ground.Ground.Select(place => place.Cell).ToHashSet(), [.. walked.Select(place => place.Cell)]);
        return
        [
            .. ground.Ground
                .Select(place => (Place: place, Owner: record.BlockAt(place.X, place.Y - 1, place.Z)?.Piece))
                .Where(standing => standing.Owner is { Kind: PieceKinds.Shape } && land.Contains(standing.Place.Cell))
                .GroupBy(standing => standing.Owner!.Value)
                .Where(shape => shape.Count() >= StandingPlaces && !shape.Any(standing => walked.Contains(standing.Place)))
                .OrderBy(shape => shape.Key.ToString())
                .Select(shape => PieceTopReached.Fails(shape.Key,
                    [.. shape.Select(standing => (standing.Place.X, standing.Place.Y - 1, standing.Place.Z))])),
        ];
    }

    private static Columns Land(IReadOnlySet<(int X, int Z)> footprint, IReadOnlyList<(int X, int Z)> from) =>
        Columns.Of(footprint.Select(column => (Column)column)).Reached(from.Select(cell => (Column)cell));

    /// <summary>The value given most often, nulls left out.</summary>
    internal static string? Most(IEnumerable<string?> names) =>
        names.OfType<string>().GroupBy(name => name).OrderByDescending(group => group.Count()).FirstOrDefault()?.Key;

    /// <summary>The piece given most often as a subject, nulls left out.</summary>
    internal static Subject? Most(IEnumerable<PieceId?> pieces) =>
        pieces.OfType<PieceId>().GroupBy(piece => piece).OrderByDescending(group => group.Count()).FirstOrDefault() is { } most ? most.Key : null;
}
