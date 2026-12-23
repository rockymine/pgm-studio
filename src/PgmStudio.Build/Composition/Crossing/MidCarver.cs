using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition;

/// <summary>The rows of stones in a crossing: none, one astride the axis, or one on each side of it.</summary>
public enum MidForm { None, SingleRank, DoubleRank }

/// <summary>How deep the stones are: as deep as the size band states, or one lane.</summary>
public enum MidGrain { Broad, Fine }

/// <summary>What a crossing is laid as, fixed before the team is laid out.</summary>
/// <param name="HalfGapCells">The cells between a front line and the axis.</param>
/// <param name="SplitBand">Whether two bands are asked for.</param>
/// <param name="Form">Its rows of stones.</param>
/// <param name="Grain">How deep its stones are.</param>
public sealed record CrossingDesign(int HalfGapCells, bool SplitBand, MidForm Form, MidGrain Grain);

/// <summary>A mid stepping stone standing astride the axis inside the band.</summary>
public sealed record MidStone(string Id, ColumnRect Rect, int Surface);

/// <summary>A crossing laid between two front lines, in cells.</summary>
/// <param name="BandRect">The band.</param>
/// <param name="Stones">The stones in it.</param>
/// <param name="Form">The rows they stand in.</param>
/// <param name="Grain">The depth it was drawn for.</param>
/// <param name="KeyedToFront">Whether each stone stands before a face of the front line.</param>
public sealed record MidResult(
    ColumnRect BandRect, IReadOnlyList<MidStone> Stones, MidForm Form, MidGrain Grain, bool KeyedToFront);

/// <summary>Lays the crossing between two front lines: a band as wide as their faces, and a row of stones in it.</summary>
public static class MidCarver
{
    /// <summary>The id every mid stone carries in front of its index, so a reader of a composed plan can tell
    /// the crossing's ground from the team unit's.</summary>
    public const string StoneIdPrefix = "mid-stone-";

    /// <summary>Whether a plan piece id names one of the crossing's own stones. A reader that means <em>the
    /// authored unit</em> asks this and leaves them out: a stone is ordinary generating terrain to everything
    /// that walks a board, and the one piece that sits across the axis, so a front-row read that counts it
    /// measures the crossing instead of the unit.</summary>
    public static bool IsStone(string? pieceId) =>
        pieceId is not null && pieceId.StartsWith(StoneIdPrefix, StringComparison.Ordinal);

    private static Limit StoneDeep(string band, MidGrain grain) =>
        (grain == MidGrain.Fine ? ComposerNumbers.Lane : ComposerNumbers.StoneDepth).Of(band);

    /// <summary>A mid stone's depth on this board, in cells — <b>even</b>, because a stone stands astride the
    /// axis and spends half its depth each side, which is what makes its own fanned image abut it into one
    /// shared island instead of landing as a second one across the gap (CT11).</summary>
    public static int StoneDeepCells(ComposeEnvelope env, MidGrain grain = MidGrain.Broad) => 2 * Math.Max(1,
        StoneDeep(env.Band, grain).NearestCells(2.0 * env.Cell));

    /// <summary>One hop on a grid of <paramref name="cell"/>-block cells.</summary>
    public static int HopCells(int cell) =>
        Math.Max(1, ComposerNumbers.Hop.NearestCells(cell));

    /// <summary>The cells of a crossing without stones on each side of the axis, on a grid of <paramref name="cell"/> blocks.</summary>
    public static int EmptyHalfGapCells(int cell) => Math.Max(
        ComposerNumbers.CrossingHalf.LeastCells(cell),
        ComposerNumbers.CrossingGap.NearestCells(2.0 * cell));

    /// <summary>How far a <b>double rank</b> stands off the axis, in cells: one hop, so the void between the
    /// two facing ranks is two of them — the board's longest single jump, and the one that crosses the centre
    /// line. A rank clear of the axis has its own image for the opposite rank, so a board carrying one is a
    /// stone each rather than a stone shared.</summary>
    public static int RankOffsetCells(int cell) => HopCells(cell);

    /// <summary>Whether the crossing's share can pay for two ranks at all: each rank is fanned, so the pair
    /// spends twice one rank's land, and the narrowest stone the aspect rule admits is as wide as it is deep.
    /// Below this the draw is not offered and the single rank is the only form — a band that asked for a pair
    /// it cannot afford would come out with nothing standing in it.</summary>
    public static bool AffordsTwoRanks(ComposeEnvelope env) =>
        env.MidLandCells >= 2 * StoneDeepCells(env) * (double)StoneDeepCells(env);

