using PgmStudio.Export.Authors.Composition;
using System.Globalization;
using LinqToDB;
using LinqToDB.Async;
using LinqToDB.Data;
using Microsoft.Extensions.Configuration;
using PgmStudio.Data.Compose;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Import;
using PgmStudio.Migrations;
using PgmStudio.Pgm;
using PgmStudio.Vocabulary;

// Numbers are dot-separated whatever the host's regional settings say — the same pin the API and the client
// hold. This process reads map.xml coordinates and writes them into the database, so a comma-decimal locale
// would ingest the corpus with a different contract than the one that serves it back.
var invariant = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentCulture = invariant;
CultureInfo.DefaultThreadCurrentUICulture = invariant;
CultureInfo.CurrentCulture = invariant;
CultureInfo.CurrentUICulture = invariant;

// Importer: processed map output dirs → MariaDB.
//   dotnet run --project src/PgmStudio.Import [outputRoot]
// The connection string is resolved exactly as the API resolves it (see ResolveConnection), so a
// migration applied here lands on the same database the API reads.

var (connectionString, source) = ResolveConnection();
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine(
        "No database connection. Set it via the PGM_STUDIO_DB environment variable, or (matching the API) " +
        "User Secrets (dotnet user-secrets set \"ConnectionStrings:PgmStudio\" ... --project src/PgmStudio.Api) " +
        "or the ConnectionStrings__PgmStudio environment variable.");
    return 1;
}
var outputRoot = args.FirstOrDefault(a => !a.StartsWith("--")) ?? Environment.GetEnvironmentVariable("PGM_STUDIO_OUTPUT_ROOT");

Console.WriteLine($"Database: {Mask(connectionString)}  (source: {source})");

// Read the schema state before applying so pending migrations can be summarised (MigrateUp itself
// only logs each migration as it runs; the summary line below makes "did nothing" unambiguous).
SchemaState stateBefore;
try
{
    stateBefore = SchemaMigrator.GetSchemaState(connectionString);
    Console.WriteLine($"Ensuring schema (applied version {stateBefore.AppliedVersion}, " +
                      $"{stateBefore.Pending.Count} pending) …");
    SchemaMigrator.MigrateUp(connectionString);
}
catch (Exception error) when (args.Contains("--migrate-only"))
{
    Console.Error.WriteLine($"the migration failed: {error.Message}");
    return 1;
}

// --migrate-only: apply pending migrations and exit (no import) — e.g. to add a new table to a live DB.
if (args.Contains("--migrate-only"))
{
    if (stateBefore.Pending.Count == 0)
        Console.WriteLine($"no pending migrations - schema is up to date at version {stateBefore.AppliedVersion}.");
    else
        Console.WriteLine($"applied {stateBefore.Pending.Count} migration(s): " +
                          $"{SchemaMigrator.FormatVersion(stateBefore.Pending[0])}.." +
                          $"{SchemaMigrator.FormatVersion(stateBefore.Pending[^1])}");
    return 0;
}

await using var db = new PgmDb(PgmDataOptions.ForConnectionString(connectionString));

// --compose-library: compose what the Generator page's board library is missing for the running composer
// version, 500 boards per size band and symmetry (docs/tools/generator.md). The deploy starts it at the lowest
// CPU priority after each release; --per-band, --bands and --symmetries narrow it, for a test or a first look.
if (args.Contains("--compose-library"))
{
    string? Option(string name) => args.FirstOrDefault(arg => arg.StartsWith(name + "="))?[(name.Length + 1)..];
    var perBand = Option("--per-band") is { } stated ? int.Parse(stated, invariant) : ComposedBoardLibrary.PerBand;
    var bands = Option("--bands")?.Split(',') ?? SizeBands.All;
    var symmetries = Option("--symmetries")?.Split(',') ?? LibraryBoard.Symmetries;
    if (bands.Except(SizeBands.All).FirstOrDefault() is { } band)
    { Console.Error.WriteLine($"--bands names '{band}', which is not a size band ({string.Join(", ", SizeBands.All)})."); return 1; }
    if (symmetries.Except(LibraryBoard.Symmetries).FirstOrDefault() is { } symmetry)
    { Console.Error.WriteLine($"--symmetries names '{symmetry}', which the library does not hold ({string.Join(", ", LibraryBoard.Symmetries)})."); return 1; }

    Console.WriteLine($"composing the board library for composer {ComposerVersion.Current}, {perBand} per band and symmetry");
    var composed = await ComposedBoardLibrary.FillAsync(new ComposedBoardStore(db), perBand, bands, symmetries, Console.WriteLine);
    Console.WriteLine($"composed {composed} boards");
    return 0;
}
var artifacts = new MapArtifactStore(db);
var importer = new MapImporter(db, artifacts);

