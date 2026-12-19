using System.Reflection;
using System.Text.RegularExpressions;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria.Tests;

/// <summary>Every criterion takes one shape, stands once in the catalogue, reads a catalogued measure and states its limits.</summary>
public sealed class CriteriaCatalogueTests
{
    private static readonly Assembly Criteria = typeof(CriteriaCatalogue).Assembly;

    private static readonly string[] Uncatalogued =
    [
        "bedrockWhereAllowed", "chestFilled", "enclosureHoldsObjective", "flatJoinsLand", "goalOnAPath",
        "groundJoinsWithoutLip", "groundPainted", "nearestTreeTurned",
        "observerHoldersOverMap", "observerStated", "pointNamed", "spawnFacesWayOut", "spawnPointClear",
        "surfaceOneCourse", "symmetryHeld", "treeTurnsUsed", "wallNotRounded", "woolDoorMarked",
        "woolDoorMeetsGround", "woolRoomNotWalkedRound", "zoneOffObjectives",
        "zonesShareAFace",
    ];

    private static readonly string[] Sweeping = ["BlockCriteria.cs", "ObserverCriteria.cs", "SymmetryCriteria.cs"];

    [Test]
    public async Task Every_criterion_is_named_once_in_lower_camel_case()
    {
        var names = CriteriaCatalogue.All.Select(criterion => criterion.Name).ToList();
        await Assert.That(names.Distinct().Count()).IsEqualTo(names.Count);
        await Assert.That(names.Where(name => !Regex.IsMatch(name, "^[a-z][A-Za-z]+$"))).IsEmpty();
    }

    [Test]
    public async Task Every_criterion_judges_a_thing_kind_and_asks_one_sentence()
    {
        foreach (var criterion in CriteriaCatalogue.All)
        {
            if (criterion.Kind is { } kind) await Assert.That(ThingKinds.All).Contains(kind);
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

        var named = CriteriaCatalogue.All.Where(criterion => criterion.Reads is { } reads && CriteriaCatalogue.Measure(criterion) is null)
            .Select(criterion => criterion.Name).ToList();
        await Assert.That(named).IsEmpty();
    }

    [Test]
    public async Task Every_number_a_criterion_class_states_is_a_limit_of_one_of_its_criteria()
    {
        foreach (var type in Criteria.GetTypes().Where(type => type is { IsPublic: true, IsAbstract: true, IsSealed: true }))
        {
            var limits = type.GetFields(BindingFlags.Public | BindingFlags.Static).Where(field => field.FieldType == typeof(Criterion))
                .SelectMany(field => ((Criterion)field.GetValue(null)!).Holds).Select(limit => (limit.Name, limit.Value)).ToHashSet();
            var numbers = type.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.IsLiteral && (field.FieldType == typeof(int) || field.FieldType == typeof(double)))
                .Select(field => (field.Name, Value: Convert.ToDouble(field.GetRawConstantValue(), System.Globalization.CultureInfo.InvariantCulture)))
                .ToList();
            await Assert.That(numbers.Where(number => !limits.Contains(number)).Select(number => $"{type.Name}.{number.Name}")).IsEmpty();
        }
    }

    [Test]
    public async Task Only_the_sweeping_criteria_read_every_claim_and_only_on_foot_seats_a_stated_point()
    {
        var src = Src();
        var files = Directory.EnumerateFiles(Path.Combine(src, "PgmStudio.Criteria"), "*.cs", SearchOption.TopDirectoryOnly).ToList();
        var sweeping = files.Where(file => File.ReadAllText(file).Contains(".Every")).Select(file => Path.GetFileName(file)!).Order(StringComparer.Ordinal).ToList();
        await Assert.That(sweeping).IsEquivalentTo(Sweeping.Order(StringComparer.Ordinal).ToList());

        var seating = files.Where(file => File.ReadAllText(file).Contains(".Nearest(")).Select(file => Path.GetFileName(file)!).ToList();
        await Assert.That(seating).IsEquivalentTo(new[] { "OnFoot.cs" });
    }

    [Test]
    public async Task Blocks_centres_regions_and_void_each_have_one_reader()
    {
        var src = Src();
        var files = new[] { "PgmStudio.Criteria", "PgmStudio.Measures" }
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(src, project), "*.cs", SearchOption.TopDirectoryOnly)).ToList();
        string[] Using(string text) =>
            [.. files.Where(file => File.ReadAllText(file).Contains(text)).Select(file => Path.GetFileName(file)!).Order(StringComparer.Ordinal)];
        await Assert.That(Using("Math.Floor(")).IsEmpty();
        await Assert.That(Using("Math.Ceiling(")).IsEmpty();
        await Assert.That(Using("0.5")).IsEmpty();
        await Assert.That(Using("RegionSpan.")).IsEquivalentTo(new[] { "ZoneStatements.cs" });
        await Assert.That(Using(".Protection")).IsEmpty();
        var floorRead = new Regex(@"GetBlock\([^,()]+, 0,");
        await Assert.That(files.Where(file => floorRead.IsMatch(File.ReadAllText(file))).Select(file => Path.GetFileName(file)!)).IsEmpty();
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

    private static string Src()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "PgmStudio.Criteria")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "src");
    }
}
