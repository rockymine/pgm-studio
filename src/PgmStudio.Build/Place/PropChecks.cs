using PgmStudio.Intent;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Asks the criteria a prop is held to before a block of it is laid.</summary>
public static class PropChecks
{
    private static readonly string[] LaidWhole = [PieceKinds.Tree, PieceKinds.Cloud, PieceKinds.Chest];

    /// <summary>Why the copies may not stand, or null where they may; what only complains is added to the answers.</summary>
    public static Finding? Declines(BuildSite site, PlacedProp prop, IReadOnlyList<PropSite> seats)
    {
        var (dressing, kind, around) = (site.Dressing, seats[0].Ready.Piece.Id.Kind, site.Around);
        var aloft = prop is IPointPlacement { Course: not null };
        if (kind == PieceKinds.Boulder && !aloft && Lies(dressing, prop, seats[0].Ready.Piece) is { } steep) return steep;

        var remarks = new List<Finding>();
        var whole = LaidWhole.Contains(kind);
        var space = new Space(site.Log, site.World, Regions: dressing.Context.Regions, Surface: aloft ? null : dressing.Context.GroundFor(prop));
        if (prop is RecipeProp { Room: not null }) space = space with { Regions = BesideItsRooms(site.Log, site.Standing, site.Dressing.Context.Regions!, [.. seats.Select(seat => seat.Ready.Piece.Parent).OfType<PieceId>()]) };
        var first = seats[0].Ready.Piece;
        var counting = PlacementRules.For(first.Id.Kind, first.Use, first.Id.Unit, first.Recipe, dressing.Context.Lines);
        dressing.Judged(seats.Select(seat => seat.Ready.Piece), counting);
        var masks = new AskedMasks(counting.Masked, dressing.Context.GroundFor(prop), around);
        var stopped = Asking.Stops(space, Asked(site, seats, around, at => at.Part == StampParts.Foot, seat => seat.FootUnderWorld), remarks, CriteriaCatalogue.With(counting.Rows))
            ?? seats.Select(seat => Declined(masks, seat, dressing.Context.GroundFor(prop))).FirstOrDefault(found => found is not null)
            ?? Asking.Loses(site.Log, Asked(site, seats, around, _ => whole), whole ? Kept(site, seats) : [], remarks);
        if (stopped is null) dressing.Answers.AddRange(remarks);
        return stopped;
    }

    /// <summary>Why the copies of a building may not stand, asked by its walls and its eaves, or null.</summary>
    public static Finding? Declines(BuildSite site, IReadOnlyList<HouseSite> seats, IReadOnlyList<ReadyPiece> ready, List<Finding> remarks)
    {
        var space = new Space(site.Log, site.World, Regions: site.Dressing.Context.Regions, Surface: seats[0].Ground);
        var overBottom = seats.SelectMany(seat => seat.Plan.Cells).Distinct().Where(cell => seats[0].Ground.GetValueOrDefault(cell) > Placer.NoGround)
            .ToDictionary(cell => cell, cell => seats[0].Ground[cell]);
        var built = seats.Zip(ready, (seat, piece) => (Seat: seat, Ready: new PropSite((HouseProp)seat.Piece.Settings!, piece))).ToList();
        List<(Piece, BuildStep)> Footed(Func<HouseSite, IEnumerable<Column>> foot) => [.. built.Select(at => (at.Seat.Piece, OnFoot(site, at.Ready, [.. foot(at.Seat)])))];
        var house = seats[0].Piece;
        var counting = PlacementRules.For(house.Id.Kind, house.Use, house.Id.Unit, house.Recipe, site.Dressing.Context.Lines);
        site.Dressing.Judged(seats.Select(seat => seat.Piece), counting);
        return Asking.Stops(space with { Surface = overBottom }, Footed(seat => seat.Plan.Cells), remarks, counting.Walls)
            ?? Asking.Stops(space, Footed(seat => seat.Covered), remarks, counting.Eaves)
            ?? Declined(new AskedMasks(counting.Masked, seats[0].Ground, site.Around), house, seats.SelectMany(seat => seat.Plan.Cells).Select(cell => (Column)cell),
                seats[0].Ground, built.SelectMany(at => at.Ready.Wanted).Select(at => at.Block.Y));
    }

    private static Finding? Declined(AskedMasks masks, PropSite seat, IReadOnlyDictionary<Column, int> ground) =>
        Declined(masks, seat.Ready.Piece, FootOf(seat), ground, seat.Wanted.Select(at => at.Block.Y));

    private static Finding? Declined(AskedMasks masks, Piece piece, IEnumerable<Column> foot, IReadOnlyDictionary<Column, int> ground, IEnumerable<int> courses)
    {
        var columns = foot.ToList();
        var from = columns.Select(cell => ground.GetValueOrDefault(cell)).DefaultIfEmpty(0).Min();
        return masks.Declines(columns, piece.Id, from, courses.DefaultIfEmpty(from).Max());
    }

