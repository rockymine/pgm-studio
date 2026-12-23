using PgmStudio.Build.Dressing;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.PropAnswers;

namespace PgmStudio.Build;

/// <summary>One block of a prop, offset from its anchor.</summary>
/// <param name="X">Its x offset.</param>
/// <param name="Y">Its course over the seat.</param>
/// <param name="Z">Its z offset.</param>
/// <param name="Id">The block id.</param>
/// <param name="Data">The block data.</param>
/// <param name="Buried">Whether it may replace ground.</param>
/// <param name="Part">The part it belongs to, null for a prop of one part.</param>
public readonly record struct PropBlock(int X, int Y, int Z, int Id, int Data, bool Buried, string? Part = null)
{
    /// <summary>The block turned about the anchor.</summary>
    public PropBlock Turned(Turn turn)
    {
        var block = new LaidBlock(X, Y, Z, Id, Data).At(new Frame(default, turn), _ => 0);
        return this with { X = block.X, Z = block.Z, Data = block.Data };
    }
}

/// <summary>One copy of a prop where it stands.</summary>
/// <param name="Anchor">The column its anchor lands on.</param>
/// <param name="Body">Its blocks, turned.</param>
/// <param name="BaseY">The course its anchor stands at.</param>
public readonly record struct SeatedCopy(Column Anchor, List<PropBlock> Body, int BaseY)
{
    /// <summary>Where a block of the body lands in the world.</summary>
    public LaidBlock At(PropBlock block)
    {
        var (x, z) = Anchor.Shifted(block.X, block.Z);
        return new LaidBlock(x, BaseY + block.Y, z, block.Id, block.Data);
    }
}

/// <summary>Seats the copies of a prop on the ground and lays their blocks.</summary>
public static class PropSeating
{
    private static readonly BlockGroup Water = BlockGroups.Named(BlockGroups.Water)!;

    /// <summary>The anchor of each copy with the body turned as it stands there.</summary>
    public static IEnumerable<(Column Anchor, List<PropBlock> Body)> Turned<T>(PropCopies<T> copies, List<PropBlock> body) where T : PlacedProp =>
        copies.Pieces.Select(piece => piece.Placement.Frame).Select(frame => (frame.Origin, body.ConvertAll(block => block.Turned(frame.Turn))));

    /// <summary>Lays every copy where each finds a seat, or none and an answer.</summary>
    /// <param name="site">The dressed ground.</param>
    /// <param name="copies">The prop and its copies.</param>
    /// <param name="body">Its blocks before they are turned.</param>
    /// <param name="wades">Whether it may stand in water.</param>
    /// <param name="whole">Whether blocks that do not land are kept as a stamp.</param>
    public static PlacedCopies Seat<T>(DressingSite site, PropCopies<T> copies, List<PropBlock> body, bool wades = false, bool whole = false) where T : PlacedProp
    {
        if (body.Count == 0) return PlacedCopies.None;
        var claims = site.Claims(copies);
        var seats = new List<SeatedCopy>(copies.Pieces.Count);
        foreach (var (anchor, turned) in Turned(copies, body))
        {
            if (!Seats(site, copies.Prop, anchor, turned, claims, wades, out var baseY, out var decline))
            {
                site.Answers.Add(decline!);
                return PlacedCopies.None;
            }
            seats.Add(new SeatedCopy(anchor, turned, baseY));
        }
        var asked = copies.Pieces.Zip(seats, (piece, seat) => (piece, Commit.Step(site.Log, BuildOperations.Place, piece.Id,
            [(null, [.. seat.Body.Where(block => Lands(site, seat.At(block), block, wades, BlockRead.Of(site.World, seat.At(block).X, seat.At(block).Y, seat.At(block).Z).Id)).Select(seat.At)])]))).ToList();
        if (Asking.Loses(site.Log, asked, [], site.Answers) is { } lost)
        {
            site.Answers.Add(lost);
            return PlacedCopies.None;
        }
        return Land(site, copies, claims, seats, [.. Enumerable.Range(0, seats.Count)], wades, whole);
    }

