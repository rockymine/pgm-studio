using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Lay;

/// <summary>Splits the moves of a solved ground among its pieces, and puts them together again.</summary>
public static class GroundPieces
{
    /// <summary>The piece of the ground no move names.</summary>
    public static readonly PieceId Rest = new(PieceKinds.Ground, PieceKinds.Ground, 0);

    /// <summary>The moves of every piece in the order they are laid, ending at the solid runs of <paramref name="columns"/>.</summary>
    /// <param name="columns">The runs the ground ends as.</param>
    /// <param name="moves">What made the ground, in order.</param>
    /// <param name="pieces">The pieces whose layers' runs are their own.</param>
    public static IReadOnlyList<PieceMove> Split(IReadOnlyCollection<ColumnSegment> columns, IReadOnlyList<GroundMove> moves,
        IReadOnlyList<DrawnPiece> pieces)
    {
        var solid = Solid(columns);
        foreach (var cell in moves.SelectMany(move => move.Courses.Keys.Concat(move.Removed.Keys).Concat(move.Drawn.SelectMany(shape => shape.Courses.Keys)))) solid.TryAdd(cell, default);
        var ofLayer = PiecesByLayer(pieces);
        var standing = PiecesAt(columns, ofLayer);
        var laid = new Dictionary<Column, CourseSet>();
        var split = new List<PieceMove>();
        foreach (var move in moves)
        {
            var of = move with { Courses = NoCourses, Removed = NoCourses, Owned = new Dictionary<Column, IReadOnlyList<ColumnPiece>>(), CutFor = new Dictionary<Column, PieceId>(), Drawn = [] };
            var drawn = new Dictionary<Column, List<ColumnPiece>>();
            foreach (var shape in SharesOf(move.Drawn, solid, ofLayer, drawn)) Take(shape with { Of = of });

            var shares = new Shares(of);
            foreach (var (cell, courses) in move.Removed)
                if (solid.ContainsKey(cell)) shares.Remove(move.Maker ?? move.CutFor.GetValueOrDefault(cell, Rest), move.Part, cell, courses);
            foreach (var (cell, courses) in move.Courses)
            {
                if (!solid.ContainsKey(cell)) continue;
                var stands = drawn.GetValueOrDefault(cell) ?? [];
                var spare = All(stands).Except(courses);
                foreach (var held in Holders(move, cell, standing.GetValueOrDefault(cell) ?? []))
                {
                    var own = All(stands.Where(stood => stood.Piece == held.Piece && stood.Part == held.Part));
                    shares.Lay(held.Piece, held.Part, cell, held.Courses.Except(own));
                    shares.Remove(held.Piece, held.Part, cell, spare);
                    spare = default;
                }
            }
            if (move.Maker is { } maker) shares.Name(maker, move.Part);
            foreach (var share in shares.All) Take(share);
        }

        var rest = new Shares(null);
        rest.Name(Rest, null);
        foreach (var (cell, courses) in solid)
        {
            var named = laid.GetValueOrDefault(cell);
            rest.Lay(Rest, null, cell, courses.Except(named));
            rest.Remove(Rest, null, cell, named.Except(courses));
        }
        foreach (var share in rest.All) Take(share);
        return split;

        void Take(PieceMove share)
        {
            split.Add(share with { Turn = split.Count });
            foreach (var (cell, courses) in share.Removed) laid[cell] = laid.GetValueOrDefault(cell).Except(courses);
            foreach (var (cell, courses) in share.Courses) laid[cell] = laid.GetValueOrDefault(cell).Union(courses);
        }
    }

    /// <summary>The moves of the whole ground that <paramref name="pieces"/> are the split of, over the columns that end solid.</summary>
    public static IReadOnlyList<GroundMove> Together(IEnumerable<PieceMove> pieces)
    {
        pieces = [.. pieces];
        var ends = new Dictionary<Column, CourseSet>();
        foreach (var share in pieces.OrderBy(share => share.Turn))
        {
            foreach (var (cell, courses) in share.Removed) ends[cell] = ends.GetValueOrDefault(cell).Except(courses);
            foreach (var (cell, courses) in share.Courses) ends[cell] = ends.GetValueOrDefault(cell).Union(courses);
        }
        Dictionary<Column, CourseSet> Ending(Dictionary<Column, CourseSet> columns) =>
            columns.Where(column => !ends.GetValueOrDefault(column.Key).IsEmpty).ToDictionary();
        var whole = new List<GroundMove>();
        foreach (var shares in pieces.Where(share => share.Of is not null).OrderBy(share => share.Turn).GroupBy(share => share.Of!, ReferenceEqualityComparer.Instance))
        {
            var (set, gone) = (new Dictionary<Column, CourseSet>(), new Dictionary<Column, CourseSet>());
            foreach (var share in shares)
            {
                foreach (var (cell, courses) in share.Removed)
                {
                    var here = set.GetValueOrDefault(cell);
                    if (courses.Except(here) is { IsEmpty: false } older) gone[cell] = gone.GetValueOrDefault(cell).Union(older);
                    if (here.Except(courses) is { IsEmpty: false } kept) set[cell] = kept;
                    else set.Remove(cell);
                }
                foreach (var (cell, courses) in share.Courses) set[cell] = set.GetValueOrDefault(cell).Union(courses);
            }
            whole.Add(((GroundMove)shares.Key!) with { Courses = Ending(set), Removed = Ending(gone), Drawn = [.. shares.Select(share => share.Drawn).OfType<DrawnShape>()] });
        }
        return whole;
    }

    private static readonly IReadOnlyDictionary<Column, CourseSet> NoCourses = new Dictionary<Column, CourseSet>();

