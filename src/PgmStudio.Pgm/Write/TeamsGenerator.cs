using System.Globalization;
namespace PgmStudio.Pgm.Authoring;

using PgmStudio.Pgm.Editing;
using Dict = Dictionary<string, object?>;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.Intent;

/// <summary>
/// Forward generation for the Teams slice of the declarative authoring model
/// (docs/pgm/new-map-authoring.md). Projects a <see cref="MapIntent"/> into the PGM document:
/// teams, a spawn kit, per-team spawn-point + protection regions with the spawn-protection wiring
/// (an <c>enter</c> apply-rule naming the team itself, which PGM reads as a filter matching its members —
/// docs/pgm/filter-region-wiring.md template 2), the <c>spawns[]</c> links, and the observer
/// (<c>&lt;default&gt;</c>) spawn.
/// <para>Mirror of <c>RegionCategorizer</c>: the regions it emits read back as <c>spawn/point</c>,
/// <c>spawn/protection</c>, and <c>observer_spawn</c> (the consistency check).</para>
/// <para>Idempotent: clears its own prior output (by deterministic id) before regenerating, so
/// re-running after an intent edit never duplicates. The save path is entity-replace anyway, so the
/// doc is rebuilt from scratch each save — see docs/pgm/region-data-flow.md.</para>
/// </summary>
public static class TeamsGenerator
{
    private const string ProtectionMessage = "You may not enter the enemy's spawn!";
    /// <summary>The message on the one rule protecting every spawn's blocks, which is how a later slice finds it.</summary>
    public const string BlockProtectionMessage = "You may not block/break spawns!";
    // One fixed spawn kit for now — the author never sees or picks it (the "Standard" preset below).
    private const string SpawnKitId = SpawnKit.Id;

    public static void Apply(Dict doc, MapIntent intent, Standing? standing = null)
    {
        standing ??= Standing.Stated(intent);
        if (intent.Teams is { Count: > 0 }) GenerateTeams(doc, intent);
        if (intent.IsFreeForAll) doc["teams"] = new List<object?>();
        if (intent.IsFreeForAll) doc["players"] = new Dict { ["max"] = intent.MaxPlayers, ["colors"] = true };
        else if (intent.Teams is { Count: > 0 } || intent.Spawns.Count > 0) doc.Remove("players");
        GenerateKits(doc, intent, standing);
        GenerateSpawns(doc, intent, standing);
        GenerateObserver(doc, intent, standing);
    }

    // ── teams ────────────────────────────────────────────────────────────────────────
    // Replace the team list from the intent (one shared cap; symmetric map). Spawns/filters reference
    // team ids, so the intent's team ids must match its spawn intents' Team values.
    private static void GenerateTeams(Dict doc, MapIntent intent)
    {
        doc["teams"] = new List<object?>();
        foreach (var t in intent.Teams!)
            TeamEditor.AddTeam(doc, new Dict
            {
                ["id"] = IntentNaming.TeamId(t.Id),
                ["name"] = string.IsNullOrEmpty(t.Name) ? t.Id : t.Name,
                ["color"] = t.Color,
                ["max_players"] = intent.MaxPlayers,
                ["min_players"] = 0,
            });
    }

    // ── kit ──────────────────────────────────────────────────────────────────────────
    // Clear-then-build: the kit is fully owned by the generator (a new map). Emit the single fixed
    // "Standard" preset whenever the map has spawns. Standard = the corpus norm (survey across 345
    // kitted maps): iron tier + infinity bow, golden apple, team-coloured leather armour with chainmail
    // leggings, all unbreakable — and the blocks and tools of the board's build mode (BuildHalf).
    private static void GenerateKits(Dict doc, MapIntent intent, Standing standing)
    {
        var kits = DocAccess.EnsureList(doc, "kits");
        kits.Clear();
        kits.AddRange((intent.Kits ?? []).Select(Stated));
        if ((intent.Spawns.Count > 0 || intent.IsFreeForAll) && SpawnKit.Of(intent) is null)
            kits.Add(StandardSpawnKit(SpawnKitId, BuildHalf(intent, standing.Build), intent.Rage ?? doc.GetValueOrDefault("rage") is true));
    }

