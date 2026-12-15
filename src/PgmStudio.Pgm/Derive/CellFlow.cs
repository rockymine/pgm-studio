using PgmStudio.Minecraft.Movement;
using System.Text;
using PgmStudio.Geom;
using PgmStudio.Pgm.Boards;

namespace PgmStudio.Pgm.Derive;

/// <summary>One side's reading of one objective: how far it is for them, how many ways they have, and where
/// each choice is made. <b>A fork belongs to a demand set</b> — the same hole answers differently to a side
/// walking in and a side walking back out with the wool, because those are different choices over one piece
/// of ground.</summary>
/// <param name="Demand">Who is walking and why — one of <see cref="CellFlow.Attacking"/>,
/// <see cref="CellFlow.Defending"/>, <see cref="CellFlow.Chasing"/>, <see cref="CellFlow.Returning"/>.</param>
/// <param name="Distance">How far it is for them, in blocks.</param>
/// <param name="Ways">Distinct routes, kept when the piece sequence differs.</param>
/// <param name="Forks">Their decisions, one per door, ordered as the walk meets them.</param>
public sealed record Approach(string Demand, int Distance, int Ways, IReadOnlyList<RouteFork> Forks);

/// <summary>How one objective is come at, and by whom. Distances are blocks.</summary>
/// <param name="Goal">The objective this leg is come at — the id the plan names it by.</param>
/// <param name="Approaches">One per demand set, each on the ground that side actually walks.</param>
/// <param name="SharedRoad">True when the defender's own shortest walk runs through the attackers' last
/// merge, so both sides come up the same road; false when going round it is shorter, which is a defence
/// arriving from behind the objective.</param>
/// <param name="Split">Where the attackers' routes part for the <b>last</b> time, or null where they never
/// do — the choice still open when they arrive.</param>
/// <param name="Fuse">Where that last choice comes back together, or null where there is none.</param>
/// <param name="SplitWidth">How wide the ground is at the split, in blocks.</param>
/// <param name="FuseWidth">How wide it is at the merge — the frontage a defender has to hold.</param>
/// <param name="MergeToGoal">Blocks from that merge to the objective: how far in the last shared stretch runs.</param>
/// <param name="MergeDetour">What bypassing the merge saves the defender. Zero is a shared road.</param>
/// <param name="Interference">How much of the ground a defence crosses to reach this objective is ground the
/// attack is already on — the share of the defender's corridor the attacker's also covers. A board whose two
/// ways collide everywhere offers the attack no approach that misses the reinforcement lane, whatever its
/// route count says; one where the share falls is a board on which going round buys something.</param>
public sealed record FlowLeg(
    string Goal,
    IReadOnlyList<Approach> Approaches,
    (int X, int Z)? Split, (int X, int Z)? Fuse,
    int SplitWidth, int FuseWidth, int MergeToGoal,
    bool SharedRoad, int MergeDetour, double Interference)
{
    /// <summary>One side's reading, or null where this board gives them none.</summary>
    public Approach? Of(string demand) => Approaches.FirstOrDefault(one => one.Demand == demand);

    /// <summary>The attacker's walk from their own spawn.</summary>
    public int Attack => Of(CellFlow.Attacking)?.Distance ?? 0;

    /// <summary>The defender's walk from theirs — the same goal, from the other side, ending at the door of
    /// the room they defend because they may not enter it.</summary>
    public int Defend => Of(CellFlow.Defending)?.Distance ?? 0;

    /// <summary>The same walk from the nearest crossing instead: a player already at the frontline who sees
    /// the attack and turns is defending too, and starts from somewhere a respawn never does.</summary>
    public int Chase => Of(CellFlow.Chasing)?.Distance ?? 0;

    /// <summary>Distinct routes in, kept when the piece sequence differs.</summary>
    public int Ways => Of(CellFlow.Attacking)?.Ways ?? 0;

    /// <summary>How far the defender travels against how far the attacker does. The corpus reads match length
    /// off this before anything else geometric: under a quarter runs a median 7.6 minutes against 3.9 over
    /// 0.6 (`match-flow.md` §6.10).</summary>
    public double DefenderRatio => Attack <= 0 ? 0 : Defend / (double)Attack;
}

