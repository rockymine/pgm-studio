using PgmStudio.Build.Place;
using static PgmStudio.Build.Place.SiteReadings;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.Place.PropAnswers;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>What one copy of a building reads of its site before a block changes there.</summary>
/// <param name="Piece">The copy.</param>
/// <param name="Stated">The house as drawn, on the floor this site gives it.</param>
/// <param name="Plan">The plan of its walls where the copy stands.</param>
/// <param name="Ground">The first course of air over each column of its layer.</param>
/// <param name="Rise">How far the ground rises across its walls.</param>
public sealed record HouseSite(Piece Piece, StatedHouse Stated, BuildingPlan Plan, IReadOnlyDictionary<Column, int> Ground, int Rise)
{
    /// <summary>The word its answers call it by.</summary>
    public const string Word = "building";

    /// <summary>The site of a copy, or null for a statement that makes no building.</summary>
    public static HouseSite? Of(DressingContext context, Piece piece)
    {
        var house = (HouseProp)piece.Settings!;
        if (house.Plan() is not { } authored) return null;
        var stated = AsStated(house, authored);
        var plan = authored.CarriedBy(stated.Middle.Inverse().Then(piece.Placement.Frame));
        var ground = context.GroundFor(house);
        var standing = plan.Cells.Where(cell => ground.ContainsKey(cell)).ToList();
        if (standing.Count == 0) return new HouseSite(piece, stated with { FloorY = Placer.NoGround }, plan, ground, 0);
        var (lowest, highest, _) = SiteLevel.Read(ground, standing);
        return new HouseSite(piece, stated with { FloorY = lowest - 1 }, plan, ground, highest - lowest);
    }

    /// <summary>The house as its prop states it, with its door, before any floor.</summary>
    internal static StatedHouse AsStated(HouseProp house, BuildingPlan authored) =>
        new(authored, 0, house.Style, Doors: house.Front is { } front ? Doorway(house.Style, authored, front) : null);

    /// <summary>The course of its floor, the lowest ground under its walls.</summary>
    public int FloorY => Stated.FloorY;

    /// <summary>The columns its walls and its eaves take.</summary>
    public IReadOnlyList<Column> Covered { get; } =
        [.. Plan.Wings.SelectMany(wing => HouseStamper.StampedCells(wing.Rect, Stated.Style).Cells()).Distinct()];

    /// <summary>What <paramref name="criterion"/> says of the ground under its walls, or null where it holds.</summary>
    public Finding? Fails(Criterion criterion) => Fails(criterion, Plan, Stated.Style, ((HouseProp)Piece.Settings!).Id, Ground);

    /// <summary>The same of a house as <paramref name="name"/> calls it, on any plan.</summary>
    public static Finding? Fails(Criterion criterion, BuildingPlan plan, HouseStyle style, string name, IReadOnlyDictionary<Column, int> ground) => StatedCheck.Declines(criterion,
        new StatedRect(LayoutRoles.HousePlan, plan.Bounds, Name: name, Top: SiteLevel.Limit(style), Covers: Columns.Of(plan.Cells)), ground);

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

    private static IReadOnlyList<RoomDoor> Doorway(HouseStyle style, BuildingPlan plan, Side front)
    {
        var centreTwice = HouseDoorways.TwiceMiddle(plan, front);
        return plan.WallFacing(front, centreTwice / 2) is { } wall
            && HouseDoorways.Fit(wall, style.Doorway.CutWidth, centreTwice) is { } fitted
            ? [new RoomDoor(front, fitted.Lo, fitted.Width)]
            : [];
    }

    /// <summary>A room on its floor, or a building with its front door cut, or nothing where none is stated.</summary>
    public static SiteReading? Read(BuildSite site, Piece piece) => piece.Settings is RoomSettings ? Room(site, piece)
        : HouseSite.Of(site.Dressing.Context, piece) is not { } read ? null : At(piece, read.FloorY, new HouseSettings(read.Stated)
        {
            Opened = [.. read.Digs(site.World).Cleared.Select(place => piece.Placement.Frame.ToLocal(place.Column) is var at ? new BlockPlace(at.X, place.Y - read.FloorY, at.Z) : default)],
        });

    internal static SiteReading Room(BuildSite site, Piece piece) => RoomOn(site.Terrain.SurfaceFor(((RoomSettings)piece.Settings!).Layer), piece);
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
}
