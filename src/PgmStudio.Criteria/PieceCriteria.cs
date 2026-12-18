using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>One piece of ground or schematic at fault: its owner, the step that laid it and its blocks.</summary>
/// <param name="Criterion">The criterion it fails.</param>
/// <param name="Owner">The thing owning most of its blocks, as kind:unit#image.</param>
/// <param name="Step">The build step that laid most of its blocks, or null.</param>
/// <param name="Blocks">Every block of the piece.</param>
public sealed record PieceJudgement(string Criterion, string Owner, string? Step, IReadOnlyList<(int X, int Y, int Z)> Blocks);

/// <summary>The criteria that every piece of ground and every schematic stands tied by faces to the world's floor.</summary>
public static class PieceCriteria
{
    /// <summary>A piece reaches the floor along faces through ground, schematics or an enclosure, or touches what does.</summary>
    public const string PieceHeld = "pieceHeld";

    /// <summary>A piece meets what holds it along a face, never only along an edge or at a corner.</summary>
    public const string PieceMeetsByFace = "pieceMeetsByFace";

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

    private static string? Most(IEnumerable<string?> names) =>
        names.Where(name => name is not null).GroupBy(name => name).OrderByDescending(group => group.Count()).FirstOrDefault()?.Key;
}