    /// <summary>The items the spawn kit of <paramref name="intent"/> hands out, stated or the studio's own.</summary>
    public static IReadOnlyList<KitItemIntent> SpawnKitItems(MapIntent intent, Standing standing) =>
        SpawnKit.Of(intent) is { } stated
            ? stated.Items
            : [.. ((List<object?>)StandardSpawnKit(SpawnKitId, BuildHalf(intent, standing.Build), false)["items"]!)
                .Cast<Dict>().Select(Read)];

    private static KitItemIntent Read(Dict item) => new()
    {
        Slot = (int)item["slot"]!,
        Material = (string)item["material"]!,
        Enchantments = item.GetValueOrDefault("enchantments") is string stated
            ? [.. stated.Split(',').Select(one => one.Split(':')).Select(parts => new Enchantment(parts[0], int.Parse(parts[1], CultureInfo.InvariantCulture)))]
            : [],
    };

    private static Dict Stated(KitIntent kit)
    {
        var written = new Dict
        {
            ["id"] = kit.Id, ["clear"] = kit.Clear,
            ["items"] = kit.Items.Select(item => { var stack = Stack(item); stack["slot"] = item.Slot; return stack; }).ToList<object?>(),
            ["armor"] = kit.Worn.Select(piece => { var worn = Stack(piece.Item); worn["slot_name"] = piece.Slot; return worn; }).ToList<object?>(),
            ["effects"] = kit.Effects.Select(effect => Effect(effect.Type, effect.Duration, effect.Amplifier)).ToList<object?>(),
        };
        if (kit.MaxHealth is { } health) written["max_health"] = health;
        if (kit.GameMode is { } mode) written["carried_elements"] = new List<object?> { $"<game-mode>{mode}</game-mode>" };
        return written;
    }

    private static Dict Stack(KitItemIntent item)
    {
        var (material, damage) = Named(item.Material);
        var stack = new Dict { ["material"] = material };
        if (item.Amount != 1) stack["amount"] = item.Amount;
        if (damage != 0) stack["damage"] = damage;
        if (item.Unbreakable) stack["unbreakable"] = true;
        if (item.TeamColor) stack["team_color"] = true;
        if (item.Locked) stack["locked"] = true;
        if (item.Name.Length > 0) stack["name"] = item.Name;
        if (item.Enchantments.Count > 0) stack["enchantments"] = string.Join(",", item.Enchantments.Select(enchantment => $"{enchantment.Name}:{Math.Max(1, enchantment.Level)}"));
        return stack;
    }

    private static Dict StandardSpawnKit(string id, IEnumerable<Dict> buildHalf, bool rage) => new()
    {
        ["id"] = id,
        // Empty what the last life left behind before handing out the kit.
        ["clear"] = true,
        ["items"] = new List<Dict?>
        {
            // Slot layout follows docs/pgm/template.xml: hotbar 0–3 = tools/weapons, 4–5 = build blocks,
            // 7–8 = water bucket + golden apple; the utility items sit in the inventory row (28–30).
            Item(0, "iron sword", unbreakable: true, enchantments: rage ? "sharpness:1" : null),
            Item(1, "bow", unbreakable: true, enchantments: rage ? "power:1" : "infinity:1"),
            rage ? null : Item(8, "golden apple"),
            // one arrow: the infinity bow makes it endless
            Item(28, "arrow"),
        }.OfType<Dict>().Concat(buildHalf).OrderBy(item => (int)item["slot"]!).ToList<object?>(),
        ["armor"] = new List<object?>
        {
            Armor("helmet", "leather helmet", teamColor: true, enchantments: "projectile_protection:1"),
            Armor("chestplate", "leather chestplate", teamColor: true, enchantments: "projectile_protection:1"),
            Armor("leggings", "chainmail leggings", enchantments: "projectile_protection:1"),
            Armor("boots", "leather boots", teamColor: true, enchantments: "projectile_protection:1"),
        },
        // Full damage-immunity for the first seconds of a life, which is what a player spends leaving the spawn.
        ["effects"] = new List<object?> { Effect("damage resistance", SpawnResistance, 100) },
    };

