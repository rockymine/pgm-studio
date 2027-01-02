using PgmStudio.Build.Masks;
using PgmStudio.Intent;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.Place.PieceAnswers;

namespace PgmStudio.Build.Place;

/// <summary>Every question a thing is asked before it stands; a recipe names its own in order.</summary>
public static class Questions
{
    private static readonly string[] LaidWhole = [PieceKinds.Tree, PieceKinds.Cloud, PieceKinds.Chest];

    /// <summary>Whether the statement of a building makes one; what it says of itself is told.</summary>
    public static readonly Question Statement = new("the statement", StatementBuilds);

    /// <summary>Whether it keeps the distances and masks it is asked.</summary>
    public static readonly Question KeptOff = new("distances and masks", asked => asked.Settings is HousePiece { Blocks: null } ? BuildingKeptOff(asked) : PieceKeptOff(asked));

    /// <summary>Whether the ground under a building rises too far for it.</summary>
    public static readonly Question LevelSite = new("level ground", LevelEnough);

    /// <summary>Whether a building leaves the roads in one piece and the ways open.</summary>
    public static readonly Question WayKept = new("the road and the way", KeepsTheWay);

    /// <summary>Whether it loses too great a share of its blocks to other pieces.</summary>
    public static readonly Question BlocksKept = new("its blocks kept", KeepsItsBlocks);

    /// <summary>How deep a building digs, which only complains.</summary>
    public static readonly Question DigDepth = new("how deep it digs", Digs);

    private static bool StatementBuilds(Placing asked)
    {
        var house = (HousePiece)asked.Settings!;
        if (house.Plan() is not { } plan)
        {
            foreach (var refusal in house.Check().Refusals)
                asked.Declines(refusal with
                {
                    Message = $"{HouseSite.Word} '{house.Id}' makes no building: {refusal.Message}", Severity = Severity.Decline, Field = null, Subjects = [house.Id],
                });
            return false;
        }
        var narrow = StatedCheck.Declines(SizeCriteria.HouseWideEnough, new StatedRect(LayoutRoles.HousePlan, plan.Bounds, Name: house.Id), rules: asked.Rules);
        if (narrow is { Severity: Severity.Decline }) return asked.Declines(narrow);
        if (narrow is not null) asked.Remarks.Add(narrow);
        asked.Remarks.AddRange(house.Check(asked.Rules).Select(finding => finding with { Message = $"{HouseSite.Word} '{house.Id}': {finding.Message}", Subjects = [house.Id] }));
        return true;
    }

    private static bool PieceKeptOff(Placing asked)
    {
        var (site, seats, placed) = (asked.Site, asked.Seats, (PlacedPiece)asked.Settings!);
        if (seats.All(seat => seat.Wanted.Count == 0)) return seats.All(seat => seat.Ready.Stamp.FiguresOnly);
        var around = site.Around;
        var first = seats[0].Ready.Piece;
        var aloft = placed is IPointPlacement { Course: not null };
        var space = new Space(site.Log, site.World, Regions: site.Regions, Surface: aloft ? null : site.GroundFor(placed)) { Rules = asked.Rules };
        if (placed is HousePiece { Blocks: not null, For: not null }) space = space with { Regions = BesideItsRooms(site.Log, site.Standing, site.Regions!, [.. seats.Select(seat => seat.Ready.Piece.Parent).OfType<PieceId>()]) };
        var counting = Counting(site, first, seats.Select(seat => seat.Ready.Piece));
        var ground = site.GroundFor(placed);
        return Decides(asked, Stops(site, counting, [(space, Asked(site, seats, around, at => at.Part == StampParts.Foot, seat => seat.FootUnderWorld), CriteriaCatalogue.With(counting.Rows))],
            seats.Select(seat => (seat.Ready.Piece, (IEnumerable<Column>)FootOf(seat), ground, seat.Wanted.Select(at => at.Block.Y))), asked.Remarks, aloft)
            ?? Counted(asked, counting, seats.Select(seat => (seat.Wanted, seat.Ready.Piece.Id)), ground));
    }

