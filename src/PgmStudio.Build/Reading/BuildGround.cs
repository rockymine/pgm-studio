using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>The ground a build stands on, solved whole before a block of it is laid.</summary>
/// <param name="Columns">The solid runs it is laid as.</param>
/// <param name="DrawnPieces">The pieces whose layers are no ground.</param>
/// <param name="PieceMoves">What each piece lays in each move, in order.</param>
/// <param name="Raised">What the checks of its stages found.</param>
/// <param name="Enclosures">The underground sections, each image apart.</param>
/// <param name="PieceImages">The orbit image that drew each cell of a piece.</param>
public sealed record BuildGround(
    IReadOnlyList<ColumnSegment> Columns, IReadOnlyList<DrawnPiece> DrawnPieces, IReadOnlyList<PieceMove> PieceMoves,
    IReadOnlyList<Finding> Raised, IReadOnlyList<Enclosure> Enclosures,
    IReadOnlyDictionary<(string Layer, int X, int Z), int> PieceImages)
{
    /// <summary>Every shape the layers draw, with its images.</summary>
    public IReadOnlyList<Lay.DrawnShape> Shapes { get; init; } = [];

    /// <summary>Solid runs no sketch drew.</summary>
    public static BuildGround Of(IReadOnlyList<ColumnSegment> columns) =>
        new(columns, [], GroundPieces.Split(columns, [], []), [], [], new Dictionary<(string Layer, int X, int Z), int>());

    private readonly ILookup<PieceId, PieceMove> byPiece = PieceMoves.ToLookup(move => move.Piece);

    /// <summary>Every move that made it, in order: <see cref="PieceMoves"/> put together on each call.</summary>
    public IReadOnlyList<GroundMove> WholeMoves() => GroundPieces.Together(PieceMoves);

    /// <summary>What <paramref name="piece"/> lays, in order.</summary>
    public IReadOnlyList<PieceMove> MovesOf(PieceId piece) => [.. byPiece[piece]];

    /// <summary>The layers of <see cref="DrawnPieces"/>, whose every span is a piece's.</summary>
    public IReadOnlySet<string> PieceLayers { get; } = DrawnPieces.SelectMany(piece => piece.Layers).ToHashSet(StringComparer.Ordinal);

    /// <summary>Every column the ground stands in, the pieces on it left out.</summary>
    public Columns Land => Geom.Columns.Of(Columns.Where(run => !PieceLayers.Contains(run.Layer)).Select(run => run.Cell));

    /// <summary>The floor of the hall whose layer <paramref name="layer"/> names, with the ways into it, or null where it names none.</summary>
    public Columns? HallOf(string? layer) =>
        Enclosures.Where(enclosure => enclosure.PartsLayer == layer).ToList() is { Count: > 0 } halls
            ? Geom.Columns.Of(halls.SelectMany(hall => hall.Floor.Keys.Concat(hall.Entries.SelectMany(entry => entry.Passage.Keys)))) : null;

    /// <summary>The piece of every one of <see cref="DrawnPieces"/>.</summary>
    public IReadOnlySet<PieceId> DrawnPieceIds { get; } = DrawnPieces.Select(piece => new PieceId(piece.Kind, piece.Id, 0)).ToHashSet();

    /// <summary>The ground a sketch layout draws, each stage of it checked.</summary>
    public static BuildGround OfSketch(string layoutJson)
    {
        var sketch = SketchImages.Parse(layoutJson);
        var pieces = SketchRasterizer.DrawnPieces(sketch);
        var enclosures = SketchRasterizer.Enclosures(sketch);
        var columns = SketchRasterizer.RasterizeColumns(sketch);
        var history = SketchRasterizer.GroundHistory(sketch);
        return new BuildGround(columns, pieces, GroundPieces.Split(columns, history, pieces),
            [.. SketchRasterizer.GroundStages(sketch).SelectMany(GroundChecks.Of)], enclosures,
            ImagesOf(sketch, pieces.SelectMany(piece => piece.Layers).ToHashSet(StringComparer.Ordinal), enclosures))
        { Shapes = [.. history.SelectMany(move => move.Drawn)] };
    }

    private static Dictionary<(string Layer, int X, int Z), int> ImagesOf(
        SketchImages sketch, IReadOnlySet<string> pieceLayers, IReadOnlyList<Enclosure> enclosures)
    {
        var images = SketchGround.MirroredImages(sketch)
            .Where(entry => pieceLayers.Contains(entry.Key.Layer))
            .ToDictionary(entry => entry.Key, entry => entry.Value);
        foreach (var copies in enclosures.GroupBy(enclosure => enclosure.PartsLayer))
            foreach (var (copy, image) in copies.Select((copy, image) => (copy, image)))
                foreach (var (layer, (x, z)) in copy.PieceCells)
                    images.TryAdd((layer, x, z), image);
        return images;
    }
}