    private static IEnumerable<Dict> BuildHalf(MapIntent intent, BuildIntent? build)
    {
        switch (build?.ModeFor(intent) ?? BuildModes.Void)
        {
            case BuildModes.Never:
                yield break;
            case BuildModes.Only:
                foreach (var (stack, i) in SpawnKit.Blocks(intent, build).Select((stack, i) => (stack, i)))
                {
                    var (name, damage) = Named(stack.Material);
                    yield return Item(i < CoverSlots.Length ? CoverSlots[i] : 31 + i - CoverSlots.Length, name,
                                      amount: stack.Amount, damage: damage);
                }
                yield break;
            default:
                // The corpus norm is a substitution, not an addition: a destroy map's kit carries whatever
                // pickaxe its own destroyables/cores need in place of the iron one, not both (MG18).
                yield return Item(2, DestroyKitPairing.RequiredPickaxe(intent), unbreakable: true,
                    enchantments: intent.LongMatch == LongMatchEndings.EfficiencyVariables ? null : "efficiency:1");
                yield return Item(3, "iron axe", unbreakable: true, enchantments: "efficiency:1");
                foreach (var (stack, i) in SpawnKit.Blocks(intent, build).Select((stack, i) => (stack, i)))
                    yield return Item(4 + i, stack.Material, amount: stack.Amount, teamColor: stack.TeamColour);
                yield return Item(7, "water bucket");
                yield return Item(29, "shears", unbreakable: true);
                yield return Item(30, "iron spade", unbreakable: true);
                yield break;
        }
    }

    /// <summary>The hotbar slots an <c>only</c> board's materials take, between the weapons and the golden apple;
    /// a seventh material onwards goes to the inventory row.</summary>
    private static readonly int[] CoverSlots = [2, 3, 4, 5, 6, 7];

    // A material as PGM's filter names it — `leaves`, or `wool:14` with its data — split into an item's
    // material and damage.
    private static (string Name, int Damage) Named(string material)
    {
        var parts = material.Split(':', 2);
        return (parts[0].Trim(), parts.Length == 2 && int.TryParse(parts[1], out var damage) ? damage : 0);
    }

    /// <summary>How long the spawn kit's damage immunity lasts, in PGM's duration syntax.</summary>
    public const string SpawnResistance = "5s";

    internal static Dict Effect(string type, string duration, int amplifier) =>
        new() { ["type"] = type, ["duration"] = duration, ["amplifier"] = amplifier };

    private static Dict Item(int slot, string material, int amount = 1, bool unbreakable = false, bool teamColor = false,
                             string? enchantments = null, int damage = 0)
    {
        var r = new Dict { ["slot"] = slot, ["material"] = material };
        if (amount != 1) r["amount"] = amount;
        if (damage != 0) r["damage"] = damage;
        if (unbreakable) r["unbreakable"] = true;
        if (teamColor) r["team_color"] = true;
        if (enchantments is not null) r["enchantments"] = enchantments;
        return r;
    }

    private static Dict Armor(string slotName, string material, bool teamColor = false, string? enchantments = null)
    {
        var r = new Dict { ["slot_name"] = slotName, ["material"] = material, ["unbreakable"] = true };
        if (teamColor) r["team_color"] = true;
        if (enchantments is not null) r["enchantments"] = enchantments;
        return r;
    }

