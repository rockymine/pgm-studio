namespace PgmStudio.Vocabulary.Tests;

/// <summary>
/// The glossary is the one place a word is defined, so it has to hold together on its own: one entry per
/// word, every other name pointing at exactly one term, every word a definition leans on defined too, and
/// every definition short and plain enough to read in a tooltip.
/// </summary>
public class GlossaryTests
{
    private static readonly StringComparer Words = StringComparer.OrdinalIgnoreCase;

    [Test]
    public async Task Every_word_is_one_entry()
    {
        var doubled = Glossary.Terms.GroupBy(term => term.Term, Words).Where(group => group.Count() > 1)
            .Select(group => group.Key);

        await Assert.That(doubled).IsEmpty();
    }

    /// <summary>Another name answers one term and is never a term itself, or looking it up would answer two
    /// things.</summary>
    [Test]
    public async Task Every_other_name_points_at_one_term()
    {
        var terms = Glossary.Terms.Select(term => term.Term).ToHashSet(Words);
        var names = Glossary.Terms.SelectMany(term => term.AlsoCalled).Select(other => other.Name).ToList();

        await Assert.That(names.Where(terms.Contains)).IsEmpty();
        await Assert.That(names.GroupBy(name => name, Words).Where(group => group.Count() > 1).Select(group => group.Key))
            .IsEmpty();
    }

    [Test]
    public async Task Every_term_is_filed_under_one_listed_group()
    {
        var unfiled = Glossary.Terms.Where(term => !GlossaryGroups.All.Contains(term.Group))
            .Select(term => $"{term.Term}: '{term.Group}'");

        await Assert.That(unfiled).IsEmpty();
        await Assert.That(GlossaryGroups.All.Except(Glossary.Terms.Select(term => term.Group))).IsEmpty();
    }

    [Test]
    public async Task Every_other_name_carries_a_listed_mark()
    {
        var unmarked = Glossary.Terms.SelectMany(term => term.AlsoCalled).Where(other => !NameMarks.All.Contains(other.Mark));

        await Assert.That(unmarked).IsEmpty();
    }

    [Test]
    public async Task Every_related_word_is_defined()
    {
        var terms = Glossary.Terms.Select(term => term.Term).ToHashSet(Words);
        var dangling = Glossary.Terms
            .SelectMany(term => term.Related.Where(related => !terms.Contains(related)).Select(related => $"{term.Term} -> {related}"));

        await Assert.That(dangling).IsEmpty();
    }

    /// <summary>A definition holds to the glossary-definition surface: short, plain, and in the glossary's own
    /// words.</summary>
    [Test]
    public async Task Every_definition_holds_to_its_surface()
    {
        var found = Glossary.Terms.SelectMany(term => Writing.Check(term.Definition, TextSurfaces.GlossaryDefinition)
            .Select(fault => $"{term.Term}: {fault}")).ToList();

        await Assert.That(found).IsEmpty().Because(string.Join(Environment.NewLine, found));
    }

    [Test]
    public async Task A_word_is_found_by_its_own_name_or_another()
    {
        await Assert.That(Glossary.Find("Layout").Single().Term).IsEqualTo("layout");
        await Assert.That(Glossary.Find("board").Single().Term).IsEqualTo("layout");
        await Assert.That(Glossary.Find("destroyable").Single().Term).IsEqualTo("monument");
        await Assert.That(Glossary.Find("not a word")).IsEmpty();
    }
}
