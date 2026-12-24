using PgmStudio.Build.Dressing;
using PgmStudio.Build.Houses;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.PropAnswers;

namespace PgmStudio.Build;

/// <summary>What one copy of a building reads of its site before a block changes there.</summary>
/// <param name="Piece">The copy.</param>
/// <param name="Stated">The house as drawn, on the floor this site gives it.</param>
/// <param name="Plan">The plan of its walls where the copy stands.</param>
/// <param name="Ground">The first course of air over each column of its layer.</param>
/// <param name="Rise">How far the ground rises across its walls.</param>
/// <param name="Bare">The first column under its walls without ground, or null.</param>
public sealed record HouseSite(Piece Piece, StatedHouse Stated, BuildingPlan Plan, IReadOnlyDictionary<Column, int> Ground, int Rise, Column? Bare)
{
    /// <summary>The word its answers call it by.</summary>
    public const string Word = "building";

    /// <summary>The site of a copy, or null for a statement that makes no building.</summary>
    public static HouseSite? Of(DressingContext context, Piece piece)
    {
        var house = (HouseProp)piece.Settings!;
        if (house.Plan() is not { } authored) return null;
        var stated = new StatedHouse(authored, 0, house.Style, Doors: house.Front is { } front ? Doorway(house.Style, authored, front) : null);
        var plan = authored.CarriedBy(stated.Middle.Inverse().Then(piece.Placement.Frame));
        var ground = context.GroundFor(house);
        var (lowest, highest, bare) = SiteLevel.Read(ground, plan.Cells);
        return new HouseSite(piece, stated with { FloorY = lowest - 1 }, plan, ground, highest - lowest, bare);
    }

    /// <summary>The course of its floor, the lowest ground under its walls.</summary>
    public int FloorY => Stated.FloorY;

    /// <summary>The columns its walls and its eaves take.</summary>
    public IReadOnlyList<Column> Covered { get; } =
        [.. Plan.Wings.SelectMany(wing => HouseStamper.StampedCells(wing.Rect, Stated.Style).Cells()).Distinct()];

    /// <summary>Why the building may not stand here, or null; <paramref name="remarks"/> takes what only complains.</summary>
    public Finding? Declines(DressingContext context, WorldProvenance record, GroundClaims.LayerClaims claims, List<Finding> remarks)
    {
        if (First(Plan.Cells, cell => !context.AllowsProp(cell.X, cell.Z)) is { } crowded
            && TurnsAway(On(ObjectiveRules.PropInClearance, crowded, "inside the clearance of an objective"), remarks, out var inClearance))
            return inClearance;
        if (First(Plan.Cells, cell => context.KeptClearAt(cell.X, cell.Z) == KeepOut.Approach) is { } lane
            && TurnsAway(On(DressingRules.KeptClear, lane, KeptFor(KeepOut.Approach) + (context.Regions?.GetValueOrDefault(PlayRegions.DoorApproach) is { } approaches && RoomFloor.ApproachAt(record, approaches, lane) is { } strip ? $": {strip}" : "")), remarks, out var inApproach))
            return inApproach;
        if (First(Covered, cell => claims.At(cell.X, cell.Z) is { } held && !Overlaps.Share(PieceKinds.House, held.Kind)) is { } taken)
            return On(DressingRules.GroundTaken, taken, HeldBy(claims.At(taken.X, taken.Z)));
        if (Bare is { } column)
            return Said(DressingRules.NoGround, $"has no ground under ({column.X}, {column.Z}), a cell inside its footprint");
        if (FloorY < 1) return Said(DressingRules.NoGround, "has no ground under any of its cells");
        var buries = SiteLevel.Limit(Stated.Style);
        return Rise >= buries && TurnsAway(Said(DressingRules.SiteNotLevel,
                $"stands on ground that rises {Wording.Count(Rise, "block", "blocks")} across "
                + $"its footprint, at least {Wording.Count(buries, "block", "blocks")}"), remarks, out var notLevel)
            ? notLevel : null;
    }

    /// <summary>What levelling the site takes out: every course over its floor that ground stands in.</summary>
    public SiteDig Digs(VoxelWorld world)
    {
        var tops = Plan.Cells.Where(cell => Ground.ContainsKey(cell)).Select(cell => new BlockPlace(cell.X, Ground[cell] - 1, cell.Z));
        List<BlockPlace> cleared = [.. BlockRead.Among(world, tops, block => !DressingPalette.IsStamp(block.Id)).SelectMany(top => OverFloor(top.At))];
        return new SiteDig(this, cleared, BlockRead.Among(world, cleared, block => !block.IsAir));
    }

    /// <summary>An answer about the building.</summary>
    public Finding Said(string rule, string what) => Declined(rule, ((HouseProp)Piece.Settings!).Id, Word, what);

    private IEnumerable<BlockPlace> OverFloor(BlockPlace top) =>
        Enumerable.Range(FloorY + 1, Math.Max(0, Math.Min(top.Y, VoxelWorld.MaxHeight - 1) - FloorY)).Select(y => top with { Y = y });

    private Finding On(string rule, Column cell, string what) => Said(rule, $"stands on ({cell.X}, {cell.Z}), {what}");

    private static Column? First(IEnumerable<Column> cells, Func<Column, bool> among) =>
        cells.Where(among).Select(cell => (Column?)cell).FirstOrDefault();

    private static IReadOnlyList<RoomDoor> Doorway(HouseStyle style, BuildingPlan plan, Side front)
    {
        var centreTwice = HouseDoorways.TwiceMiddle(plan, front);
        return plan.WallFacing(front, centreTwice / 2) is { } wall
            && HouseDoorways.Fit(wall, style.Doorway.CutWidth, centreTwice) is { } fitted
            ? [new RoomDoor(front, fitted.Lo, fitted.Width)]
            : [];
    }
}

/// <summary>The ground a building's site loses.</summary>
/// <param name="Site">The site.</param>
/// <param name="Cleared">Every place it turns to air.</param>
/// <param name="Removed">The blocks that stood there.</param>
public sealed record SiteDig(HouseSite Site, IReadOnlyList<BlockPlace> Cleared, IReadOnlyList<BlockRead> Removed)
{
    private readonly List<IGrouping<Column, BlockRead>> columns = [.. Removed.GroupBy(block => block.At.Column)];

    /// <summary>The most blocks one column loses.</summary>
    public int Deepest => columns.Select(column => column.Count()).DefaultIfEmpty().Max();

    private Column DeepestAt => columns.First(column => column.Count() == Deepest).Key;

    /// <summary>The complaint about a site dug deeper than a building settles, or null.</summary>
    public Finding? Complaint => Deepest <= DressingLimits.SettleDepth ? null : Site.Said(DressingRules.SiteDug,
        $"digs its site {Wording.Count(Deepest, "block", "blocks")} deep at "
        + $"({DeepestAt.X}, {DeepestAt.Z}), more than {DressingLimits.SettleDepth} blocks, with its floor "
        + $"at y{Site.FloorY}, {Wording.Count(columns.Count, "column", "columns")} carved and "
        + $"{Wording.Count(Removed.Count, "block", "blocks")} of ground removed") with { Severity = Severity.Complaint };
}
