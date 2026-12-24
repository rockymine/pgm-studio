using PgmStudio.Build.Composition;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>Lays a form in a wool box and checks the side it docks by.</summary>
public static class BoxFiller
{
    /// <summary>The wool of <paramref name="box"/> with its hub at <paramref name="mouth"/>, or null where <paramref name="refused"/> says why.</summary>
    public static Compound? Fill(Box box, Side mouth, out Findings refused)
    {
        var form = (box.Wool ?? WoolFill.Straight).Family;
        if (!FillMenu.For(TeamRoles.Wool).Contains(form))
        {
            refused = FillFindings.NotOffered(form, TeamRoles.Wool);
            return null;
        }
        if (WoolBoxEmitter.Fill(box, mouth, out refused) is not { } compound) return null;
        refused = Docks.Check(compound, Bounds(box), mouth);
        return refused.Count == 0 ? compound : null;
    }

    /// <summary>The stretch the entry of the wool takes on <paramref name="mouth"/>, or null where the wool does not fit.</summary>
    public static Span? EntryOn(Box box, Side mouth) =>
        Fill(box, mouth, out _) is { } compound ? BoxInterfaces.On(compound, Bounds(box), mouth).Of(CompoundParts.Entry)?.Span : null;

    /// <summary>How many cells <paramref name="compound"/> covers.</summary>
    public static int Land(Compound compound) => compound.Rects.Sum(piece => piece.Rect.Area);

    private static ColumnRect Bounds(Box box) => ColumnRect.FromSize(0, 0, box.Rect.Width, box.Rect.Depth);
}
