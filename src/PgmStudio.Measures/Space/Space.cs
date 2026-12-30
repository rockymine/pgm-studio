using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>Everything a measure may read at one moment of a build; a part that does not exist yet is null.</summary>
/// <param name="Record">The pieces, and who laid each block.</param>
/// <param name="World">The built blocks.</param>
/// <param name="Ground">The ground a walk runs over.</param>
/// <param name="Regions">The columns of each <see cref="PlayRegions"/> word.</param>
/// <param name="Standing">The intent, and where its goals, spawns and wools stand.</param>
/// <param name="Surface">Each column's standing course, one over its highest ground block.</param>
/// <param name="Mirror">The symmetry the world was built to.</param>
/// <param name="Uneditable">The void no player may place or break a block in.</param>
/// <param name="Board">The regions the board reading names.</param>
/// <param name="Layout">The stated rectangles, ground layers, underground sections and pieces.</param>
public sealed record Space(WorldProvenance Record, VoxelWorld? World = null, WalkGround? Ground = null,
    IReadOnlyDictionary<string, Columns>? Regions = null, Standing? Standing = null,
    IReadOnlyDictionary<Column, int>? Surface = null, Fold? Mirror = null, Columns? Uneditable = null,
    IReadOnlyList<BoardRegion>? Board = null, StatedLayout? Layout = null)
{
    /// <summary>Rules as the map changes them, or null.</summary>
    public IReadOnlyList<StatedRule>? Rules { get => own ?? Layout?.Rules; init => own = value; }

    private readonly IReadOnlyList<StatedRule>? own;
    private MapIntent? stated;
    private ZoneStatements? zones;
    private IReadOnlyList<PieceId>? pieces;
    private readonly Dictionary<string, object> taken = [];
    private IReadOnlyDictionary<WalkPlace, int>? reached;

    private Space(Space other) =>
        (Record, World, Ground, Regions, Standing, Surface, Mirror, Uneditable, Board, Layout, own, taken) =
        (other.Record, other.World, other.Ground, other.Regions, other.Standing, other.Surface, other.Mirror, other.Uneditable, other.Board, other.Layout, other.own, []);

    /// <summary>Whether the board is only drawn, with nothing of it built.</summary>
    public bool Drawn => World is null && Board is not null;

    /// <summary>The intent with every team's image of what one team states, or an empty intent where none is given.</summary>
    public MapIntent Stated => stated ??= (Standing?.Intent ?? new MapIntent()).Played();

    /// <summary>The teams the intent states, else those its spawns name.</summary>
    public IReadOnlyList<string> Teams => Once(nameof(Teams), () => (IReadOnlyList<string>)(Stated.Teams is { Count: > 0 } teams
        ? [.. teams.Select(team => team.Id)]
        : [.. Stated.Spawns.Select(spawn => spawn.Team).Distinct(StringComparer.OrdinalIgnoreCase)]));

    /// <summary>The standing course over the ground of <paramref name="column"/>, 0 where the space holds no surface there.</summary>
    public BlockPlace OverGround(Column column) => (column.X, Surface?.GetValueOrDefault(column) ?? 0, column.Z);

    /// <summary>The standing course over the ground in the corner of a cell of the walked ground.</summary>
    public BlockPlace OverGroundOfCell(Column cell) => OverGround(cell.FirstBlock(Ground?.BlocksPerCell ?? 1));

    /// <summary>Every piece the record holds a block of, in id order.</summary>
    public IReadOnlyList<PieceId> Pieces => pieces ??= Subject.Pieces(Record);

    /// <summary>The blocks each piece laid and lost to another.</summary>
    public IReadOnlyDictionary<PieceId, IReadOnlyList<Loss>> Lost => Once(nameof(Lost), () => By(loss => loss.Piece));

    /// <summary>The blocks each piece took from another.</summary>
    public IReadOnlyDictionary<PieceId, IReadOnlyList<Loss>> Taking => Once(nameof(Taking), () => By(loss => loss.By.Piece));

    /// <summary>The last step to take away or replace the block another piece had laid at <paramref name="place"/>, or null.</summary>
    public Loss? TakenAt(BlockPlace place) =>
        Once(nameof(TakenAt), () => Lost.Values.SelectMany(losses => losses).Where(loss => loss.How != Taken.Coloured).ToLookup(loss => loss.Cell))[place.Column]
            .Where(loss => loss.Courses.Contains(place.Y)).MaxBy(loss => loss.By.Index);

    /// <summary>The last step to lay or take away the block at <paramref name="place"/>, or null.</summary>
    public BuildStep? LastStepAt(BlockPlace place)
    {
        var laid = Record.BlockAt(place.X, place.Y, place.Z)?.Laid;
        var taken = TakenAt(place)?.By;
        return taken is null || laid?.Index >= taken.Index ? laid : taken;
    }

    /// <summary>What the intent states about building.</summary>
    public ZoneStatements Zones => zones ??= ZoneStatements.Of(Standing ?? Standing.Stated(new MapIntent()));

    /// <summary>Every place reached from a spawn, with the fewest blocks placed to reach it.</summary>
    public IReadOnlyDictionary<WalkPlace, int> Reached =>
        reached ??= ReachedFrom([.. (Zones.Spawns ?? []).Select(SeatAt).OfType<WalkPlace>().Distinct()]);

    /// <summary>Every place walked to from a spawn without placing a block.</summary>
    public IReadOnlySet<WalkPlace> Walked => Reached.Where(place => place.Value == 0).Select(place => place.Key).ToHashSet();

    /// <summary>The place a player stands at a stated point: the walked place nearest the block holding it, or null.</summary>
    public WalkPlace? SeatAt(Pt point) => Ground?.Nearest(Column.CellHolding(point.X, point.Z, Ground.BlocksPerCell), BlockHolding(point).Y);

    /// <summary>The place at <paramref name="point"/>, or the nearest one within <see cref="SeatReach"/> cells.</summary>
    public WalkPlace? SeatNear(Pt point) => SeatAt(point)
        ?? (Ground is { } ground && Column.CellHolding(point.X, point.Z, ground.BlocksPerCell).NearestWithin(SeatReach, near => ground.Footprint.Contains(near)) is { } cell
            ? ground.Nearest(cell, BlockHolding(point).Y) : null);

    /// <summary>The block holding a stated point: its column, and the course its height stands in.</summary>
    public static BlockPlace BlockHolding(Pt point) => Column.BlockHolding(point.X, point.Y, point.Z);

    /// <summary>Each single subject that <paramref name="asked"/> names here, without pieces that hold no block of it.</summary>
    public IEnumerable<Subject> Named(Subject asked) =>
        asked is { Kind: SubjectKind.Region, Word: PlayRegions.Goal } ? Goals.Select(goal => goal.Goal)
        : asked.Kind == SubjectKind.Region && Array.IndexOf(BoardRegions.All, asked.Word) >= 0
            ? (Board ?? []).Where(region => region.Word == asked.Word).Select(region => region.Subject)
        : asked.Kind == SubjectKind.Region && Array.IndexOf(LayoutRoles.All, asked.Word) >= 0 ? Layout?.Named(asked.Word!) ?? []
        : asked.Kind != SubjectKind.Piece ? [asked]
        : Drawn || asked.Word == PieceKinds.Start ? Stood.Where(place => asked.Piece is { } one ? place.Subject.Piece == one : place.Word == asked.Word).Select(place => place.Subject)
        : (asked.Piece is { } one ? [one] : Pieces.Where(piece => asked.Names(Record, piece, asked.Part)))
            .Select(piece => Whole(piece) with { Part = asked.Part, LaidToo = asked.LaidToo }).Where(subject => (subject.BlocksIn(Record).Count > 0 || TakenWhole(subject)) && !(asked.NotUnder is { } over && Cover.Roofs(Record, subject, over)));

    private bool TakenWhole(Subject part) => part is { Part: { } name, Piece: { } piece } && Lost.GetValueOrDefault(piece)?.Any(loss => loss.Part == name) == true;

    /// <summary>One piece as a subject, a house with a use called by it.</summary>
    public Subject Whole(PieceId piece) => new Subject(piece) with { Word = Record.WordOf(piece) };

    /// <summary>The spawn that <paramref name="piece"/> is the house of, or null.</summary>
    public SpawnIntent? SpawnOf(PieceId? piece) => Stated.Spawns.FirstOrDefault(spawn => spawn.Stamp.For(PieceKinds.House) == piece);

    /// <summary>Whether a way to <paramref name="word"/> past <paramref name="piece"/> is one to a wool past a spawn's room.</summary>
    public bool PastSpawnToWool(PieceId? piece, string word) => word == PieceKinds.WoolRoom && SpawnOf(piece) is not null;

    /// <summary>Every monument and core laid, by the part a player breaks, and the team it belongs to.</summary>
    public IReadOnlyList<(Subject Goal, string Team)> Goals => Once(nameof(Goals), () => (IReadOnlyList<(Subject, string)>)
    [
        .. (Stated.Destroyables ?? []).Select(goal => (Goal: new Subject(goal.Stamp, StampParts.Body), goal.Owner))
            .Concat((Stated.Cores ?? []).Select(goal => (Goal: new Subject(goal.Stamp, StampParts.Casing), goal.Owner)))
            .Where(goal => Drawn || goal.Goal.BlocksIn(Record).Count > 0),
    ]);

    /// <summary>Every goal, spawn, wool and score box a player can stand at.</summary>
    public IReadOnlyList<Placed> Placed => Once(nameof(Placed), () => (IReadOnlyList<Placed>)
        [.. Stood.Where(place => place.Seat is not null).Select(place => new Placed(place.Subject, place.Word, place.Team, place.Seat!.Value, place.Blocks))]);

    /// <summary>Every goal, spawn, wool and score box, with the place a player stands at it or null.</summary>
    public IReadOnlyList<Stood> Stood => Once(nameof(Stood), () => (IReadOnlyList<Stood>)
        [
            .. Goals.Select(goal => Drawn ? At(goal.Goal, PlayRegions.Goal, goal.Team, PlayRole.Goal, AnchorOf(goal.Goal)) : new Stood(goal.Goal, PlayRegions.Goal, goal.Team, PlayRole.Goal, SeatOf(goal.Goal), [.. Extent.Box(Record, goal.Goal)!.Value.Blocks()])),
            .. Stated.Spawns.Select(spawn => At(Room(spawn.Stamp), PieceKinds.Spawn, spawn.Team, PlayRole.Start, Standing!.PointOf(spawn))),
            .. (Stated.Starts ?? []).Select((start, index) => At(new PieceId(PieceKinds.Start, $"{index}", 0), PieceKinds.Start, "", PlayRole.Start, Standing!.PointOf(start))),
            .. (Stated.Wools ?? []).Select(wool => At(Room(wool.Stamp), PieceKinds.WoolRoom, wool.Owner, PlayRole.Goal, Standing!.PointOf(wool))),
            .. (Stated.ControlPoints ?? []).Select(point => At(point.Stamp, PieceKinds.ControlPoint, "", PlayRole.Goal,
                Standing!.PadOf(point) is { } pad ? new Pt(pad.Footprint.CentreX, pad.MaxY, pad.Footprint.CentreZ) : point.Anchor)),
            .. (Stated.Flags ?? []).SelectMany(flag => flag.Posts.Select(post => At(post.Stamp, PieceKinds.FlagPost, flag.Team, PlayRole.Goal, post.At))),
            .. (Stated.ScoreBoxes ?? []).Select((score, index) => At(new PieceId(PieceKinds.ScoreBox, $"{index}", 0), PieceKinds.ScoreBox, score.Team, PlayRole.Score,
                new Pt(score.Box.Footprint.CentreX, score.Box.MinY, score.Box.Footprint.CentreZ))),
        ]);

    /// <summary>The block of each wool monument, with the team that brings its wool there.</summary>
    public IReadOnlyList<Stood> Deliveries => Once(nameof(Deliveries), () => (IReadOnlyList<Stood>)
    [
        .. from wool in Stated.Wools ?? []
           from monument in Standing!.MonumentsOf(wool)
           let block = BlockHolding(monument.Location)
           let laid = Pieces.Where(piece => piece.Kind == PieceKinds.WoolMonument && Extent.Box(Record, piece) is { } built && built.Footprint.Contains(block.X, block.Z))
               .Select(piece => (PieceId?)piece).FirstOrDefault()
           select new Stood(new Subject(laid ?? wool.Stamp with { Kind = PieceKinds.WoolMonument }), PieceKinds.WoolMonument, monument.Team, PlayRole.Deliver,
               Ground is { } ground ? Walk.SeatBy(BlockCuboid.FromLast(block.X, block.Y, block.Z, block.X, block.Y, block.Z), ground) : null, [block]),
    ]);

    private Pt AnchorOf(Subject goal) => (Stated.Destroyables ?? []).Select(stated => (stated.Stamp, stated.Anchor)).Concat((Stated.Cores ?? []).Select(stated => (stated.Stamp, stated.Anchor)))
        .First(stated => stated.Stamp == goal.Piece).Anchor;

    private Subject Room(PieceId stated) => new Subject(stated.For(PieceKinds.House)) with { Word = stated.Kind };

    private Stood At(Subject piece, string word, string team, PlayRole role, Pt point)
    {
        var (x, y, z) = BlockHolding(point);
        var seat = SeatNear(point);
        return new(piece, word, team, role, seat, [seat is { } at ? (at.X, at.Y, at.Z) : (x, y, z)]);
    }

    /// <summary>The courses of open air a player needs: how far under a raised thing and over a road another counts.</summary>
    public const int OpenAir = 3;

    /// <summary>The lowest course a thing at <paramref name="bottom"/> looks down to where it is raised, else 0.</summary>
    public static int LookedDownTo(bool raised, int bottom) => raised ? bottom - OpenAir : 0;

    /// <summary>The starting point a subject names, or null.</summary>
    internal StartIntent? StartOf(Subject start) =>
        start.Piece is { } piece && int.TryParse(piece.Unit, out var at) ? Stated.Starts?.ElementAtOrDefault(at) : null;

    /// <summary>How many columns from its own point a player may stand at a spawn, wool, pad, post or score box.</summary>
    public const int SeatReach = 3;

    private IReadOnlyDictionary<PieceId, IReadOnlyList<Loss>> By(Func<Loss, PieceId> piece) =>
        Once(nameof(Losses), () => Losses.Of(Record)).GroupBy(piece).ToDictionary(group => group.Key, group => (IReadOnlyList<Loss>)[.. group]);

    internal T Once<T>(string name, Func<T> take) where T : notnull
    {
        if (!taken.TryGetValue(name, out var known)) taken[name] = known = take();
        return (T)known;
    }

    private Dictionary<WalkPlace, int> ReachedFrom(IReadOnlyList<WalkPlace> seats)
    {
        var fewest = new Dictionary<WalkPlace, int>();
        if (Ground is not { } ground) return fewest;
        foreach (var seat in seats)
            foreach (var (place, cost) in Walks.Field(seat, ground, MeasureWay.FewestBlocksWalk))
                fewest[place] = Math.Min(cost.Blocks, fewest.GetValueOrDefault(place, int.MaxValue));
        return fewest;
    }

    /// <summary>Where a player stands to reach the subject, or null where no ground stands near it.</summary>
    public WalkPlace? SeatOf(Subject subject) =>
        Ground is { } ground && Extent.Box(Record, subject) is { } box ? Walk.SeatBy(box, ground) : null;

    /// <summary>Which columns hold <paramref name="against"/>, and the piece there where it is no region.</summary>
    /// <param name="against">A region, a stage, or a piece or part.</param>
    /// <param name="seen">The courses asked, blind to anything over them or covered by ground.</param>
    /// <param name="but">The piece left out with its images and its room, or null.</param>
    /// <param name="lowest">The lowest course looked at, by <see cref="LookedDownTo"/>.</param>
    public Func<Column, (bool Holds, PieceId? Piece)> Holding(Other against, CourseSet seen, PieceId? but = null, int lowest = 0)
    {
        var regions = against.Subjects.Where(subject => PlayRegions.All.Contains(subject.Word))
            .Select(subject => Asked(subject.Word!, but)).OfType<Columns>().ToList();
        if (against.Subjects.All(subject => PlayRegions.All.Contains(subject.Word)))
            return column => (regions.Any(region => region.Contains(column)), null);
        var before = Record.Before;
        var stages = against.Subjects.Select(subject => subject.Word).Intersect(BuildStages.All).ToHashSet();
        var staged = before.Steps.Where(step => stages.Contains(step.Stage)).Select(step => step.Piece).ToHashSet();
        var under = CourseSet.Span(Math.Max(lowest, 0), seen.Highest);
        var own = but is { } left ? Record.WholePieceOf(left) : (PieceId?)null;
        return column =>
        {
            if (regions.Any(region => region.Contains(column))) return (true, null);
            var stack = before.StackAndPathsAt(column.X, column.Z);
            foreach (var held in stack)
            {
                if (OfOwn(Record.WholePieceOf(held.Piece)) || (own != but && OfOwn(Record.Listed(held.Piece)?.Parent))) continue;
                if (!against.Names(Record, Record.WholePieceOf(held.Piece)) && !StampParts.Within(held.Part, against.Word) && !staged.Contains(held.Piece)) continue;
                if (Uncovered(stack, held.Courses, under, seen)) return (true, Record.WholePieceOf(held.Piece));
            }
            return default;
        };

        bool OfOwn(PieceId? other) => own is not null && other is not null && (other.Value.Kind, other.Value.Unit) == (own.Value.Kind, own.Value.Unit);
    }

    private static readonly string[] OutsideWalls = [PlayRegions.GoalOutsideWalls, PlayRegions.GoalMarkerOutsideWalls];

    private Columns? Asked(string word, PieceId? asking)
    {
        var region = Regions?.GetValueOrDefault(word);
        if (region is null || asking is not { } piece || !OutsideWalls.Contains(word)) return region;
        var walls = Record.BlocksOf(piece, StampParts.Wall).Keys.Concat(Record.BlocksOf(piece, StampParts.Foot).Keys).ToList();
        if (walls.Count == 0) walls = [.. Record.BlocksOf(piece).Keys];
        if (walls.Count == 0) return region;
        return region.Except(Columns.Of(ColumnRect.Around(walls).Cells()));
    }

    /// <summary>Which columns hold one of <paramref name="blocks"/>, seen as <see cref="Holding(Other, CourseSet, PieceId?, int)"/> sees them.</summary>
    /// <param name="blocks">The blocks of each column.</param>
    /// <param name="seen">The courses asked.</param>
    public Func<Column, (bool Holds, PieceId? Piece)> Holding(IReadOnlyDictionary<Column, CourseSet> blocks, CourseSet seen, int lowest = 0)
    {
        var (before, under) = (Record.Before, CourseSet.Span(Math.Max(lowest, 0), seen.Highest));
        return column => (blocks.TryGetValue(column, out var courses) && Uncovered(before.StackAndPathsAt(column.X, column.Z), courses, under, seen), null);
    }

    private static bool Uncovered(IReadOnlyList<ColumnPiece> stack, CourseSet held, CourseSet under, CourseSet seen)
    {
        if (held.Intersect(under) is not { IsEmpty: false } courses) return false;
        var over = CourseSet.Span(courses.Highest + 1, seen.Lowest).Union(CourseSet.Span(held.Highest + 1, held.Highest + 1));
        return !stack.Any(cover => cover.Piece.OfTheGround && !cover.Courses.Intersect(over).IsEmpty);
    }
}
