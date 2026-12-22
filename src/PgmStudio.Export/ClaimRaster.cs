using PgmStudio.Geom;
using System.Text;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Geom.Render;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Stamping;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export;

/// <summary>What holds each cell of a dressed board, or keeps props off it, as a grid of class digits.</summary>
public static class ClaimRaster
{
    public const int Free = 0, Fluid = 1, Route = 2, Structure = 3, Tree = 4, Boulder = 5, Flora = 6,
        SpawnKeepOut = 7, DoorApproach = 8, GoalClearance = 9, WoolRoomKeepOut = 10, StructureKeepOut = 11;

    /// <summary>The class every cell can be, indexed by the digit it prints as: <c>0</c>–<c>9</c> then
    /// <c>a</c>, <c>b</c>.</summary>
    public static readonly IReadOnlyList<string> Classes =
    [
        "free", "fluid", "paving", "structure", "tree", "boulder", "flora",
        "spawn keep-out", "door approach", "goal clearance", "wool-room keep-out", "structure keep-out",
    ];

    /// <summary>Rows over the board's own surface — its bounding box, one character per cell, void outside
    /// the surface as a space. <see cref="Rows"/> runs <paramref name="MinZ"/> to its far edge, each row
    /// <paramref name="MinX"/> to its far edge.</summary>
    public sealed record Grid(int MinX, int MinZ, int Width, int Height, IReadOnlyList<string> Rows);

    /// <summary>The class of every cell of <paramref name="surface"/>: its claim, else a goal's clearance, else what keeps it clear.</summary>
    public static Grid Read(
        IReadOnlyList<(PieceId Piece, IReadOnlyList<(int X, int Z)> Cells)> placements, IReadOnlyDictionary<(int X, int Z), int> surface,
        Func<int, int, KeepOut?> keptClearAt, Func<int, int, bool> goalClearanceAt)
    {
        if (surface.Count == 0) return new Grid(0, 0, 0, 0, []);
        var bounds = ColumnRect.Around(surface.Keys);
        int minX = bounds.MinX, minZ = bounds.MinZ, maxX = bounds.LastX, maxZ = bounds.LastZ, width = bounds.Width;
        var claimed = ClaimedClasses(placements);

        var rows = new List<string>(maxZ - minZ + 1);
        for (var z = minZ; z <= maxZ; z++)
        {
            var row = new char[width];
            for (var x = minX; x <= maxX; x++)
                row[x - minX] = surface.ContainsKey((x, z))
                    ? TextGrid.Base36(ClassAt((x, z), claimed, keptClearAt, goalClearanceAt))
                    : ' ';
            rows.Add(new string(row));
        }
        return new Grid(minX, minZ, width, maxZ - minZ + 1, rows);
    }

    /// <summary>The grid as characters: the scale and the extent, a key naming every class, the ruler and the
    /// rows, then every decline as a line and the placed/declined tally — what a reader scans for a free cell.</summary>
    public static string Render(Grid grid, int placed, IReadOnlyList<Finding> declines)
    {
        var text = new StringBuilder();
        text.Append($"CLAIMS  1 char = 1 block  x {grid.MinX}..{grid.MinX + grid.Width - 1} across, ")
            .Append($"z {grid.MinZ}..{grid.MinZ + grid.Height - 1} down\n");
        text.Append("KEY  ")
            .AppendJoin("  ", Classes.Select((name, index) => $"{TextGrid.Base36(index)} {name}"))
            .Append("  space void\n");
        TextGrid.Frame(text, grid.MinX, grid.MinZ, grid.Width, grid.Height, 1, (column, row) => grid.Rows[row][column]);
        foreach (var decline in declines) text.Append($"decline {decline.Rule} {decline.Message}\n");
        text.Append($"placed {placed}, declined {declines.Count}\n");
        return text.ToString();
    }

    /// <summary>Why an anchor cannot take a footprint, and how many anchors that rule turned away — the
    /// tally that separates a board with no room from a board whose room is all inside one keep-out.</summary>
    public sealed record Because(string Rule, int Cells);