    /// <summary>Whether a board's symmetry admits a fine row's keying at this form. Under a laterally flipping image a
    /// stone keyed to one of the unit's own front faces has its image where the <b>enemy's</b> face is, and on
    /// a row astride the axis those two overlap — an interior clash rather than CT11's abutment. A double rank
    /// stands clear of the axis, so its image is the opposite rank and no two stones share a depth; under a
    /// mirror the cross coordinate is kept and every keyed stone is its own image, so either row serves.</summary>
    public static bool AdmitsFineRow(ComposeEnvelope env, MidForm form) =>
        form != MidForm.None && (!LateralFlip(env.Symmetry) || form == MidForm.DoubleRank);

    /// <summary>
    /// The crossing this board is allocated against: how far from the axis the unit's front sits, which row it
    /// will carry and whether the board asks for a split band. A <b>single rank</b> stands astride the axis and
    /// opens exactly one hop either side of it, so its half-gap is the hop plus half the stone; a <b>double
    /// rank</b> stands one hop off the axis, so its half-gap is that offset plus a whole stone plus the hop to
    /// the front. A split band carries none — the bay between its legs is the island — and takes
    /// <see cref="EmptyHalfGapCells"/>. Order-4 boards take the stoneless gap too: a quarter-turn mid is four
    /// fanned images of one wedge rather than two halves meeting, and CT10's archetypes are not this row.
    ///
    /// <para>Draw-free, so it perturbs no RNG sequence — <paramref name="doubleRank"/> is drawn by the caller
    /// in the board's own fixed order.</para>
    /// </summary>
    public static CrossingDesign Crossing(ComposeEnvelope env, bool splitBand, bool doubleRank, bool fine)
    {
        if (splitBand || env.Fold.Order != 2)
            return new(EmptyHalfGapCells(env.Cell), splitBand, MidForm.None, MidGrain.Broad);
        var form = doubleRank && AffordsTwoRanks(env) ? MidForm.DoubleRank : MidForm.SingleRank;
        var grain = fine && AdmitsFineRow(env, form) ? MidGrain.Fine : MidGrain.Broad;
        var deep = StoneDeepCells(env, grain);
        return form == MidForm.DoubleRank
            ? new(RankOffsetCells(env.Cell) + deep + HopCells(env.Cell), false, form, grain)
            : new(HopCells(env.Cell) + deep / 2, false, form, grain);
    }

    /// <summary>The land the crossing's stones hold on the <b>fanned</b> board, in cells. An authored stone
    /// astride the axis and its own image are one island, so the count is taken over the fan: counting what
    /// was authored would report half the ground on a board whose row is a mirrored pair, and all of it on one
    /// whose stone is centred.</summary>
    public static int StoneLandCells(ComposeEnvelope env, IReadOnlyList<MidStone> stones)
    {
        var images = Enumerable.Range(0, env.Fold.Order).ToList();
        return Columns.Of([.. stones.SelectMany(stone => images.Select(image => env.Fold.Image(stone.Rect, image)))]).Count;
    }

