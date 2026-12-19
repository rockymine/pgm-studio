using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>One piece of ground or schematic at fault: its owner, the step that laid it and its blocks.</summary>
/// <param name="Criterion">The criterion it fails.</param>
/// <param name="Owner">The thing owning most of its blocks, as kind:unit#image.</param>
/// <param name="Step">The build step that laid most of its blocks, or null.</param>
/// <param name="Blocks">Every block of the piece.</param>
/// <param name="Says">What was measured, in words, or null.</param>
public sealed record PieceJudgement(string Criterion, string Owner, string? Step, IReadOnlyList<(int X, int Y, int Z)> Blocks, string? Says = null);

/// <summary>The criteria that every piece of ground and every schematic stands tied by faces to the world's floor.</summary>
public static class PieceCriteria
{
    /// <summary>A piece reaches the floor along faces through ground, schematics or an enclosure, or touches what does.</summary>
    public const string PieceHeld = "pieceHeld";

    /// <summary>A piece meets what holds it along a face, never only along an edge or at a corner.</summary>
    public const string PieceMeetsByFace = "pieceMeetsByFace";

    /// <summary>A drawn shape a player stands on is walked onto from a spawn placing no block; a report only.</summary>
    public const string PieceTopReached = "pieceTopReached";

    /// <summary>The fewest places to stand on a shape before its top is judged.</summary>
    public const int StandingPlaces = 9;

    /// <summary>Every piece criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<string> All = [PieceHeld, PieceMeetsByFace];

    /// <summary>Whether a block of this claim carries what lies on it: ground, a schematic or an enclosure.</summary>
    public static bool Carries(ColumnClaim? claim) =>
        claim is { OfTheGround: true } || claim?.Owner?.Kind is ThingKinds.Schematic or ThingKinds.Enclosure;

    /// <summary>Every piece at fault in the built world, largest first.</summary>
    public static IReadOnlyList<PieceJudgement> Judge(VoxelWorld world, WorldProvenance record) =>
    [
        .. Distance.Unheld(world, record, Carries)
            .OrderByDescending(piece => piece.Blocks.Count)
            .Select(piece => new PieceJudgement(piece.Touches ? PieceMeetsByFace : PieceHeld,
                Most(piece.Blocks.Select(block => record.ClaimAt(block.X, block.Y, block.Z)?.Owner?.ToString())) ?? "unowned",
                Most(piece.Blocks.Select(block => record.LaidAt(block.X, block.Y, block.Z, pastPaint: true) is { } step
                    ? step.Thing is { } thing ? $"{step.Kind} {thing}" : step.Kind : null)),
                piece.Blocks)),
    ];

    /// <summary>Every drawn shape with <see cref="StandingPlaces"/> or more places, on walked land, that no walk reaches.</summary>
    /// <param name="walked">The places walked to from a spawn.</param>
    public static IReadOnlyList<PieceJudgement> Unreached(WorldProvenance record, WalkGround ground, IReadOnlySet<WalkPlace> walked)
    {
        var land = Land(ground.Ground.Select(place => place.Cell).ToHashSet(), [.. walked.Select(place => place.Cell)]);
        return
        [
            .. ground.Ground
                .Select(place => (Place: place, Owner: record.ClaimAt(place.X, place.Y - 1, place.Z)?.Owner))
                .Where(standing => standing.Owner is { Kind: ThingKinds.Shape } && land.Contains(standing.Place.Cell))
                .GroupBy(standing => standing.Owner!.Value)
                .Where(shape => shape.Count() >= StandingPlaces && !shape.Any(standing => walked.Contains(standing.Place)))
                .OrderBy(shape => shape.Key.ToString())
                .Select(shape => new PieceJudgement(PieceTopReached, shape.Key.ToString(), null,
                    [.. shape.Select(standing => (standing.Place.X, standing.Place.Y - 1, standing.Place.Z))])),
        ];
    }

    private static HashSet<(int X, int Z)> Land(IReadOnlySet<(int X, int Z)> footprint, IReadOnlyList<(int X, int Z)> from)
    {
        var land = new HashSet<(int X, int Z)>(from.Where(footprint.Contains));
        var open = new Queue<(int X, int Z)>(land);
        while (open.TryDequeue(out var cell))
            foreach (var next in new[] { (cell.X + 1, cell.Z), (cell.X - 1, cell.Z), (cell.X, cell.Z + 1), (cell.X, cell.Z - 1) })
                if (footprint.Contains(next) && land.Add(next)) open.Enqueue(next);
        return land;
    }

    /// <summary>The name given most often, nulls left out.</summary>
    internal static string? Most(IEnumerable<string?> names) =>
        names.Where(name => name is not null).GroupBy(name => name).OrderByDescending(group => group.Count()).FirstOrDefault()?.Key;
}
