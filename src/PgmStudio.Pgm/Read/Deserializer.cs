using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm;

using Dict = Dictionary<string, object?>;
using PgmStudio.Geom;

/// <summary>JSON object tree → MapXml; the inverse of <see cref="Serializer"/>.</summary>
public static class Deserializer
{
    public static MapXml FromDict(Dict d)
    {
        var regions = DocAccess.DictOf(d, "regions").ToDictionary(kv => kv.Key, kv => DecodeRegion(AsDict(kv.Value)));
        var filters = DocAccess.DictOf(d, "filters").ToDictionary(kv => kv.Key, kv => DecodeFilter(AsDict(kv.Value)));

        var wools = new List<Wool>();
        foreach (var w in DocAccess.ListOf(d, "wools")) wools.AddRange(DecodeWoolsEntry(AsDict(w)));

        var obs = Val(d, "observer_spawn");
        var map = new MapXml
        {
            Name = Str(d, "name"),
            Version = Str(d, "version"),
            DeclaredGamemode = DocAccess.ListOf(d, "gamemode").Select(g => g as string ?? "").Where(g => g.Length > 0).ToList(),
            Objective = Str(d, "objective"),
            Created = Str(d, "created"),
            Phase = Str(d, "phase"),
            MaxBuildHeight = AsIntN(Val(d, "max_build_height")),
            Authors = DocAccess.ListOf(d, "authors").Select(a => DecodeAuthor(AsDict(a))).ToList(),
            Kits = DocAccess.ListOf(d, "kits").Select(k => DecodeKit(AsDict(k))).ToList(),
            Teams = DocAccess.ListOf(d, "teams").Select(t => DecodeTeam(AsDict(t))).ToList(),
            Spawns = DocAccess.ListOf(d, "spawns").Select(s => DecodeSpawn(AsDict(s), regions)).ToList(),
            ObserverSpawn = obs is null ? null : DecodeSpawn(AsDict(obs), regions),
            Wools = wools,
            Destroyables = DocAccess.ListOf(d, "destroyables").Select(x => DecodeDestroyable(AsDict(x))).ToList(),
            Cores = DocAccess.ListOf(d, "cores").Select(x => DecodeCore(AsDict(x))).ToList(),
            ControlPoints = DocAccess.ListOf(d, "control_points").Select(x => DecodeControlPoint(AsDict(x))).ToList(),
            Flags = DocAccess.ListOf(d, "flags").Select(x => DecodeFlag(AsDict(x))).ToList(),
            FlagPosts = DocAccess.ListOf(d, "flag_posts").Select(x => DecodeFlagPost(AsDict(x))).ToList(),
            FlagNets = DocAccess.ListOf(d, "flag_nets").Select(x => DecodeFlagNet(AsDict(x))).ToList(),
            Portals = DocAccess.ListOf(d, "portals").Select(x => DecodePortal(AsDict(x))).ToList(),
            Damage = d.GetValueOrDefault("damage") is Dict damage ? DecodeDamage(damage) : null,
            Shops = DocAccess.ListOf(d, "shops").Select(x => DecodeShop(AsDict(x))).ToList(),
            Shopkeepers = DocAccess.ListOf(d, "shopkeepers").Select(x => DecodeShopkeeper(AsDict(x))).ToList(),
            Score = Val(d, "score") is Dict score ? DecodeScore(score) : null,
            Modes = DocAccess.ListOf(d, "modes").Select(x => DecodeMode(AsDict(x))).ToList(),
            Spawners = DocAccess.ListOf(d, "spawners").Select(s => DecodeSpawner(AsDict(s))).ToList(),
            Renewables = DocAccess.ListOf(d, "renewables").Select(r => DecodeRenewable(AsDict(r))).ToList(),
            BlockDropRules = DocAccess.ListOf(d, "block_drop_rules").Select(r => DecodeBlockDropRule(AsDict(r))).ToList(),
            Filters = filters,
            Regions = regions,
            ApplyRules = DocAccess.ListOf(d, "apply_rules").Select(r => DecodeApplyRule(AsDict(r))).ToList(),
        };
        DecodeMatchRules(d, map);
        return map;
    }

