using PgmStudio.Build.Dressing;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.PropAnswers;

namespace PgmStudio.Build;

/// <summary>What a prop is asked of its site before a block of it is laid.</summary>
public static class PropChecks
{
    /// <summary>Why the copies may not stand, or null where they may; what only complains is added to the answers.</summary>
    public static Finding? Declines(BuildSite site, PlacedProp prop, IReadOnlyList<PropSite> seats) => prop switch
    {
        _ when PlacedProp.PieceOf(prop) == PieceKinds.Tree => Tree(site, seats),
        CloudProp => Cloud(site, prop, seats),
        ChestProp { Course: not null } => seats.Select(seat => Stated(site, seat)).FirstOrDefault(said => said is not null),
        _ when PlacedProp.PieceOf(prop) == PieceKinds.Boulder => (Aloft(prop) ? null : Lies(site.Dressing, prop, ((IPointPlacement)prop).ToFrame().Origin)) ?? Seated(site, prop, seats),
        _ => Seated(site, prop, seats),
    };

    private static bool Aloft(PlacedProp prop) => prop is IPointPlacement { Course: not null };

    private static Finding? Seated(BuildSite site, PlacedProp prop, IReadOnlyList<PropSite> seats) =>
        seats.Select(seat => Rests(site.Dressing, prop, seat)).FirstOrDefault(said => said is not null)
        ?? Asking.Loses(site.Log, Asked(site, seats, seat => Landing(site, seat)), [], site.Dressing.Answers);

    private static Func<PartBlock, BlockRead, bool> Landing(BuildSite site, PropSite seat)
    {
        var lands = seat.Lands(site.Around);
        return (_, stood) => lands.Contains(stood.At);
    }

    private static Finding? Tree(BuildSite site, IReadOnlyList<PropSite> seats)
    {
        var (dressing, ground) = (site.Dressing, site.Dressing.Context.GroundFor(seats[0].Prop));
        if (!Aloft(seats[0].Prop) && seats.SelectMany(seat => seat.Foot).Where(column => !ground.ContainsKey(column)).Select(column => (Column?)column).FirstOrDefault() is { } bare)
            return Declined(DressingRules.NoGround, seats[0].Prop.Id, PieceKinds.Tree, $"has no ground at ({bare.X}, {bare.Z})");
        var standing = seats.SelectMany(seat => seat.Wanted.Zip(seat.Stood(site.World))).Where(at => !at.Second.IsAir).Select(at => at.First.Block).ToHashSet();
        var remarks = new List<Finding>();
        var stopped = Asking.Stops(new Space(site.Log, site.World, Regions: dressing.Context.Regions),
                          Asked(site, seats, _ => (at, stood) => at.Part == StampParts.Foot || stood.IsAir), remarks)
                      ?? Asking.Loses(site.Log, Asked(site, seats, _ => (_, _) => true), Kept(site.Log, standing), remarks);
        if (stopped is null) dressing.Answers.AddRange(remarks);
        return stopped;
    }

    private static Finding? Cloud(BuildSite site, PlacedProp cloud, IReadOnlyList<PropSite> seats) =>
        seats.SelectMany(seat => seat.Stood(site.World)).Where(stood => !stood.IsAir)
            .OrderBy(stood => stood.At.Y).ThenBy(stood => stood.At.X).ThenBy(stood => stood.At.Z).Select(stood => (BlockRead?)stood).FirstOrDefault() is { } taken
        && TurnsAway(Declined(DressingRules.PropCut, cloud.Id, PieceKinds.Cloud,
            $"has a block at ({taken.At.X}, {taken.At.Y}, {taken.At.Z}), inside {taken.Id} already standing") with { Blocks = FoundBlocks.Of([taken.At]) },
            site.Dressing.Answers, out var decline) ? decline : null;

    private static Finding? Stated(BuildSite site, PropSite chest)
    {
        var (at, course) = (chest.Ready.Piece.Placement.Frame.Origin, chest.Course);
        var there = BlockRead.Of(site.World, at.X, course, at.Z);
        var (rule, why) = !there.IsAir ? (DressingRules.GroundTaken, $", where {there.Id} already stands")
            : BlockRead.Of(site.World, at.X, course - 1, at.Z).IsAir ? (DressingRules.NoGround, " with nothing under it") : ("", "");
        return rule.Length == 0 ? null : Declined(rule, chest.Prop.Id, PieceKinds.Chest, $"is stated at ({at.X}, {course}, {at.Z}){why}") with { Blocks = FoundBlocks.Of([(at.X, course, at.Z)]) };
    }

    private static Finding? Lies(DressingSite site, PlacedProp boulder, Column drawn)
    {
        var named = boulder.Id.Length > 0 ? boulder.Id : $"boulder@{drawn.X},{drawn.Z}";
        var at = ColumnRect.FromSize(drawn.X, drawn.Z, 1, 1);
        if (StatedCheck.Declines(SlopeCriteria.BoulderOffTheFace, new StatedRect(LayoutRoles.BoulderSite, at, Name: named), site.Context.GroundFor(boulder)) is { } steep)
            return TurnsAway(steep, site.Answers, out var decline) ? decline : null;
        if (site.Context.Incline(boulder, drawn.X, drawn.Z) is { } incline && incline.Degrees >= incline.Cliff)
            site.Answers.Add(new Finding(DressingRules.BoulderOnAFace,
                $"boulder '{named}' stands at ({drawn.X}, {drawn.Z}) on ground inclined "
                + $"{incline.Degrees} degrees, at least the {incline.Cliff} degrees its palette paints as a face",
                Severity.Complaint, Field: "dressing.props", Subjects: [named]));
        return null;
    }

