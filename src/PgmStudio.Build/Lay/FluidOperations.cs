using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Lay;

/// <summary>Lays water and lava.</summary>
public static class FluidOperations
{
    /// <summary>The piece of all water the modifier stack made.</summary>
    public static readonly PieceId StackWaterPiece = new(PieceKinds.Fluid, "terraform-water", 0);

    /// <summary>Lays a fluid and its copies, and says where kept clear ground leaves it dry.</summary>
    public static void Fluid(BuildSite site, IReadOnlyList<Piece> copies)
    {
        var dry = new List<(Column Cell, string Line)>();
        foreach (var piece in copies)
        {
            if (site.Read(piece) is not { } ready) continue;
            dry.AddRange(((FluidSettings)ready.Settings!).Dry);
            if (ready.Stamp.Parts.Count == 0) continue;
            site.Place(ready, BuildOperations.Lay);
            site.Dressing.Cover(piece, [.. site.Log.BlocksOf(piece.Id).Keys]);
        }
        site.Dressing.Answers.AddRange(dry.GroupBy(held => held.Line).Select(held => HeldDry(copies[0].Id.Unit, held.Key, [.. held.Select(at => at.Cell)])));
    }

    private static Finding HeldDry(string fluid, string line, IReadOnlyList<Column> dry) =>
        new(DressingRules.HeldDry, $"fluid '{fluid}' is dry across {Wording.Count(dry.Count, "column", "columns")} of its bed, "
            + $"first at ({dry[0].X}, {dry[0].Z}), where '{line}' does not hold", Severity.Complaint, Subjects: [fluid]) { Name = line };
}
