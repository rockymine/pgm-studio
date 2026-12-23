using PgmStudio.Build.Lay;
using PgmStudio.Build.Sketch;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>The ground a build stands on, solved whole before a block of it is laid.</summary>
/// <param name="Columns">The solid runs it is laid as.</param>
/// <param name="Things">The things whose layers are no ground.</param>
/// <param name="Moves">Every move that made it, in order.</param>
/// <param name="Raised">What the <see cref="CheckStation.Ground"/> station found.</param>
/// <param name="Enclosures">The underground sections, each image apart.</param>
/// <param name="ThingImages">The orbit image that drew each cell of a thing.</param>
public sealed record BuildGround(
    IReadOnlyList<ColumnSegment> Columns, IReadOnlyList<BoardThing> Things, IReadOnlyList<GroundMove> Moves,
    IReadOnlyList<Finding> Raised, IReadOnlyList<Enclosure> Enclosures,
    IReadOnlyDictionary<(string Layer, int X, int Z), int> ThingImages)
{
    /// <summary>Solid runs no sketch drew.</summary>
    public static BuildGround Of(IReadOnlyList<ColumnSegment> columns) =>
        new(columns, [], [], [], [], new Dictionary<(string Layer, int X, int Z), int>());

    /// <summary>The layers of <see cref="Things"/>, whose every span is a thing's.</summary>
    public IReadOnlySet<string> ThingLayers { get; } = Things.SelectMany(thing => thing.Layers).ToHashSet(StringComparer.Ordinal);

    /// <summary>Every column the ground stands in, the things on it left out.</summary>
    public Columns Land => Geom.Columns.Of(Columns.Where(run => !ThingLayers.Contains(run.Layer)).Select(run => (Column)run.Cell));

    /// <summary>The floor of the hall whose layer <paramref name="layer"/> names, with the ways into it, or null where it names none.</summary>
    public Columns? HallOf(string? layer) =>
        Enclosures.Where(enclosure => enclosure.PartsLayer == layer).ToList() is { Count: > 0 } halls
            ? Geom.Columns.Of(halls.SelectMany(hall => hall.Floor.Keys.Concat(hall.Entries.SelectMany(entry => entry.Passage.Keys))).Select(cell => (Column)cell)) : null;

    /// <summary>The piece of every one of <see cref="Things"/>.</summary>
    public IReadOnlySet<PieceId> ThingPieces { get; } = Things.Select(thing => new PieceId(thing.Kind, thing.Id, 0)).ToHashSet();

    /// <summary>The ground a sketch layout draws, each stage of it judged at the <see cref="CheckStation.Ground"/> station.</summary>
    public static BuildGround OfSketch(string layoutJson)
    {
        var things = SketchRasterizer.Things(SketchLayout.Stated(layoutJson));
        var enclosures = SketchRasterizer.Enclosures(layoutJson);
        return new BuildGround(SketchRasterizer.RasterizeColumns(layoutJson), things, SketchRasterizer.GroundHistory(layoutJson),
            [.. SketchRasterizer.GroundStages(layoutJson).SelectMany(GroundChecks.Of)], enclosures,
            ImagesOf(layoutJson, things.SelectMany(thing => thing.Layers).ToHashSet(StringComparer.Ordinal), enclosures));
    }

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
