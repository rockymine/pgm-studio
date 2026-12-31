#:project ../src/PgmStudio.Api/PgmStudio.Api.csproj
// A file-based app turns reflection-based JSON off by default, and the theme materials are a polymorphic
// tagged union serialized that way — without this every material comes back as "reflection is disabled".
#:property JsonSerializerIsReflectionEnabledByDefault=true
// seed-library: put the seed folder (src/PgmStudio.Build/Library) into a database — the patterns, themes,
// house forms and house paints, the boulders and the copied trees — without starting the studio.
//
//   dotnet run tools/seed-library.cs [connection string]
//
// Falls back to PGM_STUDIO_DB, then to the local dev database. Safe on an empty database and on a full one:
// a row holding a seeded entry is rewritten in place, so a second run changes nothing, and a row whose entry
// has left the folder is deleted, or handed to the author still binding it.
using PgmStudio.Api.Services;
using PgmStudio.Data;
using PgmStudio.Data.Schema;
using PgmStudio.Data.Theme;
using PgmStudio.Migrations;

var connection = args.FirstOrDefault(arg => !arg.StartsWith("--"))
    ?? Environment.GetEnvironmentVariable("PGM_STUDIO_DB")
    ?? "Server=localhost;Database=pgm_studio;User ID=pgm;Password=pgm_dev_pw;";

// The library's tables have to exist before anything can be put in them, and a database that is already
// current costs one query to find out.
var state = SchemaMigrator.GetSchemaState(connection);
if (state.Pending.Count > 0)
{
    Console.WriteLine($"applying {state.Pending.Count} pending migration(s) …");
    SchemaMigrator.MigrateUp(connection);
}

await using var db = new PgmDb(PgmDataOptions.ForConnectionString(connection));
var styles = new ThemeStore(db);
var pieces = new RecipeStore(db);

var seed = new LibrarySeed(styles, new HouseStore(db), pieces, new LoadoutStore(db), new KitStore(db), new SeedKeyStore(db));
var tally = await seed.SeedAsync();

Console.WriteLine($"\npatterns   {tally.PatternsAdded} added, {tally.PatternsUpdated} updated");
Console.WriteLine($"forms      {tally.HouseStylesAdded} added, {tally.HouseStylesUpdated} updated");
Console.WriteLine($"paints     {tally.HousePaintsAdded} added, {tally.HousePaintsUpdated} updated");
Console.WriteLine($"themes     {tally.ThemesAdded} added, {tally.ThemesUpdated} updated");
Console.WriteLine($"recipes    {tally.RecipesAdded} added, {tally.RecipesUpdated} updated");
Console.WriteLine($"loadouts   {tally.LoadoutsAdded} added, {tally.LoadoutsUpdated} updated");
Console.WriteLine($"kits       {tally.KitsAdded} added, {tally.KitsUpdated} updated");
Console.WriteLine($"retired    {tally.Retired} deleted");
