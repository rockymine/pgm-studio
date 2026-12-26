namespace PgmStudio.Build.Paint;

/// <summary>Where a mask looks for a block, seen from the position it is asked about.</summary>
public enum MaskSide
{
    /// <summary>The position itself.</summary>
    At,

    /// <summary>The courses over it.</summary>
    Above,

    /// <summary>The courses under it.</summary>
    Below,

    /// <summary>The blocks at its height.</summary>
    Beside,

    /// <summary>The blocks on every side.</summary>
    Around,
}