// --refresh-xml: re-derive each existing map's XML entities (regions/filters/teams/wools/…) from the
// current map.xml under the corpus roots, via the editor write path (SaveDocAsync) — preserves the
// world-derived feature rows + artifacts (no world re-scan). Fixes stale regions (D1) cheaply.
if (args.Contains("--refresh-xml"))
{
    string[] corpusRoots = (Environment.GetEnvironmentVariable("PGM_STUDIO_MAPS_ROOTS") ?? "")
        .Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    if (corpusRoots.Length == 0) { Console.Error.WriteLine("--refresh-xml needs PGM_STUDIO_MAPS_ROOTS (semicolon/comma-separated corpus roots)."); return 1; }
    var writer = new MapWriter(db);
    var maps = await db.Maps.OrderBy(m => m.Slug).ToListAsync();
    Console.WriteLine($"Refreshing XML for {maps.Count} map(s) from current map.xml\n");
    int refreshed = 0, skipped = 0, errored = 0, changed = 0;
    foreach (var map in maps)
    {
        var xml = corpusRoots.Select(r => Path.Combine(r, map.Slug, "map.xml")).FirstOrDefault(File.Exists);
        if (xml is null) { skipped++; continue; }
        try
        {
            var before = await db.Regions.CountAsync(r => r.MapId == map.Id);
            var doc = Serializer.ToDict(MapParser.Parse(xml));
            await writer.SaveDocAsync(map.Id, doc);
            var after = await db.Regions.CountAsync(r => r.MapId == map.Id);
            refreshed++;
            if (before != after) { changed++; Console.WriteLine($"  {map.Slug,-24} regions {before} → {after}"); }
        }
        catch (Exception ex) { errored++; Console.WriteLine($"  {map.Slug,-24} FAILED: {ex.GetType().Name}: {ex.Message}"); }
    }
    Console.WriteLine($"\nrefreshed {refreshed} ({changed} with region-count changes), skipped {skipped} (no map.xml), failed {errored}");
    return 0;
}

// --monuments-only: ingest just the F9 monument-candidate gather (monument_candidates.parquet) for maps
// already in the DB — for a re-scan that only added monuments, without a full re-import.
if (args.Contains("--monuments-only"))
{
    if (string.IsNullOrWhiteSpace(outputRoot)) { Console.Error.WriteLine("--monuments-only needs the output root (arg or PGM_STUDIO_OUTPUT_ROOT)."); return 1; }
    var mdirs = Directory.GetDirectories(outputRoot)
        .Where(d => File.Exists(Path.Combine(d, "monument_candidates.parquet")))
        .OrderBy(d => d, StringComparer.Ordinal).ToList();
    Console.WriteLine($"Ingesting monument candidates for {mdirs.Count} map(s) with a monument file …");
    int mok = 0, mskip = 0, mtot = 0;
    foreach (var dir in mdirs)
    {
        var slug = Path.GetFileName(dir)!;
        var map = await db.Maps.FirstOrDefaultAsync(mm => mm.Slug == slug);
        if (map is null) { mskip++; continue; }
        mtot += await importer.ImportMonumentCandidatesAsync(map.Id, dir);
        mok++;
    }
    Console.WriteLine($"monument candidates: {mtot} rows across {mok} map(s); {mskip} dir(s) not in DB (full-import them first)");
    return 0;
}