    /// <summary>The match rules off the keys <see cref="Serializer.EncodeMatchRules"/> writes, onto
    /// <paramref name="map"/>.</summary>
    public static void DecodeMatchRules(Dict d, MapXml map)
    {
        if (Val(d, "time") is Dict time)
            map.TimeLimit = new TimeLimit
            {
                Id = Str(time, "id"),
                Duration = Str(time, "duration"),
                Result = Str(time, "result"),
                Overtime = Str(time, "overtime"),
                MaxOvertime = Str(time, "max_overtime"),
                EndOvertime = Str(time, "end_overtime"),
                Show = AsBoolN(Val(time, "show")),
            };
        if (Val(d, "respawn") is Dict own) map.Respawn = DecodeRespawn(own);
        map.Respawns = DocAccess.ListOf(d, "respawns").Select(x => DecodeRespawn(AsDict(x))).ToList();
        if (Val(d, "blitz") is Dict blitz)
            map.Blitz = new BlitzConfig
            {
                Lives = AsIntN(Val(blitz, "lives")),
                BroadcastLives = AsBoolN(Val(blitz, "broadcast_lives")),
                Lightning = AsBoolN(Val(blitz, "lightning")),
                FilterId = Str(blitz, "filter"),
                ScoreboardFilterId = Str(blitz, "scoreboard_filter"),
                JoinFilterId = Str(blitz, "join_filter"),
            };
        map.Rage = AsBool(Val(d, "rage"), false);
        if (Val(d, "players") is Dict players)
            map.Players = new PlayerLimits
            {
                Min = AsIntN(Val(players, "min")), Max = AsIntN(Val(players, "max")),
                MaxOverfill = AsIntN(Val(players, "max_overfill")), Colors = AsBoolN(Val(players, "colors")),
                ShowNameTags = AsBoolN(Val(players, "show_name_tags")),
            };
        map.DisabledDamage = DocAccess.ListOf(d, "disabled_damage").Select(x => AsDict(x)).Select(damage => new DisabledDamage
        {
            Cause = Str(damage, "cause"),
            Ally = AsBoolN(Val(damage, "ally")), Self = AsBoolN(Val(damage, "self")),
            Enemy = AsBoolN(Val(damage, "enemy")), Other = AsBoolN(Val(damage, "other")),
        }).ToList();
        map.Rules = TextsOf(d, "rules");
        map.ItemKeep = TextsOf(d, "item_keep");
        map.ItemRemove = TextsOf(d, "item_remove");
        map.ToolRepair = TextsOf(d, "tool_repair");
        map.HungerDepletion = Val(d, "hunger") as string;
        map.Timelock = Val(d, "timelock") as string;
        map.TimeSet = Val(d, "time_set") as string;
        map.KillRewards = DocAccess.ListOf(d, "kill_rewards").Select(x => AsDict(x)).Select(reward => new KillReward
        {
            Items = DocAccess.ListOf(reward, "items").Select(item => DecodeItemSpec(AsDict(item))).ToList(),
            FilterId = Str(reward, "filter"),
            KitId = Str(reward, "kit"),
            Action = Str(reward, "action"),
            VictimAction = Str(reward, "victim_action"),
        }).ToList();
    }

    private static List<string> TextsOf(Dict d, string key) =>
        DocAccess.ListOf(d, key).Select(item => item as string ?? "").Where(item => item.Length > 0).ToList();

    private static RespawnRule DecodeRespawn(Dict d) => new()
    {
        Delay = Str(d, "delay"),
        Auto = AsBoolN(Val(d, "auto")),
        Blackout = AsBoolN(Val(d, "blackout")),
        Spectate = AsBoolN(Val(d, "spectate")),
        Bed = AsBoolN(Val(d, "bed")),
        FilterId = Str(d, "filter"),
        Message = Str(d, "message"),
    };

    /// <summary>Decode a single region from its JSON dict (for the DB → MapXml reader).</summary>
    public static Region RegionFromDict(Dict d) => DecodeRegion(d);

    /// <summary>Decode a single filter from its JSON dict (for the DB → MapXml reader).</summary>
    public static Filter FilterFromDict(Dict d) => DecodeFilter(d);

    // ── tree access helpers ─────────────────────────────────────────────────────────
    private static object? Val(Dict d, string k) => d.GetValueOrDefault(k);
    private static object? Req(Dict d, string k) => d.TryGetValue(k, out var v) ? v : throw new KeyNotFoundException(k);
    private static Dict AsDict(object? v) => (Dict)v!;
    private static string Str(Dict d, string k, string def = "") => d.GetValueOrDefault(k) as string ?? def;
    private static int AsInt(object? v, int def) => v is null ? def : Convert.ToInt32(v);
    private static int? AsIntN(object? v) => v is null ? null : Convert.ToInt32(v);
    private static double AsDouble(object? v, double def) => v is null ? def : Convert.ToDouble(v);
    private static double? AsDoubleN(object? v) => v is null ? null : Convert.ToDouble(v);
    private static bool? AsBoolN(object? v) => v is bool b ? b : null;
    private static bool AsBool(object? v, bool def) => v is bool b ? b : def;
    private static double Cd(object? v) => Coord.Decode(v);
    private static (double x, double y, double z) Xyz(object? v)
    {
        if (v is not Dict d) return (0, 0, 0);
        return (Convert.ToDouble(d["x"]), Convert.ToDouble(d["y"]), Convert.ToDouble(d["z"]));
    }