    private static bool BuildingKeptOff(Placing asked)
    {
        var (site, seats, ready) = (asked.Site, asked.Buildings, asked.Ready);
        var space = new Space(site.Log, site.World, Regions: site.Regions, Surface: seats[0].Ground) { Rules = asked.Rules };
        var overBottom = seats.SelectMany(seat => seat.Plan.Cells).Distinct().Where(cell => seats[0].Ground.GetValueOrDefault(cell) > Placer.NoGround)
            .ToDictionary(cell => cell, cell => seats[0].Ground[cell]);
        var built = seats.Zip(ready, (seat, piece) => (Seat: seat, Ready: new PieceSite((HousePiece)seat.Piece.Settings!, piece))).ToList();
        List<(Piece, BuildStep)> Footed(Func<HouseSite, IEnumerable<Column>> foot) => [.. built.Select(at => (at.Seat.Piece, OnFoot(site, at.Ready, [.. foot(at.Seat)])))];
        var house = seats[0].Piece;
        var counting = Counting(site, house, seats.Select(seat => seat.Piece));
        var walls = seats.SelectMany(seat => seat.Plan.Cells).Select(cell => (Column)cell);
        return Decides(asked, Stops(site, counting,
            [(space with { Surface = overBottom }, Footed(seat => seat.Plan.Cells), counting.Walls), (space, Footed(seat => seat.Covered), counting.Eaves)],
            [(house, walls, seats[0].Ground, built.SelectMany(at => at.Ready.Wanted).Select(at => at.Block.Y))], asked.Remarks)
            ?? Counted(asked, counting, built.Select(at => (at.Ready.Wanted, at.Ready.Ready.Piece.Id)), seats[0].Ground));
    }

    private static bool Decides(Placing asked, Finding? stopped) => stopped is null || asked.Declines(stopped);

    private static Finding? Counted(Placing asked, CountingLines counting, IEnumerable<(IReadOnlyList<PartBlock> Blocks, PieceId Piece)> images, IReadOnlyDictionary<Column, int> ground)
    {
        var found = images.SelectMany(image => AskedMasks.Counted(counting.Masked, image.Blocks, image.Piece, ground, asked.Site.Around)).ToList();
        asked.Remarks.AddRange(found.Where(finding => finding.Severity == Severity.Complaint));
        return found.FirstOrDefault(finding => finding.Severity == Severity.Decline);
    }

    private static CountingLines Counting(BuildSite site, Piece piece, IEnumerable<Piece> judged)
    {
        var counting = PlacementRules.For(piece.Id.Kind, piece.Use, piece.Id.Unit, piece.Recipe, site.Lines);
        site.Placed.Judged(judged, counting);
        return counting;
    }

    private static Finding? Stops(BuildSite site, CountingLines counting,
        IReadOnlyList<(Space Over, List<(Piece, BuildStep)> Images, IReadOnlyList<Criterion> Rows)> feet,
        IEnumerable<(Piece Piece, IEnumerable<Column> Foot, IReadOnlyDictionary<Column, int> Ground, IEnumerable<int> Courses)> standing,
        List<Finding> remarks, bool aloft = false)
    {
        foreach (var (over, images, rows) in feet)
            if (Asking.Stops(over, images, remarks, rows) is { } stopped) return stopped;
        AskedMasks? masks = null;
        foreach (var (piece, foot, ground, courses) in standing)
        {
            masks ??= new AskedMasks(aloft ? counting.Aloft : counting.Masked, ground, site.Around);
            var (columns, from, to, raised) = Under(piece, foot, ground, courses);
            remarks.AddRange(masks.Complaints(columns, piece.Id, from, to, raised).Where(said => !remarks.Any(before => before.Key == said.Key && before.SubjectIds.SequenceEqual(said.SubjectIds))));
            if (masks.Declines(columns, piece.Id, from, to, raised) is { } stopped
                && (stopped.Rule == DressingRules.PlacementLine || TurnsAway(stopped, remarks, out _))) return stopped;
        }
        return null;
    }

