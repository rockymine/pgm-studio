using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Builds the goals, with what is laid under and beside them.</summary>
public static class GoalOperations
{
    /// <summary>Lays a monument, and for one that floats the plate under it and its defence chest.</summary>
    public static void Destroyable(BuildSite site, Piece piece, DestroyableIntent goal)
    {
        site.Lay(piece, goal.Layer);
        if (goal.Grounded || site.Standing.BoxOf(goal) is not { } box) return;
        var middle = site.Map.Fold.Middle(box.Footprint, piece.Id.Image);
        site.Place(GoalRecipes.Plate(), Under(piece, middle, new Height.Absolute(GoalRecipes.PlateUnder(middle, box.MinY - goal.Float).MinY)));
        PlaceChest(site, piece, middle, goal.Layer);
    }

    /// <summary>Lays a core and its defence chest.</summary>
    public static void Core(BuildSite site, Piece piece, CoreIntent core)
    {
        site.Lay(piece, core.Layer);
        if (site.Standing.BoxOf(core) is { } box) PlaceChest(site, piece, site.Map.Fold.Middle(box.Footprint, piece.Id.Image), core.Layer);
    }

    /// <summary>Lays a control point's pad into the ground, and a skirt down to where the ground falls away.</summary>
    public static void ControlPoint(BuildSite site, Piece piece, ControlPointIntent point)
    {
        site.Lay(piece, point.Layer);
        if (site.Standing.PadOf(point) is not { } pad) return;
        var (frame, surface) = (piece.Placement.Frame, site.Terrain.SurfaceFor(point.Layer));
        site.Place(GoalRecipes.Skirt(site.Log.BlocksOf(piece.Id, StampParts.Pad).Keys
                .Select(cell => (frame.ToLocal(cell), pad.MinY - surface.GetValueOrDefault(cell, pad.MinY)))),
            Under(piece, frame.Origin, new Height.Absolute(pad.MinY)));
    }

    /// <summary>Hangs a marker over its goal, five blocks over the build height.</summary>
    public static void Marker(BuildSite site, Piece piece, MarkerSettings marker) =>
        site.Lay(piece with { Placement = piece.Placement with { Height = new Height.Absolute(site.MarkerFloor) } });

    private static Piece Under(Piece piece, Column at, Height height, Turn turn = Turn.None) =>
        piece with { Placement = new Placement(new Frame(at, turn), height) };

    private static void PlaceChest(BuildSite site, Piece goal, Column at, string? layer) =>
        site.Place(ChestRecipes.Defence(new ChestSettings(site.Map.Options.Loadouts.Of(ChestLoadouts.Defense))),
            Under(goal, at, Height.OnGround, Side.South.Turned(site.Map.Fold.ImageTurn(goal.Id.Image)).NorthOnto()), layer);
}
