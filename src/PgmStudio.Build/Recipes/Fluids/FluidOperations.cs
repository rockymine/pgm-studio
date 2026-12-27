using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Fluids;

/// <summary>Lays water and lava.</summary>
public static class FluidOperations
{
    /// <summary>The piece of all water the modifier stack made.</summary>
    public static readonly PieceId StackWaterPiece = new(PieceKinds.Fluid, "terraform-water", 0);

    /// <summary>Counts the columns a fluid covers, and says where kept clear ground leaves it dry.</summary>
    public static void Noted(BuildSite site, IReadOnlyList<Piece> copies, IReadOnlyList<ReadyPiece> ready)
    {
        foreach (var piece in ready.Where(piece => piece.Stamp.Parts.Count > 0)) site.Dressing.Cover(copies.First(copy => copy.Id == piece.Piece.Id), [.. site.Log.BlocksOf(piece.Piece.Id).Keys]);
        site.Dressing.Answers.AddRange(ready.SelectMany(piece => ((FluidSettings)piece.Settings!).Dry).GroupBy(held => held.Line)
            .Select(held => HeldDry(copies[0].Id.Unit, held.Key, [.. held.Select(at => at.Cell)])));
    }

    private static Finding HeldDry(string fluid, string line, IReadOnlyList<Column> dry) =>
        new(DressingRules.HeldDry, $"fluid '{fluid}' is dry across {Wording.Count(dry.Count, "column", "columns")} of its bed, "
            + $"first at ({dry[0].X}, {dry[0].Z}), where '{line}' does not hold", Severity.Complaint, Subjects: [fluid]) { Name = line };
}