/// <summary>One stretch of ground no journey reaches, in blocks.</summary>
public sealed record DeadPlace(int Area, int CentroidX, int CentroidZ, IReadOnlyList<string> Pieces);

/// <summary>
/// What a board asks of the two sides, read off the plan before anything is built — and the account that
/// explains a coverage render rather than leaving a reader to infer it from red rectangles.
///
/// <para>Routes are <b>a capture board's question</b>. A wool is carried back, so the same ground is walked
/// out and in and the two sides meet somewhere definite; that is what a split, a merge and a defender's
/// relation to them describe. A destroy board has no carry and its own account, so this reports its dead
/// ground and stays quiet about flow rather than inventing a reading for it.</para>
/// </summary>
public static class CellFlow
{
    /// <summary>How far off its own ground a crossing seat may sit and still be somewhere a player of that
    /// side was standing — the width of the crossing itself, in blocks.</summary>
    public const int SnapToOwnBlocks = 20;

    /// <summary>How far a waypoint may stand from the walkable ground and still be read at the nearest of it, in
    /// blocks.</summary>
    public const int WaypointSnapBlocks = 20;

    /// <summary>How far round a waypoint its ground counts as used whatever the corridors do, in blocks: the
    /// ground a player stands on there.</summary>
    public const int WaypointReachBlocks = 10;

    /// <summary>Walking in to take the objective, from the attacker's own spawn.</summary>
    public const string Attacking = "attack";

    /// <summary>Walking to hold it, from the defender's spawn — a respawn turning round.</summary>
    public const string Defending = "defend";

    /// <summary>The same, from the crossing a player was already standing at.</summary>
    public const string Chasing = "chase";

    /// <summary>Carrying the wool home, which is its own journey rather than the attack reversed: the same
    /// hole is a different choice with the wool in hand and the other side behind.</summary>
    public const string Returning = "back-run";

    /// <summary>Under this, a split or a merge is a doorway rather than a place: everyone arrives at one
    /// point and the fight has no room. Stated in blocks across the narrower axis.</summary>
    public const int TightPassage = 8;

    /// <summary>How far apart the two sides' walks may be and still count as ground they arrive at together,
    /// in blocks: two five-block cells, an octile diagonal and a little, so the meeting line stays connected
    /// across a diagonal run.</summary>
    public const int MeetingSlackBlocks = 10;

    /// <summary>A meeting stretch shorter than this many blocks is the line clipping a corner rather than a way
    /// across.</summary>
    public const int CrossingFloorBlocks = 10;

    /// <summary>A length in blocks as the fewest whole cells of <paramref name="cell"/> blocks that cover it.</summary>
    internal static int CellsFor(int blocks, int cell) => (blocks + cell - 1) / cell;

    /// <summary>Dead stretches smaller than this are slivers between corridors, not places — counted, in
    /// <see cref="Result.UnnamedDeadPlaces"/>, but not named.</summary>
    public const int PlaceFloor = 100;

    public sealed record Result(
        string Gamemode, IReadOnlyList<FlowLeg> Legs,
        int GroundBlocks, int DeadBlocks, IReadOnlyList<DeadPlace> DeadPlaces, int UnnamedDeadPlaces, int Cell)
    {
        public double DeadShare => GroundBlocks <= 0 ? 0 : DeadBlocks / (double)GroundBlocks;

        /// <summary>The board's collision, over its objectives: how much of a defence's ground the attack is
        /// already on, averaged across the legs. A board with no leg has no two routes to lay over each
        /// other and reads zero.</summary>
        public double Interference => Legs.Count == 0 ? 0 : Legs.Average(leg => leg.Interference);
    }

