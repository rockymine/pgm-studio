using PgmStudio.Geom;

namespace PgmStudio.Build.Composition.Derive;

/// <summary>
/// The per-interface read: what happens along a piece edge, aggregated so a rule or a lint can quantify over
/// it instead of re-deriving its own geometry. Two populations, because a piece edge takes part in two
/// different relationships — a <see cref="Frontage"/> where it faces the contested crossing (how much of the edge the abutting
/// build zones turn into frontline), and an <see cref="IslandGap"/> where its landmass confronts another
/// across a bridged void (the strait a build region spans). Everything here is aggregation over
/// <see cref="BoardStructure"/>, never a second computation of its geometry.
/// </summary>
public static class PieceInterfaces
{
    /// <summary>One side of one authored piece, measured against the fanned board: how many blocks of the
    /// side are exposed (facing no other piece) and how many of those the abutting build zones turn into
    /// frontline. <see cref="FrontlineShare"/> is the fraction of the exposed run that is frontline — the
    /// number that says whether a mid-facing edge actually presents a front or mostly walls the void.</summary>
    public sealed record Frontage(string Piece, string Side, int ExposedBlocks, int FrontlineBlocks)
    {
        public double FrontlineShare => ExposedBlocks == 0 ? 0 : (double)FrontlineBlocks / ExposedBlocks;
    }

    /// <summary>Two landmasses a build region bridges, with the straight distance across the strait
    /// between their nearest columns in blocks, and a few piece
    /// ids naming each side so a finding can point at the board. <see cref="IslandA"/>/<see cref="IslandB"/>
    /// index the board's own islands, so a caller can reach the cells behind the names and measure the same
    /// pair somewhere else. <see cref="Direct"/> marks a crossing some
    /// shared region carries with no third landmass in it — the strait one bridge spans, as opposed to a
    /// chain hopping stepping stones, whose per-hop distances are the gap links' to judge.</summary>
    public sealed record IslandGap(
        IReadOnlyList<string> PiecesA, IReadOnlyList<string> PiecesB, string RoleA, string RoleB,
        int Blocks, bool Direct, int IslandA, int IslandB);

    /// <summary>A frontline run in block units: one island's contiguous void-facing face, its width (the
    /// longer extent of its bounding box) and where it stands.</summary>
    public sealed record FrontlineRun(int Team, int WidthBlocks, string Profile, int X1, int Z1, int X2, int Z2);

    /// <summary>Per authored piece side: the exposed run and its frontline share. Reads the board's own
    /// cell-edge frontline classification (which knows contested from intra-team build) rather than
    /// re-deciding what a frontline is.</summary>
    public static IReadOnlyList<Frontage> Frontages(BoardStructure board)
    {
        var frontline = board.FrontEdges.ToHashSet();
        // exposed cell edges of the authored (k=0) image, keyed by piece and side
        var exposed = new Dictionary<(string Piece, string Side), (int Exposed, int Front)>();
        foreach (var (cell, (pieceId, k)) in board.Filled)
        {
            if (k != 0) continue;
            int x = cell.Item1, z = cell.Item2;
            foreach (var (nb, seg, side) in new ((int, int) Nb, (int, int, int, int) Seg, string Side)[]
                     {
                         ((x + 1, z), (x + 1, z, x + 1, z + 1), "east"),
                         ((x - 1, z), (x, z, x, z + 1), "west"),
                         ((x, z + 1), (x, z + 1, x + 1, z + 1), "south"),
                         ((x, z - 1), (x, z, x + 1, z), "north"),
                     })
            {
                if (board.Filled.ContainsKey(nb)) continue;
                var have = exposed.GetValueOrDefault((pieceId, side));
                exposed[(pieceId, side)] = (have.Exposed + 1, have.Front + (frontline.Contains(seg) ? 1 : 0));
            }
        }
        return exposed
            .Select(pair => new Frontage(pair.Key.Piece, pair.Key.Side,
                pair.Value.Exposed * board.Cell, pair.Value.Front * board.Cell))
            .OrderBy(f => f.Piece).ThenBy(f => f.Side)
            .ToList();
    }

