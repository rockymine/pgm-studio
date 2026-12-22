using PgmStudio.Build.Sketch;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Lay;

/// <summary>Lays a ground through the commit: one step for each piece of each move, then whatever no move laid.</summary>
public static class GroundSteps
{
    /// <summary>The piece of the ground no move laid.</summary>
    public static readonly PieceId Rest = new(PieceKinds.Ground, PieceKinds.Ground, 0);

    /// <summary>Lays <paramref name="moves"/> in order into <paramref name="terrain"/>, ending at the solid runs of <paramref name="columns"/>.</summary>
    /// <param name="terrain">The empty terrain laid into, its surfaces already read.</param>
    /// <param name="columns">The runs the ground ends as.</param>
    /// <param name="moves">What made the ground, in order.</param>
    /// <param name="things">The things whose layers' runs are their own.</param>
    public static void Lay(BuiltTerrain terrain, IReadOnlyCollection<ColumnSegment> columns, IReadOnlyList<GroundMove> moves,
                           IReadOnlyList<BoardThing> things)
    {
        var solid = Solid(columns);
        var standing = ThingsAt(terrain, columns, things);
        foreach (var move in moves)
        {
            var laid = new OrderedDictionary<(PieceId Piece, string? Part), List<LaidBlock>>();
            var maker = move.Maker ?? Rest;
            foreach (var (cell, courses) in move.Removed)
                if (solid.ContainsKey(cell)) Add(laid, (maker, move.Part), cell, courses, air: true);
            foreach (var cell in move.Courses.Keys)
                if (solid.ContainsKey(cell))
                    foreach (var held in Split(move, cell, standing.GetValueOrDefault(cell) ?? []))
                        Add(laid, (held.Piece, held.Part), cell, held.Courses);
            Write(terrain, laid, move.Kind switch
            {
                GroundKinds.Mesh or GroundKinds.Fix => BuildOperations.Solve,
                GroundKinds.Modifier => BuildOperations.Change,
                _ => BuildOperations.Lay,
            });
        }

        var rest = new OrderedDictionary<(PieceId Piece, string? Part), List<LaidBlock>>();
        foreach (var (cell, courses) in solid)
        {
            var owned = terrain.Record.StackAt(cell.X, cell.Z).Aggregate(default(CourseSet), (all, held) => all.Union(held.Courses));
            Add(rest, (Rest, null), cell, courses.Except(owned));
            Add(rest, (Rest, null), cell, owned.Except(courses), air: true);
        }
        Write(terrain, rest, BuildOperations.Lay);
    }

    private static Dictionary<(int X, int Z), CourseSet> Solid(IEnumerable<ColumnSegment> columns)
    {
        var solid = new Dictionary<(int X, int Z), CourseSet>();
        foreach (var (x, z, floor, top, _) in columns)
        {
            var run = CourseSet.Span(Math.Max(1, floor), top - 1);
            if (floor <= 1) run = run.With(0);
            if (!run.IsEmpty) solid[(x, z)] = solid.GetValueOrDefault((x, z)).Union(run);
        }
        return solid;
    }

    private static Dictionary<(int X, int Z), List<ColumnPiece>> ThingsAt(
        BuiltTerrain terrain, IEnumerable<ColumnSegment> columns, IReadOnlyList<BoardThing> things)
    {
        var at = new Dictionary<(int X, int Z), List<ColumnPiece>>();
        var ofLayer = things.SelectMany(thing => thing.Layers.Select(layer => (layer, thing))).DistinctBy(entry => entry.layer)
                            .ToDictionary(entry => entry.layer, entry => entry.thing, StringComparer.Ordinal);
        foreach (var ((layer, x, z), spans) in TerrainBuilder.SpansOf(columns, ofLayer.Keys.ToHashSet()))
        {
            if (terrain.SurfaceByLayer[layer][(x, z)] < terrain.SurfaceTop[(x, z)]) continue;
            if (!at.TryGetValue((x, z), out var here)) at[(x, z)] = here = [];
            here.Add(new ColumnPiece(new PieceId(ofLayer[layer].Kind, ofLayer[layer].Id, 0),
                spans.Aggregate(default(CourseSet), (held, span) => held.Union(CourseSet.Span(span.Floor, span.Top - 1)))));
        }
        return at;
    }

    private static IEnumerable<ColumnPiece> Split(GroundMove move, (int X, int Z) cell, IReadOnlyList<ColumnPiece> things)
    {
        var taken = default(CourseSet);
        IReadOnlyList<ColumnPiece> stack = move.Owned.TryGetValue(cell, out var owned) ? owned
            : move.Maker is { } maker ? [new ColumnPiece(maker, move.Courses[cell], move.Part)] : [];
        foreach (var run in stack.Reverse())
            foreach (var held in things.Reverse().Select(thing => new ColumnPiece(thing.Piece, thing.Courses.Intersect(run.Courses), run.Part))
                                       .Append(run))
            {
                var kept = held.Courses.Except(taken);
                taken = taken.Union(kept);
                if (!kept.IsEmpty) yield return held with { Courses = kept };
            }
    }

    private static void Add(OrderedDictionary<(PieceId Piece, string? Part), List<LaidBlock>> laid, (PieceId Piece, string? Part) of,
        (int X, int Z) cell, CourseSet courses, bool air = false)
    {
        if (courses.IsEmpty) return;
        if (!laid.TryGetValue(of, out var blocks)) laid[of] = blocks = [];
        foreach (var y in courses.Courses())
            blocks.Add(new LaidBlock(cell.X, y, cell.Z, air ? Blocks.Air : y == 0 ? Blocks.Bedrock : Blocks.Stone, 0));
    }

    private static void Write(BuiltTerrain terrain, OrderedDictionary<(PieceId Piece, string? Part), List<LaidBlock>> laid, string operation)
    {
        foreach (var ((piece, part), blocks) in laid)
            Commit.Write(terrain.World, terrain.Record, operation, piece, [(part, blocks)]);
    }
}
