using PgmStudio.Geom;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Build.Composition.Shapes;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition;

/// <summary>Lays a form in each box of a team.</summary>
public static class TeamUnitFiller
{
    /// <summary>The ground of a team, or null where a form does not fit its box or no spawn is laid.</summary>
    /// <param name="boxes">The boxes, each other one against the hub.</param>
    /// <param name="cell">The width of a cell in blocks.</param>
    /// <param name="rng">The draws of the board.</param>
    public static TeamUnit? Fill(IReadOnlyList<Box> boxes, int cell, ComposeRng rng)
    {
        var hubAt = boxes.ToList().FindIndex(box => box.Role == TeamRoles.Hub);
        if (hubAt < 0 || HubBoxEmitter.Fill(boxes[hubAt], out _) is not { } hub) return null;
        var pieces = UnitPieces.Lay(hub, boxes[hubAt]).Pieces;
        Marker? spawn = null;
        var facing = SpawnFacings.Front;
        var wools = new List<Marker>();

        foreach (var joint in RectLayout.Read([.. boxes.Select(box => box.Rect)]).JointsOf(hubAt))
        {
            var box = boxes[joint.A == hubAt ? joint.B : joint.A];
            var side = joint.A == hubAt ? joint.Shared.Side : joint.Shared.Side.Opposite();
            var mouth = side.Opposite();
            var compound = box.Role switch
            {
                TeamRoles.Spawn => Spawn(box, mouth, rng),
                TeamRoles.Wool => BoxFiller.Fill(box, mouth, out _),
                TeamRoles.FrontLine => FrontLine(box, mouth, (boxes[hubAt].Hub?.Form ?? CompoundForm.I).Arms() > 0, cell, rng),
                _ => null,
            };
            if (compound is null) return null;
            var laid = UnitPieces.Lay(compound, box);
            pieces.AddRange(laid.Pieces);
            if (box.Role == TeamRoles.Spawn) (spawn, facing) = (laid.Marker, TowardHub(side));
            if (box.Role == TeamRoles.Wool) wools.Add(laid.Marker!);
        }
        return spawn is null ? null : new TeamUnit(pieces, spawn, facing, wools);
    }

    private static Compound? Spawn(Box box, Side mouth, ComposeRng rng)
    {
        var fitting = FillMenu.For(TeamRoles.Spawn).Select(form => SpawnBoxEmitter.Fill(box, mouth, form, out _)).OfType<Compound>().ToList();
        return fitting.Count == 0 ? null : rng.Pick(fitting);
    }

    private static Compound? FrontLine(Box box, Side mouth, bool hubHasArms, int cell, ComposeRng rng)
    {
        var fitting = FillMenu.For(TeamRoles.FrontLine).Where(form => FrontlineBoxEmitter.Fill(box, mouth, form, out _) is not null).ToList();
        if (fitting.Count == 0) return null;
        var armed = fitting.Where(form => form.Arms() > 0).ToList();
        var form = hubHasArms && fitting.Contains(CompoundForm.I) ? CompoundForm.I : rng.Pick(armed.Count > 0 ? armed : fitting);
        var arms = form.Arms() > 0 ? FrontlineBoxEmitter.SampleArms(rng, BoxSize.Of(box.Rect, mouth).Along, form.Arms(), cell) : null;
        return FrontlineBoxEmitter.Fill(box, mouth, form, out _, arms) ?? FrontlineBoxEmitter.Fill(box, mouth, form, out _);
    }

    /// <summary>The facing of a spawn docked on <paramref name="side"/> of its hub: into the hub.</summary>
    internal static string TowardHub(Side side) => side switch
    {
        Side.West => SpawnFacings.Right,
        Side.East => SpawnFacings.Left,
        Side.North => SpawnFacings.Back,
        _ => SpawnFacings.Front,
    };
}
