using PgmStudio.Build.Place;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PgmStudio.Api.Endpoints;
using PgmStudio.Api.Services;
using PgmStudio.Data.Schema;
using PgmStudio.Data.Theme;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build;
using PgmStudio.Build.Paint;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>
/// The seed (<see cref="LibrarySeed"/>): a fresh library is exactly the seed folder — each pattern under its name,
/// each house composing back to its file, each theme to its file, each copied tree to its cut — no single block
/// is a pattern, a part many houses share is one row, and seeding again changes nothing. Runs against
/// <c>pgm_studio_test</c>; resets the schema, so it runs serially with the rest.
/// </summary>
[NotInParallel("api-db")]
public sealed class LibrarySeedTests
{
    /// <summary>The seeder over the host's own stores, so it reads the database the host just seeded rather
    /// than a second connection with its own idea of what is there.</summary>
    private static LibrarySeed Seed(IServiceScope scope) => scope.ServiceProvider.GetRequiredService<LibrarySeed>();

    [Test]
    public async Task The_seeded_library_is_the_seed_folder()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var _ = ApiTestFactory.Shared.CreateClient();
        using var scope = ApiTestFactory.Shared.Services.CreateScope();
        await Seed(scope).SeedAsync();
        var styles = scope.ServiceProvider.GetRequiredService<ThemeStore>();

        var patterns = (await styles.ListStylesAsync()).Select(row => (row.Name, row.Params)).ToList();
        await Assert.That(patterns).IsEquivalentTo(
            SeedFolder.Patterns.Select(entry => (entry.Name, TerrainThemeJson.Serialize(entry.Material))));
        await Assert.That(patterns.Where(row => Slots.IsBlockKind(TerrainThemeParts.KindOf(
            TerrainThemeJson.DeserializeMaterial(row.Params))))).IsEmpty().Because("a single block is never a pattern");

        var houses = scope.ServiceProvider.GetRequiredService<HouseStore>();
        await Assert.That((await houses.ListStylesAsync()).Select(row => (row.Name, HouseStyleJson.Serialize(HouseLibrary.StyleOf(row)))))
            .IsEquivalentTo(SeedFolder.Houses.Select(entry => (entry.Name, HouseStyleJson.Serialize(entry.Style))));
        await Assert.That((await houses.ListPaintsAsync()).Select(row => (row.Name, JsonSerializer.Serialize(HouseLibrary.PaintOf(row)))))
            .IsEquivalentTo(SeedFolder.HousePaints.Select(entry => (entry.Name, JsonSerializer.Serialize(entry.Rules))));

        var themes = new ThemeLibrary(styles);
        var finishes = (await styles.ListThemesAsync()).ToDictionary(theme => theme.Name, theme => theme.Id);
        await Assert.That(finishes.Keys).IsEquivalentTo(SeedFolder.Themes.Select(theme => theme.Name));
        foreach (var (name, theme) in SeedFolder.Themes)
            await Assert.That(await themes.ComposeJsonAsync(finishes[name])).IsEqualTo(TerrainThemeJson.Serialize(theme))
                .Because($"{name} came back from the store as another finish");

        var props = scope.ServiceProvider.GetRequiredService<PropStyleStore>();
        var trees = await props.ListTreesAsync();
        foreach (var tree in SeedFolder.Trees.Trees)
        {
            var row = trees.SingleOrDefault(row => row.CutX == tree.Foot.X && row.CutY == tree.Foot.Y && row.CutZ == tree.Foot.Z);
            await Assert.That(row?.Name).IsEqualTo(tree.Name);
            await Assert.That(row!.Body).IsEqualTo(JsonSerializer.Serialize(tree.Body));
        }
        await Assert.That((await props.ListBouldersAsync()).Select(row => row.Name))
            .IsEquivalentTo(SeedFolder.Boulders.Select(boulder => boulder.Name));

