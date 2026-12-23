namespace PgmStudio.Vocabulary;

/// <summary>The region elements PGM reads that state numbers of their own.</summary>
public static class RegionTypes
{
    /// <summary>The bounded shapes, none of them made from another region.</summary>
    public static readonly string[] Shapes = ["rectangle", "cuboid", "cylinder", "circle", "sphere", "point", "block"];
}
