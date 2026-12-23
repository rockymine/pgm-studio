using PgmStudio.Geom;
using PgmStudio.Build.Composition.Shapes;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition;

/// <summary>Lays the form of a front line in its box: the spine at the hub, the arms towards the enemy.</summary>
public static class FrontlineBoxEmitter
{
    /// <summary>Draws the stretch of each arm along <paramref name="spine"/> cells, or null where the spine is too short.</summary>
    public static IReadOnlyList<Span>? SampleArms(ComposeRng rng, int spine, int arms, int cell)
    {
        var least = ComposerNumbers.NarrowestLane.LeastCells(cell);
        int leastBay = ComposerNumbers.FrontLineBay.LeastCells(cell), mostBay = ComposerNumbers.FrontLineBay.MostCells(cell);
        if (arms == 1)
        {
            var most = Math.Min(mostBay, (spine - 1) / 2);
            if (most < leastBay) return null;
            var notch = rng.NextInt(leastBay, most + 1);
            return rng.NextBool(ComposerNumbers.ArmAtLowEnd) ? [new(0, spine - notch)] : [new(notch, spine)];
        }
        if (arms != 2 || spine < 2 * least + leastBay) return null;
        var bay = rng.NextInt(leastBay, Math.Min(mostBay, spine - 2 * least) + 1);
        var ends = rng.NextInt(0, Math.Min(spine - 2 * least - bay, (int)(spine * ComposerNumbers.FrontLineEnds.High!.Value)) + 1);
        var both = spine - bay - ends;
        var ratio = ComposerNumbers.FrontLineArmRatio.Highest;
        int narrowest = Math.Max(least, (both + ratio) / (ratio + 1)), widest = Math.Min(both - least, ratio * both / (ratio + 1));
        if (narrowest > widest) return null;
        var first = rng.NextInt(narrowest, widest + 1);
        var start = rng.NextInt(0, ends + 1);
        return [new(start, start + first), new(start + first + bay, start + both + bay)];
    }

    /// <summary>A front line laid in its box, or null where <paramref name="refused"/> says why.</summary>
    /// <param name="box">The box.</param>
    /// <param name="mouth">The side the hub lies at.</param>
    /// <param name="form">The form.</param>
    /// <param name="refused">Why nothing is laid.</param>
    /// <param name="arms">The stretch each arm takes, or null for arms at the ends.</param>
    public static Compound? Fill(Box box, Side mouth, CompoundForm form, out Findings refused, IReadOnlyList<Span>? arms = null)
    {
        refused = Findings.None;
        var (spine, depth) = BoxSize.Of(box.Rect, mouth);
        var lane = box.LaneWidth;
        if (!FillMenu.For(TeamRoles.FrontLine).Contains(form))
        {
            refused = FillFindings.NotOffered(form, TeamRoles.FrontLine);
            return null;
        }
        arms ??= form.Arms() switch
        {
            1 => [new(0, spine - lane)],
            2 => [new(0, lane), new(spine - lane, spine)],
            _ => [],
        };
        if (arms.Count != form.Arms() || (form is CompoundForm.L && arms[0].Length <= spine - arms[0].Length))
        {
            refused = FillFindings.NotBuilt($"The form {form.Word()} has {form.Arms()} arms, and a single one is wider than the notch beside it; this spine is {spine} cells long.");
            return null;
        }
        try
        {
            var compound = form.Arms() == 0
                ? CompoundEmitter.Rectangle(spine, depth)
                : CompoundEmitter.SpineArms(spine, lane, [.. arms.Select(arm => (arm.Min, arm.Length, depth - lane))]);
            return compound.Turned(mouth.NorthOnto(), spine, depth);
        }
        catch (ArgumentException reason)
        {
            refused = FillFindings.NotBuilt(reason.Message);
            return null;
        }
    }
}
