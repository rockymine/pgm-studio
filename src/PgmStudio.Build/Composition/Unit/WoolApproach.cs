using PgmStudio.Geom;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Build.Composition.Shapes;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition;

/// <summary>The ground of one wool box as a defence sees it: how far each cell lies from the room, and where a wall may stand.</summary>
public sealed class WoolApproach
{
    private readonly PieceMap map;
    private readonly IReadOnlyList<UnitPiece> pieces;
    private readonly Columns land;
    private readonly Columns room;
    private readonly Dictionary<(int X, int Z), int> fromRoom;
    private readonly int cell;

    /// <summary>The approach to <paramref name="room"/> among the pieces of its team.</summary>
    public WoolApproach(IReadOnlyList<UnitPiece> team, UnitPiece room, int cell)
    {
        this.cell = cell;
        this.room = Columns.Of(room.Rect);
        map = new PieceMap(team);
        pieces = [.. team.Where(piece => piece.Box.Id == room.Box.Id)];
        land = Columns.Of([.. pieces.Select(piece => piece.Rect)]);
        fromRoom = map.Land.StepsFrom(this.room);
    }

    /// <summary>The place nearest the standoff that a shortest walk from <paramref name="front"/> crosses, or null.</summary>
    public WallPlace? Across(Columns front)
    {
        var fromFront = map.Land.StepsFrom(front);
        var shortest = fromFront.Where(steps => fromRoom.ContainsKey(steps.Key)).Select(steps => steps.Value + fromRoom[steps.Key]).DefaultIfEmpty(-1).Min();
        return Places().Where(place => place.Seam.Faces().Any(face => OnTheWay(face.Before) && OnTheWay(face.After)))
            .OrderBy(place => place.OffTheStandoff).ThenBy(place => place.Standoff).FirstOrDefault();

        bool OnTheWay(Column at) => fromRoom.TryGetValue(at, out var back) && fromFront.TryGetValue(at, out var forth) && back + forth == shortest;
    }

    /// <summary>The pairs of places that close the way round a hole only together, those on two legs first.</summary>
    public IEnumerable<IReadOnlyList<WallPlace>> Pairs()
    {
        if (land.Holes().Count == 0) return [];
        var entries = land.Where(at => at.Beside().Any(beside => map.Land.Contains(beside) && !land.Contains(beside))).ToList();
        var open = Places().Where(place => !Closed(place)).ToList();
        return open.SelectMany((first, index) => open.Skip(index + 1).Select(second => new[] { first, second }))
            .Where(pair => (pair[0].Cut is not { } cut || cut.Piece.Id != pair[1].Cut?.Piece.Id) && Closed(pair))
            .OrderByDescending(pair => pair.All(place => place.Cut?.Piece.Part == CompoundParts.Leg))
            .ThenByDescending(pair => pair.Min(place => place.Standoff)).ThenByDescending(pair => pair.Sum(place => place.Standoff));

        bool Closed(params WallPlace[] walls) => !Behind(entries, walls).Overlaps(room);
    }

    /// <summary>The team's pieces with a wall at each of <paramref name="places"/>, or null where one spans two pieces.</summary>
    public WalledPieces? Wall(IReadOnlyList<UnitPiece> team, IReadOnlyList<WallPlace> places)
    {
        var behind = Behind(room, places);
        var cut = team.ToList();
        foreach (var place in places)
        {
            if (place.Cut is not { } halves) continue;
            var lane = halves.Piece;
            if (cut.Any(piece => piece.Id == lane.Id + WallPlacer.InnerSuffix)) return null;
            var lowIsInner = LowIsInner(place.Seam);
            cut.RemoveAll(piece => piece.Id == lane.Id);
            cut.Add(lane with { Rect = lowIsInner ? halves.High : halves.Low });
            cut.Add(lane with { Id = lane.Id + WallPlacer.InnerSuffix, Rect = lowIsInner ? halves.Low : halves.High });
        }

        var laid = new PieceMap(cut);
        var walls = new List<ComposedWall>();
        foreach (var place in places)
        {
            if (laid.Whole(place.Seam.Before) is not { } low || laid.Whole(place.Seam.After) is not { } high) return null;
            walls.Add(LowIsInner(place.Seam) ? new(high.Id, low.Id) : new(low.Id, high.Id));
        }
        return new(cut, walls);

        bool LowIsInner(WallSeam seam)
        {
            var (before, after) = seam.Faces().First();
            return behind.Contains(before) != behind.Contains(after) ? behind.Contains(before) : fromRoom[before] < fromRoom[after];
        }
    }

