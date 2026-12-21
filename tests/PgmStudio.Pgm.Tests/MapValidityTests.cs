using PgmStudio.Vocabulary;
using PgmStudio.Pgm;

namespace PgmStudio.Pgm.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Structural validity checks PGM enforces at load. A wool is parsed with parseRequiredRegionProperty,
/// so a monument-less wool is an unloadable map — <see cref="MapValidity"/> raises it under <c>OB34</c>,
/// matching PGM's "Missing required region 'monument'".
/// </summary>
public sealed class MapValidityTests
{
    private static Dict Wool(string color, params Dict[] monuments) => new()
    {
        ["id"] = color, ["color"] = color, ["monuments"] = monuments.Cast<object?>().ToList(),
    };

    private static Dict MonumentAt(double x, double y, double z) => new()
    {
        ["team"] = "blue", ["location"] = new Dict { ["x"] = x, ["y"] = y, ["z"] = z },
    };

    [Test]
    public async Task A_wool_with_a_monument_raises_nothing()
    {
        var doc = new Dict { ["wools"] = new List<object?> { Wool("red", MonumentAt(10, 1, 10)) } };
        var r = MapValidity.Check(doc);
        await Assert.That(r.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_wool_with_no_monument_raises_an_OB34_complaint()
    {
        var doc = new Dict { ["wools"] = new List<object?> { Wool("red") } };
        var r = MapValidity.Check(doc);
        await Assert.That(r.Refuses).IsFalse();
        await Assert.That(r.Count).IsEqualTo(1);
        await Assert.That(r.Single().Rule).IsEqualTo(ObjectiveRules.WoolCapturers);
        await Assert.That(r.Single().Subjects!.Single()).IsEqualTo("red");
    }

    [Test]
    public async Task A_monument_by_region_reference_counts()
    {
        var mon = new Dict { ["team"] = "blue", ["monument_region"] = "red-monument" };
        var doc = new Dict { ["wools"] = new List<object?> { Wool("red", mon) } };
        await Assert.That(MapValidity.Check(doc).Count).IsEqualTo(0);
    }

    [Test]
    public async Task Each_monument_less_wool_is_reported_separately()
    {
        var doc = new Dict { ["wools"] = new List<object?> { Wool("red"), Wool("blue", MonumentAt(1, 1, 1)), Wool("green") } };
        var r = MapValidity.Check(doc);
        await Assert.That(r.Count(finding => finding.Rule == ObjectiveRules.WoolCapturers)).IsEqualTo(2);
    }

    [Test]
    public async Task No_wools_raises_nothing()
    {
        await Assert.That(MapValidity.Check(new Dict()).Count).IsEqualTo(0);
    }
}
