using System.Reflection;
using System.Text.Json.Serialization;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Api.Tests;

/// <summary>
/// A kind word is declared once, in <c>Vocabulary</c>, and every party that spells it takes it from there —
/// the type hierarchy a placement deserializes by, the gate that judges a shape and the canvas that draws both. What a shared constant cannot check
/// is whether each word still has a <b>reader</b>: a set may name a kind nothing builds, and the board loses
/// it in silence rather than refusing.
///
/// <para>So this asks the readers directly. A prop kind must name a derived type and a shape kind must
/// rasterize. Adding a word to a set without teaching a reader is what the two below fail on.</para>
/// </summary>
public sealed class KindVocabularyTests
{
    /// <summary>Every prop kind names a subtype of <see cref="PlacedProp"/>, a stated recipe one of each label, and the hierarchy declares no
    /// kind the set does not carry — the two are one list, so the refusal that names the known kinds
    /// and the picker that offers them cannot disagree.</summary>
    [Test]
    public async Task Every_prop_kind_is_a_derived_type_and_every_derived_type_is_a_prop_kind()
    {
        var declared = typeof(PlacedProp)
            .GetCustomAttributes<JsonDerivedTypeAttribute>()
            .Select(derived => (string)derived.TypeDiscriminator!)
            .SelectMany(kind => kind == StatedRecipes.Kind ? StatedRecipes.Labels : [kind])
            .Distinct().ToList();

        await Assert.That(declared.Order(StringComparer.Ordinal))
            .IsEquivalentTo(PieceKinds.Props.Order(StringComparer.Ordinal));
    }

    /// <summary>Every prop kind answers the two questions the pass asks of one — where it goes in the order,
    /// and how far a tree stands off it — since both are read off a prototype of the kind's own type.</summary>
    [Test]
    public async Task Every_prop_kind_has_a_prototype_the_pass_can_ask()
    {
        foreach (var kind in PieceKinds.Props)
            await Assert.That(ReaderTable.PlaceOfProp(kind)).IsNotNull()
                .Because($"'{kind}' is a prop kind and the pass has no order for it");
    }

    /// <summary>Every shape kind draws ground. A kind the rasterizer's switch does not name falls through to
    /// an empty ring, so the shape is in the document, contributes no cell, and nothing says so — asked here
    /// through the rasterizer's own door rather than against its switch, since what matters is the
    /// ground.</summary>
    [Test]
    public async Task Every_shape_kind_draws_ground()
    {
        foreach (var kind in ShapeKinds.All)
        {
            var layout = """
                {"layers":[{"id":"g","layout":{"shapes":[{
                  "id":"s","type":"KIND","operation":"add",
                  "min_x":-10,"min_z":-10,"max_x":10,"max_z":10,
                  "center_x":0,"center_z":0,"radius":10,
                  "vertices":[[-10,-10],[10,-10],[10,10],[-10,10]]
                }],"groups":[]}}]}
                """.Replace("KIND", kind);
            await Assert.That(SketchRasterizer.Rasterize(layout).Count).IsGreaterThan(0)
                .Because($"'{kind}' is a shape kind and the rasterizer draws no ground for it");
        }
    }
}