    /// <summary>Lays the seated copies, and answers where one lost its feet or most of its blocks.</summary>
    /// <param name="site">The dressed ground.</param>
    /// <param name="copies">The prop and its copies.</param>
    /// <param name="claims">The claims the prop asks through.</param>
    /// <param name="seats">Where each copy stands.</param>
    /// <param name="owning">For each copy, the first copy that stands on its anchor.</param>
    /// <param name="wades">Whether it may stand in water.</param>
    /// <param name="whole">Whether blocks that do not land are kept as a stamp.</param>
    public static PlacedCopies Land<T>(DressingSite site, PropCopies<T> copies, GroundClaims.LayerClaims claims, List<SeatedCopy> seats,
        IReadOnlyList<int> owning, bool wades = false, bool whole = false) where T : PlacedProp
    {
        var covered = new List<List<(int X, int Z)>>();
        var stamped = new List<List<LaidBlock>>();
        var worst = (Severed: 0, Blocked: 0, Landed: 0, Wanted: 0, At: default((int X, int Y, int Z)?));
        var clipped = new List<ClippedBlock>();
        foreach (var (seat, owner) in seats.Zip(owning))
        {
            var cells = new HashSet<(int X, int Z)>();
            var wanted = new HashSet<(int X, int Y, int Z)>(seat.Body.Count);
            var landed = new HashSet<(int X, int Y, int Z)>(seat.Body.Count);
            var stamp = new List<LaidBlock>(whole ? seat.Body.Count : 0);
            (int X, int Y, int Z)? stoppedAt = null;
            var laying = new Laying(site.World);
            foreach (var part in seat.Body)
            {
                var block = seat.At(part);
                var (x, y, z) = (block.X, block.Y, block.Z);
                if (y is < 1 or >= VoxelWorld.MaxHeight) continue;
                wanted.Add((x, y, z));
                if (whole) stamp.Add(block);
                var there = laying.GetBlock(x, y, z).Id;
                if (!Lands(site, block, part, wades, there))
                {
                    stoppedAt ??= (x, y, z);
                    if (!whole) clipped.Add(new ClippedBlock(owner, x, y, z, part.Id, there));
                    continue;
                }
                laying.Set(copies.Id.At(owner), x, y, z, part.Id, part.Data, part.Part);
                if (wades) claims.ClaimThroughFluid(x, z);
                else claims.Claim(x, z);
                cells.Add((x, z));
                landed.Add((x, y, z));
            }
            laying.Lay(site.Log, BuildOperations.Place);
            var taken = landed.Where(at => site.Log.BlockAt(at.X, at.Y, at.Z)?.Piece != copies.Id.At(owner)).ToHashSet();
            landed.ExceptWith(taken);
            if (!whole)
                clipped.AddRange(seat.Body.Select(seat.At).Where(block => taken.Contains((block.X, block.Y, block.Z)))
                    .Select(block => new ClippedBlock(owner, block.X, block.Y, block.Z, block.Id, Blocks.Air)));
            if (owner == covered.Count) covered.Add([.. cells]);
            else
            {
                covered[owner] = [.. covered[owner].Union(cells)];
                covered.Add([]);
            }
            stamped.Add(stamp);

            var (blocked, severed) = Lost(site.World, wanted, landed);
            if (severed > worst.Severed || (severed == worst.Severed && blocked > worst.Blocked))
                worst = (severed, blocked, landed.Count, wanted.Count, stoppedAt);
        }

        var buried = seats.All(seat => seat.Body.All(block => block.Part is null)) && worst.Wanted > 0 && worst.Blocked >= worst.Wanted * DressingLimits.ClipBlockedShare;
        if (!whole && (worst.Severed >= DressingLimits.ClipSevered || buried))
        {
            var broken = new List<string>();
            if (worst.Severed >= DressingLimits.ClipSevered)
                broken.Add($"{Wording.Count(worst.Severed, "block", "blocks")} cut off from its feet, "
                           + $"at least {DressingLimits.ClipSevered}");
            if (buried)
                broken.Add($"{worst.Blocked} of its {worst.Wanted} blocks inside something already standing, "
                           + $"at least {(int)Math.Round(DressingLimits.ClipBlockedShare * 100)} percent");
            site.Answers.Add(new Finding(DressingRules.PropCut,
                $"{copies.Id.Kind} '{copies.Prop.Id}' has {string.Join(" and ", broken)}"
                + (worst.At is { } at ? $", first stopped at ({at.X}, {at.Y}, {at.Z})" : "")
                + $", with {Wording.Count(worst.Landed, "block", "blocks")} in the world",
                Severity: null, Subjects: [copies.Prop.Id]));
        }

        return new PlacedCopies(seats.Count, covered, whole ? stamped : null, clipped);
    }

    private static bool Lands(DressingSite site, LaidBlock at, PropBlock block, bool wades, int there) =>
        there == Blocks.Air || (wades && Water.Holds(there, 0)) || (block.Buried && site.Context.Held?.Invoke(at.X, at.Y, at.Z) != true);

    private static (int Blocked, int Severed) Lost(VoxelWorld world, IReadOnlySet<(int X, int Y, int Z)> wanted,
                                                   IReadOnlySet<(int X, int Y, int Z)> landed)
    {
        if (wanted.Count == landed.Count) return (0, 0);
        var whole = Footed(world, wanted);
        var left = Footed(world, landed);
        return (wanted.Count - landed.Count, whole.Count(block => landed.Contains(block) && !left.Contains(block)));
    }

    private static HashSet<(int X, int Y, int Z)> Footed(VoxelWorld world, IReadOnlySet<(int X, int Y, int Z)> body)
    {
        var held = new HashSet<(int X, int Y, int Z)>();
        var frontier = new Queue<(int X, int Y, int Z)>();
        foreach (var block in body)
        {
            var under = (block.X, Y: block.Y - 1, block.Z);
            if (!body.Contains(under) && under.Y >= 0
                && world.GetBlock(under.X, under.Y, under.Z).Id != Blocks.Air && held.Add(block))
                frontier.Enqueue(block);
        }
        while (frontier.TryDequeue(out var at))
            foreach (var next in BlockStep.Faces.Select(face => face.From(at)))
                if (body.Contains(next) && held.Add(next)) frontier.Enqueue(next);
        return held;
    }

