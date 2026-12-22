using PgmStudio.Build.Dressing;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Builder;

/// <summary>A built world, with the intent it was built from and everything a check reads of the build.</summary>
/// <param name="World">The world.</param>
/// <param name="SpawnX">The world spawn's x.</param>
/// <param name="SpawnY">The world spawn's y.</param>
/// <param name="SpawnZ">The world spawn's z.</param>
/// <param name="Standing">Where every piece of the intent stands in it.</param>
/// <param name="Provenance">The build record.</param>
/// <param name="Shells">The building each kind of room was finished with.</param>
/// <param name="Declined">What the build said, or null; read <see cref="Declines"/>.</param>
/// <param name="Columns">The solid runs the ground was laid from.</param>
/// <param name="Dressing">What the dressing placed and what it declined.</param>
/// <param name="Ground">The first air course over each ground column.</param>
/// <param name="ThingLayers">The layers of <paramref name="Columns"/> that belong to a thing.</param>
/// <param name="Enclosures">The underground sections, each image apart.</param>
/// <param name="WoolDoors">The blocks filling wool room doorways, which a player breaks.</param>
/// <param name="SurfaceByLayer">The first air course over each layer's own span.</param>
/// <param name="Moves">Every move that made the ground, in order.</param>
/// <param name="Regions">The columns of each <see cref="PlayRegions"/> word, or null without dressing.</param>
/// <param name="Ended">What ended the build early, or null.</param>
public sealed record BuiltWorld(
    VoxelWorld World, int SpawnX, int SpawnY, int SpawnZ, Standing Standing, WorldProvenance Provenance,
    RoomShells Shells,
    IReadOnlyList<Finding>? Declined = null,
    IReadOnlyList<ColumnSegment>? Columns = null,
    DressingPlacement Dressing = default,
    IReadOnlyDictionary<(int X, int Z), int>? Ground = null,
    IReadOnlySet<string>? ThingLayers = null,
    IReadOnlyList<Enclosure>? Enclosures = null,
    IReadOnlySet<(int X, int Y, int Z)>? WoolDoors = null,
    IReadOnlyDictionary<string, IReadOnlyDictionary<(int X, int Z), int>>? SurfaceByLayer = null,
    IReadOnlyList<GroundMove>? Moves = null,
    IReadOnlyDictionary<string, Columns>? Regions = null,
    StageEnd? Ended = null)
{
    /// <summary>The intent it was built from, as its author stated it.</summary>
    public MapIntent Intent => Standing.Intent;

    /// <summary>The tops of <paramref name="layer"/>, or <see cref="Surface"/> for no layer and for one without ground.</summary>
    public IReadOnlyDictionary<(int X, int Z), int> SurfaceFor(string? layer) =>
        layer is { Length: > 0 } named && SurfaceByLayer?.TryGetValue(named, out var tops) == true ? tops! : Surface;

    /// <summary>The first air course over the ground of each column, things left out.</summary>
    public IReadOnlyDictionary<(int X, int Z), int> Surface => Ground ?? Empty;

    private static readonly IReadOnlyDictionary<(int X, int Z), int> Empty =
        new Dictionary<(int X, int Z), int>();

    /// <summary>Everything the build said, the refusal that ended it first and as a complaint.</summary>
    public IReadOnlyList<Finding> Declines => [.. Ended?.Findings.Select(finding => finding.AsComplaint()) ?? [], .. Declined ?? []];
}
