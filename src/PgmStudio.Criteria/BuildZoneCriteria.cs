using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Criteria;

/// <summary>The criteria a build zone is judged by over the built world and what the intent states.</summary>
public static class BuildZoneCriteria
{
    /// <summary>A zone piece lies over void somewhere: a zone wholly over ground lets nothing be built.</summary>
    public static readonly Criterion ZoneOverVoid = Criterion.Complaint("zoneOverVoid",
        "A zone piece lies over void somewhere: a zone wholly over ground lets nothing be built.", ThingKinds.BuildArea, "extent void");

    /// <summary>Two zone pieces never meet at a corner alone, which leaves no face to place a block against.</summary>
    public static readonly Criterion ZonesShareAFace = Criterion.Complaint("zonesShareAFace",
        "Two zone pieces never meet at a corner alone, which leaves no face to place a block against.", ThingKinds.BuildArea, null);

    /// <summary>Each end of the middle zone reaches the front's end, or lines up with a mid island's edge.</summary>
    public static readonly Criterion ZoneClosesFront = Criterion.Complaint("zoneClosesFront",
        "Each end of the middle zone reaches the front's end, or lines up with a mid island's edge.", ThingKinds.BuildArea, "extent front",
        new Limit(nameof(BuildZoneFit.IslandSlack), BuildZoneFit.IslandSlack, "blocks"));

    /// <summary>Coasts facing each other over the front's rows have a zone across the void between them.</summary>
    public static readonly Criterion CrossingHasZone = Criterion.Complaint("crossingHasZone",
        "Coasts facing each other over the front's rows have a zone across the void between them.", ThingKinds.BuildArea, "extent front",
        new Limit(nameof(BuildZoneFit.CrossingRows), BuildZoneFit.CrossingRows, "rows"));

    /// <summary>A player walks from some spawn to beside a zone piece without placing a block.</summary>
    public static readonly Criterion ZoneReachable = Criterion.Complaint("zoneReachable",
        "A player walks from some spawn to beside a zone piece without placing a block.", ThingKinds.BuildArea, "distance walked");

    /// <summary>A zone piece keeps void between itself and every spawn room, and a middle piece keeps clear of wool rooms.</summary>
    public static readonly Criterion ZoneOffObjectives = Criterion.Complaint("zoneOffObjectives",
        "A zone piece keeps void between itself and every spawn room, and a middle piece keeps clear of wool rooms.", ThingKinds.BuildArea, null, new Limit(nameof(WoolClearance), WoolClearance, "blocks"));

    /// <summary>No strip of void narrower than <see cref="BuildZoneGap.Reach"/> lies between a coast and a zone where nobody may build.</summary>
    public static readonly Criterion NoVoidSlit = Criterion.Complaint("noVoidSlit",
        "No strip of void narrower than the gap reach lies between a coast and a zone where nobody may build.", ThingKinds.BuildArea, "extent void",
        new Limit(nameof(BuildZoneGap.Reach), BuildZoneGap.Reach, "blocks"));

    /// <summary>A pit of void closed in by ground lies wholly inside the build zone or wholly outside it.</summary>
    public static readonly Criterion PitWhollyZoned = Criterion.Complaint("pitWhollyZoned",
        "A pit of void closed in by ground lies wholly inside the build zone or wholly outside it.", ThingKinds.BuildArea, "extent pits");

    /// <summary>How near a middle zone piece may come to a wool's room, in blocks.</summary>
    public const int WoolClearance = 10;

    /// <summary>Every build zone criterion.</summary>
    public static readonly IReadOnlyList<Criterion> All =
        [ZoneOverVoid, ZonesShareAFace, ZoneClosesFront, CrossingHasZone, ZoneReachable, ZoneOffObjectives, NoVoidSlit, PitWhollyZoned];