    /// <summary>The straits: for every pair of islands that a build region bridges (neither of them
    /// decorative), the straight distance across the gap between their nearest columns, read through
    /// <see cref="ShapeRelation"/> and rounded to whole cells.</summary>
    public static IReadOnlyList<IslandGap> IslandGaps(BoardStructure board)
    {
        // build regions — connected components of buildable cells not covered by terrain
        var open = board.Build.Where(c => !board.Filled.ContainsKey(c)).ToHashSet();
        var regions = BoardDeriver.PartsInOrder(open);
        var regionCount = regions.Count;
        var regionOf = new Dictionary<(int, int), int>();
        for (var region = 0; region < regionCount; region++) foreach (var cell in regions[region]) regionOf[cell] = region;

        // which islands each region touches
        var touching = new List<HashSet<int>>(Enumerable.Range(0, regionCount).Select(_ => new HashSet<int>()));
        foreach (var (cell, region) in regionOf)
            foreach (var nb in ((Column)cell).Beside())
                if (board.IslandOf.TryGetValue(nb, out var island)) touching[region].Add(island);

        // pairs, and whether some shared region carries the pair alone (no third non-decorative landmass in
        // it): that region is one bridge between the two, so its span is a strait rather than a chain
        var pairs = new Dictionary<(int, int), bool>();
        foreach (var islands in touching)
        {
            var landmasses = islands.Where(island => board.Roles[island] != "decorative").ToList();
            foreach (var a in landmasses)
                foreach (var b in landmasses)
                {
                    if (a >= b) continue;
                    var direct = landmasses.Count == 2;
                    pairs[(a, b)] = pairs.GetValueOrDefault((a, b)) || direct;
                }
        }
        if (pairs.Count == 0) return [];

        var shapes = new Dictionary<int, Columns>();
        Columns Shape(int island) => shapes.TryGetValue(island, out var shape) ? shape : shapes[island] = Columns.Of(board.Islands[island].Select(column => (Column)column));

        // The fan copies every crossing once per orbit image, so gaps are keyed by the piece names of their
        // two sides and each keeps the shortest strait, a direct one before a chain and the lower pair of islands
        // between two copies equally near: the reading a finding about the authored board wants.
        var gaps = new Dictionary<(string, string), IslandGap>();
        foreach (var ((a, b), direct) in pairs.OrderBy(pair => pair.Key))
        {
            var gapCells = (int)Math.Round(ShapeRelation.Of(Shape(a), Shape(b)).Distance);
            var namesA = PieceNames(board, a);
            var namesB = PieceNames(board, b);
            var keyA = string.Join(",", namesA);
            var keyB = string.Join(",", namesB);
            var key = string.CompareOrdinal(keyA, keyB) <= 0 ? (keyA, keyB) : (keyB, keyA);
            var gap = new IslandGap(namesA, namesB, board.Roles[a], board.Roles[b], gapCells * board.Cell,
                                    direct, a, b);
            if (!gaps.TryGetValue(key, out var held)
                || gap.Blocks < held.Blocks
                || (gap.Blocks == held.Blocks && gap.Direct && !held.Direct)
                || (gap.Blocks == held.Blocks && gap.Direct == held.Direct && (a, b).CompareTo((held.IslandA, held.IslandB)) < 0))
                gaps[key] = gap;
        }
        return [.. gaps.OrderBy(entry => entry.Key).Select(entry => entry.Value)];
    }

    /// <summary>The board's frontline runs, in blocks.</summary>
    public static IReadOnlyList<FrontlineRun> Runs(BoardStructure board) =>
        [.. board.FrontlineRuns.Select(run => new FrontlineRun(
            run.Team, run.Width * board.Cell, run.Profile,
            run.X1 * board.Cell, run.Z1 * board.Cell, run.X2 * board.Cell, run.Z2 * board.Cell))];

    // A short name for an island: its distinct authored piece ids, at most three, so a finding stays a sentence.
    private static IReadOnlyList<string> PieceNames(BoardStructure board, int island) =>
        [.. board.Islands[island]
            .Select(cell => board.Filled.GetValueOrDefault(cell).Owner)
            .Where(id => id is not null)
            .Distinct().Order().Take(3)];
}
