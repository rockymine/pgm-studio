using System.Reflection;

namespace PgmStudio.Vocabulary.Tests;

public sealed class BoardRegionsTests
{
    [Test]
    public async Task Every_region_word_is_listed_once_and_defined_in_the_glossary()
    {
        var declared = typeof(BoardRegions).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral).Select(field => (string)field.GetRawConstantValue()!).ToList();

        await Assert.That(BoardRegions.All).IsEquivalentTo(declared);
        await Assert.That(BoardRegions.All.Except(Glossary.Terms.Select(term => term.Term))).IsEmpty();
        await Assert.That(BoardRegions.All.Intersect([.. PlayRegions.All, .. PieceKinds.All])).IsEmpty();
    }
}
