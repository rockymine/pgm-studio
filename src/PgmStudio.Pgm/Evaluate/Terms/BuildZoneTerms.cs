using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Pgm.Compose;
using PgmStudio.Pgm.Derive;
using PgmStudio.Pgm.Boards;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Evaluate.Terms;

/// <summary>BZ6: the build region between the fronts keeps its distance from every wool's room, in every symmetry
/// copy. Reads the front-to-front build cells against each room, as the sketch's board check measures them.</summary>
public sealed class BandWoolClearance : ILayoutTerm
{
    public string Id => "band-wool-clearance";
    public string RuleId => LayoutRules.MidZoneNearWool;
    public TermKind Kind => TermKind.Hard;

    public TermScore Measure(EvalContext ctx) => TermScores.Raised(this, ctx);
}

/// <summary>MD7: the mid build region is at least <see cref="WidthFloorBlocks"/> wide across the fronts for the
/// layout's size band. The distance is the shortfall over half the floor. A plan with no <c>mid-band</c> zone is
/// not read.</summary>
public sealed class ThinMiddle : ILayoutTerm
{
    /// <summary>The narrowest band the author accepts for a layout of <paramref name="band"/>, in blocks.</summary>
    public static int WidthFloorBlocks(string band) => SizeBands.Canonical(band) switch
    {
        SizeBands.Nano => 24,
        SizeBands.Micro => 32,
        SizeBands.Milli => 40,
        _ => 48,
    };

    public string Id => "thin-middle";
    public string RuleId => LayoutRules.ThinMiddle;
    public TermKind Kind => TermKind.Soft;

    public TermScore Measure(EvalContext ctx)
    {
        if (ctx.Mid is not { } band) return TermScores.Clean(this);
        var floor = WidthFloorBlocks(SizeBands.Of(ctx.MaxPlayers));
        var distance = Math.Max(0, floor - band.Width) / (floor / 2.0);
        if (distance <= 0) return TermScores.Clean(this);
        return TermScores.Soft(this, distance, $"the mid build region is {band.Width:0} blocks wide, less than {floor} blocks",
            band.Subjects, [Ev.Rect(EvidenceTags.Offender, band.Rect)], new Measurement(band.Width, Low: floor));
    }
}

/// <summary>MD8: the mid build region runs front to front at most <see cref="MaxLengthPerWidth"/> times its width.
/// The distance is how far the ratio runs over. A plan with no <c>mid-band</c> zone is not read.</summary>
public sealed class LongMiddle : ILayoutTerm
{
    /// <summary>A band longer than this many times its width reads as a corridor to walk rather than ground to
    /// fight over.</summary>
    public const double MaxLengthPerWidth = 2.0;

    public string Id => "long-middle";
    public string RuleId => LayoutRules.LongMiddle;
    public TermKind Kind => TermKind.Soft;

    public TermScore Measure(EvalContext ctx)
    {
        if (ctx.Mid is not { } band) return TermScores.Clean(this);
        var distance = Math.Max(0, band.Length / band.Width - MaxLengthPerWidth);
        if (distance <= 0) return TermScores.Clean(this);
        return TermScores.Soft(this, distance,
            $"the mid build region is {band.Length:0} blocks long, {band.Length / band.Width:0.##} times its width, more "
            + $"than {MaxLengthPerWidth:0} times",
            band.Subjects, [Ev.Rect(EvidenceTags.Offender, band.Rect)],
            new Measurement(band.Length / band.Width, High: MaxLengthPerWidth));
    }
}

/// <summary>The build band between the fronts, in cells, measured in blocks across the fronts and front to
/// front, with what a finding over it highlights. Null where there is none, or one with no width.</summary>
internal sealed record MidBand(CellRect Rect, double Width, double Length, IReadOnlyList<string> Subjects)
{

    /// <summary>The rectangle round a board's front-to-front build cells: the region linking the two fronts.</summary>
    public static MidBand? Of(BoardStructure board, string? mode)
    {
        var band = board.BuildKindOf.Where(entry => entry.Value == "front-front").Select(entry => entry.Key).ToList();
        if (band.Count == 0) return null;
        int minX = band.Min(cell => cell.Item1), minZ = band.Min(cell => cell.Item2);
        var rect = new CellRect(minX, minZ, band.Max(cell => cell.Item1) - minX + 1, band.Max(cell => cell.Item2) - minZ + 1);
        return Measured(rect, mode ?? "", board.Cell, []);
    }

    private static MidBand? Measured(CellRect rect, string mode, int cell, IReadOnlyList<string> subjects)
    {
        var span = Frame.For(mode).FromRect(rect);
        double width = span.VSpan * cell, length = span.USpan * cell;
        return width <= 0 ? null : new MidBand(rect, width, length, subjects);
    }
}