    private static bool Seats(DressingSite site, PlacedProp prop, Column anchor, List<PropBlock> body, GroundClaims.LayerClaims claims, bool wades,
        out int baseY, out Finding? decline)
    {
        var (context, kind, id) = (site.Context, claims.Kind, prop.Id);
        var tops = context.GroundFor(prop);
        baseY = int.MaxValue;
        decline = null;
        var restsAt = body.Min(block => block.Y);
        var footprint = body.Where(block => block.Y == restsAt).Select(block => new Column(block.X, block.Z)).ToHashSet();
        foreach (var block in body.Where(block => block.Y == restsAt))
        {
            (int X, int Z) ground = anchor.Shifted(block.X, block.Z);
            var held = claims.At(ground.X, ground.Z);
            if (!context.AllowsProp(ground.X, ground.Z)
                && TurnsAway(Declined(ObjectiveRules.PropInClearance, id, kind,
                    $"rests on ({ground.X}, {ground.Z}), inside the clearance of an objective"), site.Answers, out decline))
                return false;
            if (context.KeptClearAt(ground.X, ground.Z) is { } keptFor
                && TurnsAway(Declined(DressingRules.KeptClear, id, kind,
                    $"rests on ({ground.X}, {ground.Z}), {KeptFor(keptFor)}"), site.Answers, out decline))
                return false;
            if (prop.RestsItsEdgeOnRoutes && held is { Kind: ClaimKind.Paving }
                && new Column(block.X, block.Z).Beside().All(footprint.Contains)
                && TurnsAway(Declined(DressingRules.RoadStandoff, id, kind,
                    $"rests on the road at ({ground.X}, {ground.Z}) deeper than the outer ring of its footprint"), site.Answers, out decline))
                return false;
            if (held is { } holder && Overlaps.Of(new Claimant(kind, wades, prop.RestsItsEdgeOnRoutes), holder.Kind) is var overlap and not Overlap.Shares)
            {
                var taken = Declined(DressingRules.GroundTaken, id, kind, $"rests on ({ground.X}, {ground.Z}), {HeldBy(held)}");
                if (overlap == Overlap.Refused) decline = taken;
                if (overlap == Overlap.Refused || TurnsAway(taken, site.Answers, out decline)) return false;
            }
            if (prop.RouteStandoff > 0 && claims.NearerThan(ground.X, ground.Z, ClaimKind.Paving, prop.RouteStandoff) is { } road
                && TurnsAway(Declined(DressingRules.RoadStandoff, id, kind,
                    $"rests on ({ground.X}, {ground.Z}), less than {prop.RouteStandoff} blocks from the road "
                    + $"at ({road.X}, {road.Z})") with { Edit = MovedOffRoad(prop, anchor, ground, road, claims) }, site.Answers, out decline))
                return false;
            if (!tops.TryGetValue(ground, out var top))
            {
                decline = Declined(DressingRules.NoGround, id, kind, $"has no ground at ({ground.X}, {ground.Z})");
                return false;
            }
            baseY = Math.Min(baseY, wades ? StandingWater.BedUnder(new Laying(site.World), ground.X, top, ground.Z) : top);
        }
        return true;
    }

    private static DocumentEdit? MovedOffRoad(PlacedProp prop, Column anchor, Column rests, (int X, int Z) road, GroundClaims.LayerClaims claims)
    {
        var standoff = prop.RouteStandoff;
        var awayX = Math.Sign(rests.X - road.X);
        var awayZ = Math.Sign(rests.Z - road.Z);
        (int StepX, int StepZ)[] directions =
            [(0, awayZ == 0 ? 1 : awayZ), (0, awayZ == 0 ? -1 : -awayZ),
             (awayX == 0 ? 1 : awayX, 0), (awayX == 0 ? -1 : -awayX, 0)];
        (int StepX, int StepZ, int By)? best = null;
        foreach (var (stepX, stepZ) in directions)
            for (var by = 1; by <= standoff + 1; by++)
            {
                var moved = rests.Shifted(stepX * by, stepZ * by);
                if (claims.NearerThan(moved.X, moved.Z, ClaimKind.Paving, standoff) is not null) continue;
                if (best is null || by < best.Value.By) best = (stepX, stepZ, by);
                break;
            }
        if (best is not { } move) return null;
        var to = anchor.Shifted(move.StepX * move.By, move.StepZ * move.By);
        var towards = move.StepX > 0 ? "east" : move.StepX < 0 ? "west" : move.StepZ > 0 ? "south" : "north";
        return DocumentEdit.Of(DocumentNames.Layout, $"dressing.props[{prop.Id}]", DocumentEdit.Move,
            new { x = to.X, z = to.Z },
            $"move `dressing.props[{prop.Id}]` {Wording.Count(move.By, "block")} {towards} to ({to.X}, {to.Z})");
    }
}
