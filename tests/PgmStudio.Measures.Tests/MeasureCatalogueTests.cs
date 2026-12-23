using System.Reflection;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures.Tests;

public sealed class MeasureCatalogueTests
{
    [Test]
    public async Task Every_measure_type_is_in_the_catalogue_and_every_row_names_a_method_it_has()
    {
        var measures = typeof(MeasureCatalogue).Assembly.GetTypes()
            .Where(type => type.Namespace == typeof(MeasureCatalogue).Namespace && type is { IsPublic: true, IsAbstract: true, IsSealed: true })
            .Where(type => type != typeof(MeasureCatalogue) && type != typeof(Relations))
            .ToHashSet();

        await Assert.That(MeasureCatalogue.All.Select(row => row.Kernel).ToHashSet().SetEquals(measures)).IsTrue();
        foreach (var row in MeasureCatalogue.All)
            await Assert.That(row.Kernel.GetMethods(BindingFlags.Public | BindingFlags.Static).Any(method => method.Name == row.Method)).IsTrue();
    }

    [Test]
    public async Task Every_row_is_taken_in_a_way_of_its_measure_and_stands_once()
    {
        await Assert.That(MeasureCatalogue.All.Where(row => !MeasureWays.Of(row.Asked.Measure).Contains(row.Asked.Way)).Select(row => $"{row.Asked}")).IsEmpty();
        await Assert.That(MeasureCatalogue.All.Select(row => row.Asked).Distinct().Count()).IsEqualTo(MeasureCatalogue.All.Count);
    }

    [Test]
    public async Task Every_row_names_what_it_counts_only_where_its_unit_is_a_count() =>
        await Assert.That(MeasureCatalogue.All.Where(row => (row.Unit == MeasureUnit.Count) != (row.Counts is not null)).Select(row => $"{row.Asked}")).IsEmpty();

    [Test]
    public async Task No_way_is_named_after_a_thing_a_team_or_a_place()
    {
        string[] things = [.. PieceKinds.All, .. PieceParts.All, .. PlayRegions.All, .. BoardRegions.All, .. MeasuredPlaces.All, .. LayoutRoles.All, "team", .. Enum.GetValues<Whose>().Select(whose => whose.Spoken())];
        await Assert.That(Enum.GetValues<MeasureWay>().Select(way => way.Spoken())
            .Where(way => things.Any(thing => $" {way} ".Contains($" {thing} ", StringComparison.OrdinalIgnoreCase)))).IsEmpty();
    }

    [Test]
    public async Task No_role_of_a_stated_layout_is_also_a_piece_or_a_region_of_the_board()
    {
        string[] read = [.. PieceKinds.All, .. PlayRegions.All, .. BoardRegions.All];
        await Assert.That(LayoutRoles.All.Intersect(read)).IsEmpty();
    }

    // The list may only get shorter: a new thing or place is named by the criterion.
    [Test]
    public async Task Every_place_a_measure_finds_by_itself_is_pinned()
    {
        var found = MeasureCatalogue.All.Select(row => row.Asked.Found).OfType<string>().ToHashSet();
        await Assert.That(found.SetEquals(MeasuredPlaces.All)).IsTrue();
        await Assert.That(MeasuredPlaces.All.Length).IsEqualTo(69);
    }

    [Test]
    public async Task Every_named_relation_reads_a_row_and_names_a_method_on_relations()
    {
        var relations = typeof(Relations).GetMethods(BindingFlags.Public | BindingFlags.Static).Select(method => method.Name).ToHashSet();

        var methods = MeasureCatalogue.Named.Select(relation => (Delegate?)relation.Of ?? (Delegate?)relation.Between ?? relation.Among).ToList();

        await Assert.That(MeasureCatalogue.Named.All(relation => new Delegate?[] { relation.Of, relation.Between, relation.Among }.Count(method => method is not null) == 1)).IsTrue();
        await Assert.That(methods.Select(method => method!.Method.Name).ToHashSet().SetEquals(relations)).IsTrue();
        await Assert.That(methods.All(method => method!.Method.DeclaringType == typeof(Relations))).IsTrue();
        foreach (var relation in MeasureCatalogue.Named)
            await Assert.That(MeasureCatalogue.All.Any(row => row.Asked == relation.Reads)).IsTrue();
    }
}