    /// <summary>Carve the band for a composed unit, or null when the band cannot keep its contact discipline
    /// (the caller retries the attempt).</summary>
    public static MidResult? TryCarve(ComposeEnvelope env, CrossingDesign design, TeamUnit unit)
    {
        var frame = Frame.OfFold(env.Symmetry);
        var h = design.HalfGapCells;
        var flip = LateralFlip(env.Symmetry);

        var local = unit.Pieces.Select(piece => (piece.Id, Rect: frame.ToLocal(piece.Rect))).ToList();
        var front = local.Min(piece => piece.Rect.MinZ);
        var frontPieces = local.Where(piece => piece.Rect.MinZ == front).ToList();
        var frontIds = frontPieces.Select(piece => piece.Id).ToHashSet();

        // the opposing faces the band connects: the unit's frontline faces and their orbit counterparts
        // across the axis — the band spans exactly their hull (BZ9, no slack)
        var faces = frontPieces.Select(piece => piece.Rect.X).ToList();
        var across = faces.Concat(faces.Select(face => flip ? new Span(-face.Max, -face.Min) : face))
            .Aggregate((all, face) => all.Around(face));

        // ...unless the face offers a split and the crossing asked for one, in which case the band spans a single
        // leg and the symmetry supplies its partner — two parallel crossings with the bay between them left as an
        // island. The mid reads the face here; it never asks the frontline to be shaped a particular way.
        var split = design.SplitBand ? SplitRun(faces, flip) : null;
        if (split is { } run) across = run;
        // A split the face refused leaves one band across the stoneless gap, and that band carries the single
        // rank at the depth the gap leaves a hop either side of.
        var refusedDeep = design.SplitBand && split is null ? RefusedSplitDeepCells(env) : 0;
        var form = refusedDeep > 0 ? MidForm.SingleRank : design.Form;

        var band = frame.ToMap(new ColumnRect(across.Min, -h, across.Max, h));
        if (!BandContactsOk(env, unit, band, frontIds)) return null;
        // the faces a keyed row lines up with are this unit's own, merged where two pieces abut, since two
        // touching pieces present one face to the mid rather than two
        var merged = Span.Merged(faces);
        var stones = Stones(env, band, form, design.Grain, merged, refusedDeep > 0 ? refusedDeep : null);
        var landed = design.Grain == MidGrain.Fine && Keyed(env, frame, merged,
                         StoneDeepCells(env, design.Grain), design.Form == MidForm.DoubleRank).Count > 0;
        return new MidResult(
            band, stones, stones.Count == 0 ? MidForm.None : form, design.Grain, landed);
    }

    /// <summary>How deep the stone a <b>refused</b> split carries stands, in cells, or 0 where it carries none.
    /// The gap was fixed at <see cref="EmptyHalfGapCells"/> before the face was known, so the stone takes what
    /// that gap leaves once a hop is kept to each front — even, because it stands astride the axis — and never
    /// more than the band's own stone depth. Only a two-image board carries one: a quarter-turn crossing is four
    /// wedges rather than a row.</summary>
    public static int RefusedSplitDeepCells(ComposeEnvelope env)
    {
        if (env.Fold.Order != 2) return 0;
        var room = 2 * (EmptyHalfGapCells(env.Cell) - HopCells(env.Cell));
        return room < 2 ? 0 : Math.Min(room, StoneDeepCells(env));
    }

    /// <summary>The row of stones in a band, each wider than it is deep, or none where no stone has room.</summary>
    /// <param name="env">The sizes of the board.</param>
    /// <param name="band">The band.</param>
    /// <param name="form">The rows asked for.</param>
    /// <param name="grain">The depth asked for.</param>
    /// <param name="faces">The faces of the front line a row may stand before.</param>
    /// <param name="deepCells">The depth of a stone, or null for the size band's.</param>
    public static IReadOnlyList<MidStone> Stones(
        ComposeEnvelope env, ColumnRect band, MidForm form, MidGrain grain = MidGrain.Broad,
        IReadOnlyList<Span>? faces = null, int? deepCells = null)
    {
        if (form == MidForm.None) return [];
        var frame = Frame.OfFold(env.Symmetry);
        var deep = deepCells ?? StoneDeepCells(env, grain);
        var pair = form == MidForm.DoubleRank;
        if (grain == MidGrain.Fine && faces is { Count: >= 2 }
            && Keyed(env, frame, faces, deep, pair) is { Count: > 0 } keyed) return keyed;
        var uMin = pair ? RankOffsetCells(env.Cell) : -deep / 2;
        var across = frame.ToLocal(band).X;
        var inset = ComposerNumbers.StoneFromEnd.LeastCells(env.Cell);
        var lo = across.Min + inset;
        var hi = across.Max - inset;
        var flip = LateralFlip(env.Symmetry);

        for (var count = ComposerNumbers.StonesInRow.Highest; count >= 1; count--)
            foreach (var hop in new[] { HopCells(env.Cell), HopCells(env.Cell) + 1 })
            {
                var byHull = (hi - lo - (count - 1) * hop) / count;
                var byLand = (int)(env.MidLandCells / ((pair ? 2 : 1) * count * (double)deep));
                var wide = Math.Min(byHull, byLand);
                if (count == 1 && !pair && wide % 2 != 0) wide--;  // a lone shared stone's span carries the parity
                if (wide < deep) continue;                     // wider than deep, or it is a line
                var span = count * wide + (count - 1) * hop;
                // a row astride the axis under a cross-flipping image has to sit symmetric about the axis's
                // own cell boundary, which takes an even span and centres the row on zero. A rank clear of the
                // axis is under no such rule — its image is the opposite rank, which lands where it lands — so
                // an odd span there only offsets the two ranks a cell from each other. A mirror keeps the
                // cross coordinate either way, and its rows centre in the band.
                if (!pair && flip && span % 2 != 0) continue;
                var rowLeft = flip ? -span / 2 : lo + (hi - lo - span) / 2;
                if (rowLeft < lo || rowLeft + span > hi) continue;

                var stones = new List<MidStone>();
                for (var index = 0; index < count; index++)
                {
                    var vMin = rowLeft + index * (wide + hop);
                    // in a row astride the axis the outer stones are each other's images; a rank clear of it
                    // has the opposite rank for its image, so every stone in it is authored
                    if (!pair && flip && 2 * vMin < -wide) continue;
                    stones.Add(new MidStone($"{StoneIdPrefix}{stones.Count}",
                                            frame.ToMap(ColumnRect.FromSize(vMin, uMin, wide, deep)), env.Surface));
                }
                return stones;
            }
        return [];
    }

