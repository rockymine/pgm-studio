using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Evaluate;
using PgmStudio.Pgm.Evaluate.Terms;
using PgmStudio.Pgm.Boards;
using PgmStudio.Pgm.Sketch;
using System.Text.Json;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Compose;

/// <summary>Everything one compose attempt produced, kept apart so tests can gate each step separately.</summary>
public sealed record ComposedStages(
    ComposeEnvelope Envelope, TeamUnit Unit, CrossingDesign Crossing, MidResult Mid, BoardModel Plan);

/// <summary>
/// Composes a full <see cref="BoardModel"/> from nothing but a player count and team shape, through the
/// partition-first box pipeline: derive the board envelope (<see cref="Envelope"/>), fix the crossing
/// arithmetic (<see cref="MidCarver.Crossing"/>), allocate the team unit's box layout under the front
/// guard (<see cref="TeamUnitAllocator"/>), fill it hub-first into labeled pieces + rooms
/// (<see cref="TeamUnitFiller"/>), carve the mid band (<see cref="MidCarver.TryCarve"/>), and assemble the
/// plan. The mid is one build band spanning the axis, docked <b>flush</b> against the unit's front faces — a
/// flat front edge takes the build zone straight against it — carrying a row of shared stones astride the
/// axis where the front hull affords them, so the fanned board is two units connected by the crossing and
/// the ground in it. Every attempt's assembled plan, compiled to its sketch, must pass the
/// <see cref="LayoutEvaluator"/> hard-terms gate (<see cref="Gate"/>) — no structural errors, no WL2/PC-C/G2 lint, every void hop
/// in G5's band, the mid band clear of every wool by two cells (BZ6), the spawn and every wool far enough from
/// the crossing (SP10, WL10) — or the whole attempt is resampled (an optional <see cref="IComposeRejectSink"/>
/// captures why). Each wool approach gets one defence wall where a seam qualifies (<see cref="WallPlacer"/>).
/// </summary>
public static class Composer
{
    private const int ComposeAttempts = 60;

    /// <summary>The lateral slack the mid band may carry over the front it docks, in cells
    /// (<see cref="FrontHullSlackCells"/>). Zero admits every front whose hull is symmetric about the axis — the
    /// twin front with unequal legs, the asymmetric hub form — which a per-face test refuses. A small
    /// positive cap additionally admits a narrow front slid off-centre, at the cost of the band reaching past it
    /// by that much; the slack is <c>2 ×</c> the front hull's offset from the axis, so this allows one cell of
    /// offset per cell of cap, halved.
    ///
    /// <para>This bounds an <b>authored</b> plan (the BZ9 finding in <see cref="Producibility"/>), which may draw
    /// its front anywhere. The composer does not consult it: it centres the unit on its face
    /// (<see cref="UnitPlacement.CentreFaceOnAxis"/>) and the face's span is even
    /// (<see cref="TeamUnitAllocator"/>), so a composed front's residual offset is at most half a cell — one cell
    /// of slack against a cap of four, which is why nothing resamples against it.</para></summary>
    internal const int FrontSlackCapCells = 4;

    public static BoardModel Compose(ComposeRequest request, IComposeRejectSink? rejects = null) =>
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
        var splitBand = MidCarver.LateralFlip(envelope.Symmetry) && rng.NextBool(MidCarver.SplitBandChance);
        // both row draws are made whenever a band could carry stones at all, so the sequence does not depend
        // on how they combine. A keyed row under a laterally flipping image needs the pair — its stones'
        // images land on the enemy's own faces, which only a second rank keeps clear of them — so asking to
        // key is also asking for two ranks wherever the share can pay for them.
        var fine = !splitBand && rng.NextBool(MidCarver.FineRowChance);
        var wantsPair = !splitBand && rng.NextBool(MidCarver.DoubleRankChance);
        var doubleRank = MidCarver.AffordsTwoRanks(envelope)
                         && (wantsPair || (fine && MidCarver.LateralFlip(envelope.Symmetry)));
        var crossing = MidCarver.Crossing(envelope, splitBand, doubleRank, fine);

