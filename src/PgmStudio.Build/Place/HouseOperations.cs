using PgmStudio.Build.Dressing;
using PgmStudio.Build.Houses;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using RoomDoor = PgmStudio.Intent.RoomDoor;
using static PgmStudio.Build.PropAnswers;

namespace PgmStudio.Build;

/// <summary>Places buildings: judges the site of every copy, digs it level and stamps the house.</summary>
public static class HouseOperations
{
    private const string Word = "building";

    private static readonly Placement InWorld = new(default, new Height.Absolute(0));

    private readonly record struct SeatedHouse(Piece Piece, Turn Turn, BuildingPlan Plan, IReadOnlyList<(int X, int Z)> Covered, int FloorY);

    private readonly record struct Excavation(int FloorY, int Columns, int Blocks, int Deepest, (int X, int Z) At);

    /// <summary>Places a building and its copies, or none and an answer.</summary>
    public static void House(DressingSite site, PropCopies<HouseProp> copies)
    {
        var house = copies.Prop;
        if (Planned(site, house) is not { } plan) return;
        site.Answers.AddRange(house.Check().Select(finding => finding with { Message = $"{Word} '{house.Id}': {finding.Message}", Subjects = [house.Id] }));
        var claims = site.Claims(copies);
        var seats = new List<SeatedHouse>(copies.Pieces.Count);
        var cramped = false;
        foreach (var (piece, carry) in copies.Pieces.Zip(copies.Carries))
        {
            var image = plan.CarriedBy(carry);
            var covered = Covered(image, house.Style);
            if (Declines(site, house, claims, image, covered, out var floorY) is { } decline)
            {
                site.Answers.Add(decline);
                return;
            }
            if (!cramped && Cramps(site, house, claims, FootingOf(image, covered)) is { } complaint)
            {
                cramped = true;
                site.Answers.Add(complaint);
            }
            seats.Add(new SeatedHouse(piece, carry.Turn, image, covered, floorY));
        }
        if (Closes(site, house, seats) is { } closed)
        {
            site.Answers.Add(closed);
            return;
        }

        var deepest = seats.Select(seat => Raise(site, house, seat)).ToList().MaxBy(dug => dug.Deepest);
        site.Count(PieceKinds.House, seats.Count);
        if (deepest.Deepest > DressingLimits.SettleDepth)
            site.Answers.Add(Said(DressingRules.SiteDug, house,
                $"digs its site {Wording.Count(deepest.Deepest, "block", "blocks")} deep at "
                + $"({deepest.At.X}, {deepest.At.Z}), more than {DressingLimits.SettleDepth} blocks, with its floor "
                + $"at y{deepest.FloorY}, {Wording.Count(deepest.Columns, "column", "columns")} carved and "
                + $"{Wording.Count(deepest.Blocks, "block", "blocks")} of ground removed"));
    }

    /// <summary>For each building copy among <paramref name="pieces"/>, the footing of the group it stands in.</summary>
    public static IReadOnlyDictionary<Footing, Footing> Groups(IReadOnlyList<Piece> pieces)
    {
        var footings = PropCopies.Among<HouseProp>(pieces).SelectMany(copies => copies.Prop.Plan() is { } plan
            ? copies.Carries.Select(carry => plan.CarriedBy(carry)).Select(image => FootingOf(image, Covered(image, copies.Prop.Style))) : []);
        return Passage.Grouped([.. footings]).DistinctBy(pair => pair.Own).ToDictionary(pair => pair.Own, pair => pair.Group);
    }

    private static Finding Said(string rule, HouseProp house, string what) =>
        new(rule, $"{Word} '{house.Id}' {what}", Severity.Complaint, Subjects: [house.Id]);

    private static BuildingPlan? Planned(DressingSite site, HouseProp house)
    {
        if (house.Plan() is not { } plan)
        {
            site.Answers.AddRange(house.Check().Refusals.Select(refusal =>
                Declined(refusal.Rule, house.Id, Word, $"makes no building: {refusal.Message}")));
            return null;
        }
        if (plan.Bounds.ShortSide >= DressingLimits.FootprintMin) return plan;
        site.Answers.Add(Declined(DressingRules.FootprintFloor, house.Id, Word,
            $"has a footprint of {plan.Width} by {plan.Length} blocks, less than {DressingLimits.FootprintMin} blocks across its shorter side"));
        return null;
    }

