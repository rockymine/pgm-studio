using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Criteria;

/// <summary>One build zone criterion judged at one place: a zone piece, or the middle zone against the front.</summary>
/// <param name="Criterion">The criterion's name.</param>
/// <param name="At">The column it was judged at.</param>
/// <param name="Met">Whether the zone meets it there.</param>
/// <param name="Says">What was measured, in words.</param>
public sealed record ZoneJudgement(string Criterion, (int X, int Z) At, bool Met, string Says);

/// <summary>The criteria a build zone is judged by over the built world and what the intent states.</summary>
public static class BuildZoneCriteria
{
    /// <summary>A zone piece lies over void somewhere: a zone wholly over ground lets nothing be built.</summary>
    public const string ZoneOverVoid = "zoneOverVoid";

    /// <summary>Two zone pieces never meet at a corner alone, which leaves no face to place a block against.</summary>
    public const string ZonesShareAFace = "zonesShareAFace";

    /// <summary>Each end of the middle zone reaches the front's end, or lines up with a mid island's edge.</summary>
    public const string ZoneClosesFront = "zoneClosesFront";

    /// <summary>Coasts facing each other over the front's rows have a zone across the void between them.</summary>
    public const string CrossingHasZone = "crossingHasZone";

    /// <summary>A player walks from some spawn to beside a zone piece without placing a block.</summary>
    public const string ZoneReachable = "zoneReachable";

    /// <summary>A zone piece keeps void between itself and every spawn room, and a middle piece keeps clear of wool rooms.</summary>
    public const string ZoneOffObjectives = "zoneOffObjectives";

    /// <summary>No strip of void narrower than <see cref="BuildZoneGap.Reach"/> lies between a coast and a zone where nobody may build.</summary>
    public const string NoVoidSlit = "noVoidSlit";

    /// <summary>A pit of void closed in by ground lies wholly inside the build zone or wholly outside it.</summary>
    public const string PitWhollyZoned = "pitWhollyZoned";

    /// <summary>How near a middle zone piece may come to a wool's room, in blocks.</summary>
    public const int WoolClearance = 10;

    /// <summary>Every build zone criterion.</summary>
    public static readonly IReadOnlyList<string> All =
        [ZoneOverVoid, ZonesShareAFace, ZoneClosesFront, CrossingHasZone, ZoneReachable, ZoneOffObjectives, NoVoidSlit, PitWhollyZoned];

    /// <summary>Every build zone criterion judged on <paramref name="world"/>, with the front they read; nothing unless players build over void.</summary>
    /// <param name="world">The built blocks.</param>
    /// <param name="statements">What the intent states.</param>
    /// <param name="onFoot">The ground walked placing no block, or null to leave zoneReachable unjudged.</param>
    public static (IReadOnlyList<ZoneJudgement> Judgements, ZoneFront.Reading? Front) Judge(
        VoxelWorld world, ZoneStatements statements, WalkGround? onFoot = null)
    {
        var judgements = new List<ZoneJudgement>();
        if (!statements.OverVoid) return (judgements, null);
        var pieces = GridComponents.Label(statements.Zone);
        foreach (var piece in pieces)
        {
            var overVoid = piece.Count(cell => world.GetBlock(cell.X, 0, cell.Z).Id == Blocks.Air);
            judgements.Add(new ZoneJudgement(ZoneOverVoid, piece[0], overVoid > 0,
                $"{overVoid} of {piece.Count} columns over void"));
        }
        for (var first = 0; first < pieces.Count; first++)
            for (var second = first + 1; second < pieces.Count; second++)
                if (ShapeRelation.Of(Columns.Of(pieces[first]), Columns.Of(pieces[second])).Contact == ShapeContact.Corner)
                    judgements.Add(new ZoneJudgement(ZonesShareAFace, pieces[first][0], false,
                        $"meets the piece at {pieces[second][0].X},{pieces[second][0].Z} at a corner only"));

        if (onFoot is not null) judgements.AddRange(Reachable(pieces, statements, onFoot));
        judgements.AddRange(OffObjectives(pieces, statements));
        if (statements.Zone.Count > 0) judgements.Add(Slits(world, statements));
        judgements.AddRange(Pits(world, statements));

        var front = Extent.Front(world, statements.Zone, statements.First, statements.Second);
        if (front is { Joined: true })
            judgements.Add(new ZoneJudgement(ZoneClosesFront, front.At(front.Zone.Min), true, "the halves are joined by ground"));
        if (front is { Joined: false })
        {
            judgements.Add(Closes(front));
            var offered = front.Crossings.Where(crossing => crossing.Rows.Max - crossing.Rows.Min >= BuildZoneFit.CrossingRows).ToList();
            judgements.Add(offered.Count == 0
                ? new ZoneJudgement(CrossingHasZone, front.At(front.Zone.Min), true, "no coasts face each other across open void")
                : new ZoneJudgement(CrossingHasZone, front.At(offered[0].Rows.Min), false, string.Join("; ", offered.Select(crossing =>
                    $"{crossing.Rows.Max - crossing.Rows.Min} rows {BuildZoneFit.Where(front, crossing.Rows)} face across {crossing.Gap} blocks"))));
        }
        return (judgements, front);
    }