        for (var attempt = 0; attempt < ComposeAttempts; attempt++)
        {
            if (TeamUnitAllocator.Allocate(envelope, rng, crossing) is not { } layout) continue;
            if (TeamUnitFiller.Fill(layout, rng) is not { } filled) continue;
            // place the finished unit rather than take where it was built: the allocator anchors on the hub, but
            // the face is what the mid docks, so re-anchor the unit on its face before the band is derived
            var unit = UnitPlacement.CentreFaceOnAxis(filled, envelope.Symmetry);
            // no parallel-fronts resample is needed: under a laterally-flipping symmetry a front sitting off
            // the axis would make the band overflow past the faces it docks, but centring the unit on its face
            // leaves a residual offset of half a cell at most. The rule still binds authored
            // plans, which may draw a front anywhere; it is read back there (BZ9).

            // the spend gate: what the unit actually built, against the band's budget. The allocator aims in box
            // footprints, which is all it has before a fill exists, and a holed compound's land is a fifth less than
            // its footprint — so the contract is read here, off the pieces, and an attempt that left land
            // unplaced or overran the band is resampled rather than shipped.
            var built = LandCells(unit);
            if (built < envelope.UnitBudgetCells * UnitTuning.SpendFloor
                || built > envelope.UnitBudgetCells * UnitTuning.SpendCeiling)
            {
                rejects?.Reject(new RejectRecord(
                    request.Seed, request.PlayersPerTeam, request.Teams, request.Symmetry, attempt, "spend",
                    "spend", LayoutRules.LayoutFill, [$"built {built:F0} of {envelope.UnitBudgetCells:F0} cells"]));
                continue;
            }

            var mid = MidCarver.TryCarve(envelope, crossing, unit);
            if (mid is null) continue;

            var (walled, walls) = WallPlacer.Place(unit, envelope.Cell);
            var plan = Assemble(request, envelope, walled, mid, walls);
            var violation = Gate(plan, walled, envelope.Cell);
            if (violation is not null)
            {
                rejects?.Reject(new RejectRecord(
                    request.Seed, request.PlayersPerTeam, request.Teams, request.Symmetry, attempt, "acceptance",
                    violation.TermId, violation.RuleId, violation.Subjects));
                continue;
            }
            return new ComposedStages(envelope, walled, crossing, mid, plan);
        }
        throw new ComposeException(
            $"composition could not assemble an acceptable plan within {ComposeAttempts} attempts " +
            $"(players {request.PlayersPerTeam}, teams {request.Teams}, symmetry '{request.Symmetry}', seed {request.Seed})");
    }

    /// <summary>The acceptance gate: the composer profile's hard terms, in their order, on the sketch the plan
    /// compiles to, read at the composer's own cell. The void hop (<c>G5</c>) is the one term read off the
    /// composer's boxes instead, because the composer bounds the hop between every two pieces a build band
    /// bridges and the sketch knows only the nearest gap between two landmasses (<see cref="BoxHops"/>).
    /// Null when the board is accepted.</summary>
    public static Violation? Gate(BoardModel plan, TeamUnit unit, int cell)
    {
        var (layout, intent) = ComposedSketch.Of(plan, unit);
        var layoutJson = JsonSerializer.Serialize(layout, SketchLayout.Json);
        var sketch = SketchMeasures.Context(layoutJson, intent, layout.Setup?.Board, cell)
            ?? throw new InvalidOperationException("a composed plan compiled to a sketch that builds nothing");
        foreach (var term in LayoutEvaluator.AllTerms)
        {
            if (term.Kind != TermKind.Hard || !EvaluationProfile.Composer.Enabled(term.Id)) continue;
            var violation = term is GapHopBand hop ? BoxHops.Violation(plan, hop) : term.Measure(sketch).Violation;
            if (violation is not null) return violation;
        }
        return null;
    }

    /// <summary>The land a team unit holds, in cells — the distinct cells its pieces cover, so two pieces
    /// meeting on a shared run count the overlap once. This is the currency the band's budget is stated in and
    /// the one the corpus was measured in: ground a player stands on, not the boxes it was seated in.</summary>
    public static int LandCells(TeamUnit unit)
    {
        var cells = new HashSet<(int X, int Z)>();
        foreach (var piece in unit.Pieces)
            for (var x = piece.Rect.X; x < piece.Rect.X + piece.Rect.Width; x++)
                for (var z = piece.Rect.Z; z < piece.Rect.Z + piece.Rect.Height; z++)
                    cells.Add((x, z));
        return cells.Count;
    }

    /// <summary>
    /// The lateral <b>slack</b> the mid band carries because the unit's front faces are not centred on the axis,
    /// in cells — the parallel-fronts requirement, measured rather than assumed.
    ///
    /// <para><see cref="MidCarver.TryCarve"/> spans the band across the hull of <em>both</em> images' faces, so
    /// the band is self-symmetric by construction and an off-centre front never makes it impossible — it makes it
    /// <b>wider than the front it docks</b>, which is precisely what BZ9 bounds ("fit to the crossing it serves,
    /// no slack"). This measures that excess: zero when the faces' hull is symmetric about the axis, growing as
    /// the front slides off it.</para>
    ///
    /// <para>The measure is the hull's offset, not a per-face mirror test: asking every face to have its mirror
    /// among the faces is something only a centred front can satisfy, and would reject every shifted or asymmetrically
    /// legged front outright, including ones whose hull is perfectly symmetric and which cost the band nothing.
    /// The hull is what the band actually reads.</para>
    ///
    /// <para>Takes the <paramref name="frame"/> rather than a symmetry string because a composed unit always grows
    /// on the +u side while an authored one may be drawn on either, and reading the front off the wrong side
    /// measures the back of the unit.</para>
    /// </summary>
    internal static int FrontHullSlackCells(Frame frame, IEnumerable<CellRect> rects)
    {
        var uv = rects.Select(frame.FromRect).ToList();
        if (uv.Count == 0) return 0;
        var minU = uv.Min(r => r.UMin);
        var faces = uv.Where(r => r.UMin == minU).Select(r => (Lo: r.VMin, Hi: r.VMin + r.VSpan)).ToList();
        int ownLo = faces.Min(f => f.Lo), ownHi = faces.Max(f => f.Hi);
        // the band takes the hull of the faces and their mirrors; its excess over the unit's own hull is the slack
        return Math.Max(ownHi, -ownLo) - Math.Min(ownLo, -ownHi) - (ownHi - ownLo);
    }

    /// <summary>The intent of a composed board with the player count it is for written into its name and its
    /// <c>maxPlayers</c> — the only two places a board differs across the player counts of one size band.</summary>
    public static MapIntent Label(MapIntent intent, int playersPerTeam, int teams, ulong seed) => intent with
    {
        MaxPlayers = playersPerTeam,
        Meta = (intent.Meta ?? new MetaIntent()) with { Name = Name(playersPerTeam, teams, seed) },
    };

    private static string Name(int playersPerTeam, int teams, ulong seed) => $"Composed p{playersPerTeam} t{teams} #{seed}";

    internal static BoardModel Assemble(
        ComposeRequest request, ComposeEnvelope envelope, TeamUnit unit, MidResult mid,
        IReadOnlyList<ComposedWall> walls)
    {
        var plan = new BoardModel
        {
            Globals = new BoardGlobals
            {
                Cell = envelope.Cell,
                Symmetry = envelope.Symmetry,
                Surface = envelope.Surface,
            },
        };
        plan.Meta = new BoardMeta { Name = Name(request.PlayersPerTeam, request.Teams, request.Seed) };
        plan.Globals.MaxPlayers = request.PlayersPerTeam;

        foreach (var piece in unit.Pieces)
            plan.Pieces.Add(new BoardPiece { Id = piece.Id, Role = piece.Role, Rect = piece.Rect });
        foreach (var stone in mid.Stones)
            plan.Pieces.Add(new BoardPiece
            {
                Id = stone.Id,
                Role = PieceRoles.Piece,
                Rect = stone.Rect,
                Surface = stone.Surface == envelope.Surface ? null : stone.Surface,
            });

        plan.Zones.Add(new BoardZone { Id = "mid-band", Rect = mid.BandRect });

        plan.Placements.Spawns.Add(new SpawnMarker
        {
            Piece = unit.Spawn.Piece, At = MarkerOffset(unit.Spawn, plan.Globals.Cell),
            Facing = unit.SpawnFacing,
        });
        foreach (var wool in unit.Wools)
            plan.Placements.Wools.Add(new WoolMarker
            {
                Piece = wool.Piece, At = MarkerOffset(wool, plan.Globals.Cell),
            });
        foreach (var wall in walls)
            plan.Walls.Add(new BoardWall { A = wall.Outer, B = wall.Inner });

        return plan;
    }

    // The emitters work in cells; a plan marker states blocks, so the conversion happens here, at the one
    // boundary where an emitted point becomes a stored offset.
    //
    // A marker must land on the block lattice with one parity on both axes (WX3), which SpawnPad.SameParity
    // is the one statement of.
    internal static double[] MarkerOffset(Marker marker, int cell)
    {
        var (x, z) = SpawnPad.SameParity(marker.X * cell, marker.Z * cell);
        return [x, z];
    }
}
