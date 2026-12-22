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

namespace PgmStudio.Export;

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
            raised.AddRange(Checks.Run(CheckStation.Ground, stage));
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

/// <summary>What the stages after the ground read from a map besides its intent.</summary>
/// <param name="Shells">The building every wool room and spawn room is finished with.</param>
/// <param name="Symmetry">The frame every prop is fanned through and paint cell folded into.</param>
/// <param name="ThemeAt">The paint a cell of a layer takes.</param>
/// <param name="Carves">What is carved out of the ground once it is painted.</param>
/// <param name="Props">Everything placed on the ground by hand.</param>
/// <param name="KeepClear">Cells drawn as not ground to dress, kept clear exactly.</param>
/// <param name="StackWater">The water the modifier stack made; null where there is none.</param>
/// <param name="Biome">The biome field every chunk takes its byte from; null leaves plains.</param>
/// <param name="Loadouts">The loadouts the stamped chests hold.</param>
/// <param name="StopAfter">The stage or <see cref="StagedCarve.Name"/> the build ends with, or null.</param>
/// <param name="DoorsOf">The doors a wool room is cut with, or null when stated.</param>
public sealed record BuildOptions(
    RoomShells Shells,
    Fold Symmetry,
    Func<string, int, int, CellPaint> ThemeAt,
    IReadOnlyList<StagedCarve> Carves,
    IReadOnlyList<PlacedProp> Props,
    IReadOnlyCollection<(int X, int Z)> KeepClear,
    StackedWater? StackWater,
    BiomeField? Biome,
    ChestLoadouts Loadouts,
    string? StopAfter = null,
    Func<WoolIntent, IReadOnlyList<StatedDoor>>? DoorsOf = null)
{
    /// <summary>Everything a sketch layout states for the stages after its ground, with the map's places a paint
    /// rule may be held to.</summary>
    public static BuildOptions OfSketch(string layoutJson, string? placesJson = null)
    {
        var stated = SketchLayout.Stated(layoutJson);
        return new BuildOptions(
            RoomStyleScope.StylesOf(layoutJson),
            DressingScope.SymmetryOf(layoutJson),
            TerrainThemeScope.ThemeAt(layoutJson, placesJson),
            SketchRasterizer.CarvesOf(stated),
            DressingScope.PropsOf(layoutJson),
            SketchRasterizer.KeepClearCells(SketchLayout.Parse(layoutJson)),
            DressingScope.StackWaterOf(layoutJson),
            BiomeScope.FieldOf(layoutJson),
            ChestLoadouts.OfSketch(layoutJson));
    }
}
