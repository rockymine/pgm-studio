using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FastEndpoints;
using FastEndpoints.Swagger;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using PgmStudio.Api.Access;
using PgmStudio.Api.Endpoints;
using PgmStudio.Api.Http;
using PgmStudio.Data.Access;
using PgmStudio.Data.Features;
using PgmStudio.Data.Map;
using PgmStudio.Import;
using PgmStudio.Data.Schema;
using PgmStudio.Vocabulary;

// Every number this process reads or writes is dot-separated, whatever the host's regional settings say.
// The server has no user-facing text to localise, but it does parse and format numbers on three boundaries
// that must agree with the client byte for byte — query/route values, map.xml attributes and SVG geometry —
// and each of those defaults to the ambient culture. Under a comma-decimal locale that silently reinterprets
// a dot as a group separator, so "0.55" becomes 55: a valid number, a hundred times too large, and correct
// again the moment the same build runs on a dot-decimal machine. The client pins itself the same way, which
// is what makes the two ends one wire format rather than two locale-dependent ones.
var invariant = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentCulture = invariant;
CultureInfo.DefaultThreadCurrentUICulture = invariant;
CultureInfo.CurrentCulture = invariant;
CultureInfo.CurrentUICulture = invariant;

var builder = WebApplication.CreateBuilder(args);

// The host launches the built DLL from an arbitrary working directory (the repo root in dev, often /
// for a service), so the default ContentRoot-relative appsettings probe can miss them. Also load them
// from next to the binary, then re-apply env vars last so env still overrides file config.
builder.Configuration
    .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: true, reloadOnChange: false)
    .AddJsonFile(Path.Combine(AppContext.BaseDirectory, $"appsettings.{builder.Environment.EnvironmentName}.json"), optional: true, reloadOnChange: false)
    .AddEnvironmentVariables();

builder.Services.AddFastEndpoints();

// Which rules stop the work (docs/refusals.md § Which rules stop the work): Rules:Mode=minimal relaxes every rule
// outside MinimalRules, Rules:Levels states a level per rule, and an admin's level, loaded below, wins over both.
PgmStudio.Api.RuleSettings.Configure(builder.Configuration);