    // ── spawns + protection ────────────────────────────────────────────────────────────
    private static void GenerateSpawns(Dict doc, MapIntent intent, Standing standing)
    {
        var rebuilt = intent.Spawns.Select(sp => IntentNaming.Slug(sp.Team));
        if (intent.IsFreeForAll) rebuilt = rebuilt.Concat(SpawnTeams(doc).Select(IntentNaming.Slug));
        foreach (var team in rebuilt.Where(team => team.Length > 0).Distinct().ToList())
            RemoveSpawns(doc, team);   // clear-then-build (idempotent)
        if (intent.IsFreeForAll || intent.Spawns.Count > 0) RemoveStarts(doc);
        // The shared spawn-protection region + its block rule are rebuilt below; drop any prior copy.
        DocAccess.Regions(doc).Remove("spawns");
        DocAccess.Regions(doc).Remove("spawn-areas");
        DocAccess.Regions(doc).Remove("not-spawns");
        if (doc.GetValueOrDefault("apply_rules") is List<object?> priorRules)
            priorRules.RemoveAll(r => r is Dict d && d.GetValueOrDefault("region") as string is "spawns" or "not-spawns");
        if (doc.GetValueOrDefault("kits") is List<object?> kits)
            kits.RemoveAll(k => k is Dict d && d.GetValueOrDefault("id") as string == "reset-resistance-kit");

        if (intent.IsFreeForAll)
        {
            var starts = intent.Starts!.Select((start, index) =>
            {
                var id = SpawnNames.Point($"start-{index + 1}");
                var point = standing.PointOf(start);
                RegionEditor.CreateRegion(doc, new Dict
                {
                    ["type"] = "point", ["id"] = id, ["category"] = "spawn",
                    ["coords"] = new Dict { ["x"] = point.X, ["y"] = point.Y, ["z"] = point.Z },
                });
                return (object?)new Dict { ["region"] = id, ["yaw"] = start.Turn };
            }).ToList();
            DocAccess.EnsureList(doc, "spawns").Add(new Dict { ["team"] = "", ["kit"] = SpawnKitId, ["spread"] = true, ["regions"] = starts });
            return;
        }

        var protIds = new List<string>();
        var stems = SpawnNames.Stems(intent.Spawns.Select(sp => IntentNaming.Slug(sp.Team)));
        foreach (var (sp, stem) in intent.Spawns.Zip(stems))
        {
            var pointId = SpawnNames.Point(stem);
            var point = standing.PointOf(sp);
            var protection = standing.ProtectionOf(sp);
            RegionEditor.CreateRegion(doc, new Dict
            {
                ["type"] = "point", ["id"] = pointId, ["category"] = "spawn",
                ["coords"] = new Dict { ["x"] = point.X, ["y"] = point.Y, ["z"] = point.Z },
            });
            SpawnEditor.AddSpawnLink(doc, new Dict
            {
                ["region_id"] = pointId, ["team"] = IntentNaming.TeamId(sp.Team), ["kit"] = SpawnKitId, ["yaw"] = sp.Turn,
            });

            if (protection.Count > 0)
            {
                // One protection rect is the region itself; several union into it (the buildable-area pattern).
                var protId = stem;
                ZoneWriter.Region(doc, protId, "spawn", protection);
                // Keep enemies out, per team: a team id is itself the filter matching its members. The block
                // protection is shared, on the spawns region.
                ZoneWriter.Rules(doc, protId, new ZoneRules { Enter = IntentNaming.TeamId(sp.Team), EnterMessage = ProtectionMessage });
                protIds.Add(protId);
            }
        }

        // One shared spawns region carries the block protection (template structure). WoolGenerator folds the
        // wool monuments out of it (→ a complement) so capturing a wool doesn't trip this rule, and
        // ResourceRenewables relaxes block=never to "only the spawn ore is breakable" when ore lives here.
        if (protIds.Count > 0)
        {
            var spawnsId = RegionEditor.Gather(doc, SpawnOreProtection.SpawnsId, protIds);
            ZoneWriter.Rules(doc, spawnsId, new ZoneRules { Block = "never", EditMessage = BlockProtectionMessage });
        }
    }