    // ── region decode ───────────────────────────────────────────────────────────────
    private static Region DecodeRegion(Dict d)
    {
        var id = Str(d, "id");
        var type = Str(d, "type");
        var r = new Region { Id = id, Type = type };
        switch (type)
        {
            case "rectangle":
                var rb = AsDict(Req(d, "bounds_2d"));
                var mn = AsDict(rb["min"]); var mx = AsDict(rb["max"]);
                r.MinX = Cd(mn["x"]); r.MinZ = Cd(mn["z"]); r.MaxX = Cd(mx["x"]); r.MaxZ = Cd(mx["z"]);
                if (r.MinX is { } a && r.MinZ is { } b && r.MaxX is { } c && r.MaxZ is { } e) r.Bounds2d = Rectangle.Spanning(a, b, c, e);
                break;
            case "cuboid":
                var cmn = AsDict(Req(d, "min")); var cmx = AsDict(Req(d, "max"));
                r.MinX = Cd(cmn["x"]); r.MinY = Cd(cmn["y"]); r.MinZ = Cd(cmn["z"]);
                r.MaxX = Cd(cmx["x"]); r.MaxY = Cd(cmx["y"]); r.MaxZ = Cd(cmx["z"]);
                if (r.MinX is { } a2 && r.MinZ is { } b2 && r.MaxX is { } c2 && r.MaxZ is { } e2) r.Bounds2d = Rectangle.Spanning(a2, b2, c2, e2);
                break;
            case "cylinder":
                var cb = AsDict(Req(d, "base"));
                r.BaseX = Cd(cb["x"]); r.BaseY = Cd(cb["y"]); r.BaseZ = Cd(cb["z"]);
                r.Radius = Cd(Req(d, "radius"));
                if (d.ContainsKey("height")) r.Height = Cd(d["height"]);
                r.Bounds2d = Rectangle.Spanning(Or0(r.BaseX) - Or0(r.Radius), Or0(r.BaseZ) - Or0(r.Radius), Or0(r.BaseX) + Or0(r.Radius), Or0(r.BaseZ) + Or0(r.Radius));
                break;
            case "circle":
                var cc = AsDict(Req(d, "center"));
                r.CentreX = Cd(cc["x"]); r.CentreZ = Cd(cc["z"]); r.Radius = Cd(Req(d, "radius"));
                r.Bounds2d = Rectangle.Spanning(Or0(r.CentreX) - Or0(r.Radius), Or0(r.CentreZ) - Or0(r.Radius), Or0(r.CentreX) + Or0(r.Radius), Or0(r.CentreZ) + Or0(r.Radius));
                break;
            case "sphere":
                var so = AsDict(Req(d, "origin"));
                r.OriginX = Cd(so["x"]); r.OriginY = Cd(so["y"]); r.OriginZ = Cd(so["z"]); r.Radius = Cd(Req(d, "radius"));
                r.Bounds2d = Rectangle.Spanning(Or0(r.OriginX) - Or0(r.Radius), Or0(r.OriginZ) - Or0(r.Radius), Or0(r.OriginX) + Or0(r.Radius), Or0(r.OriginZ) + Or0(r.Radius));
                break;
            case "block" or "point":
                var p = AsDict(Req(d, "position"));
                r.PosX = Cd(p["x"]); r.PosY = Cd(p["y"]); r.PosZ = Cd(p["z"]);
                r.Bounds2d = type == "block"
                    ? Rectangle.Spanning(Or0(r.PosX), Or0(r.PosZ), Or0(r.PosX) + 1, Or0(r.PosZ) + 1)
                    : Rectangle.Spanning(Or0(r.PosX) - 0.5, Or0(r.PosZ) - 0.5, Or0(r.PosX) + 0.5, Or0(r.PosZ) + 0.5);
                break;
            case "union" or "negative" or "complement" or "intersect":
                r.Children = DocAccess.ListOf(d, "children").Select(x => (string)x!).ToList();
                break;
            case "mirror":
                var moo = AsDict(Req(d, "origin")); var mno = AsDict(Req(d, "normal"));
                r.SourceId = Str(d, "source_id");
                r.OriginX = Cd(moo["x"]); r.OriginY = Cd(moo["y"]); r.OriginZ = Cd(moo["z"]);
                r.NormalX = Cd(mno["x"]); r.NormalY = Cd(mno["y"]); r.NormalZ = Cd(mno["z"]);
                break;
            case "translate":
                var off = AsDict(Req(d, "offset"));
                r.SourceId = Str(d, "source_id");
                r.OffsetX = Cd(off["x"]); r.OffsetY = Cd(off["y"]); r.OffsetZ = Cd(off["z"]);
                break;
            case "half":
                var ho = AsDict(Req(d, "origin")); var hn = AsDict(Req(d, "normal"));
                r.OriginX = Cd(ho["x"]); r.OriginY = Cd(ho["y"]); r.OriginZ = Cd(ho["z"]);
                r.NormalX = Cd(hn["x"]); r.NormalY = Cd(hn["y"]); r.NormalZ = Cd(hn["z"]);
                break;
            case "reference":
                r.RefId = Str(d, "ref_id");
                break;
            case "everywhere":
                break;
            case "above" or "below":
                r.HalfX = d.TryGetValue("x", out var hx) ? Cd(hx) : null;
                r.HalfY = d.TryGetValue("y", out var hy) ? Cd(hy) : null;
                r.HalfZ = d.TryGetValue("z", out var hz) ? Cd(hz) : null;
                break;
            case "nowhere":
                break;
        }
        return r;
    }