    private static (IReadOnlyList<Column> Columns, int From, int To, bool Raised) Under(Piece piece, IEnumerable<Column> foot, IReadOnlyDictionary<Column, int> ground, IEnumerable<int> courses)
    {
        var columns = foot.ToList();
        var raised = piece.Settings is IStatedHeight { Height.Raised: true };
        var from = raised ? courses.DefaultIfEmpty(0).Min() : columns.Select(cell => ground.GetValueOrDefault(cell)).DefaultIfEmpty(0).Min();
        return (columns, from, courses.DefaultIfEmpty(from).Max(), raised);
    }

    private static bool KeepsItsBlocks(Placing asked)
    {
        var (site, seats) = (asked.Site, asked.Seats);
        var whole = LaidWhole.Contains(seats[0].Ready.Piece.Id.Kind);
        var counting = PlacementRules.For(seats[0].Ready.Piece.Id.Kind, seats[0].Ready.Piece.Use, seats[0].Ready.Piece.Id.Unit, seats[0].Ready.Piece.Recipe, site.Lines);
        IReadOnlyList<Criterion> among =
        [
            .. LossCriteria.OfPieces.Where(row => !counting.Replaced.Contains(row.Name)),
            .. counting.Losses.Select(line => LossCriteria.OfLine(line.Name, line.Piece.Kind, line.Part, line.ToGround, line.Most, line.Declines)),
        ];
        return Decides(asked, Asking.Loses(site.Log, Asked(site, seats, site.Around, _ => whole), whole ? Kept(site, seats) : [], asked.Remarks, among));
    }

    private static bool LevelEnough(Placing asked) =>
        Decides(asked, asked.Buildings.Select(seat => seat.Fails(SlopeCriteria.HouseNotBuried, asked.Rules))
            .FirstOrDefault(found => found is not null && Kept(found, asked)));

    private static bool Kept(Finding found, Placing asked)
    {
        if (found.Severity == Severity.Decline) return TurnsAway(found, asked.Remarks, out _);
        asked.Remarks.Add(found);
        return false;
    }

    private static bool KeepsTheWay(Placing asked)
    {
        var (site, house, seats) = (asked.Site.Placed, (HousePiece)asked.Settings!, asked.Buildings);
        foreach (var built in asked.Ready.Select(piece => Taken(new PieceSite(house, piece))))
            foreach (var (road, paving) in site.Roads)
                if (RouteCrossing.Crosses(Paved(asked.Site.Log, road, paving), built)
                    && TurnsAway(Declined(DressingRules.RouteCrossed, house.Id, HouseSite.Word,
                        $"overlaps road '{road.Unit}' and leaves it in more separate runs than before"), asked.Remarks, out var crossed))
                    return Decides(asked, crossed);
        return Decides(asked, site.Ways is { HasRoutes: true } ways
            && ways.Admit(house.Id, [.. seats.SelectMany(seat => seat.Covered).Distinct()], asked.Rules) is { } closed
            && TurnsAway(closed, asked.Remarks, out _) ? closed : null);
    }

    private static Dictionary<Column, CourseSet> Paved(WorldProvenance record, PieceId road, IReadOnlyList<Column> cells)
    {
        var courses = record.BlocksOf(road);
        return cells.ToDictionary(cell => cell, cell => courses.GetValueOrDefault(cell));
    }

    private static Dictionary<Column, CourseSet> Taken(PieceSite seat) =>
        seat.Wanted.GroupBy(at => new Column(at.Block.X, at.Block.Z))
            .ToDictionary(column => column.Key, column => CourseSet.Span(column.Min(at => at.Block.Y), column.Max(at => at.Block.Y)));

