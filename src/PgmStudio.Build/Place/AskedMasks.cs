using PgmStudio.Build.Masks;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Place;

/// <summary>Asks the masks of placement lines at the ground under a column, as paint asks them.</summary>
public sealed class AskedMasks
{
    private readonly IReadOnlyList<(PlacementRuleJson Line, (MaskJson Stated, Mask Read)[] Masks)> asked;
    private readonly IReadOnlyDictionary<Column, int> ground;
    private readonly MaskSurroundings around;
    private readonly Dictionary<(Column, int, int), (PlacementRuleJson Line, int Mask)?> known = [];
    private readonly Dictionary<(Column, int, int), IReadOnlyList<(PlacementRuleJson Line, int Mask)>> warned = [];

    /// <summary>The masks of <paramref name="lines"/> over <paramref name="ground"/>, the first air of each column.</summary>
    public AskedMasks(IReadOnlyList<PlacementRuleJson> lines, IReadOnlyDictionary<Column, int> ground, MaskSurroundings around)
    {
        (this.ground, this.around) = (ground, around);
        asked = [.. lines.Where(line => line.Parts is null).Select(line => (line, line.Masks!.Select((stated, index) => (stated, MaskReader.MaskOf(stated, line.Id, index)!.Read(around))).ToArray()))];
    }

    /// <summary>The first line that declines, with the mask position that fails, at a column with ground, else null.</summary>
    public (PlacementRuleJson Line, int Mask)? Stops(Column column, int from, int to, bool raised = false, int? at = null)
    {
        if (asked.Count == 0 || !ground.TryGetValue(column, out var over)) return null;
        if (known.TryGetValue((column, from, to), out var before)) return before;
        foreach (var failed in Failing(column, from, to, raised, at ?? over, complaints: false)) return known[(column, from, to)] = failed;
        return known[(column, from, to)] = null;
    }

    /// <summary>Each line that only complains and fails at a column with ground, with the mask position that fails.</summary>
    public IReadOnlyList<(PlacementRuleJson Line, int Mask)> Warns(Column column, int from, int to, bool raised = false, int? at = null)
    {
        if (asked.Count == 0 || !ground.TryGetValue(column, out var over)) return [];
        return warned.TryGetValue((column, from, to), out var before) ? before
            : warned[(column, from, to)] = [.. Failing(column, from, to, raised, at ?? over, complaints: true)];
    }

    private IEnumerable<(PlacementRuleJson Line, int Mask)> Failing(Column column, int from, int to, bool raised, int over, bool complaints)
    {
        var lines = asked.Where(entry => (entry.Line.Verdict == PlacementRules.Complaint) == complaints);
        var slope = TerrainProfile.LedgeSlope((dx, dz) => ground.TryGetValue(column.Shifted(dx, dz), out var beside) ? beside - 1 : over - 1);
        var position = new MaskPosition(column, around.SampleOf(column.X, column.Z), over - 1, Slope: slope, Around: around, Piece: (from, to, PgmStudio.Measures.Space.LookedDownTo(raised, from))).At(over - 1);
        foreach (var (line, masks) in lines)
            for (var index = 0; index < masks.Length; index++)
                if (!masks[index].Read.Holds(in position)) { yield return (line, index); break; }
    }

    /// <summary>What a line on named parts says of a thing, where too few of their blocks pass.</summary>
    /// <param name="lines">The lines that count; one without parts says nothing here.</param>
    /// <param name="blocks">The thing's blocks by part.</param>
    /// <param name="piece">The piece they are.</param>
    /// <param name="ground">The first course of air over each column.</param>
    /// <param name="around">What the masks read.</param>
    public static IEnumerable<Finding> Counted(IReadOnlyList<PlacementRuleJson> lines, IReadOnlyList<PartBlock> blocks, PieceId piece, IReadOnlyDictionary<Column, int> ground, MaskSurroundings around)
    {
        foreach (var line in lines.Where(line => line.Parts is not null))
        {
            var masks = MaskReader.MasksOf(line.Masks, line.Id).Select(mask => mask.Read(around)).ToList();
            var lowest = line.Parts!.Contains(StampParts.Foot) && !blocks.Any(at => StampParts.Within(at.Part, StampParts.Foot))
                ? blocks.Select(at => (int?)at.Block.Y).Min() : null;
            var places = blocks.Where(at => at.Block.Y == lowest || line.Parts!.Any(part => part == PieceKinds.Whole || StampParts.Within(at.Part, StampParts.Of(piece.Kind, part)))).Select(at => at.Block).ToList();
            var passing = places.Count(at => Mask.AllHold(masks, new MaskPosition((at.X, at.Z), around.SampleOf(at.X, at.Z), ground.GetValueOrDefault((at.X, at.Z)) - 1, Around: around).At(at.Y)));
            var least = line.Share ?? 1;
            if (places.Count == 0 || passing >= least * places.Count) continue;
            yield return new Finding(DressingRules.PlacementLine, $"{line.Id} fails {piece.Kind}:{piece.Unit}: {passing} of {places.Count} blocks pass, at least {least.ToString(System.Globalization.CultureInfo.InvariantCulture)}",
                line.Verdict == PlacementRules.Complaint ? Severity.Complaint : Severity.Decline, Subjects: [piece.Unit]) { Name = line.Id };
        }
    }

    /// <summary>The line that keeps a plant or water out of a column, or null.</summary>
    public PlacementRuleJson? Bars(Column column, int? at = null) => ground.TryGetValue(column, out var over) && Stops(column, at ?? over, at ?? over, at: at) is var (line, _) ? line : null;

    /// <summary>What keeps a foot from standing, told of one piece, or null.</summary>
    public Finding? Declines(IEnumerable<Column> foot, PieceId piece, int from, int to, bool raised)
    {
        foreach (var column in foot)
            if (Stops(column, from, to, raised) is var (line, mask))
                return Said(line, mask, column, piece, Severity.Decline);
        return null;
    }

    /// <summary>What each line that only complains says of a foot, once a line.</summary>
    public IEnumerable<Finding> Complaints(IEnumerable<Column> foot, PieceId piece, int from, int to, bool raised) =>
        foot.SelectMany(column => Warns(column, from, to, raised).Select(failed => (failed.Line, failed.Mask, column)))
            .GroupBy(failed => failed.Line.Id, StringComparer.Ordinal)
            .Select(named => named.First())
            .Select(failed => Said(failed.Line, failed.Mask, failed.column, piece, Severity.Complaint));

    private static Finding Said(PlacementRuleJson line, int mask, Column column, PieceId piece, Severity severity) =>
        new(line.Id == PlacementRules.SteepGround.Id ? SlopeCriteria.BoulderOffSteepGround.Alias! : DressingRules.PlacementLine,
            $"{line.Id} fails {piece.Kind}:{piece.Unit}: its {line.Masks![mask].Kind} mask does not hold at ({column.X}, {column.Z})",
            severity, Subjects: [piece.Unit]) { Name = line.Id };
}