    private static double Or0(double? v) => v ?? 0.0;

    // ── filter decode ───────────────────────────────────────────────────────────────
    private static Filter DecodeFilter(Dict d)
    {
        var id = Str(d, "id");
        var type = Str(d, "type");
        var f = new Filter { Id = id, Type = type };
        switch (type)
        {
            case "all" or "any" or "one":
                f.Children = DocAccess.ListOf(d, "children").Select(x => (string)x!).ToList(); break;
            case "not" or "deny" or "allow":
                f.Child = Str(d, "child"); break;
            case "team": f.Team = Str(d, "team"); break;
            case "material": f.Material = Str(d, "material"); break;
            case "void": break;
            case "cause": f.Cause = Str(d, "cause"); break;
            case "blocks": f.RegionRef = Str(d, "region"); f.Child = Str(d, "child"); break;
            case "carrying":
                f.Material = Str(d, "material"); f.Damage = AsIntN(Val(d, "damage"));
                f.Enchantments = Str(d, "enchantments");
                f.IgnoreMetadata = AsBool(Val(d, "ignore_metadata"), false);
                f.IgnoreDurability = AsBool(Val(d, "ignore_durability"), true);
                break;
            case "wearing":
                f.Material = Str(d, "material"); f.Damage = AsIntN(Val(d, "damage"));
                f.IgnoreMetadata = AsBool(Val(d, "ignore_metadata"), false); break;
            case "holding":
                f.Material = Str(d, "material"); f.Damage = AsIntN(Val(d, "damage")); break;
            case "time": f.Duration = Str(d, "duration"); break;
            case "after": f.FilterRefId = Str(d, "filter"); f.Duration = Str(d, "duration"); break;
            case "pulse": f.Period = Str(d, "period"); f.Duration = Str(d, "duration"); f.FilterRefId = Str(d, "filter"); break;
            case "offset": f.Vector = Str(d, "vector"); f.Child = Str(d, "child"); break;
            case "variable": f.Var = Str(d, "var"); f.Value = Str(d, "value"); f.Team = Str(d, "team"); break;
            case "completed" or "objective" or "carrying-flag": f.Objective = Str(d, "objective"); break;
            case "flag-carried" or "flag-dropped" or "flag-returned" or "flag-captured":
                f.Objective = Str(d, "objective"); f.Post = Val(d, "post") as string; break;
            case "kill-streak":
                f.Min = AsIntN(Val(d, "min")); f.Max = AsIntN(Val(d, "max")); f.Count = AsIntN(Val(d, "count")); break;
            case "class": f.Name = Str(d, "name"); break;
            case "region": f.RegionRef = Str(d, "region"); break;
            case "players": f.Min = AsIntN(Val(d, "min")); f.Max = AsIntN(Val(d, "max")); break;
            case "spawn": f.Mob = Str(d, "mob"); break;
        }
        return f;
    }

    // ── other decoders ──────────────────────────────────────────────────────────────
    private static Author DecodeAuthor(Dict d) => new() { Uuid = Str(d, "uuid"), Role = Str(d, "role", "author"), Contribution = Str(d, "contribution"), Name = Str(d, "name") };

    private static Kit DecodeKit(Dict d) => new()
    {
        Id = Str(d, "id"),
        Force = AsBool(Val(d, "force"), false),
        Clear = AsBool(Val(d, "clear"), false),
        Items = DocAccess.ListOf(d, "items").Select(i => DecodeKitItem(AsDict(i))).ToList(),
        Armor = DocAccess.ListOf(d, "armor").Select(a => DecodeKitArmor(AsDict(a))).ToList(),
        Effects = DocAccess.ListOf(d, "effects").Select(e => DecodeEffect(AsDict(e))).ToList(),
        MaxHealth = AsDoubleN(Val(d, "max_health")),
        CarriedAttributes = Val(d, "carried_attributes") is Dict carried
            ? carried.ToDictionary(pair => pair.Key, pair => pair.Value?.ToString() ?? "")
            : [],
        CarriedElements = DocAccess.ListOf(d, "carried_elements").Select(element => element?.ToString() ?? "").ToList(),
    };

