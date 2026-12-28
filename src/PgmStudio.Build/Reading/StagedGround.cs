using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>The ground of a sketch as it stood after one of its moves.</summary>
/// <param name="World">Its blocks.</param>
/// <param name="Columns">Its solid runs, each on the layer that drew it.</param>
public sealed record StagedGround(VoxelWorld World, IReadOnlyList<ColumnSegment> Columns)
{
    /// <summary>The ground after <paramref name="stage"/>, a name of <see cref="SketchRasterizer.GroundHistory(string)"/>; a name it lacks throws.</summary>
    public static StagedGround After(string layoutJson, string stage)
    {
        var names = SketchRasterizer.GroundHistory(layoutJson).Select(move => move.Name).ToList();
        return names.LastIndexOf(stage) is >= 0 and var at ? After(layoutJson, at + 1)
            : throw new ArgumentException($"the ground has no stage named '{stage}'", nameof(stage));
    }

    /// <summary>The ground after its first <paramref name="moves"/> moves.</summary>
    public static StagedGround After(string layoutJson, int moves)
    {
        var sketch = SketchImages.Parse(layoutJson);
        var (finished, history) = (SketchRasterizer.RasterizeColumns(sketch), SketchRasterizer.GroundHistory(sketch));
        var (world, log) = (new VoxelWorld(), new WorldProvenance());
        GroundOperations.Lay(world, log, GroundPieces.Split(finished, [.. history.Take(moves)], SketchRasterizer.DrawnPieces(sketch)).Where(share => share.Of is not null));
        return new StagedGround(world, ColumnsOf(log, finished, layoutJson));
    }

    /// <summary>The moves of the ground through its first <paramref name="steps"/> running modifiers, or null where that is all.</summary>
    public static int? MovesThrough(string layoutJson, int steps)
    {
        var sketch = SketchImages.Parse(layoutJson);
        var running = sketch.Modifiers.Index().Where(modifier => !modifier.Item.Off).Select(modifier => modifier.Item.Id ?? $"modifier {modifier.Index}").ToList();
        if (steps >= running.Count) return null;
        var history = SketchRasterizer.GroundHistory(sketch);
        var moves = history.TakeWhile(move => move.Kind is not (GroundKinds.Modifier or GroundKinds.Fix or GroundKinds.Seat)).Count();
        foreach (var modifier in running.Take(steps))
            if (history.ElementAtOrDefault(moves) is { Kind: GroundKinds.Modifier, Maker: { } maker } && maker.Unit == modifier) moves++;
        return moves;
    }

