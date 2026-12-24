using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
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
/// <param name="Unbreakable">The goals the block rules keep from being broken, or null.</param>
/// <param name="Documents">The stored documents the board is read from, or null.</param>
public sealed record MapWalk(Dict? Doc, WalkGround Ground, Columns? Uneditable = null,
    GoalEyes? Eyes = null, BuiltWorld? BuiltWorld = null, Findings? Unbreakable = null,
    MapDocuments? Documents = null)
{
    private Space? space;

    /// <summary>What the criteria read of the built world, or null where the studio built none.</summary>
    public Space? Space => space ??= BuiltWorld is { } built
        ? new Space(built.Provenance, built.World, Ground, WithDoors(built), built.Standing, built.Surface, built.Intent.Symmetry, Uneditable, Board, built.Stated) : null;

    private IReadOnlyList<BoardRegion>? Board => Documents is { Intent: { } intent, LayoutJson: { } layout } ? BoardReading.Of(layout, intent) : null;

    private static IReadOnlyDictionary<string, Columns>? WithDoors(BuiltWorld built) => built.Regions is not { } regions ? null
        : new Dictionary<string, Columns>(regions) { [PlayRegions.DoorApproach] = DressingScope.BuiltApproaches(built.Provenance) };

    /// <summary>The walk over a board the studio has built, with its edit read, its blocks and the built world.</summary>
    public static MapWalk Built(BuiltWorld built, Dict? doc, MapDocuments? documents = null)
    {
        var (ground, uneditable, unbreakable) = BuiltWalk.Edited(built, doc);
        return new MapWalk(doc, ground, uneditable, GoalEyes.Of(built), built, unbreakable, documents);
    }
}
