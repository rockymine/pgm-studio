using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using PgmStudio.Contracts;
using PgmStudio.Minecraft;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>
/// The house-part library's HTTP surface. The cases that matter are the ones the level exists for: a part
/// round-trips with its stacks, a house that binds one builds <em>that</em> part rather than its own columns, a
/// house that binds none is untouched, and a part a building still wears cannot be forgotten. Runs against
/// <c>pgm_studio_test</c>; each test resets the schema, so they run serially.
/// </summary>
[NotInParallel("api-db")]
public sealed class HousePartLibraryEndpointsTests
{
    private static RoomStyleSaveRequest House(
        string name,
        long? roofStyleId = null, long? porchStyleId = null,
        IReadOnlyList<RoomStoreyDto>? stack = null,
        params RoomBandDto[] bands) => new(
        name, FloorDepth: 1, WallHeight: 7,
        RoofForms.Flat, Pitch: 1, Overhang: 0, RoofHole: true, RidgeCap: false,
        BorderWidth: 1, InlayInset: 2, StoreyCount: 1, StoreyClear: 0,
        Windows: new RoomWindowDto(WindowForms.None, Blocks.GlassPane, 0, 2, 2, 2, 3), Porch: null,
        Door: "stained-glass-pane", DoorHeight: 3,
        RoofStyleId: roofStyleId, PorchStyleId: porchStyleId, Storeys: stack ?? [], Bands: bands);

    private static RoofStyleSaveRequest Roof(string name, string form = RoofForms.Gable,
        params RoomBandDto[] bands)
        => new(name, form, Pitch: 1, Overhang: 1, RoofHole: false, RidgeCap: false, Bands: bands);

    private static StoreyStyleSaveRequest Storey(string name, int clear = 3, params RoomBandDto[] bands)
        => new(name, clear, BorderWidth: 1, InlayInset: 2,
            new RoomWindowDto(WindowForms.None, Blocks.GlassPane, 0, 2, 2, 2, 3), bands);





    private static async Task<TurnablePreviewDto> HousePreview(HttpClient client, RoomStyleSaveRequest draft)
        => (await (await client.PostAsJsonAsync("/api/room-styles/preview", draft))
            .Content.ReadFromJsonAsync<TurnablePreviewDto>())!;

    // ── the parts themselves ───────────────────────────────────────────────────────────────────────
    /// <summary>A storey's window host comes back on the wire. It is what keeps an opening out of the wrong
    /// band of a banded wall, so a read that dropped it handed the editor "cut anywhere" for a storey stored
    /// as "cut only into stone" — and saving what was read stored that answer.</summary>
    [Test]
    public async Task A_storey_answers_back_the_block_its_windows_are_cut_into()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var draft = Storey("banded", 5) with
        {
            Windows = new RoomWindowDto(WindowForms.StairLattice, Blocks.OakStairs, 0, 2, 2, 2, 3,
                HostBlock: Blocks.Stone, HostData: 0),
        };

        var saved = await (await client.PostAsJsonAsync("/api/storey-styles", draft))
            .Content.ReadFromJsonAsync<StoreyStyleDetail>();
        var read = await client.GetFromJsonAsync<StoreyStyleDetail>($"/api/storey-styles/{saved!.Id}");

