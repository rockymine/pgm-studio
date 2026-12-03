using PgmStudio.Pgm.Boards;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Compose;

/// <summary>
/// Writes a composed unit's partition into a plan as the authored <see cref="BoardBox"/> annotation — the one
/// place the compose-internal grouping crosses into the plan document.
///
/// <para>It is applied where a composed plan's boxes are read back — the reproduction gate's producibility
/// read (<see cref="Producibility"/>) — and never on the feed, which stays label-free. Members are written
/// <b>explicitly</b> (<see cref="BoardBox.Members"/>) rather than left to
/// containment, because the composer knows the grouping exactly — a wool box whose envelope happens to
/// enclose a neighbour's run must still own only its own pieces.</para>
/// </summary>
public static class PlanBoxAnnotation
{
    /// <summary>The authoring kind string for a partition <paramref name="kind"/>.</summary>
    public static string KindOf(BoxKind kind) => kind switch
    {
        BoxKind.Spawn => BoardBoxKinds.Spawn,
        BoxKind.Hub => BoardBoxKinds.Hub,
        BoxKind.Wool => BoardBoxKinds.Wool,
        BoxKind.Frontline => BoardBoxKinds.Frontline,
        _ => BoardBoxKinds.Mid,
    };

    /// <summary>The boxes a team <paramref name="unit"/> implies: one per partition group
    /// (<see cref="BoxLayout.Of"/> for the envelopes, <see cref="BoxLayout.KeyOf"/> for the members), in
    /// the order the unit's pieces first reach them.</summary>
    public static List<BoardBox> For(TeamUnit unit)
    {
        var members = new Dictionary<string, List<string>>();
        foreach (var piece in unit.Pieces)
        {
            var (id, _) = BoxLayout.KeyOf(piece);
            if (!members.TryGetValue(id, out var list)) members[id] = list = [];
            list.Add(piece.Id);
        }

        return BoxLayout.Of(unit).Boxes
            .Select(b => new BoardBox
            {
                Id = b.Id,
                Kind = KindOf(b.Kind),
                Rect = b.Rect,
                Members = members.TryGetValue(b.Id, out var ids) ? ids : null,
            })
            .ToList();
    }

    /// <summary>Replace <paramref name="plan"/>'s boxes with the ones <paramref name="unit"/> implies.</summary>
    public static void Apply(BoardModel plan, TeamUnit unit) => plan.Boxes = For(unit);
}
