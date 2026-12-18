using System.Reflection;
using PgmStudio.Measures;

namespace PgmStudio.Measures.Tests;

public sealed class MeasureCatalogueTests
{
    [Test]
    public async Task Every_measure_type_is_in_the_catalogue_and_every_kind_names_a_method_it_has()
    {
        var measures = typeof(MeasureCatalogue).Assembly.GetTypes()
            .Where(type => type.Namespace == typeof(MeasureCatalogue).Namespace && type is { IsPublic: true, IsAbstract: true, IsSealed: true })
            .Where(type => type != typeof(MeasureCatalogue) && type != typeof(Relations))
            .ToHashSet();

        await Assert.That(MeasureCatalogue.All.Select(kind => kind.Kernel).ToHashSet().SetEquals(measures)).IsTrue();
        foreach (var kind in MeasureCatalogue.All)
            await Assert.That(kind.Kernel.GetMethod(kind.Method, BindingFlags.Public | BindingFlags.Static)).IsNotNull();
    }

    [Test]
    public async Task Every_kind_is_one_of_the_agreed_measures_and_stands_once()
    {
        await Assert.That(MeasureCatalogue.All.All(kind => MeasureCatalogue.Agreed.Contains(kind.Measure))).IsTrue();
        await Assert.That(MeasureCatalogue.All.Select(kind => (kind.Measure, kind.Kind)).Distinct().Count())
            .IsEqualTo(MeasureCatalogue.All.Count);
    }

    [Test]
    public async Task Every_named_relation_reads_a_catalogued_kind_and_names_a_method_on_relations()
    {
        var relations = typeof(Relations).GetMethods(BindingFlags.Public | BindingFlags.Static).Select(method => method.Name).ToHashSet();

        await Assert.That(MeasureCatalogue.Named.Select(relation => relation.Reads.Method.Name).ToHashSet().SetEquals(relations)).IsTrue();
        await Assert.That(MeasureCatalogue.Named.All(relation => relation.Reads.Method.DeclaringType == typeof(Relations))).IsTrue();
        foreach (var relation in MeasureCatalogue.Named)
            await Assert.That(MeasureCatalogue.All.Any(kind => kind.Measure == relation.Measure && kind.Kind == relation.Kind)).IsTrue();
    }
}
