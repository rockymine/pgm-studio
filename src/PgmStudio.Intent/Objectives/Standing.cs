using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Intent;

/// <summary>Where the pieces of an intent stand: read from the build log, or as stated where nothing was built.</summary>
public sealed class Standing
{
    private readonly WorldProvenance? _log;

    /// <summary>The pieces of <paramref name="intent"/> as <paramref name="log"/> holds them.</summary>
    public Standing(MapIntent intent, WorldProvenance log) => (Intent, _log) = (intent, log);

    private Standing(MapIntent intent) => Intent = intent;

    /// <summary>The pieces of an intent no world was built from, each where it states itself.</summary>
    public static Standing Stated(MapIntent intent) => new(intent);

    /// <summary>Whether no world was built, so every piece stands where it states itself.</summary>
    public bool Unbuilt => _log is null;

    /// <summary>Whether a pad was laid for <paramref name="spawn"/>, which then sets its height.</summary>
    public bool Seats(SpawnIntent spawn) => PadIn(spawn.Stamp) is not null;

    /// <summary>Whether the stand states no height and was laid on the lowest course, no ground under it.</summary>
    public bool StandsOverNothing => Intent.Observer is { Height: null } && Ground is { } ground
        && _log?.Pieces.FirstOrDefault(piece => piece.Id.Kind == PieceKinds.Observer) is { } stand
        && _log.LaidBox(stand.Id, StampParts.Floor) is { MinY: <= 1 } floor && !Columns.Of(floor.Footprint).Any(ground.ContainsKey);

    /// <summary>The intent as its author stated it.</summary>
    public MapIntent Intent { get; }

    /// <summary>The symmetry the observer stand is turned by.</summary>
    public Fold Fold { get; init; } = Fold.None;

    /// <summary>The build ceiling measured over the built ground, or null where none was built.</summary>
    public int? MeasuredCeiling { get; set; }

    /// <summary>The standing course over each column of the built ground, or null where none was built.</summary>
    public IReadOnlyDictionary<Column, int>? Ground { get; set; }

    /// <summary>The doors a wool room is cut with.</summary>
    public Func<WoolIntent, IReadOnlyList<StatedDoor>> DoorsOf { get; init; } = wool => wool.Doors;

    /// <summary>The material a destroyable declares.</summary>
    public Func<DestroyableIntent, string?> MaterialOf { get; init; } = goal => goal.Counted;

    /// <summary>The build rules played by, the default ones where a built, scored or built-on map states none.</summary>
    public BuildIntent? Build => Intent.Build ?? (MeasuredCeiling is null && !MatchEnd.Scores(Intent) && !BuildIntent.IsBuiltOn(Intent) ? null : new BuildIntent());

    /// <summary>The highest course a player builds to: the stated one, else the measured one, or null for no limit.</summary>
    public int? MaxHeight => Intent.Build?.MaxHeight ?? MeasuredCeiling;

    /// <summary>A destroyable's blocks, or null where it stands nowhere.</summary>
    public BlockCuboid? BoxOf(DestroyableIntent goal) => _log is null ? goal.Box
        : _log.LaidBoxBut(goal.Stamp, StampParts.Plate);

    /// <summary>A core's casing and lava, or null where it stands nowhere.</summary>
    public BlockCuboid? BoxOf(CoreIntent core) => _log is null ? core.Box : _log.LaidBox(core.Stamp, StampParts.Casing, StampParts.Lava);

    /// <summary>A control point's pad, or null where none is laid.</summary>
    public BlockCuboid? PadOf(ControlPointIntent point) => PadOf(point.Stamp);

    /// <summary>The volume a player captures a control point in, or null where no pad is laid.</summary>
    public BlockCuboid? CaptureOf(ControlPointIntent point) =>
        PadOf(point) is { } pad ? ObjectiveFootprint.Capture(pad) : null;

    /// <summary>The sky marker over a control point, or null where none hangs.</summary>
    public BlockCuboid? MarkerOf(ControlPointIntent point) =>
        _log?.ChildrenOf(point.Stamp).FirstOrDefault(piece => piece.Id.Kind == PieceKinds.Marker) is { } marker
            ? _log.LaidBox(marker.Id, StampParts.Marker) : null;

    /// <summary>The banner at a flag post, or null where none is stood.</summary>
    public BlockCuboid? BannerOf(FlagPostIntent post) => _log?.LaidBox(post.Stamp, StampParts.Banner);

    /// <summary>A flag's banner and the block it stands on.</summary>
    public BlockCuboid HolderOf(FlagPostIntent post)
    {
        var (x, y, z) = BannerOf(post) is { } banner ? new BlockPlace(banner.MinX, banner.MinY, banner.MinZ) : Column.BlockHolding(post.At.X, post.At.Y, post.At.Z);
        return BlockCuboid.FromLast(x, y - 1, z, x, y + 1, z);
    }

