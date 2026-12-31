using PgmStudio.Build.Place;
using PgmStudio.Contracts;
using PgmStudio.Data.Schema;

namespace PgmStudio.Api.Services;

/// <summary>The library's kits: row to request and back.</summary>
public static class KitLibrary
{
    public static LibraryKitRow RowOf(SavedKitSaveRequest request) => new()
    {
        Name = request.Name,
        Kit = KitText.Write(KitText.Read(request.KitJson)!),
    };

    public static SavedKitDetail ToDetail(LibraryKitRow row) => new(row.Id, row.Name, row.Kit, row.SeedKey is not null);

    public static SavedKitSummary ToSummary(LibraryKitRow row) => new(row.Id, row.Name, KitText.Stored(row.Kit)?.Items.Count ?? 0);
}