// The API describes itself, at /api-docs, from the routes and DTOs rather than from a table anyone keeps by
// hand. Two audiences read it. A person opens the page, expands a route and sends a request without writing a
// client — which is the only way to look at what a route answers short of curl. An agent reads
// /api/openapi/v1.json and gets the paths, the verbs and the shapes it may post, so what the studio accepts
// is discoverable from the studio instead of from prose that nothing verifies.
//
// The XML documentation files carry each endpoint's own <summary> into the document, which is why the
// generated page reads as the endpoint's docstring rather than as a list of paths.
builder.Services.SwaggerDocument(o =>
{
    o.DocumentSettings = doc =>
    {
        doc.DocumentName = "v1";
        doc.Title = "pgm-studio";
        doc.Version = "v1";
        doc.Description =
            "The studio's whole surface, rooted at /api. Every read is open; a write needs someone on the "
            + "studio's whitelist, and answers 401 or 403 where the caller is not (docs/access.md). A refusal answers "
            + "{error, message, findings[]} whichever route raised it — GET /api/rules explains any rule id "
            + "a finding carries, and GET /api/glossary defines every word the rules use. docs/tools/flow.md is the map over the four levels a map is described at.";
    };
    // Every operation names its own area, which is its one tag. PgmStudio.Api.Endpoints.OperationSummaries
    // says how.
    o.AutoTagPathSegmentIndex = 0;
    o.ShortSchemaNames = true;
    // The document is generated with the options the endpoints write with (WireJson), so it cannot list a
    // closed set's words while the wire writes their numbers.
    o.SerializerSettings = WireJson.Configure;
    // A record publishes no `additionalProperties: false`. The studio reads a field it has nowhere to keep as
    // a complaint rather than a refusal, an answer may carry `warnings` beside its record, and a polymorphic
    // leaf is `allOf` its base and its own fields — under each of which a closed object refuses what the
    // studio accepts.
    o.DocumentSettings += doc => doc.SchemaSettings.AlwaysAllowAdditionalObjectProperties = true;
    // A field that takes one of a closed set of words publishes them, rather than crossing as a bare string
    // an agent has to learn by being refused one. PgmStudio.Api.Endpoints.WordSetSchemas says how.
    o.DocumentSettings += doc => doc.SchemaSettings.SchemaProcessors.Add(new WordSetSchemas());
    // A field held as raw JSON, because its type lives where the declaring project cannot reach, publishes
    // that type. PgmStudio.Api.Endpoints.CarriedShapes says how.
    o.DocumentSettings += doc => doc.SchemaSettings.SchemaProcessors.Add(new CarriedShapes());
    // And a field a record computes, which the wire writes like any other, is published read-only.
    // PgmStudio.Api.Endpoints.ComputedFields says how.
    o.DocumentSettings += doc => doc.DocumentProcessors.Add(new ComputedFields());
    // And a field's default, where the code states one, is published as the wire writes it.
    // PgmStudio.Api.Endpoints.StatedDefaults says how.
    o.DocumentSettings += doc => doc.SchemaSettings.SchemaProcessors.Add(new StatedDefaults());
    o.DocumentSettings += doc => doc.SchemaSettings.SchemaProcessors.Add(new BlockNameFields());
    // An operation is named after its route rather than the class serving it, since the name is what a
    // generated client calls the method. PgmStudio.Api.Endpoints.OperationNames says how.
    o.DocumentSettings += doc => doc.OperationProcessors.Add(new OperationNames());
    o.DocumentSettings += doc => doc.OperationProcessors.Add(new OperationSummaries());
    // And a body a tool document sends to a route, which a test has posted, is that operation's example.
    // PgmStudio.Api.Endpoints.DocumentedExamples says how.
    o.DocumentSettings += doc => doc.OperationProcessors.Add(new DocumentedExamples());
    // A write is signed in with a studio token, which is opaque: the studio looks it up rather than reading a
    // claim out of it, so the scheme is a bearer of no stated format and not the JWT the default would name.
    o.EnableJWTBearerAuth = false;
    o.DocumentSettings += doc => doc.AddAuth("token", new NSwag.OpenApiSecurityScheme
    {
        Type = NSwag.OpenApiSecuritySchemeType.Http,
        Scheme = "bearer",
        Description = "A studio token: issued from Tokens in the studio's account menu and sent as "
                      + "`Authorization: Bearer <token>`. It is opaque — a key the studio looks up, not a claim a "
                      + "caller can read — and acts as the person it was issued for, with at most a member's rights. "
                      + "A browser signed in with Discord carries the same rights in its session cookie. Every read "
                      + "is open; a write needs one or the other (docs/access.md).",
    });
    // One key rides on every success that has one, written by middleware rather than by any record — so the
    // document says so once, here. PgmStudio.Api.Endpoints.ComplaintChannel says how.
    o.DocumentSettings += doc => doc.OperationProcessors.Add(new ComplaintChannel());
    // A route that answers a picture says how to ask for one, beside the media type that says it can.
    // PgmStudio.Api.Endpoints.PngQuery says how.
    o.DocumentSettings += doc => doc.OperationProcessors.Add(new PngQuery());
    // And a route that answers the same reading as characters says so the same way.
    // PgmStudio.Api.Endpoints.TextQuery says how.
    o.DocumentSettings += doc => doc.OperationProcessors.Add(new TextQuery());
    // And a route that reads a word off the request rather than binding it says which words, and what each
    // takes. PgmStudio.Api.Endpoints.QueryWords says how.
    o.DocumentSettings += doc => doc.OperationProcessors.Add(new QueryWords());
    // One description per area, naming the document that covers it.
    o.TagDescriptions = tags =>
    {
        tags[nameof(Area.Maps)] = "The map list and one map as a whole: its document, history, views, places and state.";
        tags[nameof(Area.Sketch)] = "Drawing a map's ground: layers, groups, shapes, props, themes and play pieces. docs/tools/sketch.md.";
        tags[nameof(Area.Configure)] = "Importing and scanning a world, and stating its regions, teams, spawns and objectives. docs/tools/configure.md.";
        tags[nameof(Area.World)] = "Reading a built world back: pictures, columns, walks and the build record. docs/world-scan/read-backs.md.";
        tags[nameof(Area.Generator)] = "Composing boards and the plans they are drawn from. docs/tools/generator.md.";
        tags[nameof(Area.Shapes)] = "The shape vocabulary a composed board is built from. docs/tools/shapes.md.";
        tags[nameof(Area.Library)] = "The shared libraries: themes, styles, house parts, props and the terrain words. docs/tools/library.md.";
        tags[nameof(Area.Notes)] = "Notes an author leaves on a map, and handing them to an agent.";
        tags[nameof(Area.Access)] = "Who may write: signing in, the whitelist and tokens. docs/access.md.";
        tags[nameof(Area.Rules)] = "Every rule a finding can cite, its level, and the criteria. docs/refusals.md.";
        tags[nameof(Area.Studio)] = "What the studio says about itself: health, the glossary, the objective words and the Python kit.";
    };
});