    private static PotionEffect DecodeEffect(Dict d) => new()
    {
        Type = Str(d, "type"), Duration = Str(d, "duration"), Amplifier = AsInt(Val(d, "amplifier"), 0),
    };

    /// <summary>The item stack, read off the dict it was written flat into
    /// (<see cref="Serializer.ItemToDict"/>).</summary>
    public static ItemSpec ItemFromDict(Dict d) => DecodeItemSpec(d);

    private static ItemSpec DecodeItemSpec(Dict d) => new()
    {
        Material = Str(d, "material"),
        Amount = AsInt(Val(d, "amount"), 1),
        Damage = AsInt(Val(d, "damage"), 0),
        Name = Str(d, "name"),
        Lore = Str(d, "lore"),
        Color = Str(d, "color"),
        Enchantments = Str(d, "enchantments"),
        StoredEnchantments = Str(d, "stored_enchantments"),
        Unbreakable = AsBool(Val(d, "unbreakable"), false),
        TeamColor = AsBool(Val(d, "team_color"), false),
        PreventSharing = AsBool(Val(d, "prevent_sharing"), false),
        Locked = AsBool(Val(d, "locked"), false),
        Projectile = Str(d, "projectile"),
        Consumable = Str(d, "consumable"),
        Hidden = Words(d, "hidden"),
        Effects = DocAccess.ListOf(d, "effects").Select(e => DecodeEffect(AsDict(e))).ToList(),
        Attributes = DocAccess.ListOf(d, "attributes").Select(a => AsDict(a)).Select(a => new ItemAttribute
        {
            Attribute = Str(a, "attribute"), Operation = Str(a, "operation"), Amount = AsDouble(Val(a, "amount"), 0),
        }).ToList(),
        CanPlaceOn = Words(d, "can_place_on"),
        CanDestroy = Words(d, "can_destroy"),
    };

    private static List<string> Words(Dict d, string key) => DocAccess.ListOf(d, key).Select(w => w as string ?? "").ToList();

    private static KitItem DecodeKitItem(Dict d) => new() { Slot = Val(d, "slot") is { } slot ? AsInt(slot, 0) : null, Item = DecodeItemSpec(d) };

    private static KitArmor DecodeKitArmor(Dict d) => new() { SlotName = Str(d, "slot_name"), Item = DecodeItemSpec(d) };

    public static Shop DecodeShop(Dict d) => new()
    {
        Id = Str(d, "id"), Name = Str(d, "name"),
        Categories = DocAccess.ListOf(d, "categories").Select(c => AsDict(c)).Select(c => new ShopCategory
        {
            Id = Str(c, "id"),
            Icon = DecodeItemSpec(Val(c, "icon") is Dict icon ? icon : new Dict()),
            FilterId = Str(c, "filter"),
            Icons = DocAccess.ListOf(c, "icons").Select(i => AsDict(i)).Select(i => new ShopIcon
            {
                Item = DecodeItemSpec(Val(i, "item") is Dict item ? item : new Dict()),
                FilterId = Str(i, "filter"),
                ActionId = Str(i, "action"),
                Payments = DocAccess.ListOf(i, "payments").Select(pay => AsDict(pay)).Select(pay => new ShopPayment
                {
                    Price = AsInt(Val(pay, "price"), 0), Currency = Str(pay, "currency"), Color = Str(pay, "color"),
                }).ToList(),
            }).ToList(),
        }).ToList(),
    };

    public static Shopkeeper DecodeShopkeeper(Dict d)
    {
        var keeper = new Shopkeeper
        {
            ShopId = Str(d, "shop"), Name = Str(d, "name"), Mob = Str(d, "mob"),
            RegionId = Str(d, "region"), Yaw = AsDoubleN(Val(d, "yaw")),
        };
        if (Val(d, "location") is Dict at)
            keeper.Location = new Vec3(AsDouble(Val(at, "x"), 0), AsDouble(Val(at, "y"), 0), AsDouble(Val(at, "z"), 0));
        return keeper;
    }

    private static Team DecodeTeam(Dict d) => new()
    {
        Id = Str(d, "id"), Color = Str(d, "color"),
        MaxPlayers = AsInt(Val(d, "max_players"), 0), MinPlayers = AsInt(Val(d, "min_players"), 0),
        Name = Str(d, "name"), DyeColor = Str(d, "dye_color"),
    };

