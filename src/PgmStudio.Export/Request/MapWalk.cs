using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;

/// <summary>What the checks at <see cref="CheckStation.Walk"/> read of a map.</summary>
/// <param name="Doc">The map document, or null.</param>
/// <param name="Ground">The ground the walk runs over.</param>
/// <param name="Uneditable">The columns no player may edit, or null where not read.</param>
/// <param name="Eyes">The world's blocks as an eye meets them, or null.</param>
/// <param name="BuiltWorld">The world the studio built, or null.</param>
/// <param name="LaidTo">The symmetry that world was built to, or null.</param>
public sealed record MapWalk(Dict? Doc, WalkGround Ground, Columns? Uneditable = null,
    GoalEyes? Eyes = null, BuiltWorld? BuiltWorld = null, Fold? LaidTo = null)
{
    private Space? space;

    /// <summary>What the criteria read of the built world, or null where the studio built none.</summary>
    public Space? Space => space ??= BuiltWorld is { } built
        ? new Space(built.Provenance, built.World, Ground, built.Regions, built.Standing, built.Surface, LaidTo, Uneditable) : null;

    /// <summary>The walk over a board the studio has built, with its edit read, its blocks and the built world.</summary>
    public static MapWalk Built(BuiltWorld built, Dict? doc, Fold? laidTo = null)
    {
        var (ground, uneditable) = BuiltWalk.GroundAndUneditable(built, doc);
        return new MapWalk(doc, ground, uneditable, GoalEyes.Of(built), built, laidTo ?? built.Intent.Symmetry);
    }
}