        await Assert.That(saved.Windows.HostBlock).IsEqualTo(Blocks.Stone);
        await Assert.That(read!.Windows.HostBlock).IsEqualTo(Blocks.Stone);
    }

    [Test]
    public async Task A_roof_round_trips_with_its_bands_and_lists_with_a_picture()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        // Planks: a colour nothing else in the sample has.
        var shingle = new SlotBlockDto(Blocks.Planks, 0, Laid: false);
        var trim = new SlotBlockDto(Blocks.StainedClay, 0, Laid: false);

        var created = await (await client.PostAsJsonAsync("/api/roof-styles", Roof("shingled", RoofForms.Gable,
                new RoomBandDto(RoomParts.Roof, 0, 0, shingle, 1),
                new RoomBandDto(RoomParts.Verge, 0, 0, trim, 1))))
            .Content.ReadFromJsonAsync<RoofStyleDetail>();

        var detail = await client.GetFromJsonAsync<RoofStyleDetail>($"/api/roof-styles/{created!.Id}");
        await Assert.That(detail!.Form).IsEqualTo(RoofForms.Gable);
        await Assert.That(detail.Bands.Count).IsEqualTo(2);
        await Assert.That(detail.Bands.Single(c => c.Part == RoomParts.Verge).Block).IsEqualTo(trim);

        var listed = await client.GetFromJsonAsync<List<RoofStyleSummary>>("/api/roof-styles");
        await Assert.That(listed!.Count).IsEqualTo(1);
        var draft = Roof("shingled", RoofForms.Gable, new RoomBandDto(RoomParts.Roof, 0, 0, shingle, 1), new RoomBandDto(RoomParts.Verge, 0, 0, trim, 1));
        var turned = (await (await client.PostAsJsonAsync("/api/roof-styles/preview", draft)).Content.ReadFromJsonAsync<TurnablePreviewDto>())!;
        // Cut to the roof, the material the author named stands and the ground under the building does not.
        await Assert.That(ColumnsRead.Colours(turned.Columns)).Contains(Blocks.Hex(Blocks.Planks, 0));
        await Assert.That(ColumnsRead.Colours(turned.Columns)).DoesNotContain(Blocks.Hex(Blocks.Grass, 0));
    }

    /// <summary>A roof part carries its own half-course slab, which is what lets the slab/pitch pairing run
    /// here: a slab named as a whole-block roof leaves an open half between every pair and the roof reads
    /// see-through, and a roof saved on its own is stamped exactly as one bound onto a house is.</summary>
    [Test]
    public async Task A_roof_states_its_own_slab_and_a_slab_roof_with_none_is_refused()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var slabs = new SlotBlockDto(Blocks.WoodenSlab, 0, Laid: false);

        // A slab body with roofSlab unset (-1) is the see-through roof.
        var refused = await client.PostAsJsonAsync("/api/roof-styles",
            Roof("see-through", RoofForms.Gable, new RoomBandDto(RoomParts.Roof, 0, 0, slabs, 1)));
        await Assert.That((int)refused.StatusCode).IsEqualTo(400);
        var envelope = await refused.Content.ReadFromJsonAsync<RefusalDto>();
        await Assert.That(envelope!.Findings.Select(f => f.Rule)).Contains(HouseStyleRules.RoofOfSlabs);

        // The same roof with the slab named pairs correctly, and the number round-trips. The slab is the
        // body's own wood: a roof is one material and its half-course slab continues it (HS3).
        var paired = Roof("shingled", RoofForms.Gable, new RoomBandDto(RoomParts.Roof, 0, 0, slabs, 1))
            with { RoofSlab = Blocks.WoodenSlab, RoofSlabData = 0 };
        var created = await (await client.PostAsJsonAsync("/api/roof-styles", paired))
            .Content.ReadFromJsonAsync<RoofStyleDetail>();

        var detail = await client.GetFromJsonAsync<RoofStyleDetail>($"/api/roof-styles/{created!.Id}");
        await Assert.That(detail!.RoofSlab).IsEqualTo(Blocks.WoodenSlab);
        await Assert.That(detail.RoofSlabData).IsEqualTo(0);
    }

    /// <summary>A roof states the stair it steps in and its wear, and both come back as saved; a stair named
    /// beside a slab is refused, since a roof climbs one way.</summary>
    [Test]
    public async Task A_roof_states_its_stair_and_its_wear()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var planks = new SlotBlockDto(Blocks.Planks, 0, Laid: false);
        var staired = Roof("worn-oak", RoofForms.Gable, new RoomBandDto(RoomParts.Roof, 0, 0, planks, 1))
            with { RoofStair = Blocks.OakStairs };
        var created = await (await client.PostAsJsonAsync("/api/roof-styles", staired))
            .Content.ReadFromJsonAsync<RoofStyleDetail>();

        var detail = await client.GetFromJsonAsync<RoofStyleDetail>($"/api/roof-styles/{created!.Id}");
        await Assert.That(detail!.RoofStair).IsEqualTo(Blocks.OakStairs);

        var both = await client.PostAsJsonAsync("/api/roof-styles", staired with { Name = "worn-oak-slabbed", RoofSlab = Blocks.WoodenSlab });
        await Assert.That((int)both.StatusCode).IsEqualTo(400);
    }

    [Test]
    public async Task A_storey_round_trips_and_is_drawn_as_the_room_it_makes()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var timber = new SlotBlockDto(Blocks.Log, 0, Laid: false);

        var created = await (await client.PostAsJsonAsync("/api/storey-styles", Storey("shopfront", 5,
                new RoomBandDto(RoomParts.Wall, 0, 0, timber, 1),
                new RoomBandDto(RoomParts.Post, 0, 0, timber, 1))))
            .Content.ReadFromJsonAsync<StoreyStyleDetail>();

        var detail = await client.GetFromJsonAsync<StoreyStyleDetail>($"/api/storey-styles/{created!.Id}");
        await Assert.That(detail!.Clear).IsEqualTo(5);
        await Assert.That(detail.Bands.Count).IsEqualTo(2);

        // The clear rides on the summary, because a house binding a stack has to say how tall it comes out.
        var listed = await client.GetFromJsonAsync<List<StoreyStyleSummary>>("/api/storey-styles");
        await Assert.That(listed!.Single().Clear).IsEqualTo(5);
    }

    /// <summary>A storey's ceiling is the slab it closes with, and a slab only exists under something — so a
    /// storey that names one is drawn as two of itself. Without that the knob would be a knob whose picture
    /// never moves, which is the one thing the preview is for preventing.</summary>
    [Test]
    public async Task A_storey_that_names_a_ceiling_is_drawn_with_something_standing_on_it()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var timber = new SlotBlockDto(Blocks.Log, 0, Laid: false);
        var flags = new SlotBlockDto(Blocks.Bedrock, 0, Laid: false);

        var plain = Storey("plain", 3, new RoomBandDto(RoomParts.Wall, 0, 0, timber, 1));
        var ceiled = Storey("ceiled", 3,
            new RoomBandDto(RoomParts.Wall, 0, 0, timber, 1),
            new RoomBandDto(RoomParts.Deck, 0, 0, flags, 1));

        var without = (await (await client.PostAsJsonAsync("/api/storey-styles/preview", plain))
            .Content.ReadFromJsonAsync<TurnablePreviewDto>())!;
        var with = (await (await client.PostAsJsonAsync("/api/storey-styles/preview", ceiled))
            .Content.ReadFromJsonAsync<TurnablePreviewDto>())!;

        var flag = Blocks.Hex(Blocks.Bedrock, 0);
        await Assert.That(ColumnsRead.Count(with.Columns, flag)).IsGreaterThan(ColumnsRead.Count(without.Columns, flag));
        // And the building is taller than the one-storey version, because a slab is what the second is on.
        await Assert.That(ColumnsRead.Tall(with.Columns)).IsGreaterThan(ColumnsRead.Tall(without.Columns));
    }

    /// <summary>A storey's head course rings its walls over the clear, so the outside of the preview shows it
    /// and the building comes out a course taller.</summary>
    [Test]
    public async Task A_storey_that_names_a_head_band_is_drawn_with_it()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var timber = new SlotBlockDto(Blocks.Log, 0, Laid: false);
        const int goldBlock = 41;
        var head = new SlotBlockDto(goldBlock, 0, Laid: false);

        var plain = Storey("plain", 3, new RoomBandDto(RoomParts.Wall, 0, 0, timber, 1));
        var headed = Storey("headed", 3,
            new RoomBandDto(RoomParts.Wall, 0, 0, timber, 1),
            new RoomBandDto(RoomParts.Head, 0, 0, head, 1));

        var without = (await (await client.PostAsJsonAsync("/api/storey-styles/preview", plain))
            .Content.ReadFromJsonAsync<TurnablePreviewDto>())!;
        var with = (await (await client.PostAsJsonAsync("/api/storey-styles/preview", headed))
            .Content.ReadFromJsonAsync<TurnablePreviewDto>())!;

        await Assert.That(ColumnsRead.Colours(with.Columns)).Contains(Blocks.Hex(goldBlock, 0));
        await Assert.That(ColumnsRead.Colours(without.Columns)).DoesNotContain(Blocks.Hex(goldBlock, 0));
        await Assert.That(ColumnsRead.Tall(with.Columns)).IsGreaterThan(ColumnsRead.Tall(without.Columns));

        var created = await (await client.PostAsJsonAsync("/api/storey-styles", headed))
            .Content.ReadFromJsonAsync<StoreyStyleDetail>();
        var detail = await client.GetFromJsonAsync<StoreyStyleDetail>($"/api/storey-styles/{created!.Id}");
        await Assert.That(detail!.Bands.Any(band => band.Part == RoomParts.Head)).IsTrue();
    }

    /// <summary>A room has to be stood up in, so a clear under three is read as three however it is asked
    /// for — and the number handed back is the one the row stores rather than the one the request sent.</summary>
    [Test]
    public async Task A_storey_is_never_saved_shorter_than_three()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var saved = await (await client.PostAsJsonAsync("/api/storey-styles", Storey("crawlspace", 1)))
            .Content.ReadFromJsonAsync<StoreyStyleDetail>();
        await Assert.That(saved!.Clear).IsEqualTo(3);
    }

    [Test]
    public async Task A_porch_round_trips_with_its_shape()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var created = await (await client.PostAsJsonAsync("/api/porch-styles",
                new PorchStyleSaveRequest("veranda", 3, 2, PorchEdges.Front, RoofForms.Hip, 85)))
            .Content.ReadFromJsonAsync<PorchStyleDetail>();

        var detail = await client.GetFromJsonAsync<PorchStyleDetail>($"/api/porch-styles/{created!.Id}");
        await Assert.That(detail!.Depth).IsEqualTo(3);
        await Assert.That(detail.Inset).IsEqualTo(2);
        await Assert.That(detail.Roof).IsEqualTo(RoofForms.Hip);
    }

    /// <summary>A porch saved on its own is held to what a porch on a house is held to: a shed canopy is the
    /// complaint a shed is everywhere, so the porch is stored and the answer names the rule.</summary>
    [Test]
    public async Task A_shed_porch_is_stored_with_a_complaint()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var saved = await client.PostAsJsonAsync("/api/porch-styles",
            new PorchStyleSaveRequest("lean-to", 2, 0, PorchEdges.Front, RoofForms.Shed, 85));
        await Assert.That(saved.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var warnings = JsonDocument.Parse(await saved.Content.ReadAsStringAsync()).RootElement.GetProperty("warnings");
        await Assert.That(warnings.EnumerateArray().Select(finding => finding.GetProperty("rule").GetString()!))
            .IsEquivalentTo([HouseStyleRules.ShedRoof]);
        await Assert.That(await client.GetFromJsonAsync<List<PorchStyleSummary>>("/api/porch-styles")).Count().IsEqualTo(1);
    }

    // ── what a house does with them ────────────────────────────────────────────────────────────────
    /// <summary>The whole point of the level: a house that binds a roof builds <em>that</em> roof, and a house
    /// that binds none is exactly the building its own columns always described.</summary>
    [Test]
    public async Task A_bound_roof_replaces_the_houses_own_and_an_unbound_one_changes_nothing()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var slate = new SlotBlockDto(Blocks.StainedClay, 0, Laid: false);
        var roof = await (await client.PostAsJsonAsync("/api/roof-styles", Roof("gabled", RoofForms.Gable,
                new RoomBandDto(RoomParts.Roof, 0, 0, slate, 1))))
            .Content.ReadFromJsonAsync<RoofStyleDetail>();

        var flat = await HousePreview(client, House("plain"));
        var gabled = await HousePreview(client, House("gabled", roofStyleId: roof!.Id));

        // A gable is a different building, not a different lid — it stands taller than the flat one it
        // replaced, and it is laid in the roof style's material rather than the built-in.
        await Assert.That(ColumnsRead.Tall(gabled.Columns)).IsGreaterThan(ColumnsRead.Tall(flat.Columns));
        await Assert.That(ColumnsRead.Tops(gabled.Columns)).Contains(Blocks.Hex(Blocks.StainedClay, 0));

        // And binding nothing leaves the house exactly as it draws with no parts in the library at all.
        await Assert.That(string.Join(',', (await HousePreview(client, House("plain"))).Columns.Cols)).IsEqualTo(string.Join(',', flat.Columns.Cols));
    }

    /// <summary>A stack of bound storeys is what a house's height becomes: two storeys of three clear is 4 + 3
    /// courses of wall, taller than the seven-course single-storey house it replaced by nothing at all — so
    /// the assertion that matters is the <b>ladder</b>, which only a stacked building has.</summary>
    [Test]
    public async Task A_bound_stack_makes_the_house_a_stack_of_rooms()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var storey = await (await client.PostAsJsonAsync("/api/storey-styles", Storey("room", 3)))
            .Content.ReadFromJsonAsync<StoreyStyleDetail>();

        var one = await HousePreview(client, House("one", stack: [new RoomStoreyDto(storey!.Id, 0)]));
        var three = await HousePreview(client, House("three", stack:
            [new RoomStoreyDto(storey.Id, 0), new RoomStoreyDto(storey.Id, 0), new RoomStoreyDto(storey.Id, 0)]));

        await Assert.That(ColumnsRead.Tall(three.Columns)).IsGreaterThan(ColumnsRead.Tall(one.Columns));
        // The ladder is the thing a stack has and a single storey does not: three storeys have a way up, one
        // has nowhere to go.
        await Assert.That(ColumnsRead.Colours(three.Columns)).Contains(Blocks.Hex(Blocks.Ladder, 3));
        await Assert.That(ColumnsRead.Colours(one.Columns)).DoesNotContain(Blocks.Hex(Blocks.Ladder, 3));
    }

    /// <summary>One preset, two heights: the house's own clear for a position overrides the storey style's, so
    /// a tall ground floor under ordinary rooms is one preset bound twice rather than two presets.</summary>
    [Test]
    public async Task A_stack_slot_can_override_the_storeys_own_clear()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var storey = await (await client.PostAsJsonAsync("/api/storey-styles", Storey("room", 3)))
            .Content.ReadFromJsonAsync<StoreyStyleDetail>();

        var even = await HousePreview(client, House("even", stack:
            [new RoomStoreyDto(storey!.Id, 0), new RoomStoreyDto(storey.Id, 0)]));
        var tallGround = await HousePreview(client, House("shop", stack:
            [new RoomStoreyDto(storey.Id, 6), new RoomStoreyDto(storey.Id, 0)]));

        await Assert.That(ColumnsRead.Tall(tallGround.Columns)).IsGreaterThan(ColumnsRead.Tall(even.Columns));
    }

    /// <summary>The stack is an order, and the order is the position in the list — so a house reads back with
    /// its storeys in the order it saved them, ground first.</summary>
    [Test]
    public async Task A_houses_stack_reads_back_in_the_order_it_was_saved()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var shop = await (await client.PostAsJsonAsync("/api/storey-styles", Storey("shop", 6)))
            .Content.ReadFromJsonAsync<StoreyStyleDetail>();
        var flat = await (await client.PostAsJsonAsync("/api/storey-styles", Storey("flat", 3)))
            .Content.ReadFromJsonAsync<StoreyStyleDetail>();

        var created = await (await client.PostAsJsonAsync("/api/room-styles", House("flat-roofed-townhouse", stack:
                [new RoomStoreyDto(shop!.Id, 0), new RoomStoreyDto(flat!.Id, 0), new RoomStoreyDto(flat.Id, 0)])))
            .Content.ReadFromJsonAsync<RoomStyleDetail>();

        var detail = await client.GetFromJsonAsync<RoomStyleDetail>($"/api/room-styles/{created!.Id}");
        await Assert.That(detail!.Storeys.Select(s => s.StoreyStyleId))
            .IsEquivalentTo(new[] { shop.Id, flat.Id, flat.Id });
    }

    /// <summary>A part a building still wears cannot be forgotten: deleting it would silently change every
    /// house bound to it, which is the answer a style already gives a theme.</summary>
    [Test]
    public async Task A_part_a_house_still_binds_cannot_be_deleted()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var roof = await (await client.PostAsJsonAsync("/api/roof-styles", Roof("hipped", RoofForms.Hip)))
            .Content.ReadFromJsonAsync<RoofStyleDetail>();
        var storey = await (await client.PostAsJsonAsync("/api/storey-styles", Storey("room")))
            .Content.ReadFromJsonAsync<StoreyStyleDetail>();
        await client.PostAsJsonAsync("/api/room-styles",
            House("hipped-cottage", roofStyleId: roof!.Id, stack: [new RoomStoreyDto(storey!.Id, 0)]));

        await Assert.That((await client.DeleteAsync($"/api/roof-styles/{roof.Id}")).StatusCode)
            .IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That((await client.DeleteAsync($"/api/storey-styles/{storey.Id}")).StatusCode)
            .IsEqualTo(HttpStatusCode.Conflict);

        // An unbound one goes freely.
        var spare = await (await client.PostAsJsonAsync("/api/roof-styles", Roof("spare")))
            .Content.ReadFromJsonAsync<RoofStyleDetail>();
        await Assert.That((await client.DeleteAsync($"/api/roof-styles/{spare!.Id}")).StatusCode)
            .IsEqualTo(HttpStatusCode.NoContent);
    }

    /// <summary>A draft previews exactly as a save composes, which is the discipline the whole library runs
    /// on: the picture cannot promise a part the save would not build.</summary>
    [Test]
    public async Task A_draft_part_previews_as_the_saved_one_draws()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();

        var slate = new SlotBlockDto(Blocks.StainedClay, 0, Laid: false);
        var draft = Roof("hipped", RoofForms.Hip, new RoomBandDto(RoomParts.Roof, 0, 0, slate, 1));

        var previewed = await (await client.PostAsJsonAsync("/api/roof-styles/preview", draft))
            .Content.ReadFromJsonAsync<TurnablePreviewDto>();
        var saved = await (await client.PostAsJsonAsync("/api/roof-styles", draft))
            .Content.ReadFromJsonAsync<RoofStyleDetail>();
        var listed = await client.GetFromJsonAsync<List<RoofStyleSummary>>("/api/roof-styles");

        await Assert.That(ColumnsRead.Colours(previewed!.Columns)).Contains(Blocks.Hex(Blocks.StainedClay, 0));
        var card = CardPictures.RouteOf(listed!.Single(entry => entry.Id == saved!.Id).Preview);
        await Assert.That((await client.GetAsync(card)).Content.Headers.ContentType!.MediaType).IsEqualTo("image/png");
    }
}