    /// <summary>A score box with its door, its floor and one block of the wall round it.</summary>
    public BlockCuboid ShellOf(ScoreBoxIntent score) =>
        (_log?.LaidBox(score.Stamp, StampParts.Floor, StampParts.Door, StampParts.Air) ?? score.Box).Expand(1);

    /// <summary>Where a spawner's stack lands: on the built drop, else at its stated course, else at 0.</summary>
    /// <param name="spawner">The spawner.</param>
    /// <param name="index">Its place in the list, which names one without an id.</param>
    public double DropOf(SpawnerIntent spawner, int index) =>
        LowestOf(new PieceId(PieceKinds.Spawner, spawner.Id is { Length: > 0 } id ? id : $"{index}", 0), StampParts.Drop)
            ?? (spawner.Height as Height.Absolute)?.Y ?? 0;

    /// <summary>Where a keeper's feet stand: on the built body, else its stated course or spawn point.</summary>
    public double FeetOf(KeeperStand keeper) =>
        LowestOf(keeper.Id, StampParts.Inside)
            ?? (keeper.Keeper.Height as Height.Absolute)?.Y ?? (keeper.Spawn is { } spawn ? PointOf(spawn).Y : 0);

    /// <summary>The column a keeper stands in: the middle of the built body's block, else the one worked out.</summary>
    public (double X, double Z) ColumnOf(KeeperStand keeper) =>
        _log?.PlacesOf(keeper.Id, StampParts.Inside) is { Count: > 0 } places && places.Keys.First().Centre is var centre
            ? (centre[0], centre[1]) : (keeper.X, keeper.Z);

    private double? LowestOf(PieceId piece, string part) =>
        _log?.PlacesOf(piece, part) is { Count: > 0 } places ? places.Values.Min(courses => courses.Lowest) : null;

    /// <summary>Where a player spawns: over an own pad's block 0, 0, 0, else on the laid pad's middle.</summary>
    public Pt PointOf(SpawnIntent spawn) => (OwnPointIn(spawn.Stamp) is { } own ? own with { Y = own.Y + 1 } : (Pt?)null) ?? (PadIn(spawn.Stamp) is { } pad
        ? new Pt(pad.Footprint.CentreX, pad.MaxY, pad.Footprint.CentreZ) : StoodAt(spawn.Point, spawn.Height));

    /// <summary>Where a player starts: its stated course, else on the ground of its column.</summary>
    public Pt PointOf(StartIntent start) => StoodAt(start.Point, start.Height);

    private Pt StoodAt(Pt point, Height? height) =>
        height is not Height.Absolute && Ground is { } ground && ground.TryGetValue(Column.Holding(point.X, point.Z), out var course)
            ? new Pt(point.X, course + (height?.OverGround ?? 0), point.Z) : point;

    /// <summary>Where a wool spawns: in an own pad's block 0, 0, 0, else the laid pad's middle.</summary>
    public Pt PointOf(WoolIntent wool) => OwnPointIn(wool.Stamp) ?? (PadIn(wool.Stamp) is { } pad
        ? new Pt(pad.Footprint.CentreX, pad.MinY, pad.Footprint.CentreZ) : StoodAt(wool.Spawn.Point, wool.Spawn.Height));

    /// <summary>The ground a spawn is protected on: the stated one, or the default room it was built as.</summary>
    public IReadOnlyList<RegionRing> ProtectionOf(SpawnIntent spawn) => ProtectionOf(spawn.Protection, spawn.Point, spawn.Stamp);

    /// <summary>The ground of a wool room: the stated one, or the default room it was built as.</summary>
    public IReadOnlyList<RegionRing> ProtectionOf(WoolIntent wool) => ProtectionOf(wool.Protection, wool.Spawn.Point, wool.Stamp);

    /// <summary>The ground of every spawn's and every wool's room.</summary>
    public Columns Rooms => Intent.Spawns.SelectMany(ProtectionOf).Concat((Intent.Wools ?? []).SelectMany(ProtectionOf)).Ground();

    /// <summary>The columns of a spawn's room.</summary>
    public Columns RoomOf(SpawnIntent spawn) => ProtectionOf(spawn).Ground();

    /// <summary>The columns of a wool's room.</summary>
    public Columns RoomOf(WoolIntent wool) => ProtectionOf(wool).Ground();

    /// <summary>The areas closed to <paramref name="team"/>, or to any team where null: enemy spawns, own wool rooms and closed zones.</summary>
    public IReadOnlyList<Columns> ClosedTo(string? team)
    {
        var expanded = Intent.Played();
        bool Same(string other) => team is not null && string.Equals(other, team, StringComparison.OrdinalIgnoreCase);
        return
        [
            .. expanded.Spawns.Where(spawn => !Same(spawn.Team)).Select(RoomOf),
            .. (expanded.Wools ?? []).Where(wool => team is null || Same(wool.Owner)).Select(RoomOf),
            .. (expanded.Zones ?? []).Where(zone => zone.Enter == ZoneEntries.Nobody
                || (zone.Enter == ZoneEntries.Team && zone.Team.Length > 0 && !Same(zone.Team))).Select(zone => zone.Area.Ground()),
        ];
    }

