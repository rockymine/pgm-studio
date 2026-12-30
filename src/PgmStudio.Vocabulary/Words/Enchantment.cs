namespace PgmStudio.Vocabulary;

/// <summary>An enchantment on a stack.</summary>
/// <param name="Name">PGM's name, Bukkit's name or the game's number.</param>
/// <param name="Level">Its level, 1 the first.</param>
public sealed record Enchantment(string Name, int Level = 1);
