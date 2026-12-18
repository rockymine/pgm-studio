using LinqToDB;
using LinqToDB.Async;
using PgmStudio.Data.Schema;

namespace PgmStudio.Data.Theme;

/// <summary>Persistence for the library's chest loadouts (M0113), one row per loadout.</summary>
public sealed class LoadoutStore(PgmDb db)
{
    public Task<List<ChestLoadoutRow>> ListAsync(CancellationToken ct = default)
        => db.ChestLoadouts.OrderBy(r => r.Id).ToListAsync(ct);

    public Task<ChestLoadoutRow?> GetAsync(long id, CancellationToken ct = default)
        => db.ChestLoadouts.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<long> CreateAsync(ChestLoadoutRow loadout, CancellationToken ct = default)
    {
        loadout.CreatedAt = DateTime.UtcNow;
        loadout.OwnerUuid ??= db.Writer;
        return await db.InsertWithInt64IdentityAsync(loadout, token: ct);
    }

    public async Task<bool> UpdateAsync(long id, ChestLoadoutRow loadout, CancellationToken ct = default)
        => await db.ChestLoadouts.Where(r => r.Id == id)
            .Set(r => r.Name, loadout.Name)
            .Set(r => r.Items, loadout.Items)
            .UpdateAsync(ct) > 0;

    public Task<int> DeleteAsync(long id, CancellationToken ct = default)
        => db.ChestLoadouts.Where(r => r.Id == id).DeleteAsync(ct);
}