    private static Spawn DecodeSpawn(Dict d, Dictionary<string, Region> regions) => new()
    {
        Team = Str(d, "team"),
        Kit = Str(d, "kit"),
        Spread = AsBool(Val(d, "spread"), false),
        Safe = AsBool(Val(d, "safe"), false),
        Regions = DocAccess.ListOf(d, "regions").Select(entry => DecodeSpawnRegion(AsDict(entry), regions)).OfType<SpawnRegion>().ToList(),
    };

    /// <summary>One <c>{region, yaw}</c> of a spawn; null where it names a region the document does not hold.</summary>
    private static SpawnRegion? DecodeSpawnRegion(Dict d, Dictionary<string, Region> regions)
    {
        var region = Val(d, "region") switch
        {
            string id => regions.GetValueOrDefault(id),
            Dict inline => DecodeRegion(inline),
            _ => null,
        };
        return region is null ? null : new SpawnRegion { Region = region, Yaw = AsDouble(Val(d, "yaw"), 0.0) };
    }

    private static List<Wool> DecodeWoolsEntry(Dict d)
    {
        if (d.ContainsKey("monuments"))
        {
            var color = Str(d, "color");
            var (lx, ly, lz) = Xyz(Val(d, "location"));
            var room = Val(d, "wool_room_region") as string;
            return DocAccess.ListOf(d, "monuments").Select(mObj =>
            {
                var mon = AsDict(mObj);
                var (mxx, myy, mzz) = Xyz(Val(mon, "location"));
                return new Wool
                {
                    Team = Str(mon, "team"), Color = color, Location = new Vec3(lx, ly, lz),
                    Monument = new Vec3(mxx, myy, mzz), MonumentRegionId = Val(mon, "monument_region") as string,
                    WoolRoomRegion = room,
                };
            }).ToList();
        }
        // legacy flat entry
        var monD = Val(d, "monument") as Dict ?? new Dict();
        var (lx2, ly2, lz2) = Xyz(Val(d, "location"));
        var (mx2, my2, mz2) = Xyz(monD);
        return [new Wool
        {
            Team = Str(d, "team"), Color = Str(d, "color"), Location = new Vec3(lx2, ly2, lz2),
            Monument = new Vec3(mx2, my2, mz2), MonumentRegionId = Val(monD, "region_id") as string,
            WoolRoomRegion = Val(d, "wool_room_region") as string,
        }];
    }

    private static Destroyable DecodeDestroyable(Dict d) => new()
    {
        Id = Str(d, "id"),
        Name = Str(d, "name"),
        Owner = Str(d, "owner"),
        RegionId = Str(d, "region"),
        Materials = Str(d, "materials"),
        Completion = Val(d, "completion") is { } c ? AsDouble(c, 1.0) : null,
        Show = Val(d, "show") is not false,
        Repairable = Val(d, "repairable") is not false,
        ModeChanges = Val(d, "mode_changes") is true,
        Modes = d.ContainsKey("modes") ? DocAccess.ListOf(d, "modes").Select(m => m as string ?? "").ToList() : null,
    };

    private static Core DecodeCore(Dict d) => new()
    {
        Id = Str(d, "id"),
        Name = Str(d, "name"),
        Owner = Str(d, "owner"),
        RegionId = Str(d, "region"),
        Material = Str(d, "material"),
        Leak = AsIntN(Val(d, "leak")),
        ModeChanges = Val(d, "mode_changes") is true,
        Modes = d.ContainsKey("modes") ? DocAccess.ListOf(d, "modes").Select(m => m as string ?? "").ToList() : null,
    };

    private static ControlPoint DecodeControlPoint(Dict d) => new()
    {
        Id = Str(d, "id"),
        Name = Str(d, "name"),
        Element = Str(d, "element") == "king" ? ControlPointElement.King : ControlPointElement.ControlPoints,
        CaptureRegionId = Str(d, "capture_region"),
        ProgressRegionId = Str(d, "progress_region"),
        OwnerRegionId = Str(d, "owner_region"),
        VisualMaterialsFilterId = Str(d, "visual_materials"),
        InitialOwner = Str(d, "initial_owner"),
        CaptureTime = Str(d, "capture_time"),
        CaptureRule = Str(d, "capture_rule"),
        CaptureFilterId = Str(d, "capture_filter"),
        PlayerFilterId = Str(d, "player_filter"),
        Incremental = AsBoolN(Val(d, "incremental")),
        Recovery = AsDoubleN(Val(d, "recovery")),
        Decay = AsDoubleN(Val(d, "decay")),
        OwnedDecay = AsDoubleN(Val(d, "owned_decay")),
        Contested = AsDoubleN(Val(d, "contested")),
        TimeMultiplier = AsDoubleN(Val(d, "time_multiplier")),
        NeutralState = AsBoolN(Val(d, "neutral_state")),
        Permanent = Val(d, "permanent") is true,
        Points = AsDoubleN(Val(d, "points")),
        OwnerPoints = AsDoubleN(Val(d, "owner_points")),
        PointsGrowth = AsDoubleN(Val(d, "points_growth")),
        ShowProgress = AsBoolN(Val(d, "show_progress")),
        Required = AsBoolN(Val(d, "required")),
        Show = Val(d, "show") is not false,
    };

