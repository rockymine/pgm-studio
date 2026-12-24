using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>Everything one compose attempt produced, kept apart so tests can gate each step separately.</summary>
public sealed record ComposedStages(
    ComposeEnvelope Envelope, TeamUnit Unit, CrossingDesign Crossing, MidResult Mid, ComposedBoard Plan);

/// <summary>Composes a board from a request: land, boxes, forms, the middle, the gate, and again where an attempt is dropped.</summary>
public static class Composer
{
    public static ComposedBoard Compose(ComposeRequest request, IComposeRejectSink? rejects = null) =>
        ComposeStages(request, rejects).Plan;

    public static ComposedStages ComposeStages(ComposeRequest request, IComposeRejectSink? rejects = null)
    {
        var rng = new ComposeRng(request.Seed);
        var envelope = Envelope.Derive(request, rng);
        // what this board's middle is, decided once for it and before allocation, because the allocator takes
        // the crossing's half-gap as its axis margin. The split draw is only made where the symmetry could
        // carry one, so a mirror board's sequence is untouched; the carve still grants it only if the face it
        // ends up with can host it, and a face that can is equally valid crossed by a single band. The rank
        // draw is only made where the crossing's share can pay for two, so a band that cannot is untouched
        // as well.
        var splitBand = MidCarver.LateralFlip(envelope.Symmetry) && rng.NextBool(ComposerNumbers.SplitCrossing);
        // both row draws are made whenever a band could carry stones at all, so the sequence does not depend
        // on how they combine. A keyed row under a laterally flipping image needs the pair — its stones'
        // images land on the enemy's own faces, which only a second rank keeps clear of them — so asking to
        // key is also asking for two ranks wherever the share can pay for them.
        var fine = !splitBand && rng.NextBool(ComposerNumbers.StonesBeforeArms);
        var wantsPair = !splitBand && rng.NextBool(ComposerNumbers.TwoRows);
        var doubleRank = MidCarver.AffordsTwoRanks(envelope)
                         && (wantsPair || (fine && MidCarver.LateralFlip(envelope.Symmetry)));
        var crossing = MidCarver.Crossing(envelope, splitBand, doubleRank, fine);

        for (var attempt = 0; attempt < ComposerNumbers.Attempts.Highest; attempt++)
        {
            void Drop(AttemptStage stage, string? rule = null, string? says = null, IReadOnlyList<string>? subjects = null) =>
                rejects?.Reject(new RejectRecord(request, attempt, stage, rule, says, subjects));

            if (TeamUnitAllocator.Allocate(envelope, rng, crossing) is not { } boxes)
            {
                Drop(AttemptStage.Boxes);
                continue;
            }
            if (TeamUnitFiller.Fill(boxes, envelope.Cell, rng) is not { } filled)
            {
                Drop(AttemptStage.Forms);
                continue;
            }
            // place the finished unit rather than take where it was built: the allocator anchors on the hub, but
            // the face is what the mid docks, so re-anchor the unit on its face before the band is derived
            var placed = UnitPlacement.CentreFaceOnAxis(filled, envelope.Symmetry);
            // no parallel-fronts resample is needed: under a laterally-flipping symmetry a front sitting off
            // the axis would make the band overflow past the faces it docks, but centring the unit on its face
            // leaves a residual offset of half a cell at most.

            if (WoolRoomSeat.Seat(placed, new Fold(envelope.Symmetry), envelope.Cell, out var tight) is not { } unit)
            {
                Drop(AttemptStage.Rooms, says: "a wool room has no space for its redstone line", subjects: [tight!]);
                continue;
            }

            // the spend gate: what the unit actually built, against the band's budget. The allocator aims in box
            // footprints, which is all it has before a fill exists, and a holed compound's land is a fifth less than
            // its footprint — so the contract is read here, off the pieces, and an attempt that left land
            // unplaced or overran the band is resampled rather than shipped.
            var built = LandCells(unit, envelope.Cell);
            if (built < envelope.UnitBudgetCells * ComposerNumbers.LandSpent.Low
                || built > envelope.UnitBudgetCells * ComposerNumbers.LandSpent.High)
            {
                Drop(AttemptStage.Land, says: $"built {built:F0} of {envelope.UnitBudgetCells:F0} cells");
                continue;
            }

            if (MidCarver.TryCarve(envelope, crossing, unit) is not { } mid)
            {
                Drop(AttemptStage.Crossing);
                continue;
            }

            var (walled, walls) = WallPlacer.Place(unit, envelope.Cell);
            var plan = Assemble(request, envelope, walled, mid, walls);
            if (BoardGate.Dropping(plan, walled, envelope.Cell) is { } finding)
            {
                Drop(AttemptStage.Gate, finding.Key, finding.Message, finding.Subjects);
                continue;
            }
            return new ComposedStages(envelope, walled, crossing, mid, plan);
        }
        throw new ComposeException(
            $"composition could not assemble an acceptable plan within {ComposerNumbers.Attempts.Highest} attempts " +
            $"(players {request.PlayersPerTeam}, teams {request.Teams}, symmetry '{request.Symmetry.Word()}', seed {request.Seed})");
    }

