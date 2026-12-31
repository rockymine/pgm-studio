using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Trees;
using PgmStudio.Geom;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Api.Endpoints;
using PgmStudio.Contracts;
using PgmStudio.Intent;
using PgmStudio.Data.Schema;
using PgmStudio.Data.Theme;
using PgmStudio.Minecraft;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build;
using PgmStudio.Build.Paint;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>Puts the seed folder into a library: patterns, themes, houses and their paints, boulders, trees, loadouts and biomes.</summary>
public sealed class LibrarySeed(ThemeStore styles, HouseStore houses,
                               RecipeStore pieces, LoadoutStore loadouts, KitStore kits,
                               SeedKeyStore keys)
{
    /// <summary>What one run did.</summary>
    public readonly record struct Tally(
        int PatternsAdded, int PatternsUpdated, int HouseStylesAdded, int HouseStylesUpdated, int HousePaintsAdded, int HousePaintsUpdated,
        int ThemesAdded, int ThemesUpdated, int RecipesAdded, int RecipesUpdated, int Retired = 0,
        int LoadoutsAdded = 0, int LoadoutsUpdated = 0, int KitsAdded = 0, int KitsUpdated = 0)
    {
        public static Tally operator +(Tally first, Tally then) => new(
            first.PatternsAdded + then.PatternsAdded, first.PatternsUpdated + then.PatternsUpdated,
            first.HouseStylesAdded + then.HouseStylesAdded, first.HouseStylesUpdated + then.HouseStylesUpdated,
            first.HousePaintsAdded + then.HousePaintsAdded, first.HousePaintsUpdated + then.HousePaintsUpdated,
            first.ThemesAdded + then.ThemesAdded, first.ThemesUpdated + then.ThemesUpdated,
            first.RecipesAdded + then.RecipesAdded, first.RecipesUpdated + then.RecipesUpdated,
            first.Retired + then.Retired,
            first.LoadoutsAdded + then.LoadoutsAdded, first.LoadoutsUpdated + then.LoadoutsUpdated,
            first.KitsAdded + then.KitsAdded, first.KitsUpdated + then.KitsUpdated);
    }

    /// <summary>Seed everything. A run that deleted a row runs once more, so a name the deleted row held goes to
    /// the entry that wanted it.</summary>
    public async Task<Tally> SeedAsync(CancellationToken ct = default)
    {
        var tally = await PassAsync(ct);
        return tally.Retired > 0 ? tally + await PassAsync(ct) : tally;
    }

    private async Task<Tally> PassAsync(CancellationToken ct)
    {
        var patterns = await SeedPatternsAsync(ct);
        var forms = await SeedHouseStylesAsync(ct);
        var paints = await SeedHousePaintsAsync(ct);
        var themes = await SeedThemesAsync(ct);
        var recipes = await SeedRecipesAsync(ct);
        var biomes = await SeedBiomesAsync(ct);
        var chests = await SeedLoadoutsAsync(ct);
        var outfits = await SeedKitsAsync(ct);

        var leaving = new Retirement();
        await leaving.RetireAsync(forms.Claims, id => houses.DeleteStyleAsync(id, ct));
        await leaving.RetireAsync(paints.Claims, id => houses.DeletePaintAsync(id, ct));
        await leaving.RetireAsync(themes.Claims, id => styles.DeleteThemeAsync(id, ct));
        await leaving.RetireAsync(recipes.Trees, id => pieces.DeleteTreeAsync(id, ct));
        await leaving.RetireAsync(recipes.Boulders, id => pieces.DeleteBoulderAsync(id, ct));
        await leaving.RetireAsync(biomes, id => styles.DeleteBiomeAsync(id, ct));
        await leaving.RetireAsync(chests.Claims, id => loadouts.DeleteAsync(id, ct));
        await leaving.RetireAsync(outfits.Claims, id => kits.DeleteAsync(id, ct));
        await leaving.RetireAsync(patterns.Claims, id => styles.DeleteStyleAsync(id, ct));

        return new Tally(
            patterns.Added, patterns.Updated, forms.Added, forms.Updated, paints.Added, paints.Updated,
            themes.Added, themes.Updated, recipes.Added, recipes.Updated, leaving.Retired,
            chests.Added, chests.Updated, outfits.Added, outfits.Updated);
    }

    /// <summary>One kind's rows as a pass meets them: the row each key names, and the rows it may still take for
    /// an entry no row carries — an author's, or one whose entry has left the folder.</summary>
    private sealed class Claims<TRow>(
        SeedKeyStore keys, IReadOnlyList<TRow> rows, IEnumerable<string> stated,
        Func<TRow, long> idOf, Func<TRow, string?> keyOf) where TRow : class
    {
        private readonly HashSet<string> stated = new(stated, StringComparer.Ordinal);
        private readonly Dictionary<string, TRow> byKey = rows.Where(row => keyOf(row) is not null)
            .ToDictionary(row => keyOf(row)!, StringComparer.Ordinal);
        private readonly HashSet<long> claimed = [];

        /// <summary>The row holding entry <paramref name="key"/>: the one carrying it, else the lowest free row the
        /// first of <paramref name="holds"/> that accepts any accepts, keyed to it now. Null where no row holds it.</summary>
        public async Task<TRow?> ClaimAsync(string key, IReadOnlyList<Func<TRow, bool>> holds, CancellationToken ct)
        {
            if (byKey.TryGetValue(key, out var keyed))
            {
                claimed.Add(idOf(keyed));
                return keyed;
            }
            foreach (var test in holds)
            {
                if (rows.Where(row => !claimed.Contains(idOf(row)) && Free(row) && test(row)).MinBy(idOf) is not { } free)
                    continue;
                await keys.SetAsync<TRow>(idOf(free), key, ct);
                claimed.Add(idOf(free));
                return free;
            }
            return null;
        }

        private bool Free(TRow row) => keyOf(row) is not { } key || !stated.Contains(key);

        /// <summary>The keyed rows whose entry has left the folder, and that this pass took for no other.</summary>
        public IEnumerable<long> Leaving => rows
            .Where(row => keyOf(row) is { } key && !stated.Contains(key) && !claimed.Contains(idOf(row)))
            .Select(idOf);
    }

    /// <summary>The rows a pass retires, counted.</summary>
    private sealed class Retirement
    {
        public int Retired;

        public async Task RetireAsync<TRow>(
            Claims<TRow> claims, Func<long, Task<int>> delete) where TRow : class
        {
            foreach (var id in claims.Leaving.ToList())
            {
                await delete(id);
                Retired++;
            }
        }
    }

    // ── the patterns ──────────────────────────────────────────────────────────────────────────────────
    private sealed record Patterns(int Added, int Updated, Claims<StyleRow> Claims);

    private async Task<Patterns> SeedPatternsAsync(CancellationToken ct)
    {
        int added = 0, updated = 0;
        var stored = await styles.ListStylesAsync(ct: ct);
        var contents = stored.ToDictionary(row => row.Id, row => ThemeLibrary.ContentOf(row.Params));
        var taken = new Taken(stored.Select(row => (row.Id, row.Name)));
        var claims = new Claims<StyleRow>(
            keys, stored, SeedFolder.Patterns.Select(entry => entry.Name), row => row.Id, row => row.SeedKey);
        foreach (var (seededName, material) in SeedFolder.Patterns)
        {
            var content = TerrainThemeJson.Serialize(material);
            var kind = Materials.KindOf(material);
            var held = await claims.ClaimAsync(seededName,
                [row => contents[row.Id] == content, row => Named(row.Name, seededName)], ct);
            var name = taken.For(seededName, held?.Id);
            if (held is null)
            {
                taken.Carry(await styles.CreateStyleAsync(
                    new StyleRow { Name = name, SeedKey = seededName, Kind = kind, Params = content }, ct), null, name);
                added++;
            }
            else if (held.Name != name || held.Kind != kind || held.Params != content)
            {
                await styles.UpdateStyleAsync(held.Id, name, kind, content, ct);
                taken.Carry(held.Id, held.Name, name);
                updated++;
            }
        }
        return new(added, updated, claims);
    }

    private static bool Named(string name, string seeded) => string.Equals(name, seeded, StringComparison.OrdinalIgnoreCase);

    private async Task<(int Added, int Updated, Claims<HouseStyleRow> Claims)> SeedHouseStylesAsync(CancellationToken ct)
    {
        int added = 0, updated = 0;
        var stored = await houses.ListStylesAsync(ct);
        var claims = new Claims<HouseStyleRow>(keys, stored, SeedFolder.Houses.Select(house => house.Name), row => row.Id, row => row.SeedKey);
        var names = new Taken(stored.Select(row => (row.Id, row.Name)));
        foreach (var (name, style) in SeedFolder.Houses)
        {
            var held = await claims.ClaimAsync(name, [row => Named(row.Name, name)], ct);
            var seeded = new HouseStyleRow { Name = names.For(name, held?.Id), SeedKey = name, Form = HouseStyleJson.Serialize(style) };
            if (held is null)
            {
                names.Carry(await houses.CreateStyleAsync(seeded, ct), null, seeded.Name);
                added++;
            }
            else if ((held.Name, held.Form, held.Footprint) != (seeded.Name, seeded.Form, seeded.Footprint))
            {
                await houses.UpdateStyleAsync(held.Id, seeded, ct);
                names.Carry(held.Id, held.Name, seeded.Name);
                updated++;
            }
        }
        return (added, updated, claims);
    }

    private async Task<(int Added, int Updated, Claims<HousePaintRow> Claims)> SeedHousePaintsAsync(CancellationToken ct)
    {
        int added = 0, updated = 0;
        var stored = await houses.ListPaintsAsync(ct);
        var claims = new Claims<HousePaintRow>(keys, stored, SeedFolder.HousePaints.Select(paint => paint.Name), row => row.Id, row => row.SeedKey);
        var names = new Taken(stored.Select(row => (row.Id, row.Name)));
        foreach (var (name, rules) in SeedFolder.HousePaints)
        {
            var held = await claims.ClaimAsync(name, [row => Named(row.Name, name)], ct);
            var seeded = HouseLibrary.RowOf(names.For(name, held?.Id), rules);
            seeded.SeedKey = name;
            if (held is null)
            {
                names.Carry(await houses.CreatePaintAsync(seeded, ct), null, seeded.Name);
                added++;
            }
            else if ((held.Name, held.Rules) != (seeded.Name, seeded.Rules))
            {
                await houses.UpdatePaintAsync(held.Id, seeded, ct);
                names.Carry(held.Id, held.Name, seeded.Name);
                updated++;
            }
        }
        return (added, updated, claims);
    }

    private async Task<(int Added, int Updated, Claims<ThemeRow> Claims)> SeedThemesAsync(CancellationToken ct)
    {
        int added = 0, updated = 0;
        var stored = await styles.ListThemesAsync(ct);
        var claims = new Claims<ThemeRow>(keys, stored, SeedFolder.Themes.Select(theme => theme.Name), row => row.Id, row => row.SeedKey);
        var names = new Taken(stored.Select(row => (row.Id, row.Name)));
        foreach (var (name, theme) in SeedFolder.Themes)
        {
            var held = await claims.ClaimAsync(name, [row => Named(row.Name, name)], ct);
            var seeded = ThemeLibrary.RowOf(names.For(name, held?.Id), theme.Paint);
            seeded.SeedKey = name;
            if (held is null)
            {
                names.Carry(await styles.CreateThemeAsync(seeded, ct), null, seeded.Name);
                added++;
            }
            else if ((held.Name, held.Rules) != (seeded.Name, seeded.Rules))
            {
                await styles.UpdateThemeAsync(held.Id, seeded, ct);
                names.Carry(held.Id, held.Name, seeded.Name);
                updated++;
            }
        }
        return (added, updated, claims);
    }

    private sealed record Recipes(int Added, int Updated, Claims<TreeStyleRow> Trees, Claims<BoulderStyleRow> Boulders);

    /// <summary>The recipes a click puts down: a template tree per species at its natural height, the folder's
    /// boulders and the trees cut out of the showcase world. Without them a studio opens two of its libraries on
    /// nothing, and a picker with no rows in it is a picker an author cannot use at all. A template is keyed by its
    /// species, a copied tree by its cut — the world it came from and the foot it stood on — and a boulder by its
    /// name in the folder.</summary>
    private async Task<Recipes> SeedRecipesAsync(CancellationToken ct)
    {
        int added = 0, updated = 0;
        var cut = SeedFolder.Trees;
        string TemplateKey(TreeSpecies species) => $"template {species.Name}";
        string CutKey(BlockPlace foot) => $"{cut.World} {foot.X} {foot.Y} {foot.Z}";

        var trees = await pieces.ListTreesAsync(ct);
        var treeClaims = new Claims<TreeStyleRow>(keys, trees,
            PlantPalette.Species.Select(TemplateKey).Concat(cut.Trees.Select(tree => CutKey(tree.Foot))),
            row => row.Id, row => row.SeedKey);
        var treeNames = new Taken(trees.Select(row => (row.Id, row.Name)));

        async Task SeedTreeAsync(string key, TreeStyleRow seeded, Func<TreeStyleRow, bool> holds)
        {
            var held = await treeClaims.ClaimAsync(key, [holds], ct);
            seeded.Name = treeNames.For(seeded.Name, held?.Id);
            seeded.SeedKey = key;
            if (held is not null)
            {
                seeded.CutAt = held.CutAt ?? seeded.CutAt;
                seeded.CutWorld = held.CutWorld ?? seeded.CutWorld;
                if (held.Name == seeded.Name && held.Form == seeded.Form && held.Species == seeded.Species
                    && held.Height.Equals(seeded.Height) && held.Body == seeded.Body
                    && held.CutBuilder == seeded.CutBuilder) return;
                await pieces.UpdateTreeAsync(held.Id, seeded, ct);
                treeNames.Carry(held.Id, held.Name, seeded.Name);
                updated++;
                return;
            }
            treeNames.Carry(await pieces.CreateTreeAsync(seeded, ct), null, seeded.Name);
            added++;
        }

        foreach (var species in PlantPalette.Species)
            await SeedTreeAsync(TemplateKey(species),
                RecipeLibrary.RowOf(new TreeStyleSaveRequest(species.Name, TreeForms.Template, species.Name, species.Height)),
                row => row.Form == TreeForms.Template && Named(row.Name, species.Name));

        foreach (var tree in cut.Trees)
        {
            var seeded = RecipeLibrary.RowOf(cut.World, tree);
            seeded.CutAt = DateTime.UtcNow;
            await SeedTreeAsync(CutKey(tree.Foot), seeded,
                row => row is { CutWorld.Length: > 0, CutX: { } x, CutY: { } y, CutZ: { } z }
                    && Path.GetFileName(row.CutWorld.TrimEnd('/')) == cut.World
                    && (x, y, z) == tree.Foot);
        }

        var boulders = await pieces.ListBouldersAsync(ct);
        var boulderClaims = new Claims<BoulderStyleRow>(
            keys, boulders, SeedFolder.Boulders.Select(boulder => boulder.Name), row => row.Id, row => row.SeedKey);
        var boulderNames = new Taken(boulders.Select(row => (row.Id, row.Name)));
        foreach (var (name, boulder) in SeedFolder.Boulders)
        {
            var held = await boulderClaims.ClaimAsync(name, [row => Named(row.Name, name)], ct);
            var seeded = RecipeLibrary.RowOf(boulderNames.For(name, held?.Id), boulder);
            seeded.SeedKey = name;
            if (held is not null)
            {
                if (held.Name == seeded.Name && held.Form == seeded.Form && held.Size.Equals(seeded.Size)
                    && held.Width.Equals(seeded.Width) && held.Height.Equals(seeded.Height)
                    && held.Rough.Equals(seeded.Rough) && held.Rock == seeded.Rock) continue;
                await pieces.UpdateBoulderAsync(held.Id, seeded, ct);
                boulderNames.Carry(held.Id, held.Name, seeded.Name);
                updated++;
                continue;
            }
            boulderNames.Carry(await pieces.CreateBoulderAsync(seeded, ct), null, seeded.Name);
            added++;
        }
        return new Recipes(added, updated, treeClaims, boulderClaims);
    }

    private async Task<(int Added, int Updated, Claims<ChestLoadoutRow> Claims)> SeedLoadoutsAsync(CancellationToken ct)
    {
        int added = 0, updated = 0;
        var stored = await loadouts.ListAsync(ct);
        var claims = new Claims<ChestLoadoutRow>(
            keys, stored, SeedFolder.Loadouts.Select(loadout => loadout.Name), row => row.Id, row => row.SeedKey);
        var names = new Taken(stored.Select(row => (row.Id, row.Name)));
        foreach (var (name, items) in SeedFolder.Loadouts)
        {
            var held = await claims.ClaimAsync(name, [row => Named(row.Name, name)], ct);
            var seeded = new ChestLoadoutRow
            {
                Name = names.For(name, held?.Id), SeedKey = name, Items = DressingJson.SerializeItems(items),
            };
            if (held is not null)
            {
                if (held.Name == seeded.Name && held.Items == seeded.Items) continue;
                await loadouts.UpdateAsync(held.Id, seeded, ct);
                names.Carry(held.Id, held.Name, seeded.Name);
                updated++;
                continue;
            }
            names.Carry(await loadouts.CreateAsync(seeded, ct), null, seeded.Name);
            added++;
        }
        return (added, updated, claims);
    }

    private async Task<(int Added, int Updated, Claims<LibraryKitRow> Claims)> SeedKitsAsync(CancellationToken ct)
    {
        int added = 0, updated = 0;
        var stored = await kits.ListAsync(ct);
        var claims = new Claims<LibraryKitRow>(
            keys, stored, SeedFolder.Kits.Select(kit => kit.Name), row => row.Id, row => row.SeedKey);
        var names = new Taken(stored.Select(row => (row.Id, row.Name)));
        foreach (var (name, kit) in SeedFolder.Kits)
        {
            var held = await claims.ClaimAsync(name, [row => Named(row.Name, name)], ct);
            var seeded = new LibraryKitRow { Name = names.For(name, held?.Id), SeedKey = name, Kit = KitText.Write(kit) };
            if (held is not null)
            {
                if (held.Name == seeded.Name && held.Kit == seeded.Kit) continue;
                await kits.UpdateAsync(held.Id, seeded, ct);
                names.Carry(held.Id, held.Name, seeded.Name);
                updated++;
                continue;
            }
            names.Carry(await kits.CreateAsync(seeded, ct), null, seeded.Name);
            added++;
        }
        return (added, updated, claims);
    }

    // ── the biome patterns ────────────────────────────────────────────────────────────────────────────
    /// <summary>One flat pattern per biome, so wanting a board that is simply desert is a pick rather than a
    /// document to write. Computed from the biome table, keyed by the biome's id and named for the biome
    /// (<see cref="LibraryNaming.Tidy"/>).</summary>
    private async Task<Claims<BiomePatternRow>> SeedBiomesAsync(CancellationToken ct)
    {
        string KeyOf(PgmStudio.Minecraft.Palette.BiomeRow biome) => $"biome {biome.Id}";
        var stored = await styles.ListBiomesAsync(ct: ct);
        var claims = new Claims<BiomePatternRow>(
            keys, stored, PgmStudio.Minecraft.Palette.Biome.All.Select(KeyOf), row => row.Id, row => row.SeedKey);
        var names = new Taken(stored.Select(row => (row.Id, row.Name)));

        foreach (var biome in PgmStudio.Minecraft.Palette.Biome.All)
        {
            var tidy = LibraryNaming.Tidy(biome.Name);
            var held = await claims.ClaimAsync(KeyOf(biome), [row => Named(row.Name, tidy)], ct);
            var name = names.For(tidy, held?.Id);
            var json = TerrainThemeJson.SerializeBiome(new SolidBiome(biome.Id));
            if (held is not null)
            {
                if (held.Name == name && held.Kind == BiomeKinds.Solid && held.Params == json) continue;
                await styles.UpdateBiomeAsync(held.Id, name, BiomeKinds.Solid, json, ct);
                names.Carry(held.Id, held.Name, name);
                continue;
            }
            names.Carry(await styles.CreateBiomeAsync(new BiomePatternRow
            {
                Name = name, SeedKey = KeyOf(biome), Kind = BiomeKinds.Solid, Params = json,
            }, ct), null, name);
        }
        return claims;
    }
}

/// <summary>The names one kind's rows carry; a seeded name another row holds is counted on (<see cref="FreeName.For"/>).</summary>
internal sealed class Taken(IEnumerable<(long Id, string Name)> rows)
{
    private readonly Dictionary<string, long> holders = rows
        .GroupBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(group => group.Key, group => group.Min(row => row.Id), StringComparer.OrdinalIgnoreCase);

    /// <summary><paramref name="name"/> where nobody but <paramref name="self"/> carries it, else the first free
    /// count after it.</summary>
    public string For(string name, long? self)
        => !holders.TryGetValue(name, out var holder) || holder == self
            ? name
            : FreeName.For(name, holders.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase));

    /// <summary>Row <paramref name="id"/> now carries <paramref name="name"/> rather than <paramref name="was"/>.</summary>
    public void Carry(long id, string? was, string name)
    {
        if (was is not null && holders.TryGetValue(was, out var holder) && holder == id) holders.Remove(was);
        holders[name] = id;
    }
}
