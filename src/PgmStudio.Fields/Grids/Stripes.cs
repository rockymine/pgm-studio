namespace PgmStudio.Fields.Grids;

/// <summary>Stripes of stated lengths that repeat along a line.</summary>
public static class Stripes
{
    /// <summary>The index of the stripe a position falls in.</summary>
    /// <param name="lengths">At least one length; below 1 counts as 1.</param>
    public static int At(ReadOnlySpan<int> lengths, int position)
    {
        var cycle = 0;
        foreach (var length in lengths) cycle += Math.Max(1, length);
        var left = (position % cycle + cycle) % cycle;
        for (var index = 0; index < lengths.Length; index++)
        {
            var length = Math.Max(1, lengths[index]);
            if (left < length) return index;
            left -= length;
        }
        return lengths.Length - 1;
    }

    /// <summary>The position that leans stripes into diagonals.</summary>
    public static int Leaning(int along, int row, int slope) => along + row * slope;
}
