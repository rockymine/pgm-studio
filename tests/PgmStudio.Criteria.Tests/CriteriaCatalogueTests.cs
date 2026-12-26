using System.Reflection;
using System.Text.RegularExpressions;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>Every criterion takes one shape, stands once in the catalogue, reads a catalogued measure and states its limits.</summary>
public sealed class CriteriaCatalogueTests
{
    private static readonly Assembly Criteria = typeof(CriteriaCatalogue).Assembly;

    private static readonly string[] Uncatalogued = ["observer at height", "observer between teams", "observer stated", "point named"];

    [Test]
    public async Task Every_criterion_is_judged_by_the_one_judge()
    {
        var own = Criteria.GetTypes().Where(type => type != typeof(CriteriaCatalogue) && type.Name.EndsWith("Criteria", StringComparison.Ordinal))
            .SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(method => method.ReturnType != typeof(Criterion)).Select(method => $"{method.DeclaringType!.Name}.{method.Name}").ToList();
        await Assert.That(own).IsEmpty();
        await Assert.That(CriteriaCatalogue.All.Where(criterion => (criterion.Relation is { } relation ? MeasureCatalogue.Taking(relation) : MeasureCatalogue.Row(criterion.Reads)?.Read) is null).Select(criterion => criterion.Name)).IsEmpty();
    }

    [Test]
    public async Task Every_criterion_is_named_once_in_plain_words()
    {
        var names = CriteriaCatalogue.All.Select(criterion => criterion.Name).ToList();
        await Assert.That(names.Distinct().Count()).IsEqualTo(names.Count);
        await Assert.That(names.Where(name => !Regex.IsMatch(name, "^[a-z]+( [a-z]+)+$"))).IsEmpty();
    }

    [Test]
    public async Task Every_criterion_judges_a_thing_kind_and_asks_one_sentence()
    {
        foreach (var criterion in CriteriaCatalogue.All)
        {
            await Assert.That(CriteriaGroups.All).Contains(criterion.Group);
            await Assert.That(criterion.Subject.Piece).IsNull();
            if (criterion.Subject.Word is { } word)
                await Assert.That(criterion.Subject.Kind == SubjectKind.Piece ? PieceKinds.All : [.. PlayRegions.All, .. BoardRegions.All, .. PieceKinds.All, .. LayoutRoles.All]).Contains(word);
            await Assert.That(criterion.Asks.EndsWith('.') && criterion.Asks.Count(letter => letter == '.') == 1).IsTrue();
        }
    }

    [Test]
    public async Task Every_criterion_class_lists_each_of_its_criteria_and_the_catalogue_lists_every_class()
    {
        var classes = Criteria.GetTypes().Where(type => type is { IsPublic: true, IsAbstract: true, IsSealed: true }
            && type.GetFields(BindingFlags.Public | BindingFlags.Static).Any(field => field.FieldType == typeof(Criterion))).ToList();
        var catalogued = CriteriaCatalogue.All.ToHashSet();
        foreach (var type in classes)
        {
            var stated = type.GetFields(BindingFlags.Public | BindingFlags.Static).Where(field => field.FieldType == typeof(Criterion))
                .Select(field => (Criterion)field.GetValue(null)!).ToHashSet();
            var listed = ((IReadOnlyList<Criterion>)type.GetField("All")!.GetValue(null)!).ToHashSet();
            await Assert.That(stated.IsSubsetOf(listed)).IsTrue();
            await Assert.That(listed.IsSubsetOf(catalogued)).IsTrue();
        }
        await Assert.That(classes.Sum(type => ((IReadOnlyList<Criterion>)type.GetField("All")!.GetValue(null)!).Count)
            + RecordCriteria.All.Count).IsEqualTo(CriteriaCatalogue.All.Count);
    }

    [Test]
    public async Task One_judgement_shape_and_no_criterion_named_by_a_bare_string()
    {
        var judgements = Criteria.GetTypes().Where(type => type.IsPublic && type.Name.EndsWith("Judgement", StringComparison.Ordinal))
            .Select(type => type.Name).ToList();
        await Assert.That(judgements).IsEquivalentTo(new[] { nameof(Judgement) });

        var names = Criteria.GetTypes().Where(type => type.IsPublic)
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(field => field is { IsLiteral: true } && field.FieldType == typeof(string))
            .Select(field => $"{field.DeclaringType!.Name}.{field.Name}").ToList();
        await Assert.That(names).IsEmpty();
    }