    /// <summary>Where each capturing team places a wool: on the built monuments, or on the stated ones.</summary>
    public IReadOnlyList<MonumentIntent> MonumentsOf(WoolIntent wool)
    {
        if (_log is null || PadIn(wool.Stamp) is null)
            return [.. wool.Monuments.Select(monument => monument.Placed
                ? monument with { Location = StoodAt(monument.Location, monument.Height) } : monument)];
        var built = new List<MonumentIntent>();
        foreach (var team in Capturers(wool))
        {
            var cells = Intent.Spawns.Where(spawn => spawn.Team == team).Reverse().Select(spawn => CellOf(spawn, wool)).OfType<Pt>().ToList();
            var stated = wool.Monuments.FirstOrDefault(monument => monument.Team == team && monument.Placed);
            if (cells.Count > 0)
                built.Add(new MonumentIntent
                {
                    Team = team,
                    Location = cells.FirstOrDefault(cell => stated is not null && SameColumn(cell, stated.Location), cells[0]),
                });
        }
        return built;
    }

    private static bool SameColumn(Pt left, Pt right) => Column.Holding(left.X, left.Z) == Column.Holding(right.X, right.Z);

    /// <summary>The wools <paramref name="team"/> captures, in the order its spawn seats their monuments.</summary>
    public IReadOnlyList<WoolIntent> CapturedBy(string team) => [.. (Intent.Wools ?? []).Where(wool => Capturers(wool).Contains(team))];

    /// <summary>Where the observers spawn, or null where the intent states no observer.</summary>
    public ObserverIntent? Observer
    {
        get
        {
            if (Intent.Observer is not { } stated || _log?.Pieces.FirstOrDefault(piece => piece.Id.Kind == PieceKinds.Observer) is not { } stand
                || _log.LaidBox(stand.Id, StampParts.Floor) is not { } floor) return Intent.Observer;
            var (x, z) = stand.Placement.Frame.Origin;
            return stated with { X = x, Z = z, Height = new Height.Absolute(floor.MaxY), Turn = ObserverFacing().Turn ?? stated.Turn };
        }
    }

    /// <summary>The observer where <paramref name="piece"/> is its stand, else null.</summary>
    public ObserverIntent? ObserverOf(PieceId? piece) => piece?.Kind == PieceKinds.Observer ? Observer : null;

    /// <summary>The sides of the observer pad that carry signs, and the turn replacing the stated one.</summary>
    public (IReadOnlyList<Side> Sides, double? Turn) ObserverFacing()
    {
        var stated = Intent.Observer ?? new ObserverIntent();
        if (stated.SignHolders is not null) return ([], null);
        var (x, z) = ObjectiveFootprint.AnchorCell(stated.Point);
        return ObserverSides.Of(x, z, stated.Turn, Fold, [.. Intent.Spawns.Select(spawn => (spawn.Team, PointOf(spawn).X, PointOf(spawn).Z))]);
    }

    private BlockCuboid? PadIn(PieceId room) => _log?.ChildrenOf(room.For(PieceKinds.House)).Select(piece => PadOf(piece.Id)).FirstOrDefault(pad => pad is not null);

    private Pt? OwnPointIn(PieceId room) => _log?.ChildrenOf(room.For(PieceKinds.House))
        .FirstOrDefault(piece => piece.Settings is IOwnForm { OwnForm: true } && PadOf(piece.Id) is not null) is { Placement: { Height: Height.Absolute course } placed }
        ? new Pt(placed.Frame.Origin.Centre[0], course.Y, placed.Frame.Origin.Centre[1]) : null;

    private BlockCuboid? PadOf(PieceId piece) => _log?.LaidBox(piece, StampParts.Pad);

    private IReadOnlyList<RegionRing> ProtectionOf(IReadOnlyList<RegionRing> stated, Pt marker, PieceId piece)
    {
        if (stated.Count > 0 || PadIn(piece) is null) return stated;
        return [(Rectangle)RoomFrames.Default(marker.X, marker.Z)];
    }

    private IReadOnlyList<string> Capturers(WoolIntent wool) => wool.Monuments.Count > 0
        ? [.. wool.Monuments.Select(monument => monument.Team)]
        : [.. (Intent.Teams ?? []).Select(team => team.Id).Where(team => team != wool.Owner)];

    private Pt? CellOf(SpawnIntent spawn, WoolIntent wool)
    {
        var index = CapturedBy(spawn.Team).Select(captured => captured.Stamp).ToList().IndexOf(wool.Stamp);
        var monument = new PieceId(PieceKinds.WoolMonument, $"{spawn.Stamp.Unit}:{index}", spawn.Stamp.Image);
        return index >= 0 && _log!.LaidBox(monument, StampParts.Pedestal) is { } pedestal
            ? new Pt(pedestal.MinX, pedestal.MaxY, pedestal.MinZ) : null;
    }
}
