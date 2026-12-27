using LinqToDB;
using LinqToDB.Async;
using PgmStudio.Data.Schema;
using PgmStudio.Pgm;

namespace PgmStudio.Import;

using Dict = Dictionary<string, object?>;
using PgmStudio.Geom;

/// <summary>
/// Reconstructs a <see cref="MapXml"/> from the relational hybrid rows — the inverse of
/// <c>PgmStudio.Import.MapImporter</c>. Polymorphic region/filter shapes are rebuilt through the
/// validated <see cref="Deserializer"/> decoders; everything else is mapped directly.
/// </summary>
public sealed class MapReader(PgmDb db)
{
    public async Task<MapXml?> ReadAsync(string slug, CancellationToken ct = default)
    {
        var map = await db.Maps.FirstOrDefaultAsync(m => m.Slug == slug, ct);
        return map is null ? null : await ReadAsync(map, ct);
    }

    /// <summary>
    /// Build the full map document (xml_data.json shape). Wools are built directly from the grouped
    /// wool+monument rows (not via the flat <see cref="MapXml"/>, which can't represent a wool with
    /// no monuments or wool-level fields) so editor states round-trip faithfully.
    /// </summary>
    public async Task<Dict?> ReadDocAsync(string slug, CancellationToken ct = default)
    {
        var map = await db.Maps.FirstOrDefaultAsync(m => m.Slug == slug, ct);
        return map is null ? null : await ReadDocAsync(map, ct);
    }

    public async Task<Dict> ReadDocAsync(MapRow map, CancellationToken ct = default)
    {
        var doc = Serializer.ToDict(await ReadAsync(map, ct));
        doc["wools"] = await GroupedWoolsAsync(map.Id, ct);
        return doc;
    }

    private async Task<List<object?>> GroupedWoolsAsync(long mapId, CancellationToken ct)
    {
        var outp = new List<object?>();
        foreach (var w in await db.Wools.Where(x => x.MapId == mapId).OrderBy(x => x.Id).ToListAsync(ct))
        {
            var group = new Dict
            {
                ["id"] = w.WoolKey, ["color"] = w.Color,
                ["location"] = w.LocationJson is { } lj ? JsonTree.FromJson(lj) : null,
                ["wool_room_region"] = w.WoolRoomRegionKey,
                ["monuments"] = new List<object?>(),
            };
            if (w.Team is { } t) group["team"] = t;
            foreach (var mon in await db.Monuments.Where(x => x.WoolId == w.Id).OrderBy(x => x.Id).ToListAsync(ct))
                ((List<object?>)group["monuments"]!).Add(new Dict
                {
                    ["id"] = mon.MonumentKey, ["team"] = mon.Team,
                    ["location"] = mon.LocationJson is { } ml ? JsonTree.FromJson(ml) : null,
                    ["monument_region"] = mon.MonumentRegionKey,
                });
            outp.Add(group);
        }
        return outp;
    }

