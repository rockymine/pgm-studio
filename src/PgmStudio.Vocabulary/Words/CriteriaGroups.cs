namespace PgmStudio.Vocabulary;

/// <summary>What a rule or a criterion is about, one word each.</summary>
public static class CriteriaGroups
{
    /// <summary>The ground and the paths over it.</summary>
    public const string Ground = "ground";

    /// <summary>The build zones, the approach walls and the ways between them.</summary>
    public const string Zones = "zones";

    /// <summary>The monuments, cores, wools and spawns.</summary>
    public const string Goals = "goals";

    /// <summary>The houses, trees, chests and other pieces.</summary>
    public const string Pieces = "pieces";

    /// <summary>How things line up and mirror.</summary>
    public const string Layout = "layout";

    /// <summary>The single blocks.</summary>
    public const string Blocks = "blocks";

    /// <summary>Whether a stored document, a file or a world can be read.</summary>
    public const string Reading = "reading";

    /// <summary>The call itself.</summary>
    public const string Request = "request";

    /// <summary>Every group.</summary>
    public static readonly string[] All = [Ground, Zones, Goals, Pieces, Layout, Blocks, Reading, Request];
}