// Data access: one DataOptions (singleton) + a scoped PgmDb/readers per request. The connection string
// is a secret — it comes from User Secrets in dev (dotnet user-secrets) or the ConnectionStrings__PgmStudio
// / PGM_STUDIO_DB env var in prod; never committed.
var connectionString = builder.Configuration.GetConnectionString("PgmStudio")
    ?? Environment.GetEnvironmentVariable("PGM_STUDIO_DB")
    ?? throw new InvalidOperationException(
        "No database connection. Set it via User Secrets (dotnet user-secrets set \"ConnectionStrings:PgmStudio\" ...) " +
        "in development, or the ConnectionStrings__PgmStudio / PGM_STUDIO_DB environment variable in production.");
// Schema-drift guard: refuse to serve against a database behind the migrations this build needs,
// so requests fail loudly at startup with the fix instead of throwing "Unknown column" mid-request.
// The database lifecycle stays explicit — this never auto-applies migrations.
PgmStudio.Migrations.SchemaMigrator.AssertUpToDate(connectionString);

builder.Services.AddSingleton(PgmDataOptions.ForConnectionString(connectionString));
builder.Services.AddScoped<PgmDb>();
builder.Services.AddScoped<MapRepository>();
builder.Services.AddScoped<MapArtifactStore>();
builder.Services.AddScoped<MapChangeLog>();
builder.Services.AddScoped<MapNoteStore>();
builder.Services.AddSingleton<PgmStudio.Api.Services.NotePictures>();
PgmStudio.Api.Services.Drawings.Configure(builder.Configuration);
// The agent the author hands notes to: a Claude Code Routine fired through its API trigger (docs/tools/sketch.md).
builder.Services.AddSingleton<PgmStudio.Api.Services.AgentHandoff>();
builder.Services.AddHttpClient(PgmStudio.Api.Services.AgentHandoff.ClientName, c => c.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddHostedService<PgmStudio.Api.Services.NotePictureSweep>();
builder.Services.AddScoped<PgmStudio.Data.Compose.ComposedBoardStore>();
builder.Services.AddScoped<PgmStudio.Data.Theme.ThemeStore>();
builder.Services.AddScoped<PgmStudio.Api.Services.ThemeLibrary>();
builder.Services.AddScoped<PgmStudio.Data.Theme.RoomStyleStore>();
builder.Services.AddScoped<PgmStudio.Data.Theme.HousePartStore>();
builder.Services.AddScoped<PgmStudio.Api.Services.RoomStyleLibrary>();
builder.Services.AddScoped<PgmStudio.Api.Services.HousePartLibrary>();
builder.Services.AddScoped<PgmStudio.Data.Theme.PropStyleStore>();
builder.Services.AddScoped<PgmStudio.Data.Theme.LoadoutStore>();
builder.Services.AddScoped<PgmStudio.Data.Theme.SeedKeyStore>();
builder.Services.AddScoped<PgmStudio.Api.Services.LibrarySeed>();
builder.Services.AddScoped<PgmStudio.Api.Services.PropStyleLibrary>();
builder.Services.AddScoped<PgmStudio.Api.Services.LibraryCardSource>();
builder.Services.AddHostedService<PgmStudio.Api.Services.LibraryCardDrawing>();
builder.Services.AddScoped<PgmStudio.Api.Services.LibraryNames>();
builder.Services.AddScoped<MapReader>();
builder.Services.AddScoped<MapWriter>();
builder.Services.AddScoped<WorldFeatureWriter>();
builder.Services.AddScoped<PgmStudio.Api.Services.FeatureData>();
builder.Services.AddScoped<PgmStudio.Api.Services.MapReport>();

// Who may write (docs/access.md). An open studio signs every request in as the local admin; an invited one
// reads a session cookie or a bearer token, and a request with neither may read and nothing else. The mode is
// read from the built configuration, per request, so a host that layers its settings on at build time is the
// one that decides.
// Which policy a route takes is AccessRules' decision, applied to every endpoint by the configurator below.
builder.Services.AddSingleton(services => AccessOptions.From(services.GetRequiredService<IConfiguration>()));
builder.Services.AddScoped<StudioUserStore>();
builder.Services.AddScoped<PgmStudio.Data.Access.RuleLevelStore>();
builder.Services.AddScoped<StudioTokenStore>();
builder.Services.AddScoped<Callers>();
builder.Services.AddAuthentication(AccessOptions.Scheme)
    .AddPolicyScheme(AccessOptions.Scheme, null, scheme => scheme.ForwardDefaultSelector = http =>
        http.RequestServices.GetRequiredService<AccessOptions>().IsOpen ? OpenAccessHandler.SchemeName
        : TokenAccessHandler.Carries(http.Request) ? TokenAccessHandler.SchemeName
        : CookieAuthenticationDefaults.AuthenticationScheme)
    .AddScheme<AuthenticationSchemeOptions, OpenAccessHandler>(OpenAccessHandler.SchemeName, null)
    .AddScheme<AuthenticationSchemeOptions, TokenAccessHandler>(TokenAccessHandler.SchemeName, null)
    .AddCookie(cookie =>
    {
        cookie.Cookie.Name = "pgm-studio.session";
        cookie.Cookie.HttpOnly = true;
        cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        cookie.Cookie.SameSite = SameSiteMode.Lax;
        cookie.ExpireTimeSpan = TimeSpan.FromDays(30);
        cookie.SlidingExpiration = true;
    })
    .AddDiscordSignIn();
builder.Services.AddAuthorization(AccessPolicies.Add);
builder.Services.AddScoped<IAuthorizationHandler, AccessHandler>();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, AccessRefusals>();

// Mojang username/uuid resolution for the Overview authors UI (typed HttpClient).
builder.Services.AddHttpClient<PgmStudio.Api.Services.MojangClient>(c =>
{
    c.Timeout = TimeSpan.FromSeconds(5);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("pgm-studio/1.0");
});
// The game's own block sprites, for render/eye: read from a jar the operator names, or downloaded once from
// Mojang when the operator has accepted its EULA (docs/world-scan/read-backs.md).
builder.Services.AddSingleton<PgmStudio.Api.Services.BlockTextureStore>();
builder.Services.AddHttpClient(PgmStudio.Api.Services.BlockTextureStore.ClientName, c =>
{
    c.Timeout = TimeSpan.FromMinutes(2);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("pgm-studio/1.0");
});
// What actually resolves a person: the name's own shape and what is already known come first, so the same
// few people an author types are asked of Mojang once rather than on every intent write.
builder.Services.AddScoped<PlayerNameStore>();
builder.Services.AddSingleton<PgmStudio.Api.Services.PlayerMisses>();
// The queue in front of every route that is seconds of work (docs/access.md, "What the studio builds at
// once"), sized from `Builds` in the configuration.
builder.Services.AddSingleton(services => PgmStudio.Api.Services.BuildQueueOptions.From(
    services.GetRequiredService<IConfiguration>()));
builder.Services.AddSingleton<PgmStudio.Api.Services.BuildQueue>();
builder.Services.AddScoped<PgmStudio.Api.Services.PlayerLookup>();

// Import-from-url (docs/tools/configure.md, the Import phase): a hardcoded SSRF allowlist + a dedicated
// imports root (kept out of the curated corpus) + bounded extraction.
var importRoot = builder.Configuration["Import:Root"] ?? Path.Combine(Path.GetTempPath(), "pgm-studio-imports");
var importHosts = builder.Configuration.GetSection("Import:AllowedHosts").Get<string[]>()
    ?? PgmStudio.Api.Services.ImportPolicy.DefaultAllowedHosts;
builder.Services.AddSingleton(new PgmStudio.Api.Services.ImportPolicy { AllowedHosts = importHosts, Root = importRoot });
// Dedicated client for the import fetch — NO auto-redirect (a redirect could bounce past the allowlist).
builder.Services.AddHttpClient("import", c => c.Timeout = TimeSpan.FromSeconds(120))
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });

