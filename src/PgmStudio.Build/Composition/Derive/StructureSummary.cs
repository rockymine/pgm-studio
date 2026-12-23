using PgmStudio.Geom;
using PgmStudio.Build.Composition;
using PgmStudio.Build.Composition.Shapes;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition.Derive;

/// <summary>The forms a composed unit was built of: its hub, its front line and the family of each wool approach.</summary>
public sealed record StructureSummary(
    IReadOnlyList<CompoundForm> Wools,   // sorted (deterministic canonical order)
    CompoundForm? Hub,                  // the hub compound form (null only if a unit somehow has no hub box)
    CompoundForm? Frontline)            // the frontline compound form, or null = none (a real, sampled outcome)
{
    public static StructureSummary Derive(TeamUnit unit) => new(
        WoolFamilies(unit).OrderBy(f => f).ToList(),
        BoxForm(unit, TeamRoles.Hub),
        BoxForm(unit, TeamRoles.FrontLine));

    /// <summary>Classify each wool box to its emitted form (box scope — its own pieces + room).
    /// Public because the box gallery tool shares this exact read.</summary>
    public static List<CompoundForm> WoolFamilies(TeamUnit unit)
    {
        var fams = new List<CompoundForm>();
        foreach (var boxId in WoolBoxIds(unit))
        {
            var boxPieces = unit.Rects.Where(p => p.Box.Id == boxId).ToList();
            var room = boxPieces.FirstOrDefault(p => p.Part == CompoundParts.Room);
            if (room is null) continue;
            var filled = Columns.Of(boxPieces.SelectMany(p => Columns.Of(p.Rect)));
            if (ShapeClassifier.Classify(filled, Columns.Of(Columns.Of(room.Rect))).Family is { } family) fams.Add(family);
        }
        return fams;
    }

    private static IEnumerable<string> WoolBoxIds(TeamUnit unit) =>
        unit.Rects.Where(p => p.Box.Role == TeamRoles.Wool).Select(p => p.Box.Id).Distinct();

    private static CompoundForm? BoxForm(TeamUnit unit, string role)
    {
        var boxId = unit.Rects.Where(p => p.Box.Role == role).Select(p => p.Box.Id).Distinct().FirstOrDefault();
        if (boxId is null) return null;
        var cells = Columns.Of(unit.Rects.Where(p => p.Box.Id == boxId).SelectMany(p => Columns.Of(p.Rect)));
        return cells.IsEmpty ? null : ShapeClassifier.ClassifyCompound(cells);
    }

    /// <summary>A stable, lowercase, order-independent key: <c>wools:donut,l|hub:donut|front:none</c>. Persisted
    /// on a pinned plan and used as the verdict/duel bucket key.</summary>
    public string Canonical() =>
        CanonicalOf(Wools.Select(StructureNames.Family), StructureNames.Form(Hub), StructureNames.Form(Frontline));

    /// <summary>The canonical key of a structure already read into its tokens.</summary>
    public static string CanonicalOf(IEnumerable<string> wools, string hub, string frontline) =>
        $"wools:{string.Join(",", wools)}|hub:{hub}|front:{frontline}";
}

/// <summary>The display/filter tokens for the structural vocabulary — one mapping shared by the card badges,
/// the filter chips, the canonical bucket key, and the sieve query. Lowercase and stable.</summary>
public static class StructureNames
{
    /// <summary>A wool shape token: <c>donut</c>, <c>l</c>, <c>i</c>, <c>u</c>, <c>h</c>, <c>clamp</c>…</summary>
    public static string Family(CompoundForm f) => f.Word();

    /// <summary>A hub or front-line form token: <c>i</c>, <c>l</c>, <c>u</c>, <c>e</c>, <c>donut</c>, <c>g</c>,
    /// <c>p</c>, <c>double-hole</c>, <c>two-u</c>, or <c>none</c> where the unit has no such box.</summary>
    public static string Form(CompoundForm? f) => f?.Word() ?? "none";
}