    /// <summary>Where a prop of a stated kind and footprint may seat, as digit rows over the same box the
    /// raster covers: <c>1</c> an anchor the footprint stands at, <c>0</c> one it does not, a space where the
    /// anchor cell itself is off the board. <see cref="Refused"/> counts the anchors each rule turned away;
    /// <see cref="Unasked"/> names the rules the pass still asks of a seat this answers <c>1</c>, and
    /// <see cref="SlopeLimit"/> is the rise <c>DR-SLOPE</c> was asked against, where it was.</summary>
    public sealed record Seating(int MinX, int MinZ, int Width, int Height, IReadOnlyList<string> Rows,
        string Kind, int Standoff, int FootprintWidth, int FootprintDepth, int Seats,
        IReadOnlyList<Because> Refused, IReadOnlyList<string> Unasked, int? SlopeLimit = null);

    /// <summary>The ground a building's site is read against and the rise its style may not reach
    /// (<see cref="SiteLevel"/>).</summary>
    public sealed record Level(IReadOnlyDictionary<(int X, int Z), int> Ground, int Limit);

    /// <summary>Every cell a footprint may stand on with its minimum corner, and the rules that refuse the others.</summary>
    /// <param name="grid">The claims.</param>
    /// <param name="kind">The kind of prop.</param>
    /// <param name="standoff">How many blocks it keeps from a road.</param>
    /// <param name="width">The footprint along x.</param>
    /// <param name="depth">The footprint along z.</param>
    /// <param name="level">The ground a building is judged on, or null.</param>
    /// <param name="roots">Whether a tree roots at a cell, or null.</param>
    public static Seating Seat(Grid grid, string kind, int standoff, int width, int depth, Level? level = null,
                               Func<int, int, bool>? roots = null)
    {
        width = Math.Max(1, width);
        depth = Math.Max(1, depth);
        var near = NearRoute(grid, standoff);
        var after = ReaderTable.PlaceOfProp(kind) ?? int.MaxValue;
        // Only a building has a way past to leave; a tree is asked nothing about its flanks.
        var standing = kind == "house" ? Standing(grid) : null;
        // …and only a tree is asked what it is rooted in (DR-ROOT), at its trunk, which is the whole of its
        // footprint. Null where the caller has no world to read the surface block out of.
        var rooted = kind == "tree" ? roots : null;

        var rows = new List<string>(grid.Height);
        var refused = new Dictionary<string, int>();
        var seats = 0;
        for (var row = 0; row < grid.Height; row++)
        {
            var line = new char[grid.Width];
            for (var column = 0; column < grid.Width; column++)
            {
                if (grid.Rows[row][column] == ' ') { line[column] = ' '; continue; }
                var stopped = Stops(grid, near, after, standing is not null, PlacedProp.RestsItsEdgeOnRoutesOf(kind),
                                    kind == "tree", column, row, width, depth)
                    ?? (standing is not null && level is not null && !Levels(grid, level, column, row, width, depth)
                        ? DressingRules.SiteNotLevel : null)
                    ?? (standing is null ? null : Blocked(grid, standing, column, row, width, depth))
                    ?? (rooted is null || rooted(grid.MinX + column, grid.MinZ + row)
                        ? null : DressingRules.TreeOnBareGround);
                if (stopped is null) { line[column] = '1'; seats++; continue; }
                line[column] = '0';
                refused[stopped] = refused.GetValueOrDefault(stopped) + 1;
            }
            rows.Add(new string(line));
        }

        List<string> unasked = kind == "tree" ? [DressingRules.TreesTouch]
            : standing is null ? []
            : level is null ? [DressingRules.RouteCrossed, DressingRules.WayThrough, DressingRules.SiteNotLevel]
            : [DressingRules.RouteCrossed, DressingRules.WayThrough];
        return new Seating(grid.MinX, grid.MinZ, grid.Width, grid.Height, rows, kind, standoff, width, depth,
            seats, [.. refused.OrderByDescending(entry => entry.Value).Select(entry => new Because(entry.Key, entry.Value))],
            unasked, standing is null ? null : level?.Limit);
    }

    /// <summary>Whether the box anchored here is level enough for the style to stand on — the pass's own
    /// <see cref="SiteLevel"/> arithmetic over the same cells. A box with bare ground under it is
    /// <c>DR-SITE</c>'s, asked before this.</summary>
    private static bool Levels(Grid grid, Level level, int column, int row, int width, int depth)
    {
        var (lowest, highest, bare) = SiteLevel.Read(level.Ground, Box(grid.MinX + column, grid.MinZ + row, width, depth));
        return bare is not null || lowest == int.MaxValue || highest - lowest < level.Limit;
    }