    /// <summary>Every build zone criterion judged on <paramref name="world"/>, with the front they read; nothing unless players build over void.</summary>
    /// <param name="world">The built blocks.</param>
    /// <param name="record">What laid each block.</param>
    /// <param name="statements">What the intent states.</param>
    /// <param name="onFoot">The ground walked placing no block, or null to leave zoneReachable unjudged.</param>
    public static (IReadOnlyList<Judgement> Judgements, ZoneFront.Reading? Front) Judge(
        VoxelWorld world, WorldProvenance record, ZoneStatements statements, WalkGround? onFoot = null)
    {
        var judgements = new List<Judgement>();
        if (!statements.OverVoid) return (judgements, null);
        var pieces = GridComponents.Label(statements.Zone);
        foreach (var piece in pieces)
        {
            var overVoid = piece.Count(cell => Extent.Void(world, record, cell.X, cell.Z, statements.Floor));
            judgements.Add(Zone(ZoneOverVoid, piece[0], overVoid > 0,
                $"{overVoid} of {piece.Count} columns over void"));
        }
        for (var first = 0; first < pieces.Count; first++)
            for (var second = first + 1; second < pieces.Count; second++)
                if (ShapeRelation.Of(Columns.Of(pieces[first].Select(column => (Column)column)), Columns.Of(pieces[second].Select(column => (Column)column))).Contact == ShapeContact.Corner)
                    judgements.Add(Zone(ZonesShareAFace, pieces[first][0], false,
                        $"meets the piece at {pieces[second][0].X},{pieces[second][0].Z} at a corner only"));

        if (onFoot is not null) judgements.AddRange(Reachable(pieces, statements, onFoot));
        judgements.AddRange(OffObjectives(pieces, statements, record));
        if (statements.Zone.Count > 0) judgements.Add(Slits(world, record, statements));
        judgements.AddRange(Pits(world, record, statements));

        var front = Extent.Front(world, record, statements.Zone, statements.First, statements.Second, statements.Floor);
        if (front is { Joined: true })
            judgements.Add(Zone(ZoneClosesFront, front.At(front.Zone.Min), true, "the halves are joined by ground"));
        if (front is { Joined: false })
        {
            judgements.Add(Closes(front));
            var offered = front.Crossings.Where(crossing => crossing.Rows.Max - crossing.Rows.Min >= BuildZoneFit.CrossingRows).ToList();
            judgements.Add(offered.Count == 0
                ? Zone(CrossingHasZone, front.At(front.Zone.Min), true, "no coasts face each other across open void")
                : Zone(CrossingHasZone, front.At(offered[0].Rows.Min), false, string.Join("; ", offered.Select(crossing =>
                    $"{crossing.Rows.Max - crossing.Rows.Min} rows {BuildZoneFit.Where(front, crossing.Rows)} face across {crossing.Gap} blocks"))));
        }
        return (judgements, front);
    }

    private static IEnumerable<Judgement> Reachable(
        IReadOnlyList<List<(int X, int Z)>> pieces, ZoneStatements statements, WalkGround onFoot)
    {
        var walked = OnFoot.FromSpawns(statements.Spawns ?? [], onFoot);
        var reached = new HashSet<(int X, int Z)>(walked.Select(place => place.Cell));
        foreach (var piece in pieces)
        {
            var beside = piece.Where(cell => reached.Contains(cell) || Cells.N4(cell).Any(reached.Contains)).Take(1).ToList();
            yield return Zone(ZoneReachable, piece[0], beside.Count > 0, beside.Count > 0
                ? $"a player walks from a spawn to beside it at {beside[0].X},{beside[0].Z}"
                : walked.Count == 0 ? "no spawn has ground to stand on" : "no spawn reaches it on foot without placing a block");
        }
    }

    private static IEnumerable<Judgement> Pits(VoxelWorld world, WorldProvenance record, ZoneStatements statements)
    {
        foreach (var pit in Extent.Pits(world, record, statements.Floor))
        {
            var zoned = pit.Count(statements.Zone.Contains);
            yield return Zone(PitWhollyZoned, pit[0], zoned == 0 || zoned == pit.Count,
                $"{zoned} of the pit's {pit.Count} columns in the build zone");
        }
    }