    public static Flag DecodeFlag(Dict d) => new()
    {
        Id = Str(d, "id"),
        Name = Str(d, "name"),
        Color = Str(d, "color"),
        Owner = Str(d, "owner"),
        Required = AsBoolN(Val(d, "required")),
        ShowOptions = Val(d, "show_options") is Dict options
            ? options.ToDictionary(o => o.Key, o => o.Value as string ?? "", StringComparer.Ordinal)
            : new Dictionary<string, string>(StringComparer.Ordinal),
        ScoreboardFilterId = Str(d, "scoreboard_filter"),
        Points = AsDoubleN(Val(d, "points")),
        PointsRate = AsDoubleN(Val(d, "points_rate")),
        PickupFilterId = Str(d, "pickup_filter"),
        CaptureFilterId = Str(d, "capture_filter"),
        DropFilterId = Str(d, "drop_filter"),
        PickupKitId = Str(d, "pickup_kit"),
        DropKitId = Str(d, "drop_kit"),
        CarryKitId = Str(d, "carry_kit"),
        Shared = AsBoolN(Val(d, "shared")),
        CarryMessage = Str(d, "carry_message"),
        ShowRespawnOnPickup = AsBoolN(Val(d, "show_respawn_on_pickup")),
        AllowManualDrop = AsBoolN(Val(d, "allow_manual_drop")),
        DropOnWater = AsBoolN(Val(d, "drop_on_water")),
        Beam = AsBoolN(Val(d, "beam")),
        FlagProximityMetric = Str(d, "flag_proximity_metric"),
        FlagProximityHorizontal = AsBoolN(Val(d, "flag_proximity_horizontal")),
        NetProximityMetric = Str(d, "net_proximity_metric"),
        NetProximityHorizontal = AsBoolN(Val(d, "net_proximity_horizontal")),
        PostId = Str(d, "post_id"),
        Post = Val(d, "post") is Dict post ? DecodeFlagPost(post) : null,
        Nets = DocAccess.ListOf(d, "nets").Select(x => DecodeFlagNet(AsDict(x))).ToList(),
    };

    public static FlagPost DecodeFlagPost(Dict d) => new()
    {
        Id = Str(d, "id"),
        Name = Str(d, "name"),
        Owner = Str(d, "owner"),
        Sequential = AsBoolN(Val(d, "sequential")),
        Permanent = AsBoolN(Val(d, "permanent")),
        PointsRate = AsDoubleN(Val(d, "points_rate")),
        PickupFilterId = Str(d, "pickup_filter"),
        RespawnFilterId = Str(d, "respawn_filter"),
        RecoverTime = Str(d, "recover_time"),
        RespawnTime = Str(d, "respawn_time"),
        RespawnSpeed = AsDoubleN(Val(d, "respawn_speed")),
        Yaw = Str(d, "yaw"),
        Pitch = Str(d, "pitch"),
        Point = Val(d, "point") is Dict at
            ? new Vec3(AsDouble(Val(at, "x"), 0), AsDouble(Val(at, "y"), 0), AsDouble(Val(at, "z"), 0))
            : null,
        RegionIds = Words(d, "regions"),
        Fallback = Str(d, "fallback"),
        Posts = DocAccess.ListOf(d, "posts").Select(x => DecodeFlagPost(AsDict(x))).ToList(),
    };

    public static FlagNet DecodeFlagNet(Dict d) => new()
    {
        Id = Str(d, "id"),
        RegionId = Str(d, "region"),
        Owner = Str(d, "owner"),
        Points = AsDoubleN(Val(d, "points")),
        Sticky = AsBoolN(Val(d, "sticky")),
        CaptureFilterId = Str(d, "capture_filter"),
        RespawnFilterId = Str(d, "respawn_filter"),
        RespawnTogether = AsBoolN(Val(d, "respawn_together")),
        RespawnMessage = Str(d, "respawn_message"),
        DenyMessage = Str(d, "deny_message"),
        Location = Str(d, "location"),
        PostId = Str(d, "post_id"),
        Flags = Words(d, "flags"),
        Rescue = Words(d, "rescue"),
    };

    public static DamageConfig DecodeDamage(Dict d) => new()
    {
        FilterIds = Words(d, "filters"),
        AttackerAction = Str(d, "attacker_action"),
        VictimAction = Str(d, "victim_action"),
    };

