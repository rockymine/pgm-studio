using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Builds the goals: monuments, cores, control points, and the marker in the sky over each.</summary>
public static class GoalOperations
{
    /// <summary>Lays a monument, and for one that floats the plate under it and its defence chest.</summary>
    public static void Destroyable(BuildSite site, Piece piece, DestroyableIntent goal)
    {
        DestroyableStyles.TryParse(goal.Style, out var style);
        var (materials, correction) = DestroyableBlocks.Resolve(style, goal.Materials, goal.Size, goal.Core);
        if (correction is not null)
            site.Answers.Add(new Finding(ObjectiveRules.StyleMaterial,
                $"monument '{goal.GoalName}' {correction}", Severity.Complaint, Subjects: [piece.Id.Unit]));

        site.Place(ObjectiveStamper.Destroyable(style, DestroyableBlocks.BlockId(materials), goal.Size, goal.Core), piece, goal.Layer);
        if (goal.Grounded || site.Standing.BoxOf(goal) is not { } box) return;
        var middle = site.Map.Options.Symmetry.Middle(box.Footprint, piece.Id.Image);
        var plate = StructureStamper.Platform(middle.X, middle.Z, box.MinY - goal.Float);
        site.Place(StructureStamper.PlatformStamp(), Under(piece, middle, new Height.Absolute(plate.MinY)));
        PlaceChest(site, piece, plate.Footprint.Centre, goal.Layer);
    }

    /// <summary>Lays a core and its defence chest.</summary>
    public static void Core(BuildSite site, Piece piece, CoreIntent core)
    {
        site.Place(ObjectiveStamper.Core(Blocks.Obsidian, core.Size, core.Height, core.Shell, core.OpenTop), piece, core.Layer);
        if (site.Standing.BoxOf(core) is { } box) PlaceChest(site, piece, site.Map.Options.Symmetry.Middle(box.Footprint, piece.Id.Image), core.Layer);
    }

    /// <summary>Lays a control point's pad into the ground, and a skirt down to where the ground falls away.</summary>
    public static void ControlPoint(BuildSite site, Piece piece, ControlPointIntent point)
    {
        var color = WoolColors.DamageOf(ObjectiveDefaults.ControlPointColor);
        site.Place(ControlPointStamper.Pad(point.PadSize, point.Shape == ControlPointShapes.Disc, Blocks.StainedClay, color), piece, point.Layer);
        if (site.Standing.PadOf(point) is not { } pad) return;
        var middle = piece.Placement.Frame.Origin;
        site.Place(ControlPointStamper.Skirt(site.Log.BlocksOf(piece.Id, StampParts.Pad).Keys, pad.MinY, middle,
            site.Terrain.SurfaceFor(point.Layer), Blocks.StainedClay, color), Under(piece, middle, new Height.Absolute(pad.MinY)));
    }

    /// <summary>Hangs a marker over a goal that stands, five blocks over the build height.</summary>
    public static void Marker(BuildSite site, Piece piece, MarkerSettings marker)
    {
        if (site.Log.Pieces.Any(laid => laid.Id == piece.Parent))
            site.Place(GoalMarkerStamper.Marker(marker.Color),
                piece with { Placement = piece.Placement with { Height = new Height.Absolute(site.MarkerFloor) } });
    }

    private static Piece Under(Piece piece, Column at, Height height) => piece with { Placement = new Placement(new Frame(at), height) };

    private static void PlaceChest(BuildSite site, Piece goal, Column at, string? layer) =>
        site.Place(DefenseChest.Chest(Side.South.Turned(site.Map.Options.Symmetry.ImageTurn(goal.Id.Image)), site.Map.Options.Loadouts.Of(DefenseChest.Loadout)),
            Under(goal, at, Height.OnGround), layer);
}