    private static bool Digs(Placing asked)
    {
        if (asked.Buildings.MaxBy(seat => seat.Rise)!.Fails(SlopeCriteria.HouseNotDugDeep, asked.Rules) is { } deep) asked.Remarks.Add(deep);
        return true;
    }

    /// <summary>The regions without the ground of the rooms a piece stands for the house of.</summary>
    public static Dictionary<string, Columns> BesideItsRooms(WorldProvenance record, Standing standing, IReadOnlyDictionary<string, Columns> regions, HashSet<PieceId> rooms)
    {
        var own = StatedRoom.All(new Space(record, Standing: standing)).Where(room => rooms.Contains(room.Piece)).Aggregate(Columns.Empty, (all, room) => all.Union(room.Columns));
        return regions.ToDictionary(region => region.Key,
            region => region.Key is PlayRegions.SpawnGround or PlayRegions.WoolGround ? region.Value.Except(own) : region.Value);
    }

    private static BuildStep OnFoot(BuildSite site, PieceSite seat, HashSet<Column> foot) => Commit.Step(site.Log, BuildOperations.Place, seat.Ready.Piece.Id,
    [
        (StampParts.Foot, [.. foot.Select(cell => new LaidBlock(cell.X, Math.Max(seat.Course, 0), cell.Z, Blocks.Dirt, 0))]),
        (null, [.. seat.Wanted.Select(at => at.Block).Where(block => block.Y != seat.Course || !foot.Contains((block.X, block.Z)))]),
    ]);

    /// <summary>The columns a piece is asked by before it is laid.</summary>
    public static IReadOnlyList<Column> FootOf(PieceSite seat) =>
        [.. Footed(seat).Where(at => at.Part == StampParts.Foot).Concat(seat.FootUnderWorld).Select(at => new Column(at.Block.X, at.Block.Z)).Distinct()];

    private static List<(Piece Piece, BuildStep Step)> Asked(BuildSite site, IEnumerable<PieceSite> seats, MaskSurroundings around, Func<PartBlock, bool> always,
        Func<PieceSite, IEnumerable<PartBlock>>? besides = null) =>
    [
        .. seats.GroupBy(seat => seat.Ready.Piece.Id).Select(own => (own.First().Ready.Piece, Commit.Step(site.Log, BuildOperations.Place, own.Key,
            [.. own.SelectMany(seat => seat.Lands(around) is var lands ? Footed(seat).Where(at => always(at) || lands.Contains((at.Block.X, at.Block.Y, at.Block.Z)))
                    .Concat(besides?.Invoke(seat) ?? []) : [])
                .GroupBy(at => at.Part).Select(part => ((string?)part.Key, (IReadOnlyList<LaidBlock>)[.. part.Select(at => at.Block)]))]))),
    ];

    private static IEnumerable<PartBlock> Footed(PieceSite seat)
    {
        if (seat.Piece is not RecipedPiece { Blocks: not null } || seat.Wanted.Count == 0) return seat.Wanted;
        var lowest = Subject.FootCourse(seat.Wanted.Select(at => at.Block.Y));
        return seat.Wanted.Select(at => at.Block.Y == lowest ? at with { Part = StampParts.Foot } : at);
    }

    private static List<BuildStep> Kept(BuildSite site, IEnumerable<PieceSite> seats) =>
        [.. seats.SelectMany(seat => seat.Wanted.Zip(seat.Stood(site.World)).Where(at => !(seat.Ready.Piece.Placement.Writes == Writes.Wade && at.Second.Is(BlockTag.Liquid))))
            .Where(at => !at.Second.IsAir).Select(at => at.First.Block).Distinct()
            .GroupBy(block => site.Log.BlockAt(block.X, block.Y, block.Z)?.Piece ?? GroundPieces.Rest)
            .Select(owner => Commit.Step(site.Log, BuildOperations.Place, owner.Key, [(null, [.. owner])]))];
}
