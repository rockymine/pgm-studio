namespace PgmStudio.Vocabulary.Tests;

/// <summary>Words for a screen or a message start with a capital, and nothing else of them changes.</summary>
public sealed class WordingTests
{
    [Test]
    [Arguments("dark oak", "Dark oak")]
    [Arguments("PGM map", "PGM map")]
    [Arguments("3 blocks", "3 blocks")]
    [Arguments("", "")]
    public async Task Only_the_first_letter_becomes_a_capital(string words, string shown) =>
        await Assert.That(Wording.Capitalised(words)).IsEqualTo(shown);
}
