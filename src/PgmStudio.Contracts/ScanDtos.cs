using System.Text.Json.Serialization;

namespace PgmStudio.Contracts;

/// <summary>What a world scan wrote: the map and one count per feature kind.</summary>
/// <param name="RegionDir">The folder read; answered by <c>scan-world</c> only.</param>
/// <param name="McaFiles">The archive's region file count; answered by <c>import-url</c> only.</param>
/// <param name="Slug">The map the scan wrote for.</param>
/// <param name="WoolBlocks">Wool blocks found, over every colour.</param>
/// <param name="ResourceBlocks">Iron, gold and diamond blocks found.</param>
/// <param name="ChestItems">Item slots found inside chests.</param>
/// <param name="SpawnerBlocks">Dispensers and spawners found.</param>
/// <param name="Segments">Vertical runs of ground recorded per column.</param>
/// <param name="Islands">Separate landmasses found.</param>
/// <param name="MonumentCandidates">Scored places for a wool monument.</param>
/// <param name="CoreCandidates">Scored places for a core.</param>
/// <param name="DestroyableCandidates">Destroyables the scan proposed.</param>
/// <param name="FlagCandidates">Banners found, each a place for a flag.</param>
public sealed record WorldScanDto(
    string Slug,
    [property: JsonPropertyName("wool_blocks")] int WoolBlocks,
    [property: JsonPropertyName("resource_blocks")] int ResourceBlocks,
    [property: JsonPropertyName("chest_items")] int ChestItems,
    [property: JsonPropertyName("spawner_blocks")] int SpawnerBlocks,
    [property: JsonPropertyName("segments")] int Segments,
    int Islands,
    [property: JsonPropertyName("monument_candidates")] int MonumentCandidates,
    [property: JsonPropertyName("core_candidates")] int CoreCandidates,
    [property: JsonPropertyName("destroyable_candidates")] int DestroyableCandidates,
    [property: JsonPropertyName("flag_candidates")] int FlagCandidates,
    [property: JsonPropertyName("region_dir"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RegionDir = null,
    [property: JsonPropertyName("mca_files"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? McaFiles = null);

/// <summary>A world sitting in the imports root that no map has been made from yet
/// (<c>GET /maps/import-candidates</c>): the folder it is in, the slug it would be imported under, and how
/// many region files it holds — which is the only measure of size available before it is read.</summary>
/// <param name="Folder">The directory it sits in, under the imports root.</param>
/// <param name="Slug">The slug it would be imported under.</param>
/// <param name="RegionFiles">How many <c>.mca</c> files it holds — the only measure of size available before
/// the world is read.</param>
public sealed record ImportCandidateDto(
    string Folder,
    string Slug,
    [property: JsonPropertyName("region_files")] int RegionFiles);

/// <summary>
/// The import brief (<c>GET /map/{slug}/scan-summary</c>): what the scan actually found in the world, grouped
/// so an author can see it at a glance rather than as row counts.
/// </summary>
/// <param name="ChestCount">Distinct chest positions. <paramref name="ChestItems"/> counts the slots inside
/// them, so the two differ and both are worth saying — one chest holding nine stacks is 1 and 9.</param>
/// <param name="WoolColors">Every wool colour the world holds, most of it first.</param>
/// <param name="ResourceTypes">Every resource it holds, most of it first.</param>
/// <param name="ChestItems">Item slots inside those chests.</param>
public sealed record ScanSummaryDto(
    [property: JsonPropertyName("wool_colors")] IReadOnlyList<WoolColorCountDto> WoolColors,
    [property: JsonPropertyName("resource_types")] IReadOnlyList<ResourceTypeCountDto> ResourceTypes,
    [property: JsonPropertyName("chest_count")] int ChestCount,
    [property: JsonPropertyName("chest_items")] int ChestItems);

/// <summary>One wool colour the world holds, most of it first.</summary>
/// <param name="Color">The colour's slug, which a wool goal names it by.</param>
/// <param name="Name">The colour as an author reads it.</param>
/// <param name="Hex">The swatch colour the block is.</param>
/// <param name="Count">How many blocks of it the world holds.</param>
public sealed record WoolColorCountDto(string Color, string Name, string Hex, int Count);

/// <summary>One resource the world holds — iron, gold, diamond — most of it first.</summary>
/// <param name="Type">The resource's slug — <c>iron</c>, <c>gold</c>, <c>diamond</c>.</param>
/// <param name="Name">The resource as an author reads it.</param>
/// <param name="Count">How many blocks of it the world holds.</param>
public sealed record ResourceTypeCountDto(string Type, string Name, int Count);