    /// <summary>The regions without the ground of the rooms a prop stands for the house of.</summary>
    public static Dictionary<string, Columns> BesideItsRooms(WorldProvenance record, Standing standing, IReadOnlyDictionary<string, Columns> regions, HashSet<PieceId> rooms)
    {
        var own = StatedRoom.All(new Space(record, Standing: standing)).Where(room => rooms.Contains(room.Piece)).Aggregate(Columns.Empty, (all, room) => all.Union(room.Columns));
        return regions.ToDictionary(region => region.Key,
            region => region.Key is PlayRegions.SpawnGround or PlayRegions.WoolGround ? region.Value.Except(own) : region.Value);
    }

    private static BuildStep OnFoot(BuildSite site, PropSite seat, HashSet<Column> foot) => Commit.Step(site.Log, BuildOperations.Place, seat.Ready.Piece.Id,
    [
        (StampParts.Foot, [.. foot.Select(cell => new LaidBlock(cell.X, Math.Max(seat.Course, 0), cell.Z, Blocks.Dirt, 0))]),
        (null, [.. seat.Wanted.Select(at => at.Block).Where(block => block.Y != seat.Course || !foot.Contains((block.X, block.Z)))]),
    ]);

    /// <summary>The columns a prop is asked by before it is laid.</summary>
    public static IReadOnlyList<Column> FootOf(PropSite seat) =>
        [.. Footed(seat).Where(at => at.Part == StampParts.Foot).Concat(seat.FootUnderWorld).Select(at => new Column(at.Block.X, at.Block.Z)).Distinct()];

    private static Finding? Lies(DressingSite site, PlacedProp prop, Piece piece)
    {
        var (context, drawn) = (site.Context, ((IPointPlacement)prop).ToFrame().Origin);
        var stated = new StatedRect(LayoutRoles.BoulderSite, ColumnRect.FromSize(drawn.X, drawn.Z, 1, 1), Name: piece.Id.Unit);
        Finding? Fails(Criterion criterion) => StatedCheck.Declines(criterion, stated, context.GroundFor(prop));
        if (Fails(SlopeCriteria.BoulderOffSteepGround) is { } steep) return PropAnswers.TurnsAway(steep, site.Answers, out var decline) ? decline : null;
        if (context.SteepAngleAt?.Invoke(prop.Layer, drawn.X, drawn.Z) is { } cliff
            && Fails(SlopeCriteria.BoulderOffTheSteepBand with { Limits = [Limit.Most(nameof(SlopeCriteria.ThemeMost), cliff - 1, MeasureUnit.Degrees)] }) is { } painted) site.Answers.Add(painted);
        return null;
    }

    private static List<(Piece Piece, BuildStep Step)> Asked(BuildSite site, IEnumerable<PropSite> seats, MaskSurroundings around, Func<PartBlock, bool> always,
        Func<PropSite, IEnumerable<PartBlock>>? besides = null) =>
    [
        .. seats.GroupBy(seat => seat.Ready.Piece.Id).Select(own => (own.First().Ready.Piece, Commit.Step(site.Log, BuildOperations.Place, own.Key,
            [.. own.SelectMany(seat => seat.Lands(around) is var lands ? Footed(seat).Where(at => always(at) || lands.Contains((at.Block.X, at.Block.Y, at.Block.Z)))
                    .Concat(besides?.Invoke(seat) ?? []) : [])
                .GroupBy(at => at.Part).Select(part => ((string?)part.Key, (IReadOnlyList<LaidBlock>)[.. part.Select(at => at.Block)]))]))),
    ];

    private static IEnumerable<PartBlock> Footed(PropSite seat)
    {
        if (seat.Prop is not RecipeProp || seat.Wanted.Count == 0) return seat.Wanted;
        var lowest = seat.Wanted.Min(at => at.Block.Y);
        return seat.Wanted.Select(at => at.Block.Y == lowest ? at with { Part = StampParts.Foot } : at);
    }

    private static List<BuildStep> Kept(BuildSite site, IEnumerable<PropSite> seats) =>
        [.. seats.SelectMany(seat => seat.Wanted.Zip(seat.Stood(site.World)).Where(at => !(seat.Ready.Piece.Placement.Writes == Writes.Wade && at.Second.Is(BlockTag.Liquid))))
            .Where(at => !at.Second.IsAir).Select(at => at.First.Block).Distinct()
            .GroupBy(block => site.Log.BlockAt(block.X, block.Y, block.Z)?.Piece ?? GroundPieces.Rest)
            .Select(owner => Commit.Step(site.Log, BuildOperations.Place, owner.Key, [(null, [.. owner])]))];
}
