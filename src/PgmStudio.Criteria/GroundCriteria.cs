using PgmStudio.Build.Render;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria that shaped ground joins the land around it: no long lip and no long flat face.</summary>
public static class GroundCriteria
{
    /// <summary>No lip runs along <see cref="LongestLip"/> columns or more.</summary>
    public const string GroundJoinsWithoutLip = "groundJoinsWithoutLip";

    /// <summary>No flat face runs along <see cref="LongestFlatFace"/> columns or more.</summary>
    public const string FlatJoinsLand = "flatJoinsLand";

    /// <summary>The most columns a lip may run along.</summary>
    public const int LongestLip = 5;

    /// <summary>The most columns a flat face may run along.</summary>
    public const int LongestFlatFace = 7;

    /// <summary>Every ground criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<string> All = [GroundJoinsWithoutLip, FlatJoinsLand];

    /// <summary>Every lip and flat face longer than its criterion allows, largest first, named by its owner and step.</summary>
    /// <param name="surface">The course each column's ground tops at.</param>
    public static IReadOnlyList<PieceJudgement> Judge(IReadOnlyDictionary<(int X, int Z), int> surface, WorldProvenance record) =>
    [
        .. GroundArtefactRead.Of(surface, record).Found
            .Select(laid => laid.Kind switch
            {
                ArtefactKinds.Lip when laid.Artefact.Cells.Count > LongestLip => (Criterion: GroundJoinsWithoutLip, Laid: laid),
                ArtefactKinds.FlatFace when laid.Artefact.Cells.Count > LongestFlatFace => (Criterion: FlatJoinsLand, Laid: laid),
                _ => (Criterion: (string?)null, Laid: laid),
            })
            .Where(judged => judged.Criterion is not null)
            .OrderByDescending(judged => judged.Laid.Artefact.Cells.Count)
            .Select(judged => new PieceJudgement(judged.Criterion!,
                PieceCriteria.Most(judged.Laid.Artefact.Cells.Select(cell => Owner(record, cell, surface))) ?? "ground",
                judged.Laid.LaidBy,
                [.. judged.Laid.Artefact.Cells.Select(cell => (cell.X, surface[cell] - 1, cell.Z))])),
    ];

    private static string? Owner(WorldProvenance record, (int X, int Z) cell, IReadOnlyDictionary<(int X, int Z), int> surface)
        => record.ClaimAt(cell.X, surface[cell] - 1, cell.Z)?.Owner?.ToString();
}