// Corpus roots used to locate a map's Minecraft world (<root>/<slug>/region) for the world scan; the
// imports root is searched too so scan-world finds imported worlds.
var mapsRoots = (builder.Configuration.GetSection("MapsRoots").Get<string[]>() ?? [])
    .Append(importRoot).ToArray();
builder.Services.AddSingleton(new PgmStudio.Api.Services.MapsRoots(mapsRoots));

var app = builder.Build();

// Read the access mode once at startup, so a misspelt one stops the host here rather than at its first request.
app.Logger.LogInformation("access mode: {Mode}", app.Services.GetRequiredService<AccessOptions>().Mode);

// Serve the hosted Blazor WebAssembly client.
app.UseBlazorFrameworkFiles();
// Blazor's import map points our wwwroot JS modules at fingerprinted names (e.g.
// studio-canvas.<hash>.js), but UseStaticFiles only serves the real names. Rewrite a fingerprinted
// /js/... request back to its real file so the modules resolve (the framework files are served
// separately by UseBlazorFrameworkFiles).
app.Use(async (ctx, next) =>
{
    var p = ctx.Request.Path.Value;
    if (p is not null && p.StartsWith("/js/"))
    {
        var m = System.Text.RegularExpressions.Regex.Match(p, @"^(.*)\.[0-9a-z]{8,}(\.js)$");
        if (m.Success) ctx.Request.Path = m.Groups[1].Value + m.Groups[2].Value;
    }
    await next();
});
// The hand-written CSS and JS keep their names across deploys, and modules import each other by name, so a
// browser must revalidate them rather than guess how long a copy stays good. index.html likewise.
var staticFileOptions = new StaticFileOptions
{
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "no-cache"
};
app.UseStaticFiles(staticFileOptions);

