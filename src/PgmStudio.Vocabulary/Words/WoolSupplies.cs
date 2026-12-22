namespace PgmStudio.Vocabulary;

/// <summary>Where a wool's attackers take it from: a spawner the studio writes into the room, or a chest the
/// world already holds there with the wool in it, which PGM refills by itself.</summary>
public static class WoolSupplies
{
    /// <summary>A <c>&lt;spawner&gt;</c> dropping the wool at its spawn point while an attacker is in the room.</summary>
    public const string Spawner = PieceKinds.Spawner;

    /// <summary>A chest holding the wool at its location, which PGM refills every 30 seconds.</summary>
    public const string Chest = PieceKinds.Chest;

    /// <summary>Every supply, the default first.</summary>
    public static readonly string[] All = [Spawner, Chest];
}