    private static IEnumerable<ZoneJudgement> Reachable(
        IReadOnlyList<List<(int X, int Z)>> pieces, ZoneStatements statements, WalkGround onFoot)
    {
        var walked = OnFoot.FromSpawns(statements.Spawns ?? [], onFoot);
        var reached = new HashSet<(int X, int Z)>(walked.Select(place => place.Cell));
        foreach (var piece in pieces)
        {
            var beside = piece.Where(cell => reached.Contains(cell) || Cells.N4(cell).Any(reached.Contains)).Take(1).ToList();
            yield return new ZoneJudgement(ZoneReachable, piece[0], beside.Count > 0, beside.Count > 0
                ? $"a player walks from a spawn to beside it at {beside[0].X},{beside[0].Z}"
                : walked.Count == 0 ? "no spawn has ground to stand on" : "no spawn reaches it on foot without placing a block");
        }
    }

    private static IEnumerable<ZoneJudgement> Pits(VoxelWorld world, ZoneStatements statements)
    {
        foreach (var pit in Extent.Pits(world))
        {
            var zoned = pit.Count(statements.Zone.Contains);
            yield return new ZoneJudgement(PitWhollyZoned, pit[0], zoned == 0 || zoned == pit.Count,
                $"{zoned} of the pit's {pit.Count} columns in the build zone");
        }
    }

    private static ZoneJudgement Slits(VoxelWorld world, ZoneStatements statements)
    {
        bool Occupied((int X, int Z) cell) =>
            Enumerable.Range(0, Walk.WorldHeight).Any(y => world.GetBlock(cell.X, y, cell.Z).Id != Blocks.Air);
        var gaps = BuildZoneGap.Patches(Extent.GridOf(world, statements.Zone), Occupied);
        if (gaps.Count == 0) return new ZoneJudgement(NoVoidSlit, statements.Zone.Min(), true, "every coast beside a zone reaches it");
        return new ZoneJudgement(NoVoidSlit, (gaps[0].MinX, gaps[0].MinZ), false, string.Join("; ", gaps.Select(gap =>
            $"void up to {gap.Width} blocks wide at x {gap.MinX} to {gap.MaxX}, z {gap.MinZ} to {gap.MaxZ}")));
    }

    private static IEnumerable<ZoneJudgement> OffObjectives(IReadOnlyList<List<(int X, int Z)>> pieces, ZoneStatements statements)
    {
        foreach (var piece in pieces)
        {
            var columns = Columns.Of(piece);
            var touching = (statements.SpawnRooms ?? []).Where(room => ShapeRelation.Of(columns, room).Gap == 0).ToList();
            var middle = Straddles(piece, statements);
            var near = middle
                ? (statements.WoolRooms ?? []).Select(room => ShapeRelation.Of(columns, room)).Where(relation => relation.NearerThan(WoolClearance)).ToList()
                : [];
            var says = new List<string>();
            if (touching.Count > 0) says.Add($"touches {touching.Count} spawn room{(touching.Count == 1 ? "" : "s")} with no void between");
            if (near.Count > 0) says.Add($"comes {near.Min(relation => relation.Gap)} blocks from a wool room, less than {WoolClearance}");
            yield return new ZoneJudgement(ZoneOffObjectives, piece[0], says.Count == 0,
                says.Count == 0 ? middle ? "clear of every spawn room and wool room" : "clear of every spawn room" : string.Join("; ", says));
        }
    }

    private static bool Straddles(IReadOnlyList<(int X, int Z)> piece, ZoneStatements statements)
    {
        if (statements.First.Count == 0 || statements.Second.Count == 0) return false;
        double Nearest(IReadOnlyList<(double X, double Z)> things, (int X, int Z) cell) =>
            things.Min(thing => Math.Pow(cell.X + 0.5 - thing.X, 2) + Math.Pow(cell.Z + 0.5 - thing.Z, 2));
        var sides = piece.Select(cell => Math.Sign(Nearest(statements.First, cell) - Nearest(statements.Second, cell))).ToHashSet();
        return sides.Contains(-1) && sides.Contains(1);
    }

    private static ZoneJudgement Closes(ZoneFront.Reading front)
    {
        var allowed = BuildZoneFit.EndAllowance(front);
        bool OnIsland(int end) => end <= BuildZoneFit.IslandSlack && end >= -BuildZoneFit.IslandSlack;
        var lowShort = front.Ends.Low > allowed && !(front.IslandEnds is { } low && OnIsland(low.Low));
        var highShort = front.Ends.High > allowed && !(front.IslandEnds is { } high && OnIsland(high.High));
        var says = $"zone {BuildZoneFit.Where(front, front.Zone)} on a front {BuildZoneFit.Where(front, front.Front)}, "
                   + $"ends inset {front.Ends.Low} and {front.Ends.High}"
                   + (front.Island is { } island ? $", mid island {BuildZoneFit.Where(front, island)}" : "");
        return new ZoneJudgement(ZoneClosesFront, front.At(lowShort || !highShort ? front.Zone.Min : front.Zone.Max - 1),
            !lowShort && !highShort, says);
    }
}
