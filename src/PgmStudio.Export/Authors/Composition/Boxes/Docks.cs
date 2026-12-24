using PgmStudio.Build.Composition;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>Whether a form may lie against its hub, judged as <see cref="DockCriteria"/>.</summary>
public static class Docks
{
    /// <summary>What <paramref name="compound"/>, laid in <paramref name="bounds"/>, fails at with its hub at <paramref name="side"/>.</summary>
    public static Findings Check(Compound compound, ColumnRect bounds, Side side)
    {
        var parts = compound.Rects.Where(piece => piece.Part is CompoundParts.Entry or CompoundParts.Room)
            .Select(piece => new StatedRect(piece.Part == CompoundParts.Room ? LayoutRoles.FormRoom : LayoutRoles.Entry, piece.Rect));
        var space = new Space(new WorldProvenance(), Layout: new StatedLayout([.. parts, new StatedRect(LayoutRoles.DockedSide, bounds.Strip(side, -1))]));
        return new(DockCriteria.All.SelectMany(criterion => Judge.Ask(space, criterion)).Where(judgement => !judgement.Met).Select(judgement => judgement.Raised()));
    }
}
