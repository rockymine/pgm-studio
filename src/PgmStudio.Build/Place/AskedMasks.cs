using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Asks the masks of placement lines at the ground under a column, as paint asks them.</summary>
public sealed class AskedMasks
{
    private readonly IReadOnlyList<(PlacementRuleJson Line, (PaintMaskJson Stated, Mask Read)[] Masks)> asked;
    private readonly IReadOnlyDictionary<Column, int> ground;
    private readonly MaskSurroundings around;
    private readonly Dictionary<(Column, int, int), (PlacementRuleJson Line, int Mask)?> known = [];

    /// <summary>The masks of <paramref name="lines"/> over <paramref name="ground"/>, the first air of each column.</summary>
    public AskedMasks(IReadOnlyList<PlacementRuleJson> lines, IReadOnlyDictionary<Column, int> ground, MaskSurroundings around)
    {
        (this.ground, this.around) = (ground, around);
        asked = [.. lines.Select(line => (line, line.Masks!.Select(stated => (stated, PaintRuleReader.MaskOf(stated)!.Read(around))).ToArray()))];
    }

    /// <summary>The first line and mask position that fail at a column with ground, else null.</summary>
    public (PlacementRuleJson Line, int Mask)? Stops(Column column, int from, int to, bool raised = false)
    {
        if (asked.Count == 0 || !ground.TryGetValue(column, out var over)) return null;
        if (known.TryGetValue((column, from, to), out var before)) return before;
        var slope = TerrainProfile.LedgeSlope((dx, dz) => ground.TryGetValue(column.Shifted(dx, dz), out var beside) ? beside - 1 : over - 1);
        var position = new MaskPosition(column, around.SampleOf(column.X, column.Z), over - 1, Slope: slope, Around: around, Thing: (from, to, PgmStudio.Measures.Space.LookedDownTo(raised, from))).At(over - 1);
        foreach (var (line, masks) in asked)
            for (var at = 0; at < masks.Length; at++)
                if (!masks[at].Read.Holds(in position)) return known[(column, from, to)] = (line, at);
        return known[(column, from, to)] = null;
    }

    /// <summary>The line that keeps a plant or water out of a column, or null.</summary>
    public PlacementRuleJson? Bars(Column column) => ground.TryGetValue(column, out var over) && Stops(column, over, over) is var (line, _) ? line : null;

    /// <summary>What keeps a foot from standing, told of one piece, or null.</summary>
    public Finding? Declines(IEnumerable<Column> foot, PieceId piece, int from, int to, bool raised)
    {
        foreach (var column in foot)
            if (Stops(column, from, to, raised) is var (line, mask))
                return new Finding(line.Id == PlacementRules.SteepGround.Id ? SlopeCriteria.BoulderOffSteepGround.Alias! : DressingRules.PlacementLine, $"{line.Id} fails {piece.Kind}:{piece.Unit}: its {line.Masks![mask].Kind} mask does not hold at ({column.X}, {column.Z})",
                    Severity.Decline, Subjects: [piece.Unit]) { Name = line.Id };
        return null;
    }
}
