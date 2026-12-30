using PgmStudio.Build.Place;
using System.Text.Json;
using PgmStudio.Api.Services;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build;

namespace PgmStudio.Api.Tests;

/// <summary>
/// The sample a house style is drawn on. What has to hold is that every offered footprint <b>resolves</b> —
/// a shell is refused outright below 6×6 (<c>WX2</c>) and where the piece's two axes differ in parity
/// (<c>WX3</c>), so a set of proportions is only offerable if each member survives both.
/// </summary>
public sealed class HousePreviewTests
{
    [Test]
    [MethodDataSource(nameof(Footprints))]
    public async Task Every_offered_footprint_draws_a_shell(string footprint)
    {
        var views = HousePreview.Turnable(SeedFolder.Houses[0].Style, [], footprint: footprint);
        await Assert.That(views.Columns.Cols).IsNotEmpty();
    }

    /// <summary>A style is stamped over a rectangle it says nothing about, so two proportions of one style
    /// are two buildings — which is the whole reason the sample is a parameter.</summary>
    [Test]
    public async Task A_long_shell_and_a_square_one_draw_different_buildings()
    {
        var style = SeedFolder.Houses[0].Style;
        var square = HousePreview.Turnable(style, [], footprint: HouseFootprints.Square);
        var oblong = HousePreview.Turnable(style, [], footprint: HouseFootprints.Long);

        await Assert.That(Told(oblong)).IsNotEqualTo(Told(square));
    }

    /// <summary>A word outside the set costs the wrong proportion and never the picture: a footprint is how a
    /// style is looked at rather than part of the question.</summary>
    [Test]
    public async Task An_unknown_footprint_draws_the_default_rather_than_refusing()
    {
        var style = SeedFolder.Houses[0].Style;
        await Assert.That(Told(HousePreview.Turnable(style, [], footprint: "nonsense")))
            .IsEqualTo(Told(HousePreview.Turnable(style, [], footprint: HouseFootprints.Default)));
    }

    [Test]
    public async Task A_paint_shows_in_the_picture()
    {
        var style = SeedFolder.Houses[0].Style;
        var slate = JsonSerializer.Deserialize<List<PaintRuleJson>>(
            """[{"id":"slate","material":{"kind":"solid","id":155},"masks":[{"kind":"blocks","parts":["roof"]}]}]""")!;

        await Assert.That(Told(HousePreview.Turnable(style, slate))).IsNotEqualTo(Told(HousePreview.Turnable(style, [])));
    }

    /// <summary>A card is the building on the shell its row states, under a name of its own for each shell, so a
    /// row moved to another shell is a different picture and never the old one served from the cache.</summary>
    [Test]
    public async Task A_card_is_drawn_on_the_footprint_it_is_asked_for()
    {
        var style = SeedFolder.Houses[0].Style;
        var names = new HashSet<string>();
        foreach (var (footprint, _, _) in HouseFootprints.All)
        {
            var card = HousePreview.CardOf(style, [], PictureSprites.Flat, footprint: footprint);
            await Assert.That(LibraryCards.ContentTypeOf(card.Draw())).IsEqualTo("image/png");
            names.Add(card.Name);
        }
        await Assert.That(names.Count).IsEqualTo(HouseFootprints.All.Length);
        await Assert.That(HousePreview.CardOf(style, [], PictureSprites.Flat).Name)
            .IsEqualTo(HousePreview.CardOf(style, [], PictureSprites.Flat, footprint: HouseFootprints.Default).Name);
    }

    private static string Told(PgmStudio.Contracts.TurnablePreviewDto preview) => string.Join(',', preview.Columns.Cols);

    public static IEnumerable<Func<string>> Footprints()
        => HouseFootprints.All.Select(one => (Func<string>)(() => one.Id));
}