// --islands-only: replace each map's islands_json artifact from the re-scanned islands.json files (e.g. a
// stair-aware re-detect) and refresh the derived island_sketch_json — without the full re-import, which drops
// the map row and FK-cascades away its human authoring artifacts (intent / decomposition / review / sketch).
// Only islands_json changes between re-scans of the same world, so this is the surgical update. Skips dirs
// not yet in the DB (full-import them first).
if (args.Contains("--islands-only"))
{
    if (string.IsNullOrWhiteSpace(outputRoot)) { Console.Error.WriteLine("--islands-only needs the output root (arg or PGM_STUDIO_OUTPUT_ROOT)."); return 1; }
    var idirs = Directory.GetDirectories(outputRoot)
        .Where(d => File.Exists(Path.Combine(d, "islands.json")))
        .OrderBy(d => d, StringComparer.Ordinal).ToList();
    Console.WriteLine($"Updating islands_json (+ derived island_sketch_json) for {idirs.Count} map dir(s) …");
    int iok = 0, iskip = 0, isketch = 0;
    foreach (var dir in idirs)
    {
        var slug = Path.GetFileName(dir)!;
        var map = await db.Maps.FirstOrDefaultAsync(mm => mm.Slug == slug);
        if (map is null) { iskip++; continue; }

        var data = await File.ReadAllBytesAsync(Path.Combine(dir, "islands.json"));
        await artifacts.SaveAsync(map.Id, ArtifactKind.IslandsJson, data);

        // refresh the derived sketch so island-sketch readers see the new outlines (drop a now-stale one)
        if (IslandSketchArtifact.FromIslandsJson(data) is { } sketch)
        {
            await artifacts.SaveAsync(map.Id, ArtifactKind.IslandSketchJson, sketch);
            isketch++;
        }
        else await artifacts.DeleteAsync(map.Id, ArtifactKind.IslandSketchJson);
        iok++;
    }
    Console.WriteLine($"islands-only: updated {iok} map(s) ({isketch} with a sketch); {iskip} dir(s) not in DB");
    return 0;
}

// --store-island-sketch: store each map's Douglas-Peucker simplified island outlines (+ holes) in the sketch
// layout format, under the island_sketch_json artifact. Derived from the stored islands_json — no re-scan.
if (args.Contains("--store-island-sketch"))
{
    var maps2 = await db.Maps.OrderBy(m => m.Slug).ToListAsync();
    int sok = 0, sskip = 0;
    foreach (var map in maps2)
    {
        var islandsJson = await artifacts.LoadAsync(map.Id, ArtifactKind.IslandsJson);
        if (islandsJson is null) { sskip++; continue; }
        var bytes = IslandSketchArtifact.FromIslandsJson(islandsJson);
        if (bytes is null) { sskip++; continue; }
        await artifacts.SaveAsync(map.Id, ArtifactKind.IslandSketchJson, bytes);
        sok++;
    }
    Console.WriteLine($"island-sketch: stored for {sok} map(s); {sskip} skipped (no islands)");
    return 0;
}

// Known-malformed maps, excluded by design (do NOT relax the schema to accommodate them).
var exclusions = new Dictionary<string, string>
{
    ["kytriak_te"] = "two empty-id teams (violates per-map unique team id)",
};

if (string.IsNullOrWhiteSpace(outputRoot))
{
    Console.Error.WriteLine("No output root: pass it as an argument or set PGM_STUDIO_OUTPUT_ROOT.");
    return 1;
}

var dirs = Directory.GetDirectories(outputRoot)
    .Where(d => File.Exists(Path.Combine(d, "xml_data.json")))
    .Where(d => !exclusions.ContainsKey(Path.GetFileName(d)!))
    .OrderBy(d => d, StringComparer.Ordinal).ToList();
if (exclusions.Count > 0)
    Console.WriteLine("excluded (malformed): " + string.Join(", ", exclusions.Select(e => $"{e.Key} ({e.Value})")));

Console.WriteLine($"Importing {dirs.Count} map(s) from {outputRoot}\n");
int ok = 0, failed = 0;
foreach (var dir in dirs)
{
    var slug = Path.GetFileName(dir)!;
    try
    {
        var c = await importer.ImportDirAsync(slug, dir);
        ok++;
        Console.WriteLine($"  {slug,-22} regions={c.Regions,-4} filters={c.Filters,-4} wools={c.Wools}/{c.Monuments,-5} " +
                          $"spawns={c.Spawns,-3} blocks(w/r/c/s/seg)={c.WoolBlocks}/{c.ResourceBlocks}/{c.ChestItems}/{c.SpawnerBlocks}/{c.Segments} mon_cand={c.MonumentCandidates,-4} artifacts={c.Artifacts}");
    }
    catch (Exception ex) { failed++; Console.WriteLine($"  {slug,-22} FAILED: {ex.GetType().Name}: {ex.Message}"); }
}

