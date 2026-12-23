using PgmStudio.Geom;

namespace PgmStudio.Build;

/// <summary>How high the ground reaches where a structure stands.</summary>
public static class GroundTops
{
    /// <summary>The highest top in <paramref name="tops"/> among <paramref name="columns"/>, or <paramref name="fallback"/> where none has ground.</summary>
    public static int Highest(IReadOnlyDictionary<(int X, int Z), int> tops, IEnumerable<Column> columns, int fallback) =>
        columns.Where(column => tops.ContainsKey(column)).Select(column => tops[column]).DefaultIfEmpty(fallback).Max();
}