    /// <summary>The flow over <paramref name="nav"/>, the board's structure derived by <paramref name="board"/>
    /// where a leg asks which holes a defence may round.</summary>
    public static Result Read(CellNav nav, Func<BoardStructure> board)
    {
        var cell = nav.Cell;
        var goals = nav.Waypoints().Where(w => w.Kind is "wool" or "destroyable" or "core").ToList();
        var gamemode = goals.Count == 0 ? "none"
            : goals.Any(g => g.Kind == "wool") ? "ctw" : "destroy";

        // The ground the match uses, on the coverage read's own rule: every waypoint pair claims a corridor.
        var waypoints = nav.Waypoints().Select(w => nav.Snap(w.Cell, CellsFor(WaypointSnapBlocks, cell))).Where(c => c is not null)
            .Select(c => c!.Value).Distinct().ToList();
        var ground = nav.Walkable();
        var used = new HashSet<(int X, int Z)>();
        var stands = waypoints.Select(waypoint => ground.Stand(waypoint)).ToList();
        var fields = stands.Select(stand => stand is { } place ? Walk.Field(place, ground) : null).ToList();
        for (var i = 0; i < waypoints.Count; i++)
            for (var j = i + 1; j < waypoints.Count; j++)
            {
                if (fields[i] is not { } outward || fields[j] is not { } homeward) continue;
                used.UnionWith(Walk.Corridor(outward, homeward, stands[j]!.Value, Walk.Detour).Select(place => place.Cell));
            }
        var reach = WaypointReachBlocks / cell;
        foreach (var w in waypoints)
            for (var dz = -reach; dz <= reach; dz++)
                for (var dx = -reach; dx <= reach; dx++)
                    if (nav.Navigable.Contains((w.X + dx, w.Z + dz))) used.Add((w.X + dx, w.Z + dz));

        var dead = nav.Ground.Where(c => !used.Contains(c)).ToHashSet();
        // The floor is stated in blocks and the stretches are found in cells, so it crosses over by the area
        // one cell covers; the ceiling keeps exactly the stretches worth PlaceFloor blocks.
        var perCell = cell * cell;
        var (stretches, unnamed) = Cells.Stretches(dead, (PlaceFloor + perCell - 1) / perCell);
        var places = stretches.Select(stretch => new DeadPlace(
            stretch.Area * perCell,
            stretch.CentroidX * cell,
            stretch.CentroidZ * cell,
            // named by how much of the stretch each piece is, so the first one read is the one to act on
            [.. stretch.Cells.Select(c => CellNav.BaseId(nav.PieceAt.GetValueOrDefault(c, "—")))
                .Where(n => n != "—")
                .GroupBy(n => n).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => $"{g.Key} ({g.Count() * perCell})")])).ToList();