    // ── observer (<default>) spawn ─────────────────────────────────────────────────────
    private const string ObserverRegionId = "observer-spawn";

    // PGM requires exactly one <default> spawn, so always emit one — synthesise a sensible default
    // (the spawn-points' centroid) when the author hasn't placed an observer spawn.
    private static void GenerateObserver(Dict doc, MapIntent intent, Standing standing)
    {
        DocAccess.Regions(doc).Remove(ObserverRegionId);
        doc.Remove("observer_spawn");

        List<Pt> spawns = [.. intent.Spawns.Select(standing.PointOf), .. (intent.Starts ?? []).Select(standing.PointOf)];
        var observer = standing.Observer;
        if (observer is null && spawns.Count == 0) return;   // PGM loads no map without a default spawn, and here there is none to make.
        var (point, turn) = observer is null ? (MiddleOf(spawns), 0) : (observer.Point, observer.Turn);

        RegionEditor.CreateRegion(doc, new Dict
        {
            ["type"] = "point", ["id"] = ObserverRegionId, ["category"] = "observer_spawn",
            ["coords"] = new Dict { ["x"] = point.X, ["y"] = point.Y, ["z"] = point.Z },
        });
        SpawnEditor.SetObserverSpawn(doc, new Dict { ["region_id"] = ObserverRegionId, ["yaw"] = turn });
    }

    private static Pt MiddleOf(IReadOnlyList<Pt> spawns)
    {
        double sx = 0, sy = 0, sz = 0;
        foreach (var s in spawns) { sx += s.X; sy += s.Y; sz += s.Z; }
        var n = spawns.Count;
        return new Pt(Math.Round(sx / n, 1), Math.Round(sy / n, 1), Math.Round(sz / n, 1));
    }

    // ── cleanup / helpers ──────────────────────────────────────────────────────────────

    private static List<string> SpawnTeams(Dict doc) =>
        DocAccess.ListOf(doc, "spawns").OfType<Dict>().Select(spawn => spawn.GetValueOrDefault("team") as string ?? "").ToList();

    private static void RemoveStarts(Dict doc)
    {
        if (doc.GetValueOrDefault("spawns") is not List<object?> spawns) return;
        foreach (var spawn in spawns.OfType<Dict>().Where(spawn => spawn.GetValueOrDefault("team") as string is null or "").ToList())
        {
            foreach (var id in DocAccess.SpawnRegionIds(spawn)) DocAccess.Regions(doc).Remove(id);
            spawns.Remove(spawn);
        }
    }

    private static void RemoveSpawns(Dict doc, string slug)
    {
        var regions = DocAccess.Regions(doc);
        var stems = regions.Keys
            .Select(SpawnNames.StemOf).OfType<string>()
            .Where(stem => SpawnNames.IsStem(slug, stem))
            .Append(SpawnNames.Stem(slug, 1)).Distinct().ToList();
        foreach (var stem in stems) RemoveSpawn(doc, slug, stem);
    }

    private static void RemoveSpawn(Dict doc, string slug, string stem)
    {
        var pointId = SpawnNames.Point(stem);
        var protId = stem;
        var regions = DocAccess.Regions(doc);
        regions.Remove(pointId);
        regions.Remove(protId);
        // multi-rect protection lives in numbered children ({slug}-spawn-1…) under the union
        foreach (var k in regions.Keys.Where(k => DocAccess.IsNumberedChild(protId, k)).ToList()) regions.Remove(k);
        DocAccess.Filters(doc).Remove($"only-{slug}");
        if (doc.GetValueOrDefault("spawns") is List<object?> spawns)
            spawns.RemoveAll(s => s is Dict d && DocAccess.SpawnRegionIds(d).Contains(pointId));
        if (doc.GetValueOrDefault("apply_rules") is List<object?> rules)
            rules.RemoveAll(r => r is Dict d && d.GetValueOrDefault("region") as string == protId);
    }
}
