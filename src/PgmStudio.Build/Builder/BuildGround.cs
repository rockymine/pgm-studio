using PgmStudio.Intent;
using PgmStudio.Build.Lay;
using PgmStudio.Build;
using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Geom.Relief;
using PgmStudio.Minecraft;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Painting;
using PgmStudio.Build.Stamping;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Build.Builder;

/// <summary>The ground a build stands on, whatever drew it.</summary>
/// <param name="Terrain">The laid terrain.</param>
/// <param name="Columns">The solid runs it was laid from.</param>
/// <param name="Things">The things whose layers are no ground.</param>
/// <param name="Moves">Every move that made it, in order, or null.</param>
/// <param name="Raised">What the <see cref="CheckStation.Ground"/> station found.</param>
/// <param name="Enclosures">The underground sections, each image apart, or null.</param>
/// <param name="ThingImages">The orbit image that drew each cell of a thing.</param>
public sealed record BuildGround(
    BuiltTerrain Terrain, IReadOnlyList<ColumnSegment> Columns, IReadOnlyList<BoardThing> Things,
    IReadOnlyList<GroundMove>? Moves = null,
    IReadOnlyList<Finding>? Raised = null,
    IReadOnlyList<Enclosure>? Enclosures = null,
    IReadOnlyDictionary<(string Layer, int X, int Z), int>? ThingImages = null)
{
    /// <summary>The layers of <see cref="Things"/>: every span one of them drew is a thing's, and every other span
    /// is terrain.</summary>
    public IReadOnlySet<string> ThingLayers { get; } = Things.SelectMany(thing => thing.Layers).ToHashSet(StringComparer.Ordinal);

    /// <summary>The piece of every one of <see cref="Things"/>.</summary>
    public IReadOnlySet<PieceId> ThingPieces { get; } = Things.Select(thing => new PieceId(thing.Kind, thing.Id, 0)).ToHashSet();

    /// <summary>The ground a sketch layout draws: its layers rasterized and its modifier stack run
    /// (<see cref="SketchRasterizer.RasterizeColumns(string)"/>), laid as bedrock and stone. The things are
    /// read before the terrain is laid, so the terrain answers where the <em>ground</em> is rather than what is
    /// highest. The <see cref="CheckStation.Ground"/> station is asked once per stage of the history.</summary>
    public static BuildGround OfSketch(string layoutJson)
    {
        var columns = SketchRasterizer.RasterizeColumns(layoutJson);
        var things = SketchRasterizer.Things(SketchLayout.Stated(layoutJson));
        var raised = new List<Finding>();
        foreach (var stage in SketchRasterizer.GroundStages(layoutJson))
            raised.AddRange(GroundChecks.Of(stage));
        var moves = SketchRasterizer.GroundHistory(layoutJson);
        var thingLayers = things.SelectMany(thing => thing.Layers).ToHashSet(StringComparer.Ordinal);
        var enclosures = SketchRasterizer.Enclosures(layoutJson);
        return new BuildGround(TerrainBuilder.Build(columns, moves, things), columns, things,
                               moves, raised, enclosures,
                               ImagesOf(layoutJson, thingLayers, enclosures));
    }

    /// <summary>The image that drew each cell of a thing's layer: a mirroring group's copy on a stated layer, and
    /// an enclosure's copy on its thing's layers, counted in the order the copies are fanned.</summary>
    private static Dictionary<(string Layer, int X, int Z), int> ImagesOf(
        string layoutJson, IReadOnlySet<string> thingLayers, IReadOnlyList<Enclosure> enclosures)
    {
        var images = SketchGround.MirroredImages(layoutJson)
            .Where(entry => thingLayers.Contains(entry.Key.Layer))
            .ToDictionary(entry => entry.Key, entry => entry.Value);
        foreach (var copies in enclosures.GroupBy(enclosure => enclosure.PartsLayer))
            foreach (var (copy, image) in copies.Select((copy, image) => (copy, image)))
                foreach (var (layer, (x, z)) in copy.ThingCells)
                    images.TryAdd((layer, x, z), image);
        return images;
    }
}