    private static IEnumerable<(int X, int Z)> Box(int minX, int minZ, int width, int depth)
    {
        for (var dz = 0; dz < depth; dz++)
            for (var dx = 0; dx < width; dx++)
                yield return (minX + dx, minZ + dz);
    }

    /// <summary>The rule that turns this anchor away, or null where the whole footprint seats.
    /// <paramref name="after"/> is the asked kind's place in the pass's order: a cell claimed by a kind that
    /// places later is free ground for this one, because on the next pass that prop meets this claim rather
    /// than the other way round. A <paramref name="building"/> is asked what the pass asks a building: a goal's
    /// clearance and a door's approach, and no other ring of the keep-out mask; and it is raised over paving,
    /// which is the road it is reached by. A <paramref name="tree"/> passes over another tree's cells, since the
    /// pass holds two trees apart by their blocks (<c>DR-TOUCH</c>) and not by the ground.</summary>
    private static string? Stops(Grid grid, bool[] near, int after, bool building, bool edgeOnRoutes, bool tree,
        int column, int row, int width, int depth)
    {
        for (var dz = 0; dz < depth; dz++)
            for (var dx = 0; dx < width; dx++)
            {
                int x = column + dx, z = row + dz;
                if (x >= grid.Width || z >= grid.Height) return DressingRules.NoGround;
                var held = At(grid.Rows[z][x]);
                var stopped = held switch
                {
                    GoalClearance => ObjectiveRules.PropInClearance,
                    DoorApproach => DressingRules.KeptClear,
                    SpawnKeepOut or WoolRoomKeepOut or StructureKeepOut => building ? null : DressingRules.KeptClear,
                    Route when building => null,
                    Tree when tree => null,
                    Route when edgeOnRoutes => dx == 0 || dz == 0 || dx == width - 1 || dz == depth - 1
                        ? null : DressingRules.RoadStandoff,
                    null => DressingRules.NoGround,
                    _ when held != Free && Places(held.Value) <= after => DressingRules.GroundTaken,
                    _ => null,
                };
                stopped ??= near[z * grid.Width + x] ? DressingRules.RoadStandoff : null;
                if (stopped is not null) return stopped;
            }
        return null;
    }

    /// <summary>How far a roof reaches past the walls under it, at the least — the eave every style has
    /// whatever it states, which is what the footprint asked about here is grown by.</summary>
    private const int Eave = 1;

    /// <summary>The buildings already on the board, grouped among themselves: every run of
    /// <see cref="Structure"/> cells is one building's stamped extent, since two of them are never adjacent
    /// (a building holds a ring beyond its stamp, and a second stamping into it is <c>DR-CLAIM</c>). Read once
    /// per board rather than once per anchor.</summary>
    private static List<Footing> Standing(Grid grid)
    {
        var built = new List<(int X, int Z)>();
        for (var row = 0; row < grid.Height; row++)
        for (var column = 0; column < grid.Width; column++)
            if (At(grid.Rows[row][column]) == Structure) built.Add((column, row));

        var footings = Columns.Of(built.Select(cell => (Column)cell)).Components().Select(stamp => stamp.Bounds)
            .Select(stamp => Footing.OfStamp(stamp.MinX, stamp.MinZ, stamp.LastX, stamp.LastZ, Eave)).ToList();
        return [.. Passage.Grouped(footings).Select(pair => pair.Group).Distinct()];
    }

    /// <summary>The rule a building anchored here breaks by leaving no way past itself, it and whatever it
    /// stands with, or null. The footprint asked about is the <b>walls</b>; the passage is measured from the roof
    /// over them, which is the extent the pass judges.</summary>
    private static string? Blocked(Grid grid, IReadOnlyList<Footing> standing, int column, int row, int width, int depth)
    {
        var candidate = Footing.OfWalls(column, row, column + width - 1, row + depth - 1, Eave);
        return Passage.Blocks(Passage.JoinedTo(candidate, standing),
            (x, z) => x >= 0 && x < grid.Width && z >= 0 && z < grid.Height && grid.Rows[z][x] != ' ',
            (x, z) => x >= 0 && x < grid.Width && z >= 0 && z < grid.Height && At(grid.Rows[z][x]) == Structure);
    }

    private static int Places(int claimedClass) => ReaderTable.PlaceOfProp(claimedClass switch
    {
        Fluid => PieceKinds.Fluid, Route => PieceKinds.Stroke, Structure => PieceKinds.House,
        Tree => PieceKinds.Tree, Boulder => PieceKinds.Chest, Flora => PieceKinds.Flora, _ => "",
    }) ?? int.MinValue;