    private sealed class Shares(GroundMove? of)
    {
        private readonly OrderedDictionary<(PieceId Piece, string? Part), (Dictionary<Column, CourseSet> Courses, Dictionary<Column, CourseSet> Removed)> held = [];

        public IEnumerable<PieceMove> All => held.Select(share =>
            new PieceMove(0, share.Key.Piece, share.Key.Part, of) { Courses = share.Value.Courses, Removed = share.Value.Removed });

        public void Name(PieceId piece, string? part) => held.TryAdd((piece, part), ([], []));

        public void Lay(PieceId piece, string? part, Column cell, CourseSet courses)
        {
            if (!courses.IsEmpty) Add(Of(piece, part).Courses, cell, courses);
        }

        public void Remove(PieceId piece, string? part, Column cell, CourseSet courses)
        {
            if (!courses.IsEmpty) Add(Of(piece, part).Removed, cell, courses);
        }

        private (Dictionary<Column, CourseSet> Courses, Dictionary<Column, CourseSet> Removed) Of(PieceId piece, string? part)
        {
            Name(piece, part);
            return held[(piece, part)];
        }

        private static void Add(Dictionary<Column, CourseSet> to, Column cell, CourseSet courses) => to[cell] = to.GetValueOrDefault(cell).Union(courses);
    }

    private static IEnumerable<PieceMove> SharesOf(IEnumerable<DrawnShape> drawn, Dictionary<Column, CourseSet> solid,
        Dictionary<string, PieceId> ofLayer, Dictionary<Column, List<ColumnPiece>> stands)
    {
        var halves = new Dictionary<(int Half, Column Cell), CourseSet>();
        foreach (var shape in drawn)
        {
            var (laid, cut) = (new Dictionary<Column, CourseSet>(), new Dictionary<Column, CourseSet>());
            foreach (var (cell, courses) in ofLayer.ContainsKey(shape.Layer) ? NoCourses : shape.Courses)
            {
                if (!solid.ContainsKey(cell)) continue;
                if (!stands.TryGetValue(cell, out var here)) stands[cell] = here = [];
                var half = halves.GetValueOrDefault((shape.Half, cell));
                var copies = All(here.Where(held => held.Piece.Kind == shape.Piece.Kind && held.Piece.Unit == shape.Piece.Unit));
                var moved = shape.Cuts ? half : courses.Except(copies);
                halves[(shape.Half, cell)] = shape.Cuts ? default : half.Union(courses);
                if (moved.IsEmpty) continue;
                (shape.Cuts ? cut : laid)[cell] = moved;
                for (var at = 0; at < here.Count; at++) here[at] = here[at] with { Courses = here[at].Courses.Except(moved) };
                if (!shape.Cuts) here.Add(new ColumnPiece(shape.Piece, moved));
            }
            yield return new PieceMove(0, shape.Piece, null, null) { Courses = laid, Removed = cut, Drawn = shape };
        }
    }

    private static CourseSet All(IEnumerable<ColumnPiece> stack) => stack.Aggregate(default(CourseSet), (all, held) => all.Union(held.Courses));

    private static Dictionary<Column, CourseSet> Solid(IEnumerable<ColumnSegment> columns)
    {
        var solid = new Dictionary<Column, CourseSet>();
        foreach (var (x, z, floor, top, _) in columns)
        {
            var run = CourseSet.Span(Math.Max(1, floor), top - 1);
            if (floor <= 1) run = run.With(0);
            if (!run.IsEmpty) solid[(x, z)] = solid.GetValueOrDefault((x, z)).Union(run);
        }
        return solid;
    }

    private static Dictionary<string, PieceId> PiecesByLayer(IReadOnlyList<DrawnPiece> pieces) =>
        pieces.SelectMany(piece => piece.Layers.Select(layer => (layer, piece))).DistinctBy(entry => entry.layer)
              .ToDictionary(entry => entry.layer, entry => new PieceId(entry.piece.Kind, entry.piece.Id, 0), StringComparer.Ordinal);

    private static Dictionary<Column, List<ColumnPiece>> PiecesAt(IReadOnlyCollection<ColumnSegment> columns, Dictionary<string, PieceId> ofLayer)
    {
        var at = new Dictionary<Column, List<ColumnPiece>>();
        if (ofLayer.Count == 0) return at;
        var tops = TerrainBuilder.SurfaceTops(columns);
        foreach (var ((layer, x, z), spans) in TerrainBuilder.SpansOf(columns, ofLayer.Keys.ToHashSet()))
        {
            if (ofLayer[layer].Kind == PieceKinds.Enclosure && spans.Max(span => TerrainBuilder.SurfaceOver(span.Top)) < tops[(x, z)]) continue;
            if (!at.TryGetValue((x, z), out var here)) at[(x, z)] = here = [];
            here.Add(new ColumnPiece(ofLayer[layer],
                spans.Aggregate(default(CourseSet), (held, span) => held.Union(CourseSet.Span(span.Floor, span.Top - 1)))));
        }
        return at;
    }

    private static IEnumerable<ColumnPiece> Holders(GroundMove move, Column cell, IReadOnlyList<ColumnPiece> pieces)
    {
        var taken = default(CourseSet);
        IReadOnlyList<ColumnPiece> stack = move.Owned.TryGetValue(cell, out var owned) ? owned
            : move.Maker is { } maker ? [new ColumnPiece(maker, move.Courses[cell], move.Part)] : [];
        foreach (var run in stack.Reverse())
            foreach (var held in pieces.Reverse().Select(piece => new ColumnPiece(piece.Piece, piece.Courses.Intersect(run.Courses), run.Part))
                                       .Append(run))
            {
                var kept = held.Courses.Except(taken);
                taken = taken.Union(kept);
                if (!kept.IsEmpty) yield return held with { Courses = kept };
            }
    }
}
