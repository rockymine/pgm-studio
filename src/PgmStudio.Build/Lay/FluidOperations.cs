using PgmStudio.Build.Dressing;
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
        var dry = new List<Column>();
        foreach (var piece in copies)
        {
            if (site.Read(piece) is not { } ready) continue;
            dry.AddRange(((FluidSettings)ready.Settings!).Dry);
            if (ready.Stamp.Parts.Count == 0) continue;
            site.Place(ready, BuildOperations.Lay);
            site.Dressing.Cover(piece, [.. site.Log.BlocksOf(piece.Id).Keys], part: null);
        }
        if (dry.Count > 0) site.Dressing.Answers.Add(HeldDry(site.Dressing.Context, copies[0].Id.Unit, dry));
    }

    private static Finding HeldDry(DressingContext context, string fluid, IReadOnlyList<Column> dry) =>
        new(DressingRules.HeldDry, $"fluid '{fluid}' is dry across {Wording.Count(dry.Count, "column", "columns")} of its bed, "
            + $"first at ({dry[0].X}, {dry[0].Z}), {PropAnswers.KeptFor(context.KeptClearAt(dry[0].X, dry[0].Z)!.Value)}", Severity.Complaint, Subjects: [fluid]);
}