    private Columns Behind(IEnumerable<Column> seeds, IEnumerable<WallPlace> walls)
    {
        var shut = walls.SelectMany(wall => wall.Seam.Faces()).ToHashSet();
        return land.Reached(seeds, joins: (from, to) => !shut.Contains(new(from, to)) && !shut.Contains(new(to, from)));
    }

    private IEnumerable<WallPlace> Places()
    {
        foreach (var piece in pieces.Where(piece => piece.Role != PieceRoles.WoolRoom))
        {
            foreach (var cut in Cuts(piece))
                if (Place(WallSeam.On(cut.Low, cut.Low.X == piece.Rect.X ? Side.South : Side.East), cut) is { } across) yield return across;
            foreach (var side in new[] { Side.West, Side.East, Side.North, Side.South })
                if (Place(WallSeam.On(piece.Rect, side), null) is { } beside) yield return beside;
        }
    }

    private static IEnumerable<PieceCut> Cuts(UnitPiece piece)
    {
        var rect = piece.Rect;
        foreach (var x in Enumerable.Range(rect.MinX, rect.Width).Skip(1)) yield return new(piece, rect with { MaxX = x }, rect with { MinX = x });
        foreach (var z in Enumerable.Range(rect.MinZ, rect.Depth).Skip(1)) yield return new(piece, rect with { MaxZ = z }, rect with { MinZ = z });
    }

    private WallPlace? Place(WallSeam seam, PieceCut? cut)
    {
        var mouth = seam.Length * cell;
        if (mouth < ApproachWall.MouthMinBlocks || mouth > ApproachWall.MouthMaxBlocks || seam.Ends().Any(map.Land.Contains)) return null;
        if (map.Whole(seam.Before) is not { } low || map.Whole(seam.After) is not { } high) return null;
        if (low.Role == PieceRoles.WoolRoom || high.Role == PieceRoles.WoolRoom) return null;
        var steps = seam.Before.Cells().Concat(seam.After.Cells()).Select(at => fromRoom.TryGetValue(at, out var away) ? away : (int?)null).ToList();
        if (steps.Contains(null)) return null;
        var standoff = steps.Min()!.Value * cell;
        return standoff < ApproachWall.StandoffMinBlocks ? null : new(seam, cut, standoff);
    }

    private sealed class PieceMap(IReadOnlyList<UnitPiece> pieces)
    {
        /// <summary>All ground of the team.</summary>
        public Columns Land { get; } = Columns.Of([.. pieces.Select(piece => piece.Rect)]);

        /// <summary>The one piece that lies on every cell of <paramref name="strip"/>, or null.</summary>
        public UnitPiece? Whole(ColumnRect strip)
        {
            var on = strip.Cells().Select(at => pieces.LastOrDefault(piece => piece.Rect.Contains(at))).Distinct().ToList();
            return on.Count == 1 ? on[0] : null;
        }
    }
}

/// <summary>The pieces of a team with their walls.</summary>
/// <param name="Pieces">The pieces, each lane a wall stands on cut in two.</param>
/// <param name="Walls">The walls.</param>
public sealed record WalledPieces(IReadOnlyList<UnitPiece> Pieces, IReadOnlyList<ComposedWall> Walls);