// Verification: DB feature-row counts must equal the source parquet row counts.
Console.WriteLine("\nVerifying DB row counts vs source parquet …");
var mismatches = 0;
foreach (var dir in dirs)
{
    var slug = Path.GetFileName(dir)!;
    var map = await db.Maps.FirstOrDefaultAsync(m => m.Slug == slug);
    if (map is null) continue;
    foreach (var (file, dbCount) in new (string, Func<long, Task<int>>)[]
             {
                 ("wools.parquet", id => db.WoolBlocks.CountAsync(x => x.MapId == id)),
                 ("resources.parquet", id => db.ResourceBlocks.CountAsync(x => x.MapId == id)),
                 ("chests.parquet", id => db.ChestItems.CountAsync(x => x.MapId == id)),
                 ("layer_segments.parquet", id => db.Segments.CountAsync(x => x.MapId == id)),
             })
    {
        var path = Path.Combine(dir, file);
        var srcCount = File.Exists(path) ? (await ParquetIo.ReadRowsAsync(path)).Count : 0;
        var got = await dbCount(map.Id);
        if (got != srcCount) { mismatches++; Console.WriteLine($"  MISMATCH {slug}/{file}: db={got} src={srcCount}"); }
    }
}

// Doc round-trip: MapReader(DB) → ToDict must equal the imported xml_data.json (canonical).
Console.WriteLine("Verifying DB round-trip (MapReader → doc == source xml_data.json) …");
var reader = new MapReader(db);
int rtOk = 0, rtBad = 0;
foreach (var dir in dirs)
{
    var slug = Path.GetFileName(dir)!;
    var dbDoc0 = await reader.ReadDocAsync(slug);
    if (dbDoc0 is null) { rtBad++; continue; }
    var dbDoc = JsonTree.Canonical(dbDoc0);
    var srcDoc = JsonTree.Canonical((Dictionary<string, object?>)JsonTree.FromJson(
        System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Path.Combine(dir, "xml_data.json")),
            @"(?<![\w""])(-?Infinity|NaN)(?![\w""])", "null"))!);
    if (JsonTree.DeepEquals(dbDoc, srcDoc)) rtOk++;
    else { rtBad++; Console.WriteLine($"  ROUND-TRIP DRIFT {slug}: [{string.Join(", ", JsonTree.DiffKeys(dbDoc, srcDoc))}]"); }
}
Console.WriteLine($"  round-trip: {rtOk} ok, {rtBad} drift");

Console.WriteLine($"\nimport: {ok} ok, {failed} failed; row-count verification: {(mismatches == 0 ? "all match" : $"{mismatches} mismatch(es)")}; round-trip: {rtBad} drift");
return failed == 0 && mismatches == 0 && rtBad == 0 ? 0 : 1;

static string Mask(string cs) => System.Text.RegularExpressions.Regex.Replace(cs, @"(?i)\b(password|pwd)=[^;]*", "$1=***");

// Resolve the connection string the same way the API does, so a migration applied here lands on the
// database the API reads. Precedence:
//   1. PGM_STUDIO_DB env var — the explicit override, highest precedence.
//   2. ConnectionStrings:PgmStudio from configuration: appsettings next to the binary, then the API
//      project's User Secrets (its UserSecretsId, so `dotnet user-secrets` set for the API is found),
//      then environment variables (the ConnectionStrings__PgmStudio form) which override file config.
// Returns the resolved string (null if nothing resolves) and a human-readable source label.
static (string? ConnectionString, string Source) ResolveConnection()
{
    var overrideEnv = Environment.GetEnvironmentVariable("PGM_STUDIO_DB");
    if (!string.IsNullOrWhiteSpace(overrideEnv))
        return (overrideEnv, "PGM_STUDIO_DB env var (override)");

    // The API project's UserSecretsId (src/PgmStudio.Api/PgmStudio.Api.csproj).
    const string apiUserSecretsId = "4249fc15-7c58-46ac-82a7-128f030a6a0f";
    var config = new ConfigurationBuilder()
        .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: true, reloadOnChange: false)
        .AddUserSecrets(apiUserSecretsId)
        .AddEnvironmentVariables()
        .Build();

    var cs = config.GetConnectionString("PgmStudio");
    if (string.IsNullOrWhiteSpace(cs)) return (null, "");

    // Env vars are applied last (they override file config), so if the env form is set and matches,
    // that is the effective source; otherwise it came from user secrets / appsettings.
    var envForm = Environment.GetEnvironmentVariable("ConnectionStrings__PgmStudio");
    var src = !string.IsNullOrWhiteSpace(envForm) && envForm == cs
        ? "ConnectionStrings__PgmStudio env var"
        : "user secrets / appsettings";
    return (cs, src);
}