        var legs = gamemode == "ctw" ? Legs(nav, board, cell) : [];
        return new Result(gamemode, legs, nav.Ground.Count * perCell, dead.Count * perCell,
            places, unnamed, cell);
    }

    /// <summary>How far it is between two cells at the plan fidelity, in blocks — zero where either end is
    /// off the board or nothing joins them.</summary>
    private static int Reach(WalkGround ground, (int X, int Z) from, (int X, int Z) to)
        => ground.Stand(from) is { } start && ground.Stand(to) is { } goal
            ? Walk.Between(start, goal, ground)?.Cost.Distance ?? 0
            : 0;

    /// <summary>The same distance for a side that may not stand where it is going. A team cannot enter the
    /// wool room it defends (<c>docs/pgm/filter-patterns.md</c> §1.2), so a defence's walk ends at the room's
    /// <b>doorstep</b> — the nearest cell of its own ground touching the room — and that is the number the
    /// side is read at. Where the objective is not barred this is <see cref="Reach"/>.</summary>
    private static int ReachDoorstep(CellNav nav, WalkGround theirs, (int X, int Z) from, (int X, int Z) to)
        => Doorstep(nav, theirs, from, to) is { } door ? Reach(theirs, from, door) : 0;

    /// <summary>The cell a side's walk to <paramref name="to"/> actually ends on: the objective itself where
    /// they may stand there, and otherwise the nearest cell of their own ground touching the room it sits in.
    /// Null where they can reach neither.</summary>
    private static (int X, int Z)? Doorstep(CellNav nav, WalkGround theirs,
        (int X, int Z) from, (int X, int Z) to)
    {
        if (theirs.Stand(from) is not { } start) return null;
        if (theirs.Stand(to) is not null) return to;

        var room = nav.PieceAt.GetValueOrDefault(to, "");
        var nearest = Walk.Field(start, theirs)
            .Where(place => Cells.N4(place.Key.Cell)
                .Any(side => nav.PieceAt.GetValueOrDefault(side, "") == room))
            .OrderBy(place => place.Value.Distance)
            .Select(place => (place.Key.Cell.X, place.Key.Cell.Z))
            .ToList();
        return nearest.Count > 0 ? nearest[0] : null;
    }

    /// <summary>The ground a defence rotates on: its own, less the neutral crossing. Bridging the middle to
    /// come round behind its own hole is not a rotation, so a hole the crossing forms is not a door of
    /// theirs — which is the same answer the deriver's <c>frontline</c> and <c>middle</c> classes give.</summary>
    private static WalkGround Homeward(CellNav nav, BoardStructure board, int team)
    {
        var theirs = nav.For(team);
        var crossing = theirs.Footprint
            .Where(cell => !nav.PieceAt.ContainsKey(cell)
                && board.BuildKindOf.GetValueOrDefault(cell, "") is "front-front" or "neutral-neutral")
            .ToHashSet();
        return crossing.Count == 0 ? theirs
            : theirs.Narrowed(theirs.Footprint.Where(cell => !crossing.Contains(cell)).ToHashSet());
    }

    private static List<FlowLeg> Legs(CellNav nav, Func<BoardStructure> derive, int cell)
    {
        // The deriver already classifies every enclosed void by what its boundary touches, which is what says
        // whether a hole is one a defence may round or one the crossing forms.
        var board = derive();
        var legs = new List<FlowLeg>();
        var attacker = nav.Waypoints().FirstOrDefault(w => w.Kind == "spawn" && w.K == 0);
        var defender = nav.Waypoints().FirstOrDefault(w => w.Kind == "spawn" && w.K == 1);
        if (attacker is null || defender is null) return legs;
        var snap = CellsFor(WaypointSnapBlocks, cell);
        if (nav.Snap(attacker.Cell, snap) is not { } from || nav.Snap(defender.Cell, snap) is not { } den) return legs;
        var ground = nav.Walkable();

        // The seats the two sides meet on — the origins a chase starts from, derived once for the board.
        var crossings = Walk.Crossings(
            [.. ground.Stand(from) is { } one ? new[] { one } : []],
            [.. ground.Stand(den) is { } other ? new[] { other } : []],
            ground, MeetingSlackBlocks, CellsFor(CrossingFloorBlocks, cell));

        foreach (var goal in nav.Waypoints().Where(w => w.Kind == "wool" && w.K == 1))
        {
            if (nav.Snap(goal.Cell, snap) is not { } to) continue;
            var theirs = nav.For(defender.K);
            var ours = nav.For(attacker.K);

            // Each side reads the same objective over the ground it walks. The attack and the run home cross
            // to take and to carry; a rotation stays home and does not bridge the crossing to do it.
            var approaches = new List<Approach>();
            var attacking = CellRoutes.Read(nav, from, to, attacker.K);
            if (attacking.Shortest is not { } attack) continue;
            approaches.Add(new Approach(Attacking, attack, attacking.Options.Count, attacking.Forks));

            var home = Doorstep(nav, ours, to, from);
            if (home is { } den2 && CellRoutes.Read(nav, to, den2, attacker.K) is { Shortest: { } back } run)
                approaches.Add(new Approach(Returning, back, run.Options.Count, run.Forks));

            // A defence ends at the door of the room it defends, so that is what its route read walks to.
            var homeward = Homeward(nav, board, defender.K);
            var door = Doorstep(nav, homeward, den, to);
            if (door is { } stop0
                && CellRoutes.Read(nav, den, stop0, defender.K, homeward) is { Shortest: { } held } rotation)
                approaches.Add(new Approach(Defending, held, rotation.Options.Count, rotation.Forks));

            // A defence is not only somebody who just spawned: whoever was at the crossing when the attack
            // came is defending from there, which is a different origin to the same objective.
            // The seat itself is the crossing, which is not ground a rotation walks — so the chase starts at
            // the nearest cell of their own the player would already be standing on.
            var chase = crossings
                .Select(seat => Cells.SnapToWalkable(seat.Cell, homeward.Footprint, CellsFor(SnapToOwnBlocks, cell)))
                .Where(seat => seat is not null)
                .Select(seat => Doorstep(nav, homeward, seat!.Value, to) is { } stop
                    ? CellRoutes.Read(nav, seat.Value, stop, defender.K, homeward) : null)
                .Where(read => read?.Shortest is > 0)
                .OrderBy(read => read!.Shortest).FirstOrDefault();
            if (chase is { Shortest: { } turned })
                approaches.Add(new Approach(Chasing, turned, chase.Options.Count, chase.Forks));

            // The decision still open when the attack arrives is the one a defence has to hold, so the leg's
            // split and merge are the last fork's — the rest are named in full beside them.
            var last = attacking.Forks.Count == 0 ? null
                : attacking.Forks.MinBy(fork => Reach(ours, fork.Merge, to));
            var split = last?.Split;
            var fuse = last?.Merge;
            var defend = approaches.FirstOrDefault(one => one.Demand == Defending)?.Distance ?? 0;
            var viaMerge = fuse is { } meeting
                ? Reach(theirs, den, meeting) + ReachDoorstep(nav, theirs, meeting, to) : 0;
            var detour = fuse is null ? 0 : Math.Max(0, viaMerge - defend);

            // The two sides' ribbons laid over each other. Each is walked over the ground its own side has,
            // at the same detour tolerance the coverage read uses, and the attack starts where the attack
            // starts — the attacker's own spawn, which is where it starts in both game states.
            var collision = door is { } defended
                ? Overlap(Ribbon(ours, from, to), Ribbon(homeward, den, defended))
                : 0;

            legs.Add(new FlowLeg(
                $"{goal.Kind} at ({goal.X * cell}, {goal.Z * cell})",
                approaches,
                split, fuse,
                split is { } parting ? Width(nav, parting) * cell : 0,
                fuse is { } meeting2 ? Width(nav, meeting2) * cell : 0,
                fuse is { } shared ? Reach(ours, shared, to) : 0,
                fuse is not null && detour == 0, detour, collision));
        }
        return legs;
    }

    /// <summary>The cells a side's route can reach without spending more than <see cref="Walk.Detour"/>
    /// beyond the shortest — the ribbon rather than one geodesic, because a board offering a way round is
    /// walked on both sides of it. Empty where the side cannot stand at either end.</summary>
    private static HashSet<(int X, int Z)> Ribbon(WalkGround ground, (int X, int Z) from, (int X, int Z) to)
        => ground.Stand(from) is { } start && ground.Stand(to) is { } goal
            ? [.. Walk.Corridor(start, goal, ground, Walk.Detour).Select(place => place.Cell)]
            : [];

    /// <summary>The share of <paramref name="defence"/> that <paramref name="attack"/> also covers. A defence
    /// with no ground to cross reads zero, which is the honest answer for a ratio with no denominator.</summary>
    private static double Overlap(
        IReadOnlySet<(int X, int Z)> attack, IReadOnlyCollection<(int X, int Z)> defence)
        => defence.Count == 0 ? 0 : defence.Count(attack.Contains) / (double)defence.Count;

    /// <summary>How wide the ground is where a journey passes through it: the narrower of the cell's own
    /// horizontal and vertical run. A split or a merge is a place players meet, and one no wider than a
    /// doorway is a queue rather than a fight.</summary>
    private static int Width(CellNav nav, (int X, int Z) at) => Columns.Of(nav.Navigable).WidthAt(at);

    /// <summary>The account in prose: what the board asks of each side, and what that leaves unused. Written
    /// to be read before the picture, because a render says <em>where</em> ground is dead and only the flow
    /// says <em>why</em>.</summary>
    public static string Describe(Result flow)
    {
        var text = new StringBuilder();
        var cell = flow.Cell;

        if (flow.Gamemode == "none")
        {
            text.AppendLine("This plan states no objective, so there is no journey to read and nothing to call dead.");
            return text.ToString();
        }

        if (flow.Gamemode == "ctw")
        {
            text.AppendLine("HOW THIS BOARD IS COME AT");
            text.AppendLine();
            if (flow.Legs.Count == 0)
                text.AppendLine("  Both spawns and an enemy wool are needed to read a route, and this plan is missing one.");
            foreach (var leg in flow.Legs)
            {
                text.AppendLine($"  {leg.Goal}");
                text.AppendLine($"    The attacker walks {leg.Attack} blocks to it; the defender {leg.Defend}, "
                    + $"a ratio of {leg.DefenderRatio:F2}.");
                if (leg.Chase > 0)
                    text.AppendLine($"    A player already at the crossing is {leg.Chase} blocks from it — "
                        + (leg.Chase < leg.Defend
                            ? "nearer than a respawn, so the defence that matters is whoever was already out."
                            : "further than a respawn, so this objective is defended from the back rather than "
                              + "from the front."));
                text.AppendLine("      " + (leg.DefenderRatio <= 0.25
                    ? "A defence that close is on the objective long before the attack is, which is the shape of a long match."
                    : leg.DefenderRatio >= 0.6
                        ? "A defence with that far to come arrives about when the attack does, which is the shape of a short one."
                        : "Neither side is obviously first to it."));

                if (leg.Split is null || leg.Fuse is null)
                {
                    text.AppendLine("    One way in, end to end: nothing forks and nothing merges, so the whole "
                        + "approach is one road to hold.");
                }
                else
                {
                    text.AppendLine($"    {leg.Ways} ways in. The last choice is made at "
                        + $"({leg.Split.Value.X * cell}, {leg.Split.Value.Z * cell}) and closes at "
                        + $"({leg.Fuse.Value.X * cell}, {leg.Fuse.Value.Z * cell}), {leg.MergeToGoal} blocks "
                        + "short of the objective.");
                    text.AppendLine("      " + (leg.SharedRoad
                        ? "The defender's own walk runs through that merge, so both sides come up the same road. "
                          + "A defence has to be pushed forward to hold it, and the further forward the merge sits "
                          + "the more of the board it gives up to do so."
                        : $"Going round the merge saves the defender {leg.MergeDetour} blocks, so the defence arrives "
                          + "from behind the objective while the attack arrives at its front. Those are different "
                          + "ground and the objective is the easier for it."));
                    foreach (var (what, width, at) in new[]
                        { ("split", leg.SplitWidth, leg.Split.Value), ("merge", leg.FuseWidth, leg.Fuse.Value) })
                        if (width > 0 && width < TightPassage)
                            text.AppendLine($"      The {what} is {width} blocks across. Everyone meets at one point "
                                + $"and there is no room to fight over it — widen ({at.X * cell}, {at.Z * cell}) or move it.");
                }

                text.AppendLine($"    The attack covers {100 * leg.Interference:F0}% of the ground the defence "
                    + "crosses to get here. " + (leg.Interference >= 0.6
                        ? "The two sides are on the same ground almost the whole way, so however many ways in this "
                          + "board counts, none of them misses the reinforcement lane."
                        : leg.Interference <= 0.2
                            ? "The attack barely touches the defence's ground, so it can arrive without having "
                              + "spent the approach inside the lane reinforcements come down."
                            : "The two sides share some of the approach and not all of it."));

                // Every side's decisions, each on the ground that side walks: the same hole is a different
                // choice to a player carrying the wool out than to one walking in.
                foreach (var approach in leg.Approaches.Where(one => one.Forks.Count > 0))
                {
                    text.AppendLine($"    Walking {approach.Demand} — {approach.Distance} blocks, "
                        + $"{approach.Ways} way{(approach.Ways == 1 ? "" : "s")}, "
                        + $"{approach.Forks.Count} decision{(approach.Forks.Count == 1 ? "" : "s")}:");
                    foreach (var fork in approach.Forks)
                        text.AppendLine($"      round the {fork.Area}-cell hole at ({fork.At.X * cell}, "
                            + $"{fork.At.Z * cell}): choose at ({fork.Split.X * cell}, {fork.Split.Z * cell}), "
                            + $"live over {fork.Live} blocks, the other way {fork.Ratio:F2}× the shortest.");
                }
                foreach (var approach in leg.Approaches.Where(one => one.Forks.Count == 0))
                    text.AppendLine($"    Walking {approach.Demand} — {approach.Distance} blocks, one way, "
                        + "no choice to make.");
                text.AppendLine();
            }
        }
        else
        {
            text.AppendLine("HOW THIS BOARD IS COME AT");
            text.AppendLine();
            text.AppendLine("  A destroy board is not read for routes here. There is no wool to carry back, so the "
                + "two sides do not meet at a definite place the way a capture board's do, and a split and a merge "
                + "would not mean what they mean there. The ground read below still holds.");
            text.AppendLine();
        }

        text.AppendLine("WHAT NO JOURNEY REACHES");
        text.AppendLine();
        if (flow.DeadBlocks == 0)
        {
            text.AppendLine("  Every piece of ground is on somebody's way somewhere.");
            return text.ToString();
        }

        text.AppendLine($"  {flow.DeadBlocks} of {flow.GroundBlocks} blocks "
            + $"({100 * flow.DeadShare:F0}%) sit off every route between the places this board has. "
            + "Reachable, and on the way to nothing.");
        if (flow.DeadPlaces.Count == 0)
        {
            text.AppendLine("    None of it is a place: "
                + (flow.UnnamedDeadPlaces == 1 ? "the one stretch is" : $"all {flow.UnnamedDeadPlaces} stretches are")
                + $" under {PlaceFloor} blocks, which is a sliver between corridors rather than ground anyone "
                + "would notice.");
            return text.ToString();
        }
        foreach (var place in flow.DeadPlaces.Take(6))
            text.AppendLine($"    {place.Area,6} blocks at ({place.CentroidX}, {place.CentroidZ})"
                + (place.Pieces.Count == 0 ? "" : $" — {string.Join(", ", place.Pieces)}"));
        if (flow.DeadPlaces.Count > 6)
            text.AppendLine($"    and {flow.DeadPlaces.Count - 6} smaller.");
        if (flow.UnnamedDeadPlaces > 0)
            text.AppendLine("    "
                + (flow.UnnamedDeadPlaces == 1 ? "One further stretch is" : $"{flow.UnnamedDeadPlaces} further stretches are")
                + $" under {PlaceFloor} blocks: a sliver between corridors rather than a place.");
        text.AppendLine();
        text.AppendLine("  Ground is dead because no journey passes it, not because it is far out. Bring an "
            + "objective to it, put a route through it, or take it off the board — decorating it only means "
            + "players look at it on the way past.");
        return text.ToString();
    }
}