    private static Finding? Declines(DressingSite site, HouseProp house, GroundClaims.LayerClaims claims, BuildingPlan plan,
        IReadOnlyList<(int X, int Z)> covered, out int floorY)
    {
        var (context, cells) = (site.Context, plan.Cells().ToList());
        var (lowest, highest, bare) = SiteLevel.Read(context.GroundFor(house), cells);
        floorY = lowest - 1;

        if (First(cells, cell => !context.AllowsProp(cell.X, cell.Z)) is { } crowded
            && TurnsAway(On(ObjectiveRules.PropInClearance, crowded, "inside the clearance of an objective"), site.Answers, out var inClearance))
            return inClearance;
        if (First(cells, cell => context.KeptClearAt(cell.X, cell.Z) == KeepOut.Approach) is { } lane
            && TurnsAway(On(DressingRules.KeptClear, lane, KeptFor(KeepOut.Approach)), site.Answers, out var inApproach))
            return inApproach;
        if (First(covered, cell => claims.At(cell.X, cell.Z) is { } held && Overlaps.Of(new Claimant(PieceKinds.House), held.Kind) != Overlap.Shares) is { } taken)
            return On(DressingRules.GroundTaken, taken, HeldBy(claims.At(taken.X, taken.Z)));
        if (bare is { } column)
            return Declined(DressingRules.NoGround, house.Id, Word, $"has no ground under ({column.X}, {column.Z}), a cell inside its footprint");
        if (lowest is int.MaxValue or < 2)
            return Declined(DressingRules.NoGround, house.Id, Word, "has no ground under any of its cells");
        var (rise, buries) = (highest - lowest, SiteLevel.Limit(house.Style));
        return rise >= buries && TurnsAway(Declined(DressingRules.SiteNotLevel, house.Id, Word,
                $"stands on ground that rises {Wording.Count(rise, "block", "blocks")} across "
                + $"its footprint, at least {Wording.Count(buries, "block", "blocks")}"), site.Answers, out var notLevel)
            ? notLevel : null;

        Finding On(string rule, (int X, int Z) cell, string what) => Declined(rule, house.Id, Word, $"stands on ({cell.X}, {cell.Z}), {what}");
    }

    private static (int X, int Z)? First(IEnumerable<(int X, int Z)> cells, Func<(int X, int Z), bool> among) =>
        cells.Where(among).Select(cell => ((int X, int Z)?)cell).FirstOrDefault();

    private static Finding? Cramps(DressingSite site, HouseProp house, GroundClaims.LayerClaims claims, Footing own)
    {
        var ground = site.Context.GroundFor(house);
        var group = site.Groups.GetValueOrDefault(own, own);
        if (Passage.Blocks(group, (x, z) => ground.ContainsKey((x, z)), (x, z) => claims.HoldsKind(x, z, ClaimKind.Structure)) is not { } blocked)
            return null;
        var together = group.Holds(own)
            ? ", along the group of buildings at "
              + $"x between {group.StampMinX} and {group.StampMaxX}, z between {group.StampMinZ} and {group.StampMaxZ}"
            : "";
        return Said(blocked, house, (blocked == DressingRules.SpansTheLand
            ? "stands against the coast on two facing sides"
            : $"has a side with a passage less than {DressingLimits.PassAroundWidth} blocks wide") + together);
    }

    private static Finding? Closes(DressingSite site, HouseProp house, List<SeatedHouse> seats)
    {
        foreach (var footprint in seats.Select(seat => seat.Covered.ToHashSet()))
            foreach (var (road, paving) in site.Roads)
                if (RouteCrossing.Crosses(paving, footprint)
                    && TurnsAway(Declined(DressingRules.RouteCrossed, house.Id, Word,
                        $"overlaps road '{road}' and leaves it in more separate runs than before"), site.Answers, out var crossed))
                    return crossed;
        return site.Ways is { HasRoutes: true } ways
            && ways.Admit(house.Id, [.. seats.SelectMany(seat => seat.Covered).Distinct()]) is { } closed
            && TurnsAway(closed, site.Answers, out _) ? closed : null;
    }

