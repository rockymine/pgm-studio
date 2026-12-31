using LinqToDB;
using LinqToDB.Async;
using PgmStudio.Data.Schema;

namespace PgmStudio.Data.Theme;

/// <summary>Persistence for the library's kits (M0172), one row per kit.</summary>
public sealed class KitStore(PgmDb db)
{
    public Task<List<LibraryKitRow>> ListAsync(CancellationToken ct = default)
        => db.LibraryKits.OrderBy(r => r.Id).ToListAsync(ct);

    public Task<LibraryKitRow?> GetAsync(long id, CancellationToken ct = default)
        => Stored.Row(db.LibraryKits.FirstOrDefaultAsync(r => r.Id == id, ct), "kit");

    public Task<long> CreateAsync(LibraryKitRow kit, CancellationToken ct = default) => db.InsertMadeAsync(kit, ct);

    public async Task<bool> UpdateAsync(long id, LibraryKitRow kit, CancellationToken ct = default)
        => await db.LibraryKits.Where(r => r.Id == id)
            .Set(r => r.Name, kit.Name)
            .Set(r => r.Kit, kit.Kit)
            .UpdateAsync(ct) > 0;

    public Task<int> DeleteAsync(long id, CancellationToken ct = default)
        => db.LibraryKits.Where(r => r.Id == id).DeleteAsync(ct);
}