    /// <summary>Which cells stand nearer a route than the standoff allows: the route's columns grown by one
    /// step fewer than the standoff, corner steps included, so a cell exactly the standoff away stands.</summary>
    private static bool[] NearRoute(Grid grid, int standoff)
    {
        var near = new bool[grid.Width * grid.Height];
        if (standoff <= 0) return near;
        var route = new List<(int X, int Z)>();
        for (var row = 0; row < grid.Height; row++)
            for (var column = 0; column < grid.Width; column++)
                if (At(grid.Rows[row][column]) == Route) route.Add((column, row));
        foreach (var cell in Columns.Of(route.Select(column => (Geom.Column)column)).Grown(standoff - 1, Neighbours.Eight))
            if (cell.X >= 0 && cell.X < grid.Width && cell.Z >= 0 && cell.Z < grid.Height) near[cell.Z * grid.Width + cell.X] = true;
        return near;
    }

    /// <summary>The class a printed character stands for, or null for the space a cell off the board
    /// prints — the inverse of <see cref="TextGrid.Base36"/> over <see cref="Classes"/>.</summary>
    private static int? At(char printed) =>
        printed == ' ' ? null : printed <= '9' ? printed - '0' : printed - 'a' + 10;

    /// <summary>The seat mask as characters, with the footprint and the standoff it was read for on the
    /// first line and the refusals tallied under the grid.</summary>
    public static string RenderSeats(Seating seating)
    {
        var text = new StringBuilder();
        text.Append($"SEATS  {seating.Kind}, footprint {seating.FootprintWidth}x{seating.FootprintDepth}")
            .Append(seating.Standoff > 0 ? $", {seating.Standoff} blocks off a route" : ", no route standoff")
            .Append($"  1 char = 1 block  x {seating.MinX}..{seating.MinX + seating.Width - 1} across, ")
            .Append($"z {seating.MinZ}..{seating.MinZ + seating.Height - 1} down\n");
        text.Append("KEY  1 the footprint seats with its minimum corner here  0 refused  space void\n");
        TextGrid.Frame(text, seating.MinX, seating.MinZ, seating.Width, seating.Height, 1,
            (column, row) => seating.Rows[row][column]);
        text.Append($"seats {seating.Seats}");
        if (seating.Refused.Count > 0)
            text.Append("; refused ").Append(string.Join(", ",
                seating.Refused.Select(because => $"{because.Cells} {because.Rule}")));
        text.Append('\n');
        if (seating.SlopeLimit is { } limit)
            text.Append($"{DressingRules.SiteNotLevel} asked: a site rising {limit} or more is refused\n");
        if (seating.Unasked.Count > 0)
            text.Append("NOT ASKED  ").AppendJoin(", ", seating.Unasked)
                .Append(" — the pass may still decline a seat marked 1 under these\n");
        return text.ToString();
    }

    private static int ClassAt(
        (int X, int Z) cell, IReadOnlyDictionary<(int X, int Z), int> claimed,
        Func<int, int, KeepOut?> keptClearAt, Func<int, int, bool> goalClearanceAt)
    {
        if (claimed.TryGetValue(cell, out var claimedClass)) return claimedClass;
        if (goalClearanceAt(cell.X, cell.Z)) return GoalClearance;
        return keptClearAt(cell.X, cell.Z) switch
        {
            KeepOut.Spawn => SpawnKeepOut,
            KeepOut.Approach => DoorApproach,
            KeepOut.WoolRoom => WoolRoomKeepOut,
            KeepOut.Structure or KeepOut.Built or KeepOut.Thing or KeepOut.Beside => StructureKeepOut,
            _ => Free,
        };
    }

    private static Dictionary<(int X, int Z), int> ClaimedClasses(
        IReadOnlyList<(PieceId Piece, IReadOnlyList<(int X, int Z)> Cells)> placements)
    {
        var claimed = new Dictionary<(int X, int Z), int>();
        foreach (var claim in placements)
        {
            var claimedClass = claim.Piece.Kind switch
            {
                PieceKinds.Fluid => Fluid,
                PieceKinds.Stroke => Route,
                PieceKinds.Tree => Tree,
                PieceKinds.Boulder => Boulder,
                PieceKinds.Flora => Flora,
                _ => Structure,
            };
            foreach (var cell in claim.Cells) claimed.TryAdd(cell, claimedClass);
        }
        return claimed;
    }
}
