using PgmStudio.Build.Dressing;
using PgmStudio.Contracts;
using PgmStudio.Data.Schema;
using PgmStudio.Domain;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>The library's chest loadouts: row to request and back, and the gate a save passes.</summary>
public static class LoadoutLibrary
{
    /// <summary>The stacks <paramref name="row"/> holds.</summary>
    public static IReadOnlyList<ChestItem> ItemsOf(ChestLoadoutRow row) => DressingJson.ParseItems(row.Items, row.Name);

    /// <summary>What a save of <paramref name="request"/> is refused for: stacks no chest holds.</summary>
    public static Findings Check(LoadoutSaveRequest request)
    {
        try { DressingJson.ParseItems(request.ItemsJson, request.Name); return Findings.None; }
        catch (DressingParseException fault) { return Findings.Of(fault.Finding); }
    }

    public static ChestLoadoutRow RowOf(LoadoutSaveRequest request) => new()
    {
        Name = request.Name,
        Items = DressingJson.SerializeItems(DressingJson.ParseItems(request.ItemsJson, request.Name)),
    };

    public static LoadoutDetail ToDetail(ChestLoadoutRow row) => new(row.Id, row.Name, row.Items, row.SeedKey is not null);

    public static LoadoutSummary ToSummary(ChestLoadoutRow row) => new(row.Id, row.Name, ItemsOf(row).Count);
}
