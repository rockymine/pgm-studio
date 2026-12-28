using LinqToDB;
using LinqToDB.Async;
using PgmStudio.Data.Schema;

namespace PgmStudio.Data.Theme;

/// <summary>Sets and clears the key a library row carries as an entry of the seed folder.</summary>
public sealed class SeedKeyStore(PgmDb db)
{
    /// <summary>Row <paramref name="id"/> of <typeparamref name="TRow"/>'s table now carries <paramref name="key"/>.</summary>
    public Task<int> SetAsync<TRow>(long id, string? key, CancellationToken ct = default) where TRow : class
        => db.GetTable<TRow>()
            .Where(row => Sql.Property<long>(row, "Id") == id)
            .Set(row => Sql.Property<string?>(row, "SeedKey"), key)
            .UpdateAsync(ct);
}
