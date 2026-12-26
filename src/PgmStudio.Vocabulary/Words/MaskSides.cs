namespace PgmStudio.Vocabulary;

/// <summary>Where a mask looks for a block, seen from the one it is asked about.</summary>
public static class MaskSides
{
    /// <summary>The place itself.</summary>
    public const string At = "at";

    /// <summary>The courses over it.</summary>
    public const string Above = "above";

    /// <summary>The courses under it.</summary>
    public const string Below = "below";

    /// <summary>The blocks at its height.</summary>
    public const string Beside = "beside";

    /// <summary>The blocks on every side, over and under it too.</summary>
    public const string Around = "around";

    /// <summary>The sides along one column.</summary>
    public static readonly string[] Upright = [Above, Below];

    /// <summary>The sides that reach into other columns.</summary>
    public static readonly string[] Across = [Beside, Around];

    /// <summary>Every side.</summary>
    public static readonly string[] All = [At, .. Upright, .. Across];
}
