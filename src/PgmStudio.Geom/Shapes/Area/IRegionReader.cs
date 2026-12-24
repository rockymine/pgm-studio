namespace PgmStudio.Geom;

/// <summary>What the regions of a map document cover, each asked by the reference the document makes to it.</summary>
public interface IRegionReader
{
    /// <summary>What a region covers of <paramref name="over"/>; null where it bounds no column.</summary>
    Columns? Covered(object? reference, ColumnRect over);

    /// <summary>The lowest and highest height a region covers, both inside it, infinite where it states none.</summary>
    (double Low, double High) Heights(object? reference);

    /// <summary>The covered column nearest a region's middle, read in <paramref name="over"/> where the region has no end.</summary>
    Column? Middle(object? reference, ColumnRect over);

    /// <summary>The course a region's lowest point lies in, or null where it states no height.</summary>
    int? LowestCourse(object? reference);
}