        var loadouts = await scope.ServiceProvider.GetRequiredService<LoadoutStore>().ListAsync();
        await Assert.That(loadouts.Select(row => (row.Name, LoadoutLibrary.ItemsOf(row).Count)))
            .IsEquivalentTo(SeedFolder.Loadouts.Select(loadout => (loadout.Name, loadout.Items.Count)));
    }

    /// <summary>A seeded house that differs from its entry in one field is brought back to it.</summary>
    [Test]
    public async Task A_seeded_house_takes_every_field_of_its_entry()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var _ = ApiTestFactory.Shared.CreateClient();
        using var scope = ApiTestFactory.Shared.Services.CreateScope();
        await Seed(scope).SeedAsync();
        var houses = scope.ServiceProvider.GetRequiredService<HouseStore>();
        var (style, paint) = ((await houses.ListStylesAsync())[0], (await houses.ListPaintsAsync())[0]);
        var (form, rules) = (style.Form, paint.Rules);
        style.Form = HouseStyleJson.Serialize(HouseLibrary.StyleOf(style) with { Beams = 7 });
        paint.Rules = "[]";
        await houses.UpdateStyleAsync(style.Id, style);
        await houses.UpdatePaintAsync(paint.Id, paint);

        var tally = await Seed(scope).SeedAsync();

        await Assert.That((tally.HouseStylesUpdated, tally.HousePaintsUpdated)).IsEqualTo((1, 1));
        await Assert.That((await houses.GetStyleAsync(style.Id))!.Form).IsEqualTo(form);
        await Assert.That((await houses.GetPaintAsync(paint.Id))!.Rules).IsEqualTo(rules);
    }

    /// <summary>Seeding twice changes nothing the second time. A library is something an author edits, so a seeder
    /// that created a second copy of every row on every start would bury their work in duplicates.</summary>
    [Test]
    public async Task Seeding_twice_changes_nothing_the_second_time()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var _ = ApiTestFactory.Shared.CreateClient();
        using var scope = ApiTestFactory.Shared.Services.CreateScope();
        var seed = Seed(scope);
        await seed.SeedAsync();

        var again = await seed.SeedAsync();
        await Assert.That((again.PatternsAdded, again.PatternsUpdated, again.HouseStylesAdded, again.HouseStylesUpdated,
                again.HousePaintsAdded, again.HousePaintsUpdated, again.ThemesAdded, again.RecipesAdded, again.RecipesUpdated, again.Retired,
                again.Released, again.LoadoutsAdded, again.LoadoutsUpdated))
            .IsEqualTo((0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0));
    }

    /// <summary>A seeded boulder that differs from its entry in one field is brought back to it.</summary>
    [Test]
    [Arguments("rough")]
    [Arguments("width")]
    [Arguments("height")]
    public async Task A_seeded_boulder_takes_every_field_of_its_entry(string field)
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var _ = ApiTestFactory.Shared.CreateClient();
        using var scope = ApiTestFactory.Shared.Services.CreateScope();
        var seed = Seed(scope);
        await seed.SeedAsync();
        var props = scope.ServiceProvider.GetRequiredService<PropStyleStore>();
        var row = (await props.ListBouldersAsync())[0];
        var (rough, width, height) = (row.Rough, row.Width, row.Height);
        if (field == "rough") row.Rough = 0.45;
        if (field == "width") row.Width = 0.55;
        if (field == "height") row.Height = 2.2;
        await props.UpdateBoulderAsync(row.Id, row);

        await Assert.That((await seed.SeedAsync()).RecipesUpdated).IsEqualTo(1);

        var held = (await props.GetBoulderAsync(row.Id))!;
        await Assert.That((held.Rough, held.Width, held.Height)).IsEqualTo((rough, width, height));
    }

    /// <summary>Every row a fresh seed puts down carries the key of the entry it holds, and no two rows of a kind
    /// carry one key.</summary>
    [Test]
    public async Task Every_seeded_row_carries_its_entrys_key()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var _ = ApiTestFactory.Shared.CreateClient();
        using var scope = ApiTestFactory.Shared.Services.CreateScope();
        await Seed(scope).SeedAsync();
        var styles = scope.ServiceProvider.GetRequiredService<ThemeStore>();
        var houses = scope.ServiceProvider.GetRequiredService<HouseStore>();
        var props = scope.ServiceProvider.GetRequiredService<PropStyleStore>();

        List<string?>[] kinds =
        [
            [.. (await styles.ListStylesAsync()).Select(row => row.SeedKey)],
            [.. (await styles.ListThemesAsync()).Select(row => row.SeedKey)],
            [.. (await styles.ListBiomesAsync()).Select(row => row.SeedKey)],
            [.. (await houses.ListStylesAsync()).Select(row => row.SeedKey)],
            [.. (await houses.ListPaintsAsync()).Select(row => row.SeedKey)],
            [.. (await props.ListTreesAsync()).Select(row => row.SeedKey)],
            [.. (await props.ListBouldersAsync()).Select(row => row.SeedKey)],
            [.. (await scope.ServiceProvider.GetRequiredService<LoadoutStore>().ListAsync()).Select(row => row.SeedKey)],
        ];
        foreach (var seedKeys in kinds)
        {
            await Assert.That(seedKeys).DoesNotContain((string?)null);
            await Assert.That(seedKeys.Distinct().Count()).IsEqualTo(seedKeys.Count);
        }
    }

    /// <summary>A keyed row whose entry has left the folder is deleted where nothing binds it, and handed to its
    /// author — key cleared, content kept — where a theme still binds it.</summary>
    [Test]
    public async Task A_row_whose_entry_left_is_deleted_or_handed_to_its_author()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var _ = ApiTestFactory.Shared.CreateClient();
        using var scope = ApiTestFactory.Shared.Services.CreateScope();
        var styles = scope.ServiceProvider.GetRequiredService<ThemeStore>();
        var props = scope.ServiceProvider.GetRequiredService<PropStyleStore>();
        const string Gone = """{"kind":"noise","seed":91,"scale":2,"octaves":1,"stops":[{"kind":"solid","id":1,"data":0},{"kind":"solid","id":4,"data":0}],"rise":0}""";
        const string Bound = """{"kind":"noise","seed":92,"scale":2,"octaves":1,"stops":[{"kind":"solid","id":1,"data":0},{"kind":"solid","id":4,"data":0}],"rise":0}""";

        var loose = await styles.CreateStyleAsync(new StyleRow { Name = "gone", SeedKey = "gone", Kind = "noise", Params = Gone });
        var held = await styles.CreateStyleAsync(new StyleRow { Name = "kept", SeedKey = "kept", Kind = "noise", Params = Bound });
        await styles.CreateThemeAsync(new ThemeRow { Name = "mine" }, [new ThemeBucketRow { Bucket = "wall", StyleId = held }]);
        var boulder = await props.CreateBoulderAsync(new BoulderStyleRow { Name = "retired-rock", SeedKey = "retired-rock" });

        var tally = await Seed(scope).SeedAsync();

        await Assert.That(await styles.GetStyleAsync(loose)).IsNull();
        await Assert.That(await props.GetBoulderAsync(boulder)).IsNull();
        var kept = await styles.GetStyleAsync(held);
        await Assert.That(kept?.SeedKey).IsNull();
        await Assert.That(kept!.Params).IsEqualTo(Bound);
        await Assert.That((tally.Retired, tally.Released)).IsEqualTo((2, 1));
    }

    /// <summary>An author's row holding what a seeded entry holds is not taken once the entry's own row carries its
    /// key: the key is held, so the author's row stays theirs.</summary>
    [Test]
    public async Task An_authors_row_is_not_taken_while_the_entrys_row_stands()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var _ = ApiTestFactory.Shared.CreateClient();
        using var scope = ApiTestFactory.Shared.Services.CreateScope();
        var styles = scope.ServiceProvider.GetRequiredService<ThemeStore>();
        await Seed(scope).SeedAsync();

        var (_, material) = SeedFolder.Patterns.First();
        var mine = await styles.CreateStyleAsync(new StyleRow
        {
            Name = "mine", Kind = TerrainThemeParts.KindOf(material), Params = TerrainThemeJson.Serialize(material),
        });
        await Seed(scope).SeedAsync();

        var row = await styles.GetStyleAsync(mine);
        await Assert.That(row?.SeedKey).IsNull();
        await Assert.That(row!.Name).IsEqualTo("mine");
    }

    /// <summary>A row already holding a seeded pattern is that pattern: it takes the seeded name and the entry's key
    /// rather than the seed adding a second row beside it.</summary>
    [Test]
    public async Task A_row_holding_a_seeded_pattern_takes_its_name()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var _ = ApiTestFactory.Shared.CreateClient();
        using var scope = ApiTestFactory.Shared.Services.CreateScope();
        var styles = scope.ServiceProvider.GetRequiredService<ThemeStore>();

        var (name, material) = SeedFolder.Patterns.Last();
        var id = await styles.CreateStyleAsync(new StyleRow
        {
            Name = "my field", Kind = TerrainThemeParts.KindOf(material), Params = TerrainThemeJson.Serialize(material),
        });
        await Seed(scope).SeedAsync();

        var stored = await styles.ListStylesAsync();
        await Assert.That(stored.Count).IsEqualTo(SeedFolder.Patterns.Count);
        await Assert.That(stored.Single(row => row.Id == id).Name).IsEqualTo(name);
        await Assert.That(stored.Single(row => row.Id == id).SeedKey).IsEqualTo(name);
    }

    /// <summary>Every row the seed puts down carries a library name (<see cref="LibraryNaming.Valid"/>).</summary>
    [Test]
    public async Task Every_seeded_name_is_a_library_name()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var _ = ApiTestFactory.Shared.CreateClient();
        using var scope = ApiTestFactory.Shared.Services.CreateScope();
        await Seed(scope).SeedAsync();
        var styles = scope.ServiceProvider.GetRequiredService<ThemeStore>();
        var houses = scope.ServiceProvider.GetRequiredService<HouseStore>();
        var props = scope.ServiceProvider.GetRequiredService<PropStyleStore>();

        List<string> names =
        [
            .. (await styles.ListStylesAsync()).Select(row => row.Name),
            .. (await styles.ListThemesAsync()).Select(row => row.Name),
            .. (await styles.ListBiomesAsync()).Select(row => row.Name),
            .. (await houses.ListStylesAsync()).Select(row => row.Name),
            .. (await houses.ListPaintsAsync()).Select(row => row.Name),
            .. (await props.ListTreesAsync()).Select(row => row.Name),
            .. (await props.ListBouldersAsync()).Select(row => row.Name),
        ];
        await Assert.That(names.Where(name => !LibraryNaming.Valid(name))).IsEmpty();
    }

    /// <summary>A name an author's row already carries is theirs: the seeded part that would have taken it takes
    /// the first free count after it, and the author's row keeps its name and what it holds.</summary>
    [Test]
    public async Task A_seeded_name_an_authors_row_carries_is_counted_on()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var _ = ApiTestFactory.Shared.CreateClient();
        using var scope = ApiTestFactory.Shared.Services.CreateScope();
        var props = scope.ServiceProvider.GetRequiredService<PropStyleStore>();
        var name = SeedFolder.Trees.Trees[0].Name;
        var mine = await props.CreateTreeAsync(new TreeStyleRow { Name = name });

        await Seed(scope).SeedAsync();

        var trees = await props.ListTreesAsync();
        await Assert.That(trees.Single(row => row.Id == mine).Name).IsEqualTo(name);
        await Assert.That(trees.Select(row => row.Name)).Contains($"{name}-2");
    }
}
