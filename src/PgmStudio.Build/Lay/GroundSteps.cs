using PgmStudio.Build.Sketch;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Lay;

/// <summary>Lays a ground through the commit: each drawn shape, then each piece of each move, then the rest.</summary>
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
        var ofLayer = PiecesByLayer(things);
        var standing = ThingsAt(terrain, columns, ofLayer);
        foreach (var move in moves)
        {
            LayDrawn(terrain, solid, move.Drawn.Where(shape => !ofLayer.ContainsKey(shape.Layer)));
            var laid = new OrderedDictionary<(PieceId Piece, string? Part), List<LaidBlock>>();
            var maker = move.Maker ?? Rest;
            foreach (var (cell, courses) in move.Removed)
                if (solid.ContainsKey(cell)) Add(laid, (maker, move.Part), cell, courses, air: true);
            foreach (var cell in move.Courses.Keys)
                if (solid.ContainsKey(cell))
                {
                    var stands = move.Drawn.Count > 0 ? terrain.Record.StackAt(cell.X, cell.Z) : [];
                    var spare = All(stands).Except(move.Courses[cell]);
                    foreach (var held in Split(move, cell, standing.GetValueOrDefault(cell) ?? []))
                    {
                        var own = All(stands.Where(stood => stood.Piece == held.Piece && stood.Part == held.Part));
                        Add(laid, (held.Piece, held.Part), cell, held.Courses.Except(own));
                        Add(laid, (held.Piece, held.Part), cell, spare, air: true);
                        spare = default;
                    }
                }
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
            var owned = All(terrain.Record.StackAt(cell.X, cell.Z));
            Add(rest, (Rest, null), cell, courses.Except(owned));
            Add(rest, (Rest, null), cell, owned.Except(courses), air: true);
        }
        Write(terrain, rest, BuildOperations.Lay);
    }

    private static void LayDrawn(BuiltTerrain terrain, Dictionary<(int X, int Z), CourseSet> solid, IEnumerable<DrawnShape> drawn)
    {
        var ground = new Dictionary<(int Half, (int X, int Z) Cell), CourseSet>();
        foreach (var shape in drawn)
        {
            var laid = new OrderedDictionary<(PieceId Piece, string? Part), List<LaidBlock>>();
            foreach (var (cell, courses) in shape.Courses)
            {
                if (!solid.ContainsKey(cell)) continue;
                var stood = ground.GetValueOrDefault((shape.Half, cell));
                var copies = shape.Cuts ? default : All(terrain.Record.StackAt(cell.X, cell.Z)
                    .Where(held => held.Piece.Kind == shape.Piece.Kind && held.Piece.Unit == shape.Piece.Unit));
                Add(laid, (shape.Piece, null), cell, shape.Cuts ? stood : courses.Except(copies), air: shape.Cuts);
                ground[(shape.Half, cell)] = shape.Cuts ? default : stood.Union(courses);
            }
            Write(terrain, laid, BuildOperations.Lay);
        }
    }

    private static CourseSet All(IEnumerable<ColumnPiece> stack) => stack.Aggregate(default(CourseSet), (all, held) => all.Union(held.Courses));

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

    private static Dictionary<string, PieceId> PiecesByLayer(IReadOnlyList<BoardThing> things) =>
        things.SelectMany(thing => thing.Layers.Select(layer => (layer, thing))).DistinctBy(entry => entry.layer)
              .ToDictionary(entry => entry.layer, entry => new PieceId(entry.thing.Kind, entry.thing.Id, 0), StringComparer.Ordinal);

    private static Dictionary<(int X, int Z), List<ColumnPiece>> ThingsAt(
        BuiltTerrain terrain, IEnumerable<ColumnSegment> columns, Dictionary<string, PieceId> ofLayer)
    {
        var at = new Dictionary<(int X, int Z), List<ColumnPiece>>();
        foreach (var ((layer, x, z), spans) in TerrainBuilder.SpansOf(columns, ofLayer.Keys.ToHashSet()))
        {
            if (terrain.SurfaceByLayer[layer][(x, z)] < terrain.SurfaceTop[(x, z)]) continue;
            if (!at.TryGetValue((x, z), out var here)) at[(x, z)] = here = [];
            here.Add(new ColumnPiece(ofLayer[layer],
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
