namespace PgmStudio.Vocabulary;

/// <summary>What a rectangle is in the layout it is stated in.</summary>
public static class LayoutRoles
{
    /// <summary>A rectangle of a house; at the side it shares with its hall, its ridge runs into that side.</summary>
    public const string Wing = "wing";

    /// <summary>The wing whose ridge runs along the side another wing's ridge runs into.</summary>
    public const string Hall = "hall";

    /// <summary>The floor an enclosure is grown outward from.</summary>
    public const string OriginFloor = "origin floor";

    /// <summary>The mouth of a form: the side of it a player comes in by.</summary>
    public const string Entry = "entry";

    /// <summary>Every role.</summary>
    public static readonly string[] All = [Wing, Hall, OriginFloor, Entry];
}
