namespace PgmStudio.Geom;

/// <summary>What the regions of a map document cover, each asked by the reference the document makes to it.</summary>
public interface IRegionReader
{
    /// <summary>The columns of <paramref name="over"/> a region covers, or null where it bounds no column.</summary>
    Columns? Covered(object? reference, ColumnRect over);

    /// <summary>The lowest and highest height a region covers, both inside it, infinite where it states none.</summary>
    (double Low, double High) Heights(object? reference);

    /// <summary>The covered column nearest a region's middle, or the column its point stands in; null where it has neither.</summary>
    /// <param name="reference">The region.</param>
    /// <param name="over">The columns a region without an end is read in.</param>
    Column? Middle(object? reference, ColumnRect over);

    /// <summary>The course a region's lowest point lies in, or null where it states no height.</summary>
    int? LowestCourse(object? reference);
}
