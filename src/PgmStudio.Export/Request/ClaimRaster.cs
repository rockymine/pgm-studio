using PgmStudio.Build.Render;
using PgmStudio.Build;
using PgmStudio.Criteria;
using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Build.Houses;
using PgmStudio.Minecraft.Palette;
using System.Text;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Builder;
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
        string Kind, int Rise, int FootprintWidth, int FootprintDepth, int Seats,
        IReadOnlyList<Finding> Refused, IReadOnlyList<Finding> Unasked, int? SlopeLimit = null);

    /// <summary>The courses a prop rises over the ground where a request states none.</summary>
    public static int RiseOf(string kind) => kind == PieceKinds.Chest ? 1 : 6;

    /// <summary>The courses a house laid on empty ground rises; <see cref="SiteLevel.Limit"/> where its walls leave
    /// no room inside.</summary>
    public static int RiseOf(HouseStyle style, int width, int depth)
    {
        var laid = HouseStamper.Stamp(new StatedHouse(new BuildingPlan(ColumnRect.FromSize(0, 0, width, depth)), -1, style));
        var courses = laid.Walk(default).SelectMany(owned => owned.Part.Blocks).Where(block => block.Id != Blocks.Air).Select(block => block.Y + 1).ToList();
        return courses.Count == 0 ? SiteLevel.Limit(style) : courses.Max();
    }

    /// <summary>The build a prop of <paramref name="kind"/> is placed on, without the props placed after its kind.</summary>
    public static Space Under(BuiltWorld built, string kind) => new(ReaderTable.Before(built.Provenance, kind), built.World,
        Regions: built.Regions ?? DressingScope.Regions(built.Standing, built.Shells), Surface: built.Surface);

    /// <summary>The ground a building's site is read against and the style whose roof and rise it is held to
    /// (<see cref="SiteLevel"/>).</summary>
    public sealed record Level(IReadOnlyDictionary<Column, int> Ground, HouseStyle Style)
    {
        /// <summary>The rise a site may not reach.</summary>
        public int Limit => SiteLevel.Limit(Style);
    }

    /// <summary>Every cell a footprint may stand on with its minimum corner, and the rules that refuse the others.</summary>
    /// <param name="grid">The claims, for the extent and the ground.</param>
    /// <param name="space">The build the prop goes on, as <see cref="Under"/> gives it.</param>
    /// <param name="kind">The kind of prop.</param>
    /// <param name="width">The footprint along x.</param>
    /// <param name="depth">The footprint along z.</param>
    /// <param name="rise">The courses it rises over the ground.</param>
    /// <param name="level">The ground a building is judged on, or null.</param>
    /// <param name="roots">Whether a tree roots at a cell, or null.</param>
    public static Seating Seat(Grid grid, Space space, string kind, int width, int depth, int rise, Level? level = null,
                               Func<int, int, bool>? roots = null)
    {
        width = Math.Max(1, width);
        depth = Math.Max(1, depth);
        rise = Math.Max(1, rise);
        var building = kind == PieceKinds.House;
        var kept = KeptColumns.Of(space, kind, rise, building ? PropCriteria.OfHouseWalls : null);
        var eaves = building ? KeptColumns.Stops(space, kind, rise, PropCriteria.OfHouseEaves) : null;
        var rooted = kind == PieceKinds.Tree ? roots : null;
        var style = level?.Style ?? new HouseStyle();

        var refused = new Dictionary<string, int>();
        var seats = 0;
        var rows = Printed(grid.Cells, cell =>
        {
            if (grid.ClassOf(cell) is null) return ' ';
            var (x, z) = cell.Shifted(grid.MinX, grid.MinZ);
            var site = ColumnRect.FromSize(x, z, width, depth);
            var stopped = Stops(grid, kept, site)
                ?? (eaves is null ? null : EavesStop(eaves, HouseStamper.StampedCells(site, style), SiteLevel.Read(space.Surface!, site.Cells()).Lowest))
                ?? (building && level is not null && !Levels(level, site) ? DressingRules.SiteNotLevel : null)
                ?? (rooted is null || rooted(x, z) ? null : DressingRules.TreeOnBareGround);
            if (stopped is null) { seats++; return '1'; }
            refused[stopped] = refused.GetValueOrDefault(stopped) + 1;
            return '0';
        });

        string[] still = kind == PieceKinds.Tree ? [DressingRules.TreesTouch]
            : kind == PieceKinds.Boulder ? [DressingRules.BoulderOnAFace]
            : !building ? []
            : level is null ? [DressingRules.RouteCrossed, DressingRules.WayThrough, DressingRules.PassAround, DressingRules.SiteNotLevel]
            : [DressingRules.RouteCrossed, DressingRules.WayThrough, DressingRules.PassAround];
        List<string> unasked = [.. still.Select(RuleNames.NameOf)];
        return new Seating(grid.MinX, grid.MinZ, grid.Width, grid.Height, rows, kind, rise, width, depth,
            seats, [.. refused.OrderByDescending(entry => entry.Value).Select(entry => Declined(entry.Key, entry.Value))],
            unasked.Count == 0 ? [] : [Finding.NotAsked($"the decoration may still decline a seat marked 1 under {string.Join(", ", unasked)}", unasked)], building ? level?.Limit : null);
    }

    private static string? EavesStop(Func<Column, int?, Criterion?> eaves, ColumnRect covered, int bottom)
    {
        foreach (var cell in covered.Cells())
            if (eaves(cell, bottom) is { } criterion) return criterion.Alias ?? criterion.Name;
        return null;
    }

    private static string? Stops(Grid grid, IReadOnlyDictionary<Column, Criterion> kept, ColumnRect site) =>
        site.Cells().Any(cell => !grid.Board.Contains(cell)) ? DressingRules.NoGround : Refusal(kept, site);

    private static string? Refusal(IReadOnlyDictionary<Column, Criterion> kept, ColumnRect site)
    {
        foreach (var cell in site.Cells())
            if (kept.TryGetValue(cell, out var criterion)) return criterion.Alias ?? criterion.Name;
        return null;
    }

    private static Finding Declined(string rule, int cells) => new(rule,
        $"{Wording.Count(cells, "cell")} of the board cannot take the footprint", Severity.Decline, Measured: new Measurement(cells, High: 0));

    private static bool Levels(Level level, ColumnRect site)
    {
        var (lowest, highest, bare) = SiteLevel.Read(level.Ground, site.Cells());
        return bare is not null || lowest == int.MaxValue || highest - lowest < level.Limit;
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

    /// <summary>The seat mask as characters, footprint and rise on the first line, refusals tallied under it.</summary>
    public static string RenderSeats(Seating seating)
    {
        var text = new StringBuilder();
        text.Append($"SEATS  {seating.Kind}, footprint {seating.FootprintWidth}x{seating.FootprintDepth}")
            .Append($", {Wording.Count(seating.Rise, "course")} over the ground")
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
                PieceKinds.Path => Route,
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
