using LinqToDB;
using LinqToDB.Async;
using LinqToDB.Data;
using PgmStudio.Data.Schema;

namespace PgmStudio.Data.Theme;

/// <summary>Persistence for the library's patterns, biome patterns and themes, one row each.</summary>
public sealed class ThemeStore(PgmDb db)
{
    // ── styles ──────────────────────────────────────────────────────────────────
    /// <summary>Styles, newest first, optionally one <see cref="StyleKind"/> — the "every voronoi" browse.</summary>
    public Task<List<StyleRow>> ListStylesAsync(string? kind = null, CancellationToken ct = default)
        => (kind is null ? db.Styles : db.Styles.Where(s => s.Kind == kind))
            .OrderByDescending(s => s.Id).ToListAsync(ct);

    public Task<StyleRow?> GetStyleAsync(long id, CancellationToken ct = default)
        => Stored.Row(db.Styles.FirstOrDefaultAsync(s => s.Id == id, ct), "library style");

    public Task<long> CreateStyleAsync(StyleRow row, CancellationToken ct = default) => db.InsertMadeAsync(row, ct);

    public Task<int> UpdateStyleAsync(long id, string name, string kind, string paramsJson, CancellationToken ct = default)
        => db.Styles.Where(s => s.Id == id)
            .Set(s => s.Name, name).Set(s => s.Kind, kind).Set(s => s.Params, paramsJson)
            .UpdateAsync(ct);

    public Task<int> DeleteStyleAsync(long id, CancellationToken ct = default)
        => db.Styles.Where(s => s.Id == id).DeleteAsync(ct);

    // ── biome patterns ──────────────────────────────────────────────────────────
    // Shaped like a style and stored beside one: a name, a kind and one serialized field. Nothing binds a
    // pattern — a map takes a snapshot copy the way it does a theme — so a delete asks nobody.
    /// <summary>Biome patterns, newest first, optionally one <see cref="PgmStudio.Vocabulary.BiomeKinds"/>.</summary>
    public Task<List<BiomePatternRow>> ListBiomesAsync(string? kind = null, CancellationToken ct = default)
        => (kind is null ? db.BiomePatterns : db.BiomePatterns.Where(b => b.Kind == kind))
            .OrderByDescending(b => b.Id).ToListAsync(ct);

    public Task<BiomePatternRow?> GetBiomeAsync(long id, CancellationToken ct = default)
        => Stored.Row(db.BiomePatterns.FirstOrDefaultAsync(b => b.Id == id, ct), "biome pattern");

    public Task<long> CreateBiomeAsync(BiomePatternRow row, CancellationToken ct = default) => db.InsertMadeAsync(row, ct);

    public Task<int> UpdateBiomeAsync(long id, string name, string kind, string paramsJson, CancellationToken ct = default)
        => db.BiomePatterns.Where(b => b.Id == id)
            .Set(b => b.Name, name).Set(b => b.Kind, kind).Set(b => b.Params, paramsJson)
            .UpdateAsync(ct);

    public Task<int> DeleteBiomeAsync(long id, CancellationToken ct = default)
        => db.BiomePatterns.Where(b => b.Id == id).DeleteAsync(ct);

    // ── themes ──────────────────────────────────────────────────────────────────
    /// <summary>Every theme, newest first.</summary>
    public Task<List<ThemeRow>> ListThemesAsync(CancellationToken ct = default) => db.Themes.OrderByDescending(row => row.Id).ToListAsync(ct);

    /// <summary>One theme, or null.</summary>
    public Task<ThemeRow?> GetThemeAsync(long id, CancellationToken ct = default) =>
        Stored.Row(db.Themes.FirstOrDefaultAsync(row => row.Id == id, ct), "theme");

    /// <summary>Stores a new theme and answers its id.</summary>
    public Task<long> CreateThemeAsync(ThemeRow theme, CancellationToken ct = default) => db.InsertMadeAsync(theme, ct);

    /// <summary>Replaces a theme, and answers false for an unknown id.</summary>
    public async Task<bool> UpdateThemeAsync(long id, ThemeRow theme, CancellationToken ct = default) =>
        await db.Themes.Where(row => row.Id == id)
            .Set(row => row.Name, theme.Name)
            .Set(row => row.Rules, theme.Rules)
            .UpdateAsync(ct) > 0;

    /// <summary>Forgets a theme.</summary>
    public Task<int> DeleteThemeAsync(long id, CancellationToken ct = default) => db.Themes.Where(row => row.Id == id).DeleteAsync(ct);
}
