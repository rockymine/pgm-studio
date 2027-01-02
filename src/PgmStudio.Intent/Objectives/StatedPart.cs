using System.Text.Json.Serialization;
using PgmStudio.Geom;

namespace PgmStudio.Intent;

/// <summary>One part of a stated recipe.</summary>
/// <param name="Name">Its name, which the build record keeps.</param>
/// <param name="Blocks">Rows <c>[x, y, z, id, data]</c>, <c>y</c> 0 on the ground.</param>
public sealed record StatedPart(string Name, IReadOnlyList<int[]> Blocks)
{
    /// <summary>What its blocks hold, each stating the place of its block.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<BlockContents>? Contents { get; init; }

    /// <summary>The armour stands it stands.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ArmourStand>? Stands { get; init; }

    /// <summary>The rows as blocks.</summary>
    [JsonIgnore] public IEnumerable<BlockRow> Cells => BlockRow.Of(Blocks);
}

/// <summary>One row of a block list.</summary>
/// <param name="At">Where the block stands in its list's own frame.</param>
/// <param name="Id">The block's id.</param>
/// <param name="Data">The block's data value.</param>
public readonly record struct BlockRow(BlockPlace At, int Id, int Data)
{
    /// <summary>The row as a document states it.</summary>
    public int[] Numbers => [At.X, At.Y, At.Z, Id, Data];

    /// <summary>The rows that carry five numbers; a shorter one is left out.</summary>
    public static IEnumerable<BlockRow> Of(IReadOnlyList<int[]>? rows) =>
        (rows ?? []).Where(row => row.Length >= 5).Select(row => new BlockRow((row[0], row[1], row[2]), row[3], row[4]));

    /// <summary>How many courses the rows span, or nought without one.</summary>
    public static int Courses(IEnumerable<BlockRow> rows)
    {
        var courses = rows.Select(row => row.At.Y).ToList();
        return courses.Count > 0 ? courses.Max() - courses.Min() + 1 : 0;
    }
}
