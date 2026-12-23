using System.Text.RegularExpressions;
using PgmStudio.Criteria;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>Every rule has one name in words, stated beside it or by the criteria that cite it.</summary>
public sealed class RuleNamesTests
{
    private static readonly IReadOnlyList<RuleDoc> Rules = RuleCatalog.Read(RuleList.Declaring);
    private static readonly ILookup<string, Criterion> Citing = CriteriaCatalogue.All.Where(criterion => criterion.Alias is not null).ToLookup(criterion => criterion.Alias!);

    [Test]
    public async Task Every_rule_is_named_beside_its_id_or_by_the_criteria_that_cite_it()
    {
        await Assert.That(Rules.Where(rule => rule.Name is null && !Citing[rule.Rule].Any()).Select(rule => rule.Rule))
            .IsEquivalentTo(new[] { ObjectiveRules.PairedKnobs }).Because("nothing raises it yet");
        await Assert.That(Rules.Where(rule => rule.Name is null != rule.Group is null).Select(rule => rule.Rule)).IsEmpty();
        await Assert.That(Rules.Select(rule => rule.Group).OfType<string>().Except(CriteriaGroups.All)).IsEmpty();
    }

    [Test]
    public async Task Every_name_is_plain_words_and_stands_for_one_rule()
    {
        var names = Rules.Select(rule => rule.Name).OfType<string>().Concat(CriteriaCatalogue.All.Select(criterion => criterion.Name)).ToList();
        await Assert.That(names.GroupBy(name => name).Where(same => same.Count() > 1).Select(same => same.Key)).IsEmpty();
        await Assert.That(names.Where(name => !Regex.IsMatch(name, "^[a-z][a-z' -]+$"))).IsEmpty();
    }

    [Test]
    public async Task A_rule_named_by_its_criterion_is_raised_by_nothing_else()
    {
        var nameless = Rules.Where(rule => rule.Name is null)
            .Select(rule => new Regex($@"\(\s*{Regex.Escape(string.Join('.', rule.Owner.Split('.')[^2..]))}\b")).ToList();
        var separator = Path.DirectorySeparatorChar;
        var raising = Directory.EnumerateFiles(Src(), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{separator}obj{separator}") && !file.Contains($"PgmStudio.Criteria{separator}"))
            .Select(file => (File: file, Text: File.ReadAllText(file)))
            .SelectMany(source => nameless.Where(rule => rule.IsMatch(source.Text)).Select(rule => $"{source.File}: {rule}"));
        await Assert.That(raising).IsEmpty();
    }

    private static string Src()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(folder!.FullName, "src", "PgmStudio.Criteria"))) folder = folder.Parent;
        return Path.Combine(folder.FullName, "src");
    }
}