    public async Task<MapXml> ReadAsync(MapRow map, CancellationToken ct = default)
    {
        var id = map.Id;
        var m = new MapXml
        {
            Name = map.Name,
            Version = map.Version ?? "",
            // The column holds the author's <gamemode> label(s), space-joined (no id contains a space —
            // PGM's own ids are single tokens), which most maps don't declare — an absent one stays absent
            // rather than becoming an invented "ctw". MapXml.Gamemodes is the truth.
            DeclaredGamemode = (map.Gamemode ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList(),
            Objective = map.Objective ?? "",
            MaxBuildHeight = map.MaxBuildHeight is { } h ? (int)h : null,
        };

        m.Authors = (await db.Authors.Where(a => a.MapId == id).OrderBy(a => a.Id).ToListAsync(ct))
            .Select(a => new Author { Uuid = a.Uuid, Role = a.Role, Contribution = a.Contribution ?? "", Name = a.Name ?? "" }).ToList();

        m.Teams = (await db.Teams.Where(t => t.MapId == id).OrderBy(t => t.Id).ToListAsync(ct))
            .Select(t => new Team { Id = t.TeamKey, Color = t.Color, MaxPlayers = t.MaxPlayers, MinPlayers = t.MinPlayers, Name = t.Name, DyeColor = t.DyeColor }).ToList();

        foreach (var kit in await db.Kits.Where(k => k.MapId == id).OrderBy(k => k.Id).ToListAsync(ct))
        {
            var items = await db.KitItems.Where(i => i.KitId == kit.Id).OrderBy(i => i.Id).ToListAsync(ct);
            var armor = await db.KitArmor.Where(a => a.KitId == kit.Id).OrderBy(a => a.Id).ToListAsync(ct);
            m.Kits.Add(new Kit
            {
                Id = kit.KitKey,
                Force = kit.Force ?? false,
                Clear = kit.Clear ?? false,
                MaxHealth = kit.MaxHealth,
                CarriedAttributes = Carried(kit.CarriedJson).Attributes,
                CarriedElements = Carried(kit.CarriedJson).Elements,
                Items = items.Select(i => new KitItem { Slot = i.Slot, Item = ItemSpec(i.SpecJson) }).ToList(),
                Armor = armor.Select(a => new KitArmor { SlotName = a.SlotName, Item = ItemSpec(a.SpecJson) }).ToList(),
                Effects = ListOfDicts(kit.EffectsJson).Select(e => new PotionEffect { Type = Str(e, "type"), Duration = Str(e, "duration"), Amplifier = Int(e, "amplifier") }).ToList(),
            });
        }

        foreach (var r in await db.Regions.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
            m.Regions[r.RegionKey] = Deserializer.RegionFromDict(RegionDict(r));
        // Storage persists only primitive bounds; recompute the derived compound/transform bounds_2d.
        RegionBoundsDeriver.Derive(m.Regions);

        foreach (var f in await db.Filters.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
            m.Filters[f.FilterKey] = Deserializer.FilterFromDict(FilterDict(f));

        foreach (var w in await db.Wools.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
        {
            var loc = Xyz(w.LocationJson);
            foreach (var mon in await db.Monuments.Where(x => x.WoolId == w.Id).OrderBy(x => x.Id).ToListAsync(ct))
                m.Wools.Add(new Wool
                {
                    Team = mon.Team, Color = w.Color, Location = loc, Monument = Xyz(mon.LocationJson),
                    MonumentRegionId = mon.MonumentRegionKey, WoolRoomRegion = w.WoolRoomRegionKey,
                });
        }

        foreach (var md in await db.Modes.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
            m.Modes.Add(new ObjectiveMode
            {
                Id = md.ModeKey, Name = md.Name ?? "", After = md.After, Material = md.Material ?? "",
                ShowBefore = md.ShowBefore ?? "", FilterId = md.FilterKey ?? "", ActionId = md.ActionKey ?? "",
            });

        foreach (var d in await db.Destroyables.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
            m.Destroyables.Add(new Destroyable
            {
                Id = d.DestroyableKey, Name = d.Name, Owner = d.Owner, RegionId = d.RegionKey ?? "",
                Materials = d.Materials, Completion = d.Completion, Show = d.Show,
                ModeChanges = d.ModeChanges, Modes = ModeKeys(d.ModesJson),
            });

        foreach (var c in await db.Cores.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
            m.Cores.Add(new Core
            {
                Id = c.CoreKey, Name = c.Name ?? "", Owner = c.Owner, RegionId = c.RegionKey ?? "",
                Material = c.Material ?? "", Leak = c.Leak,
                ModeChanges = c.ModeChanges, Modes = ModeKeys(c.ModesJson),
            });

        foreach (var p in await db.ControlPoints.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
            m.ControlPoints.Add(new ControlPoint
            {
                Id = p.ControlPointKey, Name = p.Name ?? "",
                Element = p.Element == "king" ? ControlPointElement.King : ControlPointElement.ControlPoints,
                CaptureRegionId = p.CaptureRegionKey ?? "",
                ProgressRegionId = p.ProgressRegionKey ?? "",
                OwnerRegionId = p.OwnerRegionKey ?? "",
                VisualMaterialsFilterId = p.VisualMaterialsKey ?? "",
                InitialOwner = p.InitialOwner ?? "",
                CaptureTime = p.CaptureTime ?? "",
                CaptureRule = p.CaptureRule ?? "",
                CaptureFilterId = p.CaptureFilterKey ?? "",
                PlayerFilterId = p.PlayerFilterKey ?? "",
                Incremental = p.Incremental, Recovery = p.Recovery, Decay = p.Decay,
                OwnedDecay = p.OwnedDecay, Contested = p.Contested,
                TimeMultiplier = p.TimeMultiplier, NeutralState = p.NeutralState, Permanent = p.Permanent,
                Points = p.Points, OwnerPoints = p.OwnerPoints, PointsGrowth = p.PointsGrowth,
                ShowProgress = p.ShowProgress, Required = p.Required, Show = p.Show,
            });

        foreach (var row in await db.FlagPosts.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
            m.FlagPosts.Add(Deserializer.DecodeFlagPost((Dict)JsonTree.FromJson(row.SpecJson)!));
        foreach (var row in await db.Flags.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
            m.Flags.Add(Deserializer.DecodeFlag((Dict)JsonTree.FromJson(row.SpecJson)!));
        foreach (var row in await db.FlagNets.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
            m.FlagNets.Add(Deserializer.DecodeFlagNet((Dict)JsonTree.FromJson(row.SpecJson)!));
        foreach (var row in await db.Portals.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
            m.Portals.Add(Deserializer.DecodePortal((Dict)JsonTree.FromJson(row.SpecJson)!));
        if (await db.Damage.Where(x => x.MapId == id).FirstOrDefaultAsync(ct) is { } damageRow)
            m.Damage = Deserializer.DecodeDamage((Dict)JsonTree.FromJson(damageRow.SpecJson)!);
        if (await db.MatchRules.Where(x => x.MapId == id).FirstOrDefaultAsync(ct) is { } rulesRow)
            Deserializer.DecodeMatchRules((Dict)JsonTree.FromJson(rulesRow.SpecJson)!, m);

        foreach (var shop in await db.Shops.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
            m.Shops.Add(Deserializer.DecodeShop(new Dict
            {
                ["id"] = shop.ShopKey, ["name"] = shop.Name ?? "",
                ["categories"] = JsonTree.FromJson(shop.CategoriesJson),
            }));

        foreach (var keeper in await db.Shopkeepers.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
            m.Shopkeepers.Add(new Shopkeeper
            {
                ShopId = keeper.ShopKey, Name = keeper.Name ?? "", Mob = keeper.Mob ?? "",
                Location = keeper.LocationJson is { } at ? Xyz(at) : null,
                RegionId = keeper.RegionKey ?? "", Yaw = keeper.Yaw,
            });

        if (await db.Scores.Where(x => x.MapId == id).FirstOrDefaultAsync(ct) is { } sc)
            m.Score = new ScoreConfig
            {
                Initial = sc.Initial, Limit = sc.Limit, EnforceLimit = sc.EnforceLimit,
                Kills = sc.Kills, Deaths = sc.Deaths, Mercy = sc.Mercy, MercyMin = sc.MercyMin,
                Display = sc.Display ?? "", ScoreboardFilterId = sc.ScoreboardFilterKey ?? "", King = sc.King,
                Boxes = [.. (await db.ScoreBoxes.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
                    .Select(row => Deserializer.DecodeScoreBox((Dict)JsonTree.FromJson(row.SpecJson)!))],
            };

        foreach (var s in await db.Spawns.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
        {
            var spawn = new Spawn
            {
                Spread = s.Spread, Safe = s.Safe,
                Team = s.Team, Kit = s.Kit ?? "",
                Regions = ListOfDicts(s.RegionsJson)
                    .Select(place => new SpawnRegion { Region = ResolveRegion(m, Str(place, "region")), Yaw = Dbl(place, "yaw") }).ToList(),
            };
            if (s.IsObserver) m.ObserverSpawn = spawn; else m.Spawns.Add(spawn);
        }

        foreach (var sp in await db.MapSpawners.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
            m.Spawners.Add(new Spawner
            {
                SpawnRegion = sp.SpawnRegionKey ?? "", PlayerRegion = sp.PlayerRegionKey ?? "",
                Delay = sp.Delay ?? "", MaxEntities = sp.MaxEntities,
                Items = ListOfDicts(sp.ItemsJson).Select(i => new SpawnerItem { Material = Str(i, "material"), Damage = Int(i, "damage"), Amount = Int(i, "amount", 1) }).ToList(),
            });

        foreach (var r in await db.Renewables.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
            m.Renewables.Add(new Renewable { RegionId = r.RegionKey ?? "", Rate = r.Rate ?? 1.0, RenewFilter = r.RenewFilter ?? "", ReplaceFilter = r.ReplaceFilter ?? "", Grow = r.Grow ?? false });

        foreach (var r in await db.BlockDropRules.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
            m.BlockDropRules.Add(new BlockDropRule
            {
                RegionId = r.RegionKey ?? "", FilterId = r.FilterKey ?? "", Replacement = r.Replacement ?? "", WrongTool = r.WrongTool ?? false,
                Items = ListOfDicts(r.ItemsJson).Select(i => new BlockDropItem { Material = Str(i, "material"), Damage = Int(i, "damage"), Amount = Int(i, "amount", 1), Chance = Dbl(i, "chance", 1.0) }).ToList(),
            });

        foreach (var ar in await db.ApplyRules.Where(x => x.MapId == id).OrderBy(x => x.Id).ToListAsync(ct))
        {
            var ev = ar.EventsJson is null ? new Dict() : (Dict)JsonTree.FromJson(ar.EventsJson)!;
            m.ApplyRules.Add(new ApplyRule
            {
                EnterFilter = Str(ev, "enter"), LeaveFilter = Str(ev, "leave"), BlockFilter = Str(ev, "block"),
                BlockPlaceFilter = Str(ev, "block_place"), BlockBreakFilter = Str(ev, "block_break"),
                BlockPhysicsFilter = Str(ev, "block_physics"), BlockPlaceAgainstFilter = Str(ev, "block_place_against"),
                UseFilter = Str(ev, "use"), FilterId = Str(ev, "filter"), RegionId = ar.RegionKey ?? "",
                Kit = Str(ev, "kit"), LendKit = Str(ev, "lend_kit"), Velocity = Str(ev, "velocity"), Message = Str(ev, "message"),
            });
        }

        return m;
    }

    // ── region/filter dict reconstruction ───────────────────────────────────────────
    private static Dict RegionDict(RegionRow r)
    {
        var d = new Dict { ["id"] = r.RegionKey, ["type"] = r.Type };
        if (r.BoundsJson is { } b) d["bounds_2d"] = JsonTree.FromJson(b);
        if (r.ChildRefIdsJson is { } c) d["children"] = JsonTree.FromJson(c);
        if (r.SourceId is { } s) d["source_id"] = s;
        Merge(d, r.CoordsJson);
        return d;
    }

    private static Dict FilterDict(FilterRow f)
    {
        var d = new Dict { ["id"] = f.FilterKey, ["type"] = f.Type };
        if (f.ChildRefIdsJson is { } c) d["children"] = JsonTree.FromJson(c);
        if (f.ChildKey is { } ck) d["child"] = ck;
        if (f.RegionKey is { } rk) d["region"] = rk;
        Merge(d, f.ParamsJson);
        return d;
    }

    private static void Merge(Dict d, string? json)
    {
        if (json is null) return;
        if (JsonTree.FromJson(json) is Dict extra)
            foreach (var (k, v) in extra) d[k] = v;
    }

    private static Region ResolveRegion(MapXml m, string key)
        => m.Regions.GetValueOrDefault(key) ?? new Region { Id = key, Type = "reference" };

    // ── small JSON helpers ──────────────────────────────────────────────────────────
    private static Vec3 Xyz(string? json)
    {
        if (json is null || JsonTree.FromJson(json) is not Dict d) return new Vec3(0, 0, 0);
        return new Vec3(Dbl(d, "x"), Dbl(d, "y"), Dbl(d, "z"));
    }

    // One stored item stack, through the codec the doc tree uses: one shape for the kit column and the shop
    // document, which is what stops the two from spelling an item differently.
    private static ItemSpec ItemSpec(string json)
        => Deserializer.ItemFromDict(JsonTree.FromJson(json) is Dict d ? d : new Dict());

    // What a kit carries without reading it: the attributes by name and the elements as written.
    private static (Dictionary<string, string> Attributes, List<string> Elements) Carried(string? json)
    {
        if (json is null || JsonTree.FromJson(json) is not Dict d) return ([], []);
        var attributes = d.GetValueOrDefault("attributes") is Dict named
            ? named.ToDictionary(pair => pair.Key, pair => pair.Value as string ?? "")
            : new Dictionary<string, string>();
        var elements = d.GetValueOrDefault("elements") is List<object?> list
            ? list.Select(element => element as string ?? "").ToList()
            : [];
        return (attributes, elements);
    }

    private static List<Dict> ListOfDicts(string? json)
        => json is not null && JsonTree.FromJson(json) is List<object?> list ? list.OfType<Dict>().ToList() : [];

    // An explicit mode set. Null is meaningful and distinct from empty: it means the objective lists no
    // modes, which with mode_changes reads as "every mode" and without it as "none".
    private static List<string>? ModeKeys(string? json)
        => json is not null && JsonTree.FromJson(json) is List<object?> list
            ? list.Select(x => x as string ?? "").ToList()
            : null;

    private static string Str(Dict d, string k) => d.GetValueOrDefault(k) as string ?? "";
    private static int Int(Dict d, string k, int def = 0) => d.GetValueOrDefault(k) is { } v ? Convert.ToInt32(v) : def;
    private static double Dbl(Dict d, string k, double def = 0) => d.GetValueOrDefault(k) is { } v ? Convert.ToDouble(v) : def;
}