    private static Excavation Raise(DressingSite site, HouseProp house, SeatedHouse seat)
    {
        var (world, plan, floorY) = (site.World, seat.Plan, seat.FloorY);
        var laying = new Laying(world);
        var dug = Excavate(laying, seat.Piece.Id, site.Context.GroundFor(house), plan, floorY);
        laying.Lay(site.Log, BuildOperations.Change);

        var window = ColumnRect.Around(seat.Covered.Concat(plan.Cells()));
        var before = Standing(world, seat.Covered);
        var doors = house.Front is { } front ? Doorway(house.Style, plan, front.Turned(seat.Turn), seat.Turn.Reflects()) : null;
        var (building, _) = Stamp.Recorded(world, (window.MinX, window.MinZ, window.LastX, window.LastZ), (0, 0, 0), StampParts.House,
            scratch => HouseStamper.Stamp(scratch, plan, floorY, house.Style, doors: doors, turn: seat.Turn, symmetry: site.Context.Symmetry));
        Placer.Lay(world, site.Log, building, InWorld, seat.Piece.Id);
        site.Stamps.Add(new PropStamp(seat.Piece.Id, [.. Standing(world, seat.Covered).Except(before)]));
        site.Raise(seat.Piece with { Placement = new Placement(new Frame(plan.Bounds.Centre, seat.Turn), new Height.Absolute(floorY)) });
        return dug;
    }

    private static List<LaidBlock> Standing(VoxelWorld world, IReadOnlyList<(int X, int Z)> columns) =>
        [.. columns.SelectMany(column => Enumerable.Range(0, VoxelWorld.MaxHeight)
            .Select(y => (Y: y, Block: world.GetBlock(column.X, y, column.Z)))
            .Where(at => at.Block.Id != Blocks.Air)
            .Select(at => new LaidBlock(column.X, at.Y, column.Z, at.Block.Id, at.Block.Data)))];

    private static Footing FootingOf(BuildingPlan plan, IReadOnlyList<(int X, int Z)> covered)
    {
        var stamped = ColumnRect.Around(covered);
        return new(stamped.MinX, stamped.MinZ, stamped.LastX, stamped.LastZ, plan.MinX, plan.MinZ, plan.MaxX, plan.MaxZ);
    }

    private static IReadOnlyList<(int X, int Z)> Covered(BuildingPlan plan, HouseStyle style) =>
        [.. plan.Wings.SelectMany(wing => HouseStamper.StampedCells((wing.MinX, wing.MinZ, wing.MaxX, wing.MaxZ), style)).Distinct()];

    private static Excavation Excavate(Laying world, PieceId piece, IReadOnlyDictionary<(int X, int Z), int> ground, BuildingPlan plan, int floorY)
    {
        var dug = new Excavation(floorY, 0, 0, 0, default);
        foreach (var (x, z) in plan.Cells())
        {
            if (!ground.TryGetValue((x, z), out var top) || DressingPalette.IsStamp(world.GetBlock(x, top - 1, z).Id)) continue;
            var removed = 0;
            for (var y = Math.Max(1, floorY + 1); y < Math.Min(top, VoxelWorld.MaxHeight); y++)
            {
                if (world.GetBlock(x, y, z).Id != Blocks.Air) removed++;
                world.Set(piece, x, y, z, Blocks.Air);
            }
            if (removed == 0) continue;
            dug = dug with { Columns = dug.Columns + 1, Blocks = dug.Blocks + removed };
            if (removed > dug.Deepest) dug = dug with { Deepest = removed, At = (x, z) };
        }
        return dug;
    }

    private static IReadOnlyList<RoomDoor> Doorway(HouseStyle style, BuildingPlan plan, Side front, bool reflected)
    {
        var centreTwice = front.AlongX() ? plan.MinX + plan.MaxX : plan.MinZ + plan.MaxZ;
        return plan.WallFacing(front, centreTwice / 2) is { } wall
            && HouseStamper.Fit(wall, style.Doorway.CutWidth, centreTwice, reflected) is { } fitted
            ? [new RoomDoor(front, fitted.Lo, fitted.Width)]
            : [];
    }
}