    private static List<MidStone> Keyed(ComposeEnvelope env, Frame frame,
                                        IReadOnlyList<Span> faces, int deep, bool pair)
    {
        var chosen = faces.OrderByDescending(face => face.Length).Take(ComposerNumbers.StonesInRow.Highest)
                          .OrderBy(face => face.Min).ToList();
        if (chosen.Count < 2) return [];
        // the faces have to clear each other by a hop, because the stones on them inherit that gap: two legs
        // closer together than one carry a row a player crosses without leaving the ground it stands on
        for (var index = 1; index < chosen.Count; index++)
            if (chosen[index].Min - chosen[index - 1].Max < HopCells(env.Cell)) return [];

        // what one stone may be at its widest, so the row fits the crossing's share. A stone spans its whole
        // face where that is affordable and sits centred on it where it is not: the face is what a stone is
        // keyed to, and keying is about where the stone stands rather than how far it reaches.
        var cap = (int)(env.MidLandCells / (chosen.Count * (double)deep * (pair ? 2 : 1)));
        var widths = chosen.Select(face => Math.Min(face.Length, cap)).ToList();
        if (widths.Any(wide => wide < deep)) return [];

        var uMin = pair ? RankOffsetCells(env.Cell) : -deep / 2;
        return [.. chosen.Select((face, index) => new MidStone(
            $"{StoneIdPrefix}{index}",
            frame.ToMap(ColumnRect.FromSize(face.Min + (face.Length - widths[index]) / 2, uMin, widths[index], deep)),
            env.Surface))];
    }

    // The band's contact discipline: it borders the frontline pieces it connects (flush — never a lap), it
    // touches NOTHING else, and it keeps two full cells of clearance to every wool-carrying piece across all
    // orbit images (BZ6).
    private static bool BandContactsOk(
        ComposeEnvelope env, TeamUnit unit, ColumnRect band, IReadOnlySet<string> frontIds)
    {
        foreach (var piece in unit.Pieces)
        {
            var contact = ShapeRelation.Of(piece.Rect, band).Contact;
            if (contact == ShapeContact.Overlap) return false;
            if (contact == ShapeContact.Edge && !frontIds.Contains(piece.Id)) return false;
        }

        // BZ6, across images: any hole the mid opens toward a wool would bridge straight to the point
        var images = Enumerable.Range(0, env.Fold.Order).ToList();
        var bandImages = images.Select(image => env.Fold.Image(band, image)).ToList();
        var woolPieces = unit.Wools.Select(wool => wool.Piece).ToHashSet();
        return !unit.Pieces.Where(piece => woolPieces.Contains(piece.Id))
            .SelectMany(piece => images.Select(image => env.Fold.Image(piece.Rect, image)))
            .Any(piece => bandImages.Any(crossing => ShapeRelation.Of(piece, crossing).NearerThan(ComposerNumbers.WoolFromCrossing.LeastCells(env.Cell))));
    }

    private static Span? SplitRun(IReadOnlyList<Span> faces, bool flip) =>
        flip && Span.Merged(faces) is [var low, var high] && low.Min == -high.Max && low.Max == -high.Min ? low : null;

    /// <summary>Whether the opposing image runs the other way across the axis.</summary>
    public static bool LateralFlip(FoldMode symmetry) => symmetry is FoldMode.Rot180 or FoldMode.Rot90;
}