// Nothing leaves /api as a stack trace. Every gate in the studio answers in one shape
// (docs/refusals.md), and a document that will not parse is supposed to arrive as a finding — but that
// holds only for the faults an endpoint thought to catch, and each of them names `JsonException` alone.
// Anything else escaped as a raw .NET or MySQL error: nine endpoints answered one to an empty body, one
// of them returning the database's own "Column 'name' cannot be null" to the caller.
//
// So the envelope is guaranteed here rather than asked of 159 endpoint classes. A JsonException is the
// document's fault and answers 400 in the canonical shape; anything else is the studio's own and stays a
// 500, because dressing a bug as a bad request sends an author hunting a mistake they did not make. The
// trace is logged, never sent. An endpoint that catches its own fault still answers first — this only
// sees what got past one.
app.Use(async (ctx, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex) when (ctx.Request.Path.StartsWithSegments("/api") && !ctx.Response.HasStarted)
    {
        // A caller that hung up is not a fault: there is nothing to report and nobody to answer. Reported as
        // one it would be a stack trace per abandoned request — and the sketch tool abandons one on every
        // edit that outruns its autosave — burying the faults this envelope exists for.
        if (PgmStudio.Api.Http.ClientDisconnect.Explains(ctx, ex))
        {
            ctx.RequestServices.GetRequiredService<ILoggerFactory>()
               .CreateLogger("PgmStudio.Api.Unhandled")
               .LogDebug("{Method} {Path} was abandoned by its caller", ctx.Request.Method, ctx.Request.Path);
            return;
        }

        if (ex is PgmStudio.Api.Access.RequestRefused refused)
        {
            await PgmStudio.Api.Endpoints.Refusals.WriteAsync(ctx, refused.Status, refused.Error, [refused.Finding],
                ctx.RequestAborted);
            return;
        }

        var document = ex is JsonException;
        if (!document)
            ctx.RequestServices.GetRequiredService<ILoggerFactory>()
               .CreateLogger("PgmStudio.Api.Unhandled")
               .LogError(ex, "unhandled at {Method} {Path}", ctx.Request.Method, ctx.Request.Path);

        await PgmStudio.Api.Endpoints.Refusals.WriteAsync(
            ctx,
            document ? 400 : 500,
            document ? "unreadable document" : "unhandled fault",
            [document
                ? JsonFaults.Said(RequestRules.Unreadable, ex)
                : new Finding(PgmStudio.Vocabulary.RequestRules.Unhandled, "the studio failed to answer the request")],
            ctx.RequestAborted);
    }
});

// And the mirror of that guarantee on the two severities that do not stop the work: a complaint or a decline
// an endpoint's gate produced rides on whatever success the endpoint answers, put there here rather than left
// to each endpoint to remember. A dropped one fails nothing, so nothing but this can catch it
// (docs/refusals.md, "What a success carries").
app.Use(PgmStudio.Api.Endpoints.Complaints.CarryAsync);

app.UseAuthentication();
app.Use(PgmStudio.Api.Access.Callers.HideAgentMapsAsync);
app.UseAuthorization();
app.Use(PgmStudio.Api.Access.Callers.StampWritesAsync);
app.Use(PgmStudio.Api.Services.BuildQueue.QueueAsync);