    private static Finding? Rests(DressingSite site, PlacedProp prop, PropSite seat)
    {
        var (context, kind, id, wades) = (site.Context, seat.Ready.Piece.Id.Kind, prop.Id, seat.Ready.Piece.Placement.Writes == Writes.Wade);
        var claims = site.Claims(prop, seat.Ready.Piece.Id);
        var tops = context.GroundFor(prop);
        var footprint = seat.Foot.ToHashSet();
        foreach (var ground in seat.Foot)
        {
            var held = claims.At(ground.X, ground.Z);
            if (!context.AllowsProp(ground.X, ground.Z)
                && TurnsAway(Declined(ObjectiveRules.PropInClearance, id, kind,
                    $"rests on ({ground.X}, {ground.Z}), inside the clearance of an objective"), site.Answers, out var decline))
                return decline;
            if (context.KeptClearAt(ground.X, ground.Z) is { } keptFor
                && TurnsAway(Declined(DressingRules.KeptClear, id, kind,
                    $"rests on ({ground.X}, {ground.Z}), {KeptFor(keptFor)}"), site.Answers, out decline))
                return decline;
            if (Aloft(prop)) continue;
            if (prop.RestsItsEdgeOnRoutes && held is { Kind: ClaimKind.Paving }
                && ground.Beside().All(footprint.Contains)
                && TurnsAway(Declined(DressingRules.RoadStandoff, id, kind,
                    $"rests on the road at ({ground.X}, {ground.Z}) deeper than the outer ring of its footprint"), site.Answers, out decline))
                return decline;
            if (held is { } holder && Overlaps.Of(new Claimant(kind, wades, prop.RestsItsEdgeOnRoutes), holder.Kind) is var overlap and not Overlap.Shares)
            {
                var taken = Declined(DressingRules.GroundTaken, id, kind, $"rests on ({ground.X}, {ground.Z}), {HeldBy(held)}");
                if (overlap == Overlap.Refused) return taken;
                if (TurnsAway(taken, site.Answers, out decline)) return decline;
            }
            if (prop.RouteStandoff > 0 && claims.NearerThan(ground.X, ground.Z, ClaimKind.Paving, prop.RouteStandoff) is { } road
                && TurnsAway(Declined(DressingRules.RoadStandoff, id, kind,
                    $"rests on ({ground.X}, {ground.Z}), less than {prop.RouteStandoff} blocks from the road "
                    + $"at ({road.X}, {road.Z})") with { Edit = MovedOffRoad(prop, seat.Ready.Piece.Placement.Frame.Origin, ground, road, claims) }, site.Answers, out decline))
                return decline;
            if (!tops.ContainsKey(ground)) return Declined(DressingRules.NoGround, id, kind, $"has no ground at ({ground.X}, {ground.Z})");
        }
        return null;
    }

    private static List<(Piece Piece, BuildStep Step)> Asked(BuildSite site, IEnumerable<PropSite> seats, Func<PropSite, Func<PartBlock, BlockRead, bool>> among) =>
    [
        .. seats.GroupBy(seat => seat.Ready.Piece.Id).Select(own => (own.First().Ready.Piece, Commit.Step(site.Log, BuildOperations.Place, own.Key,
            [.. own.SelectMany(seat => among(seat) is var asked ? seat.Wanted.Zip(seat.Stood(site.World)).Where(at => asked(at.First, at.Second)).Select(at => at.First) : [])
                .GroupBy(at => at.Part).Select(part => ((string?)part.Key, (IReadOnlyList<LaidBlock>)[.. part.Select(at => at.Block)]))]))),
    ];

    private static List<BuildStep> Kept(WorldProvenance record, IEnumerable<LaidBlock> standing) =>
        [.. standing.GroupBy(block => record.BlockAt(block.X, block.Y, block.Z)?.Piece is { } owner && owner.Kind != PieceKinds.Stroke ? owner : GroundSteps.Rest)
            .Select(owner => Commit.Step(record, BuildOperations.Place, owner.Key, [(null, [.. owner])]))];

    private static DocumentEdit? MovedOffRoad(PlacedProp prop, Column anchor, Column rests, Column road, GroundClaims.LayerClaims claims)
    {
        var standoff = prop.RouteStandoff;
        var (awayX, awayZ) = road.OffsetTo(rests);
        var (alongX, alongZ) = (awayX < 0 ? Side.West : Side.East, awayZ < 0 ? Side.North : Side.South);
        (Side Side, int By)? best = null;
        foreach (var side in new[] { alongZ, alongZ.Opposite(), alongX, alongX.Opposite() })
            for (var by = 1; by <= standoff + 1; by++)
            {
                var moved = rests.Toward(side, by);
                if (claims.NearerThan(moved.X, moved.Z, ClaimKind.Paving, standoff) is not null) continue;
                if (best is null || by < best.Value.By) best = (side, by);
                break;
            }
        if (best is not var (towards, blocks)) return null;
        var to = anchor.Toward(towards, blocks);
        return DocumentEdit.Of(DocumentNames.Layout, $"dressing.props[{prop.Id}]", DocumentEdit.Move,
            new { x = to.X, z = to.Z },
            $"move `dressing.props[{prop.Id}]` {Wording.Count(blocks, "block")} {towards.ToString().ToLowerInvariant()} to ({to.X}, {to.Z})");
    }
}
