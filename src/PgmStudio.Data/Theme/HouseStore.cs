using LinqToDB;
using LinqToDB.Async;
using PgmStudio.Data.Schema;

namespace PgmStudio.Data.Theme;

/// <summary>Persistence for the library's houses: their forms and their paints, one row each (M0153).</summary>
public sealed class HouseStore(PgmDb db)
{
    /// <summary>Every form, newest first.</summary>
    public Task<List<HouseStyleRow>> ListStylesAsync(CancellationToken ct = default) => db.HouseStyles.OrderByDescending(row => row.Id).ToListAsync(ct);

    /// <summary>One form, or null.</summary>
    public Task<HouseStyleRow?> GetStyleAsync(long id, CancellationToken ct = default) =>
        Stored.Row(db.HouseStyles.FirstOrDefaultAsync(row => row.Id == id, ct), "house style");

    /// <summary>Stores a new form and answers its id.</summary>
    public Task<long> CreateStyleAsync(HouseStyleRow style, CancellationToken ct = default) => db.InsertMadeAsync(style, ct);

    /// <summary>Replaces a form, and answers false for an unknown id.</summary>
    public async Task<bool> UpdateStyleAsync(long id, HouseStyleRow style, CancellationToken ct = default) =>
        await db.HouseStyles.Where(row => row.Id == id)
            .Set(row => row.Name, style.Name)
            .Set(row => row.Form, style.Form)
            .Set(row => row.Footprint, style.Footprint)
            .UpdateAsync(ct) > 0;

    /// <summary>Forgets a form.</summary>
    public Task<int> DeleteStyleAsync(long id, CancellationToken ct = default) => db.HouseStyles.Where(row => row.Id == id).DeleteAsync(ct);

    /// <summary>Every paint, newest first.</summary>
    public Task<List<HousePaintRow>> ListPaintsAsync(CancellationToken ct = default) => db.HousePaints.OrderByDescending(row => row.Id).ToListAsync(ct);

    /// <summary>One paint, or null.</summary>
    public Task<HousePaintRow?> GetPaintAsync(long id, CancellationToken ct = default) =>
        Stored.Row(db.HousePaints.FirstOrDefaultAsync(row => row.Id == id, ct), "house paint");

    /// <summary>Stores a new paint and answers its id.</summary>
    public Task<long> CreatePaintAsync(HousePaintRow paint, CancellationToken ct = default) => db.InsertMadeAsync(paint, ct);

    /// <summary>Replaces a paint, and answers false for an unknown id.</summary>
    public async Task<bool> UpdatePaintAsync(long id, HousePaintRow paint, CancellationToken ct = default) =>
        await db.HousePaints.Where(row => row.Id == id)
            .Set(row => row.Name, paint.Name)
            .Set(row => row.Rules, paint.Rules)
            .UpdateAsync(ct) > 0;

    /// <summary>Forgets a paint.</summary>
    public Task<int> DeletePaintAsync(long id, CancellationToken ct = default) => db.HousePaints.Where(row => row.Id == id).DeleteAsync(ct);
}
