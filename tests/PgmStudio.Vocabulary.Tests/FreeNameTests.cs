using PgmStudio.Vocabulary;

namespace PgmStudio.Vocabulary.Tests;

public class FreeNameTests
{
    [Test]
    public async Task A_taken_name_takes_the_first_free_count()
        => await Assert.That(FreeName.For("stone-noise", new HashSet<string> { "stone-noise", "stone-noise-2" }))
            .IsEqualTo("stone-noise-3");

    [Test]
    public async Task A_free_name_stays()
        => await Assert.That(FreeName.For("stone-noise", new HashSet<string> { "stone" })).IsEqualTo("stone-noise");
}