    public static Portal DecodePortal(Dict d) => new()
    {
        Id = Str(d, "id"),
        RegionId = Str(d, "region"),
        DestinationId = Str(d, "destination"),
        X = Str(d, "x"), Y = Str(d, "y"), Z = Str(d, "z"),
        Yaw = Str(d, "yaw"), Pitch = Str(d, "pitch"),
        FilterId = Str(d, "filter"),
        ObserversFilterId = Str(d, "observers"),
        ForwardFilterId = Str(d, "forward"),
        ReverseFilterId = Str(d, "reverse"),
        TransitFilterId = Str(d, "transit"),
        Bidirectional = AsBoolN(Val(d, "bidirectional")),
        Sound = AsBoolN(Val(d, "sound")),
        Smooth = AsBoolN(Val(d, "smooth")),
        Protect = AsBoolN(Val(d, "protect")),
    };

    private static ScoreConfig DecodeScore(Dict d) => new()
    {
        Initial = AsIntN(Val(d, "initial")),
        Limit = AsIntN(Val(d, "limit")),
        EnforceLimit = AsBoolN(Val(d, "enforce_limit")),
        Kills = AsIntN(Val(d, "kills")),
        Deaths = AsIntN(Val(d, "deaths")),
        Mercy = AsIntN(Val(d, "mercy")),
        MercyMin = AsIntN(Val(d, "mercy_min")),
        Display = Str(d, "display"),
        ScoreboardFilterId = Str(d, "scoreboard_filter"),
        King = Val(d, "king") is true,
        Boxes = DocAccess.ListOf(d, "boxes").Select(x => DecodeScoreBox(AsDict(x))).ToList(),
    };

    public static ScoreBox DecodeScoreBox(Dict d) => new()
    {
        RegionId = Str(d, "region"),
        Points = AsIntN(Val(d, "points")),
        FilterId = Str(d, "filter"),
        Silent = AsBoolN(Val(d, "silent")),
    };

    private static ObjectiveMode DecodeMode(Dict d) => new()
    {
        Id = Str(d, "id"),
        Name = Str(d, "name"),
        After = Str(d, "after"),
        Material = Str(d, "material"),
        ShowBefore = Str(d, "show_before"),
        FilterId = Str(d, "filter"),
        ActionId = Str(d, "action"),
    };

    private static Spawner DecodeSpawner(Dict d) => new()
    {
        SpawnRegion = Str(d, "spawn_region"), PlayerRegion = Str(d, "player_region"),
        Delay = Str(d, "delay"), MaxEntities = AsIntN(Val(d, "max_entities")),
        Items = DocAccess.ListOf(d, "items").Select(i => DecodeSpawnerItem(AsDict(i))).ToList(),
    };

    private static SpawnerItem DecodeSpawnerItem(Dict d) => new() { Material = Str(d, "material"), Damage = AsInt(Val(d, "damage"), 0), Amount = AsInt(Val(d, "amount"), 1) };

    private static Renewable DecodeRenewable(Dict d) => new()
    {
        RegionId = Str(d, "region_id"), Rate = AsDouble(Val(d, "rate"), 1.0),
        RenewFilter = Str(d, "renew_filter"), ReplaceFilter = Str(d, "replace_filter"), Grow = AsBool(Val(d, "grow"), false),
    };

    private static BlockDropRule DecodeBlockDropRule(Dict d) => new()
    {
        RegionId = Str(d, "region_id"), FilterId = Str(d, "filter_id"), Replacement = Str(d, "replacement"),
        WrongTool = AsBool(Val(d, "wrong_tool"), false),
        Items = DocAccess.ListOf(d, "items").Select(i => DecodeBlockDropItem(AsDict(i))).ToList(),
    };

    private static BlockDropItem DecodeBlockDropItem(Dict d) => new()
    {
        Material = Str(d, "material"), Damage = AsInt(Val(d, "damage"), 0), Amount = AsInt(Val(d, "amount"), 1), Chance = AsDouble(Val(d, "chance"), 1.0),
    };

    private static ApplyRule DecodeApplyRule(Dict d) => new()
    {
        EnterFilter = Str(d, "enter"), LeaveFilter = Str(d, "leave"), BlockFilter = Str(d, "block"),
        BlockPlaceFilter = Str(d, "block_place"), BlockBreakFilter = Str(d, "block_break"),
        BlockPhysicsFilter = Str(d, "block_physics"), BlockPlaceAgainstFilter = Str(d, "block_place_against"),
        UseFilter = Str(d, "use"), FilterId = Str(d, "filter"), RegionId = Str(d, "region"),
        Kit = Str(d, "kit"), LendKit = Str(d, "lend_kit"), Velocity = Str(d, "velocity"), Message = Str(d, "message"),
    };
}
