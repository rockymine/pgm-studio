namespace PgmStudio.Vocabulary;

/// <summary>The moments a rule may refuse at.</summary>
public static class RuleMoments
{
    /// <summary>What a request itself carries or names is read.</summary>
    public const string Request = "request";

    /// <summary>The documents of a map are read into its pieces, before a block is laid.</summary>
    public const string List = "list";

    /// <summary>A stage of the build closes.</summary>
    public const string Stage = "stage";

    /// <summary>The finished map is judged.</summary>
    public const string Map = "map";

    /// <summary>The <c>map.xml</c> is written.</summary>
    public const string File = "file";

    /// <summary>Every moment, in the order a map meets them.</summary>
    public static readonly string[] All = [Request, List, Stage, Map, File];
}
