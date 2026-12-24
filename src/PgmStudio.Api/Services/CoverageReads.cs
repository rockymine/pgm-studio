using PgmStudio.Build.Reading;
using PgmStudio.Build.Builder;
using PgmStudio.Build;
using PgmStudio.Pgm;
using PgmStudio.Vocabulary;
using System.Runtime.CompilerServices;
using System.Text.Json;
using PgmStudio.Analysis.Playability;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Api.Services;

using Dict = Dictionary<string, object?>;

/// <summary>
/// A built board's coverage, read once and kept with the world it was read off.
///
/// <para>The read walks the whole board — a field per waypoint and a walk per pair of them — and its JSON and
/// its picture are two answers to that one walk. Everything it derives from is the world (its layout and its
/// intent, which <see cref="BuiltWorlds"/> keys a world on) and the map document the walk is judged by, so it is
/// kept per world and keyed on the document's own bytes: an edit to either is a new world or a new key, and no
/// stale answer is served. A world let go takes its coverage with it.</para>
/// </summary>
public static class CoverageReads
{
    /// <summary>The documents a world is most often judged by at once — the stored one, and the one a read of a
    /// changed map is asking about.</summary>
    private const int DocumentsPerWorld = 2;

    private static readonly ConditionalWeakTable<BuiltWorld, Remembered<GroundCoverage.Result>> Worlds = new();

    /// <summary>The coverage of <paramref name="world"/> judged by <paramref name="doc"/> — <paramref name="read"/>'s,
    /// the first time it is asked.</summary>
    public static GroundCoverage.Result Of(BuiltWorld world, Dict doc, Func<GroundCoverage.Result> read) =>
        Worlds.GetValue(world, _ => new Remembered<GroundCoverage.Result>(DocumentsPerWorld))
              .Of(JsonSerializer.SerializeToUtf8Bytes(doc), read);

    /// <summary>The coverage of a stored map judged by <paramref name="doc"/> against <paramref name="goals"/>:
    /// walked over its built world where it has one, and over its scanned ground where it has none.</summary>
    public static async Task<GroundCoverage.Result> OfAsync(
        long mapId, Dict doc, List<NavPoint> goals, FeatureData feature, CancellationToken ct) =>
        await feature.BuiltAsync(mapId, ct) is ({ } built, var layoutJson)
            ? Of(built, doc, () =>
                OfBuilt(MapWalk.Built(built, doc, new MapDocuments(built.Intent, layoutJson, null)).Space!, DressingScope.DecorCells(layoutJson)))
            : GroundCoverage.Read(doc, RegionFootprint.ReaderOf(doc), (await feature.WalkAsync(mapId, doc, ct: ct)).Ground, [], goals);

    private static string Marked(string kind) => kind switch
    {
        PieceKinds.WoolRoom => "wool",
        PieceKinds.ControlPoint => "point",
        PieceKinds.FlagPost => "flag",
        PieceKinds.ScoreBox => "scorebox",
        _ => kind,
    };

    /// <summary>The coverage of a built board, off the ways between its spawns and goals.</summary>
    public static GroundCoverage.Result OfBuilt(Space space, IReadOnlyList<Column> props)
    {
        if (WayGround.Between(space) is not { } ways) return GroundCoverage.Classed(space.Ground!.Bounds, [], _ => false, new Dictionary<Column, int>(), 0, [], [], props);
        var shortest = ways.Ends.SelectMany(way => Walk.Between(way.From, way.To, ways.Walked)?.Cells ?? []).ToHashSet();
        return GroundCoverage.Classed(ways.Walked.Bounds, ways.Land, ways.Uses, ways.Covering, ways.Ends.Count, shortest,
            [.. ways.Places.Select(place => new GroundCoverage.Marker(Marked(place.Kind), place.Seat.X, place.Seat.Z))], props);
    }
}
