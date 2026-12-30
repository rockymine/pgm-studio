using PgmStudio.Build.Recipes.Clouds;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>A cloud is a closed body on a flat base with no block standing alone on its top.</summary>
public sealed class CloudRecipeTests
{
    [Test]
    public async Task Every_column_is_closed_and_no_block_stands_alone_on_the_top()
    {
        foreach (var form in Enum.GetValues<CloudForm>())
        foreach (var span in new double[] { 6, 9, 11 })
        {
            var blocks = CloudRecipe.Build(new CloudSettings(form, span, 8)).Walk(default).SelectMany(owned => owned.Part.Blocks).ToList();
            var tops = blocks.GroupBy(block => new Column(block.X, block.Z)).ToDictionary(column => column.Key, column => column.Max(block => block.Y) + 1);

            await Assert.That(blocks.Count).IsEqualTo(tops.Values.Sum());
            await Assert.That(tops.Where(column => column.Key.Beside().All(beside => tops.TryGetValue(beside, out var top) && top < column.Value))).IsEmpty();
        }
    }

    [Test]
    public async Task A_cloud_keeps_its_lobes_and_its_columns()
    {
        var settings = new CloudSettings(CloudForm.Heap, 11, 8);
        var stamp = CloudRecipe.Build(settings);
        var drawn = Ellipsoid.Blocks(CloudShapes.Of(settings.Form, settings.Span, settings.Seed)).Select(block => new Column(block.X, block.Z)).ToHashSet();

        await Assert.That(stamp.Footprint.ToHashSet().SetEquals(drawn)).IsTrue();
        await Assert.That(stamp.Walk(default).Select(owned => owned.Part.Name).Order()).IsEquivalentTo(Enumerable.Range(1, 6).Select(lobe => $"{StampParts.Lobe}/{lobe}"));
    }
}