// All API endpoints live under /api.
app.UseFastEndpoints(c =>
{
    c.Endpoints.RoutePrefix = "api";
    WireJson.Configure(c.Serializer.Options);
    // A discriminated union declares nothing above its discriminator: every field a material body carries
    // belongs to the leaf its `kind` names, so TerrainMaterial has no property of its own and the generator
    // reads that as an empty request. The schema it renders is complete either way — the `kind` mapping over
    // all fourteen leaves — so refusing the declaration would drop the one route whose body IS the union.
    c.Endpoints.AllowEmptyRequestDtos = true;
    c.Endpoints.Configurator = ep =>
    {
        // A field the DTO declares non-nullable and the body did not carry is refused by name before any
        // handler reads it — see RequiredFields for why the annotation alone does not hold.
        ep.PreProcessor<PgmStudio.Api.Endpoints.RequiredFields>(Order.Before);
        // Who may call the route: read open, write by policy — decided from the route, not by the endpoint.
        AccessRules.Apply(ep);
        // And whether it waits its turn in the build queue, which the route's class says.
        PgmStudio.Api.Services.BuildQueue.Apply(ep);
        // And the two answers every route can give whatever else it does, so the document says so once
        // rather than leaving each endpoint to remember: a document that will not read is 400 and the
        // studio's own fault is 500, both in the envelope the middleware above guarantees.
        ep.Description(b => b
            .Produces<PgmStudio.Contracts.RefusalDto>(400, "application/json")
            .Produces<PgmStudio.Contracts.RefusalDto>(500, "application/json"));
    };
    // Query/route/form values bind through the ambient culture unless told otherwise; this makes the
    // wire boundary itself invariant rather than leaning on the process-wide pin above.
    c.Binding.UseInvariantNumbers();
    // A binder that refuses is a gate like any other, and answers the one envelope docs/refusals.md
    // describes: RQ1 per field, named, so a caller parses a binding failure with the same reader it
    // already has for a gate's. The binder's own {statusCode, message, errors} shape is the one thing on
    // the surface a caller would need a second parser for.
    c.Errors.UseRefusalEnvelope();
});

// The generated document and the page over it. Both are served from the app's own assets — nothing is
// fetched at view time — and they are registered before the SPA fallback so it does not claim them.
app.UseSwaggerGen(
    c => c.Path = "/api/openapi/{documentName}.json",
    c =>
    {
        c.Path = "/api-docs";
        c.DocumentPath = "/api/openapi/v1.json";
        c.DocExpansion = "list";
    });

// A request under /api that no route takes is refused like any other, rather than answered with the page below.
PgmStudio.Api.Endpoints.UnroutedRequest.Map(app);

// SPA fallback: anything not matched by an API route or a static file serves the Blazor host page.
app.MapFallbackToFile("index.html", staticFileOptions);

// The library's seed folder. Every row it states is the folder's and is rewritten to it here, keeping the id
// everything binding it depends on, and a row whose entry has left is retired — deleted, or handed to the author
// still binding it. A failure here is reported and never fatal: an empty library is a usable studio, and refusing
// to serve over one would be worse than opening on it.
await using (var seeding = app.Services.CreateAsyncScope())
{
    try
    {
        var tally = await seeding.ServiceProvider.GetRequiredService<PgmStudio.Api.Services.LibrarySeed>().SeedAsync();
        app.Logger.LogInformation(
            "library seeded: {Patterns} pattern(s), {Parts} part(s), {Houses} house(s), {Themes} theme(s), "
            + "{Recipes} recipe(s) and {Loadouts} loadout(s) added; {Retired} row(s) retired and {Released} handed "
            + "to their authors",
            tally.PatternsAdded, tally.PartsAdded, tally.HousesAdded, tally.ThemesAdded, tally.RecipesAdded,
            tally.LoadoutsAdded,
            tally.Retired, tally.Released);
    }
    catch (Exception fault)
    {
        app.Logger.LogWarning(fault, "the library could not be seeded; it opens on whatever is stored");
    }
}

// The levels admins have set on rules. A failure is reported and never fatal: the configuration's levels hold.
await using (var levels = app.Services.CreateAsyncScope())
{
    try
    {
        RulePolicy.Store(
            await levels.ServiceProvider.GetRequiredService<PgmStudio.Data.Access.RuleLevelStore>().AllAsync());
    }
    catch (Exception fault)
    {
        app.Logger.LogWarning(fault, "the rule levels could not be read; the configuration's levels hold");
    }
}

app.Run();

public partial class Program; // exposed for WebApplicationFactory in tests
