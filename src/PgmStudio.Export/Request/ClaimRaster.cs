using PgmStudio.Build;
using PgmStudio.Geom;
using System.Text;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Geom.Render;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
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

    /// <summary>A class for every cell of the rectangle round the board's surface, a space where it has no ground.</summary>
    /// <param name="MinX">The lowest column along x.</param>
    /// <param name="MinZ">The lowest column along z.</param>
    /// <param name="Width">How many cells a row holds.</param>
    /// <param name="Height">How many rows there are.</param>
    /// <param name="Rows">The rows, lowest z first, one character a cell.</param>
    public sealed record Grid(int MinX, int MinZ, int Width, int Height, IReadOnlyList<string> Rows)
    {
        /// <summary>The columns of the board the grid covers.</summary>
        internal ColumnRect Board => ColumnRect.FromSize(MinX, MinZ, Width, Height);

        /// <summary>The cells of the grid, counted from its low corner.</summary>
        internal ColumnRect Cells { get; } = ColumnRect.FromSize(0, 0, Width, Height);

        /// <summary>The class of a cell, or null for one with no ground.</summary>
        internal int? ClassOf(Column cell) => At(Rows[cell.Z][cell.X]);

        /// <summary>The cells of one class.</summary>
        internal Columns Of(int kind) => Columns.Where(Cells, cell => ClassOf(cell) == kind);
    }

    /// <summary>The class of every cell of <paramref name="surface"/>: its claim, else a goal's clearance, else what keeps it clear.</summary>
    public static Grid Read(
        IReadOnlyList<(PieceId Piece, IReadOnlyList<Column> Cells)> placements, IReadOnlyDictionary<Column, int> surface,
        Func<int, int, KeepOut?> keptClearAt, Func<int, int, bool> goalClearanceAt)
    {
        if (surface.Count == 0) return new Grid(0, 0, 0, 0, []);
        var bounds = ColumnRect.Around(surface.Keys);
        var claimed = ClaimedClasses(placements);

        return new Grid(bounds.MinX, bounds.MinZ, bounds.Width, bounds.Depth, Printed(bounds, cell =>
            surface.ContainsKey(cell) ? TextGrid.Base36(ClassAt(cell, claimed, keptClearAt, goalClearanceAt)) : ' '));
    }

    /// <summary>The grid as characters: the scale and the extent, a key naming every class, the ruler and the
    /// rows, then every decline as a line and the placed/declined tally — what a reader scans for a free cell.</summary>
    public static string Render(Grid grid, int placed, IReadOnlyList<Finding> declines)
    {
        var text = new StringBuilder();
        text.Append($"CLAIMS  1 char = 1 block  {Spans(grid.Board)}\n");
        text.Append("KEY  ")
            .AppendJoin("  ", Classes.Select((name, index) => $"{TextGrid.Base36(index)} {name}"))
            .Append("  space void\n");
        TextGrid.Frame(text, grid.MinX, grid.MinZ, grid.Width, grid.Height, 1, (column, row) => grid.Rows[row][column]);
        foreach (var decline in declines) text.Append($"{decline.Line}\n");
        text.Append($"placed {placed}, declined {declines.Count(finding => finding.Declines)}\n");
        return text.ToString();
    }

    /// <summary>Where one kind and footprint seats, with the declines of <see cref="Refused"/> and the rules not asked.</summary>
    public sealed record Seating(int MinX, int MinZ, int Width, int Height, IReadOnlyList<string> Rows,
        string Kind, int Standoff, int FootprintWidth, int FootprintDepth, int Seats,
        IReadOnlyList<Finding> Refused, IReadOnlyList<Finding> Unasked, int? SlopeLimit = null);

    /// <summary>The ground a building's site is read against and the rise its style may not reach
    /// (<see cref="SiteLevel"/>).</summary>
    public sealed record Level(IReadOnlyDictionary<Column, int> Ground, int Limit);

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
        var building = kind == PieceKinds.House ? Crowded(grid) : null;
        var rooted = kind == "tree" ? roots : null;

        var refused = new Dictionary<string, int>();
        var seats = 0;
        var rows = Printed(grid.Cells, cell =>
        {
            if (grid.ClassOf(cell) is null) return ' ';
            var footprint = ColumnRect.FromSize(cell.X, cell.Z, width, depth);
            var (x, z) = cell.Shifted(grid.MinX, grid.MinZ);
            var stopped = Stops(grid, near, after, building, kind == PieceKinds.Boulder, kind == PieceKinds.Tree, footprint)
                ?? (building is not null && level is not null && !Levels(level, footprint.Shifted(grid.MinX, grid.MinZ))
                    ? DressingRules.SiteNotLevel : null)
                ?? (rooted is null || rooted(x, z) ? null : DressingRules.TreeOnBareGround);
            if (stopped is null) { seats++; return '1'; }
            refused[stopped] = refused.GetValueOrDefault(stopped) + 1;
            return '0';
        });

        string[] still = kind == "tree" ? [DressingRules.TreesTouch]
            : building is null ? []
            : level is null ? [DressingRules.RouteCrossed, DressingRules.WayThrough, DressingRules.PassAround, DressingRules.SiteNotLevel]
            : [DressingRules.RouteCrossed, DressingRules.WayThrough, DressingRules.PassAround];
        List<string> unasked = [.. still.Select(RuleNames.NameOf)];
        return new Seating(grid.MinX, grid.MinZ, grid.Width, grid.Height, rows, kind, standoff, width, depth,
            seats, [.. refused.OrderByDescending(entry => entry.Value).Select(entry => Declined(entry.Key, entry.Value))],
            unasked.Count == 0 ? [] : [Finding.NotAsked($"the dressing may still decline a seat marked 1 under {string.Join(", ", unasked)}", unasked)], building is null ? null : level?.Limit);
    }

    private static Finding Declined(string rule, int cells) => new(rule,
        $"{Wording.Count(cells, "cell")} of the board cannot take the footprint", Severity.Decline, Measured: new Measurement(cells, High: 0));

    private static bool Levels(Level level, ColumnRect site)
    {
        var (lowest, highest, bare) = SiteLevel.Read(level.Ground, site.Cells());
        return bare is not null || lowest == int.MaxValue || highest - lowest < level.Limit;
    }

    private static string? Stops(Grid grid, bool[] near, int after, Columns? building, bool boulder, bool tree, ColumnRect footprint)
    {
        for (var place = 0; place < footprint.Area; place++)
        {
            var cell = footprint.At(place);
            if (!grid.Cells.Contains(cell)) return DressingRules.NoGround;
            var held = grid.ClassOf(cell);
            var stopped = held switch
            {
                GoalClearance => ObjectiveRules.PropInClearance,
                DoorApproach => DressingRules.KeptClear,
                SpawnKeepOut or WoolRoomKeepOut or StructureKeepOut => building is not null ? null : DressingRules.KeptClear,
                Route when building is not null || boulder => null,
                Tree when tree => null,
                null => DressingRules.NoGround,
                _ when held != Free && Places(held.Value) <= after => DressingRules.GroundTaken,
                _ => null,
            };
            if (building?.Contains(cell) == true) stopped ??= DressingRules.GroundTaken;
            stopped ??= near[grid.Cells.IndexOf(cell)] ? DressingRules.RoadStandoff : null;
            if (stopped is not null) return stopped;
        }
        return null;
    }

    private const int Eave = 1;

    private static Columns Crowded(Grid grid) =>
        grid.Of(Structure).Grown(Eave + DressingLimits.StructureClearance, Neighbours.Eight).Union(grid.Of(Fluid).Grown(Eave, Neighbours.Eight));

    private static int Places(int claimedClass) => ReaderTable.PlaceOfProp(claimedClass switch
    {
        Fluid => PieceKinds.Fluid, Route => PieceKinds.Stroke, Structure => PieceKinds.House,
        Tree => PieceKinds.Tree, Boulder => PieceKinds.Chest, Flora => PieceKinds.Flora, _ => "",
    }) ?? int.MinValue;

    private static bool[] NearRoute(Grid grid, int standoff)
    {
        var near = new bool[grid.Cells.Area];
        if (standoff <= 0) return near;
        foreach (var cell in grid.Of(Route).Grown(standoff - 1, Neighbours.Eight))
            if (grid.Cells.Contains(cell)) near[grid.Cells.IndexOf(cell)] = true;
        return near;
    }

    private static IReadOnlyList<string> Printed(ColumnRect cells, Func<Column, char> printed)
    {
        var text = new char[cells.Area];
        for (var place = 0; place < text.Length; place++) text[place] = printed(cells.At(place));
        return [.. Enumerable.Range(0, cells.Depth).Select(row => new string(text, row * cells.Width, cells.Width))];
    }

    private static string Spans(ColumnRect board) => $"x {board.MinX}..{board.LastX} across, z {board.MinZ}..{board.LastZ} down";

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
            .Append($"  1 char = 1 block  {Spans(ColumnRect.FromSize(seating.MinX, seating.MinZ, seating.Width, seating.Height))}\n");
        text.Append("KEY  1 the footprint seats with its minimum corner here  0 refused  space void\n");
        TextGrid.Frame(text, seating.MinX, seating.MinZ, seating.Width, seating.Height, 1,
            (column, row) => seating.Rows[row][column]);
        text.Append($"seats {seating.Seats}\n");
        if (seating.SlopeLimit is { } limit)
            text.Append($"{RuleNames.NameOf(DressingRules.SiteNotLevel)} asked: a site rising {limit} or more is declined\n");
        foreach (var finding in seating.Refused.Concat(seating.Unasked)) text.Append($"{finding.Line}\n");
        return text.ToString();
    }

    private static int ClassAt(
        Column cell, IReadOnlyDictionary<Column, int> claimed,
        Func<int, int, KeepOut?> keptClearAt, Func<int, int, bool> goalClearanceAt)
    {
        if (claimed.TryGetValue(cell, out var claimedClass)) return claimedClass;
        if (goalClearanceAt(cell.X, cell.Z)) return GoalClearance;
        return keptClearAt(cell.X, cell.Z) switch
        {
            KeepOut.Spawn => SpawnKeepOut,
            KeepOut.Approach => DoorApproach,
            KeepOut.WoolRoom => WoolRoomKeepOut,
            KeepOut.Structure or KeepOut.Built or KeepOut.Piece or KeepOut.Beside => StructureKeepOut,
            _ => Free,
        };
    }

    private static Dictionary<Column, int> ClaimedClasses(
        IReadOnlyList<(PieceId Piece, IReadOnlyList<Column> Cells)> placements)
    {
        var claimed = new Dictionary<Column, int>();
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