    /// <summary>The solid runs of the ground <paramref name="log"/> holds, each on the layer of the piece that owns it.</summary>
    /// <param name="log">The build record up to a move of the ground.</param>
    /// <param name="finished">The runs the ground ends as.</param>
    /// <param name="layoutJson">The sketch it was built from.</param>
    public static IReadOnlyList<ColumnSegment> ColumnsOf(WorldProvenance log, IReadOnlyList<ColumnSegment> finished, string layoutJson)
    {
        var sketch = SketchImages.Parse(layoutJson);
        var drawnOn = new Dictionary<(PieceId Piece, Column Cell), string>();
        foreach (var shape in SketchRasterizer.GroundHistory(sketch).SelectMany(move => move.Drawn))
            foreach (var cell in shape.Courses.Keys) drawnOn.TryAdd((shape.Piece, cell), shape.Layer);
        var layerOf = sketch.Layers.SelectMany(layer => layer.Shapes.Select(shape => (shape.Id, Layer: layer.Id!))).ToLookup(shape => shape.Id, shape => shape.Layer);
        var layersOf = SketchRasterizer.DrawnPieces(sketch).ToDictionary(piece => new PieceId(piece.Kind, piece.Id, 0), piece => piece.Layers);
        var ofPieces = layersOf.Values.SelectMany(layers => layers).ToHashSet(StringComparer.Ordinal);
        var ends = finished.ToLookup(run => run.Cell);
        var enclosures = SketchRasterizer.DrawnEnclosures(sketch).ToDictionary(enclosure => enclosure.Piece);
        var begun = enclosures.Where(enclosure => HasBegun(log, enclosure.Value)).Select(enclosure => enclosure.Key).ToHashSet();
        var enclosed = begun.SelectMany(piece => enclosures[piece].Layers).ToHashSet(StringComparer.Ordinal);

        var runs = new List<ColumnSegment>();
        foreach (var column in log.Every.GroupBy(owned => owned.Cell, owned => owned.Held))
        {
            var byLayer = new OrderedDictionary<string, CourseSet>();
            var unnamed = default(CourseSet);
            var within = ends[column.Key].Where(run => enclosed.Contains(run.Layer) && run.YTop > run.YFloor).ToList();
            foreach (var owned in column)
            {
                var held = owned;
                foreach (var run in within)
                {
                    var inside = held.Courses.Intersect(CourseSet.Span(run.YFloor, run.LastY));
                    if (inside.IsEmpty) continue;
                    Take(run.Layer, inside);
                    held = held with { Courses = held.Courses.Except(inside) };
                }
                if (!begun.Contains(held.Piece) && drawnOn.TryGetValue((held.Piece, column.Key), out var layer)) Take(layer, held.Courses);
                else if (!begun.Contains(held.Piece) && enclosures.TryGetValue(held.Piece, out var enclosure)) Take(enclosure.Layer, held.Courses);
                else if (layersOf.TryGetValue(held.Piece, out var layers))
                    foreach (var y in held.Courses.Courses()) Take(NearestOf(ends[column.Key].Where(run => layers.Contains(run.Layer)), y) ?? layers[0], default(CourseSet).With(y));
                else if (held.Piece.Kind == PieceKinds.Shape && layerOf[held.Piece.Unit].FirstOrDefault() is { } own) Take(own, held.Courses);
                else unnamed = unnamed.Union(held.Courses);
            }
            foreach (var y in unnamed.Courses())
                Take(NearestIn(byLayer.Where(own => !ofPieces.Contains(own.Key)), y)
                    ?? NearestOf(ends[column.Key].Where(run => !ofPieces.Contains(run.Layer)), y) ?? sketch.Layers[0].Id!, default(CourseSet).With(y));
            foreach (var (layer, courses) in byLayer)
                foreach (var (floor, last) in courses.Runs()) runs.Add(new ColumnSegment(column.Key.X, column.Key.Z, floor, last + 1, layer));

            void Take(string layer, CourseSet courses) => byLayer[layer] = byLayer.GetValueOrDefault(layer).Union(courses);
        }
        return runs;
    }

    private static bool HasBegun(WorldProvenance log, Enclosure enclosure)
    {
        var parts = enclosure.Laid.Except(Enclosure.FirstParts).Select(part => enclosure.MoveOf(part).Name).ToHashSet(StringComparer.Ordinal);
        return log.Steps.Any(step => step.Move is { } move && parts.Contains(move));
    }

    private static string? NearestOf(IEnumerable<ColumnSegment> runs, int y) =>
        NearestIn(runs.Where(run => run.YTop > run.YFloor).Select(run => KeyValuePair.Create(run.Layer, CourseSet.Span(run.YFloor, run.LastY))), y);

    private static string? NearestIn(IEnumerable<KeyValuePair<string, CourseSet>> layers, int y) =>
        layers.Where(layer => !layer.Value.IsEmpty)
            .OrderBy(layer => layer.Value.Contains(y) ? 0 : layer.Value.Lowest <= y ? 1 : 2)
            .ThenBy(layer => layer.Value.Lowest <= y ? y - layer.Value.Highest : layer.Value.Lowest - y)
            .Select(layer => layer.Key).FirstOrDefault();
}