    private static Judgement Slits(VoxelWorld world, WorldProvenance record, ZoneStatements statements)
    {
        bool Occupied((int X, int Z) cell) => !Extent.Void(world, record, cell.X, cell.Z, statements.Floor);
        var gaps = BuildZoneGap.Patches(Extent.GridOf(world, record, statements.Zone, statements.Floor), Occupied);
        if (gaps.Count == 0) return Zone(NoVoidSlit, statements.Zone.Min(), true, "every coast beside a zone reaches it");
        return Zone(NoVoidSlit, (gaps[0].MinX, gaps[0].MinZ), false, string.Join("; ", gaps.Select(gap =>
            $"void up to {gap.Width} blocks wide at x {gap.MinX} to {gap.MaxX}, z {gap.MinZ} to {gap.MaxZ}")));
    }

    private static IEnumerable<Judgement> OffObjectives(IReadOnlyList<List<(int X, int Z)>> pieces, ZoneStatements statements, WorldProvenance record)
    {
        var spawnRooms = Rooms(record, ThingKinds.Spawn);
        var woolRooms = Rooms(record, ThingKinds.WoolRoom);
        foreach (var piece in pieces)
        {
            var columns = Columns.Of(piece.Select(column => (Column)column));
            var touching = spawnRooms.Where(room => ShapeRelation.Of(columns, room).Gap == 0).ToList();
            var middle = Straddles(piece, statements);
            var near = middle
                ? woolRooms.Select(room => ShapeRelation.Of(columns, room)).Where(relation => relation.NearerThan(WoolClearance)).ToList()
                : [];
            var says = new List<string>();
            if (touching.Count > 0) says.Add($"touches {touching.Count} spawn room{(touching.Count == 1 ? "" : "s")} with no void between");
            if (near.Count > 0) says.Add($"comes {near.Min(relation => relation.Gap)} blocks from a wool room, less than {WoolClearance}");
            yield return Zone(ZoneOffObjectives, piece[0], says.Count == 0,
                says.Count == 0 ? middle ? "clear of every spawn room and wool room" : "clear of every spawn room" : string.Join("; ", says));
        }
    }

    private static List<Columns> Rooms(WorldProvenance record, string kind) =>
        [.. Subject.Things(record, kind).Select(room => Columns.Of(record.BlocksOf(room).Keys.Select(column => (Column)column)))];

    private static bool Straddles(IReadOnlyList<(int X, int Z)> piece, ZoneStatements statements)
    {
        if (statements.First.Count == 0 || statements.Second.Count == 0) return false;
        double Nearest(IReadOnlyList<(double X, double Z)> things, (int X, int Z) cell) =>
            new Column(cell.X, cell.Z).Centre is var centre ? things.Min(thing => Math.Pow(centre[0] - thing.X, 2) + Math.Pow(centre[1] - thing.Z, 2)) : 0;
        var sides = piece.Select(cell => Math.Sign(Nearest(statements.First, cell) - Nearest(statements.Second, cell))).ToHashSet();
        return sides.Contains(-1) && sides.Contains(1);
    }

    private static Judgement Closes(ZoneFront.Reading front)
    {
        var allowed = BuildZoneFit.EndAllowance(front);
        bool OnIsland(int end) => end <= BuildZoneFit.IslandSlack && end >= -BuildZoneFit.IslandSlack;
        var lowShort = front.Ends.Low > allowed && !(front.IslandEnds is { } low && OnIsland(low.Low));
        var highShort = front.Ends.High > allowed && !(front.IslandEnds is { } high && OnIsland(high.High));
        var says = $"zone {BuildZoneFit.Where(front, front.Zone)} on a front {BuildZoneFit.Where(front, front.Front)}, "
                   + $"ends inset {front.Ends.Low} and {front.Ends.High}"
                   + (front.Island is { } island ? $", mid island {BuildZoneFit.Where(front, island)}" : "");
        return Zone(ZoneClosesFront, front.At(lowShort || !highShort ? front.Zone.Min : front.Zone.Max - 1),
            !lowShort && !highShort, says);
    }

    private static Judgement Zone(Criterion criterion, (int X, int Z) at, bool met, string says) =>
        criterion.Judged("map", met, [(at.X, 0, at.Z)], says);
}
