using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Geom.Relief;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Dressing;
using PgmStudio.Minecraft.Painting;
using PgmStudio.Minecraft.Stamping;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>The ground a build stands on: the laid terrain, the solid span per cell it was laid from, and the things
/// whose layers are not ground. Every stage of <see cref="WorldBuilder.BuildOn"/>
/// reads the board through it, so a ground arriving from any source is built on the same way.
/// <para><b>History</b> — how the ground was made, step by step, each with the courses it wrote per column, in
/// the order it ran; the build record files these ahead of the laid ground. Null for a ground that states
/// none.</para>
/// <para><b>Raised</b> — what the <see cref="CheckStation.Ground"/> station found, asked after each stage of
/// the history; the build carries it into <see cref="BuiltWorld.Declined"/>.</para>
/// <para><b>Enclosures</b> — the underground sections the ground holds, drawn ones and images alike, each with
/// the cells of its floor, its void, its surround and its roof. Null for a ground that states none.</para>
/// <para><b>ThingImages</b> — per cell of a thing's layer, the orbit image that drew it, where a mirroring group or
/// an enclosure's copy drew it: whose colour a thing on ground of no single team wears
/// (<see cref="TeamTerritory"/>).
/// Null for a ground that states none.</para></summary>
public sealed record BuildGround(
    BuiltTerrain Terrain, IReadOnlyList<ColumnSegment> Columns, IReadOnlyList<BoardThing> Things,
    IReadOnlyList<(string Stage, IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> Courses)>? History = null,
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
        var thingLayers = things.SelectMany(thing => thing.Layers).ToHashSet(StringComparer.Ordinal);
        var enclosures = SketchRasterizer.Enclosures(layoutJson);
        return new BuildGround(TerrainBuilder.Build(columns, thingLayers), columns, things,
                               SketchRasterizer.GroundHistory(layoutJson), raised, enclosures,
                               ImagesOf(layoutJson, thingLayers, enclosures));
    }

    /// <summary>The image that drew each cell of a thing's layer: a mirroring group's copy on a stated layer, and
    /// an enclosure's copy on its parts layer, counted in the order the copies are fanned.</summary>
    private static Dictionary<(string Layer, int X, int Z), int> ImagesOf(
        string layoutJson, IReadOnlySet<string> thingLayers, IReadOnlyList<Enclosure> enclosures)
    {
        var images = SketchGround.MirroredImages(layoutJson)
            .Where(entry => thingLayers.Contains(entry.Key.Layer))
            .ToDictionary(entry => entry.Key, entry => entry.Value);
        foreach (var copies in enclosures.GroupBy(enclosure => enclosure.PartsLayer))
            foreach (var (copy, image) in copies.Select((copy, image) => (copy, image)))
                foreach (var (x, z) in copy.Floor.Keys.Concat(copy.Fill).Concat(copy.Bedrock)
                             .Concat(copy.Entries.SelectMany(entry => entry.Passage.Keys)))
                    images.TryAdd((copies.Key, x, z), image);
        return images;
    }
}

/// <summary>What the stages after the ground read from a map besides its intent: the room shells, the symmetry
/// every prop and paint cell is folded through, the paint resolver, the carves, the dressing, the cells kept
/// clear of it, the water the ground holds, and the biome field.</summary>
/// <param name="Shells">The building every wool room and every spawn room is finished with.</param>
/// <param name="Symmetry">The frame every prop is fanned through and every paint cell folded into.</param>
/// <param name="ThemeAt">The paint a cell of a layer takes.</param>
/// <param name="Carves">The tunnels, chambers and shafts cut into the finished ground.</param>
/// <param name="Props">Everything placed on the ground by hand: trees, boulders, buildings, strokes.</param>
/// <param name="KeepClear">Cells drawn as not ground to dress, kept clear exactly, with no margin.</param>
/// <param name="StackWater">The water the ground's modifier stack made, filled before any prop is placed; null
/// where there is none.</param>
/// <param name="Biome">The biome field every chunk takes its byte from; null leaves plains.</param>
/// <param name="StopAfter">The stage the build stops after (<c>ground</c>, <c>structures</c>, … as the build record
/// names them), answering the world as it stood then; null builds every stage. What a replay of the build to
/// one of its stages asks for.</param>
public sealed record BuildOptions(
    RoomShells Shells,
    DressingSymmetry Symmetry,
    Func<string, int, int, CellPaint> ThemeAt,
    IReadOnlyList<CarveSpec> Carves,
    IReadOnlyList<PlacedProp> Props,
    IReadOnlyCollection<(int X, int Z)> KeepClear,
    StackedWater? StackWater,
    BiomeField? Biome,
    string? StopAfter = null)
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
            BiomeScope.FieldOf(layoutJson));
    }
}
