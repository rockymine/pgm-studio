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

    /// <summary>A thing named in the mask, by blocks across the ground, whatever its height.</summary>
    public const string Across = "across";

    /// <summary>The one block north of it, toward low z.</summary>
    public const string North = "north";

    /// <summary>The one block east of it, toward high x.</summary>
    public const string East = "east";

    /// <summary>The one block south of it, toward high z.</summary>
    public const string South = "south";

    /// <summary>The one block west of it, toward low x.</summary>
    public const string West = "west";

    /// <summary>The four compass sides, each the side as the author draws it.</summary>
    public static readonly string[] Compass = [North, East, South, West];

    /// <summary>The sides along one column.</summary>
    public static readonly string[] Upright = [Above, Below];

    /// <summary>The sides that reach into other columns.</summary>
    public static readonly string[] Reaching = [Beside, Around, Across, .. Compass];

    /// <summary>Every side.</summary>
    public static readonly string[] All = [At, .. Upright, .. Reaching];
}