    [Test]
    public async Task Every_criterion_reads_a_catalogued_measure_save_the_pinned_ones()
    {
        var unread = CriteriaCatalogue.All.Where(criterion => CriteriaCatalogue.Measure(criterion) is null)
            .Select(criterion => criterion.Name).Order(StringComparer.Ordinal).ToList();
        await Assert.That(unread).IsEquivalentTo(Uncatalogued.Order(StringComparer.Ordinal).ToList());
        await Assert.That(CriteriaCatalogue.All.Where(criterion => criterion.Over is { } over
            && MeasureCatalogue.Row(over.Reads)?.Read is null).Select(criterion => criterion.Name)).IsEmpty();
    }

    [Test]
    public async Task Every_criterion_reads_a_measure_or_names_a_relation_and_never_both() =>
        await Assert.That(CriteriaCatalogue.All.Where(criterion => (criterion.Reads is null) == (criterion.Relation is null)).Select(criterion => criterion.Name)).IsEmpty();

    [Test]
    public async Task Every_criterion_names_the_things_its_measure_asks_for()
    {
        var among = MeasureCatalogue.Named.Where(relation => relation.Among is not null).Select(relation => relation.Name).ToHashSet();
        await Assert.That(CriteriaCatalogue.All.Where(criterion => criterion.Relation is { } relation && among.Contains(relation) && criterion.Against is null)
            .Select(criterion => criterion.Name)).IsEmpty();
        await Assert.That(CriteriaCatalogue.All.SelectMany(criterion => criterion.Against?.Several ?? []).Select(thing => thing.Word)
            .Except([.. PieceKinds.All, .. PlayRegions.All, .. BuildStages.All])).IsEmpty();
        await Assert.That(CriteriaCatalogue.All.SelectMany(criterion => criterion.Subject.Only ?? []).Except(PieceKinds.All)).IsEmpty();
    }

    [Test]
    public async Task Every_limit_is_in_the_unit_of_what_its_criterion_reads()
    {
        var other = CriteriaCatalogue.All.SelectMany(criterion => criterion.Limits.Select(limit => (Criterion: criterion, Limit: limit)))
            .Where(held => held.Criterion.Relation is null && MeasureCatalogue.Row(held.Criterion.Reads) is var row
                && (held.Limit.Unit, held.Limit.Counts) != (held.Criterion.Over is null ? (row?.Unit, row?.Counts) : (MeasureUnit.Times, null)))
            .Select(held => $"{held.Criterion.Name} {held.Limit.Unit} {held.Limit.Counts}").ToList();
        await Assert.That(other).IsEmpty();
    }

    [Test]
    public async Task Judging_some_criteria_answers_those_alone_and_none_whose_measure_lacks_its_reading()
    {
        var record = new WorldProvenance();
        record.LayRect(0, 0, 4, 4, 0, 9);
        var bare = new Space(record, Surface: record.Every.Select(entry => entry.Cell).Distinct().ToDictionary(cell => cell, _ => 10));

        await Assert.That(CriteriaCatalogue.Judge(bare, BlockCriteria.All)).IsEmpty();
        var judged = CriteriaCatalogue.Judge(bare with { World = new VoxelWorld() }, BlockCriteria.FluidHeld);
        await Assert.That(judged.Select(judgement => judgement.Criterion)).IsEquivalentTo([BlockCriteria.FluidHeld]);
    }

    // What a constant may be to its limit: an edge that meets it, or the first whole number past the high one.
    private static double?[] Bounds(Limit limit) => [limit.Low, limit.High, limit.High + 1];

    [Test]
    public async Task Every_number_a_criterion_class_states_is_a_limit_of_one_of_its_criteria()
    {
        foreach (var type in Criteria.GetTypes().Where(type => type is { IsPublic: true, IsAbstract: true, IsSealed: true }))
        {
            var limits = type.GetFields(BindingFlags.Public | BindingFlags.Static).Where(field => field.FieldType == typeof(Criterion))
                .SelectMany(field => ((Criterion)field.GetValue(null)!).Limits).ToList();
            var numbers = type.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.IsLiteral && (field.FieldType == typeof(int) || field.FieldType == typeof(double)))
                .Select(field => (field.Name, Value: Convert.ToDouble(field.GetRawConstantValue(), System.Globalization.CultureInfo.InvariantCulture)))
                .ToList();
            await Assert.That(numbers.Where(number => !limits.Any(limit => limit.Name == number.Name && Bounds(limit).Contains(number.Value))).Select(number => $"{type.Name}.{number.Name}")).IsEmpty();
        }
    }

    [Test]
    public async Task Measures_and_criteria_keep_no_register_of_their_own()
    {
        var flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var held = new[] { Criteria, typeof(PgmStudio.Measures.MeasureCatalogue).Assembly }
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => !type.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)))
            .SelectMany(type => type.GetFields(flags).Where(field => !field.IsInitOnly && !field.IsLiteral
                && !field.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)))
                .Select(field => $"{type.Name}.{field.Name}"))
            .ToList();
        await Assert.That(held).IsEmpty();
    }
}
