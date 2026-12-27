using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build;

/// <summary>Asks the masks of placement lines at the ground under a column, as paint asks them.</summary>
public sealed class AskedMasks
{
    private readonly IReadOnlyList<(PlacementRuleJson Line, (PaintMaskJson Stated, Mask Read)[] Masks)> asked;
    private readonly IReadOnlyDictionary<Column, int> ground;
    private readonly MaskSurroundings around;
    private readonly Dictionary<Column, (PlacementRuleJson Line, int Mask)?> known = [];

    /// <summary>The masks of <paramref name="lines"/> over <paramref name="ground"/>, the first air of each column.</summary>
    public AskedMasks(IReadOnlyList<PlacementRuleJson> lines, IReadOnlyDictionary<Column, int> ground, MaskSurroundings around)
    {
        (this.ground, this.around) = (ground, around);
        asked = [.. lines.Select(line => (line, line.Masks!.Select(stated => (stated, PaintRuleReader.MaskOf(stated)!.Read(around))).ToArray()))];
    }

    /// <summary>The first line, and its mask by position, that does not hold at a column with ground; null where all do.</summary>
    public (PlacementRuleJson Line, int Mask)? Stops(Column column)
    {
        if (asked.Count == 0 || !ground.TryGetValue(column, out var over)) return null;
        if (known.TryGetValue(column, out var before)) return before;
        var slope = TerrainProfile.LedgeSlope((dx, dz) => ground.TryGetValue(column.Shifted(dx, dz), out var beside) ? beside - 1 : over - 1);
        var position = new MaskPosition(column, around.SampleOf(column.X, column.Z), over - 1, Slope: slope, Around: around).At(over - 1);
        foreach (var (line, masks) in asked)
            for (var at = 0; at < masks.Length; at++)
                if (!masks[at].Read.Holds(in position)) return known[column] = (line, at);
        return known[column] = null;
    }

    /// <summary>What keeps a foot from standing, told of one piece, or null.</summary>
    public Finding? Declines(IEnumerable<Column> foot, string piece)
    {
        foreach (var column in foot)
            if (Stops(column) is var (line, mask))
                return new Finding(DressingRules.PlacementLine, $"{line.Id} fails {piece}: its {line.Masks![mask].Kind} mask does not hold at ({column.X}, {column.Z})",
                    Severity.Decline, Subjects: [piece]) { Name = line.Id };
        return null;
    }
}