    /// <summary>How many cells of <paramref name="cell"/> blocks a team's pieces cover, back rows included.</summary>
    public static double LandCells(TeamUnit unit, int cell) =>
        (double)Columns.Of([.. unit.Rects.Select(piece => WoolRoomSeat.Blocks(piece.Rect, piece.Back, cell))]).Count / (cell * cell);

    /// <summary>The intent of a composed board with the player count it is for written into its name and its
    /// <c>maxPlayers</c> — the only two places a board differs across the player counts of one size band.</summary>
    public static MapIntent Label(MapIntent intent, int playersPerTeam, int teams, ulong seed) => intent with
    {
        MaxPlayers = playersPerTeam,
        Meta = (intent.Meta ?? new MetaIntent()) with { Name = Name(playersPerTeam, teams, seed) },
    };

    private static string Name(int playersPerTeam, int teams, ulong seed) => $"Composed p{playersPerTeam} t{teams} #{seed}";

    internal static ComposedBoard Assemble(
        ComposeRequest request, ComposeEnvelope envelope, TeamUnit unit, MidResult mid,
        IReadOnlyList<ComposedWall> walls)
    {
        var plan = new ComposedBoard
        {
            Cell = envelope.Cell,
            Symmetry = envelope.Symmetry,
            Surface = envelope.Surface,
            MaxPlayers = request.PlayersPerTeam,
            Name = Name(request.PlayersPerTeam, request.Teams, request.Seed),
        };

        foreach (var piece in unit.Rects)
            plan.Rects.Add(new BoardRect(piece.Id, piece.Role, piece.Rect, piece.Back));
        foreach (var stone in mid.Stones)
            plan.Rects.Add(new BoardRect(stone.Id, PieceRoles.Piece, stone.Rect));

        plan.Zones.Add(new BoardZone("mid-band", mid.BandRect));

        plan.Spawns.Add(new SpawnMarker(unit.Spawn.RectId, MarkerOffset(unit.Spawn, plan.Cell), unit.SpawnFacing));
        foreach (var wool in unit.Wools)
            plan.Wools.Add(new WoolMarker(wool.RectId, MarkerOffset(wool, plan.Cell)));
        foreach (var wall in walls)
            plan.Walls.Add(new BoardWall(wall.Outer, wall.Inner));

        return plan;
    }

    // The emitters work in cells; a plan marker states blocks, so the conversion happens here, at the one
    // boundary where an emitted point becomes a stored offset.
    //
    // A marker must land on the block lattice with one parity on both axes (WX3), which SpawnPad.SameParity
    // is the one statement of.
    internal static double[] MarkerOffset(Marker marker, int cell)
    {
        var (atX, atZ) = Column.InBlocks(marker.X, marker.Z, cell);
        var (x, z) = SpawnPad.SameParity(atX, atZ);
        return [x, z];
    }
}
