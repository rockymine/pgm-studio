namespace PgmStudio.Pgm.Authoring;

using PgmStudio.Pgm.Editing;
using Dict = Dictionary<string, object?>;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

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
    private const string SpawnKitId = "spawn-kit";

    public static void Apply(Dict doc, MapIntent intent)
    {
        if (intent.Teams is { Count: > 0 }) GenerateTeams(doc, intent);
        GenerateKits(doc, intent);
        GenerateSpawns(doc, intent);
        GenerateObserver(doc, intent);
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
    private static void GenerateKits(Dict doc, MapIntent intent)
    {
        var kits = DocAccess.EnsureList(doc, "kits");
        kits.Clear();
        if (intent.Spawns.Count > 0)
            kits.Add(StandardSpawnKit(SpawnKitId, BuildHalf(intent)));
    }

    private static Dict StandardSpawnKit(string id, IEnumerable<Dict> buildHalf) => new()
    {
        ["id"] = id,
        // Empty what the last life left behind before handing out the kit.
        ["clear"] = true,
        ["items"] = new List<object?>
        {
            // Slot layout follows docs/pgm/template.xml: hotbar 0–3 = tools/weapons, 4–5 = build blocks,
            // 7–8 = water bucket + golden apple; the utility items sit in the inventory row (28–30).
            Item(0, "iron sword", unbreakable: true),
            Item(1, "bow", unbreakable: true, enchantments: "infinity:1"),
            Item(8, "golden apple"),
            // one arrow: the infinity bow makes it endless
            Item(28, "arrow"),
        }.Concat(buildHalf).OrderBy(item => (int)((Dict)item!)["slot"]!).ToList(),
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

    /// <summary>The blocks a player is handed and the tools that work them, by the board's build mode
    /// (<c>docs/pgm/new-map-authoring.md</c> §5c). A <c>void</c> board hands out wood and the team's clay, the
    /// pickaxe its goals need, and the axe, spade, shears and water bucket; an <c>only</c> board a stack of each
    /// material it lets players place and nothing to dig with; a <c>never</c> board nothing. The kill reward is
    /// derived from the stacks (<see cref="MapStandards"/>), so the blocks in play are the ones handed out.</summary>
    private static IEnumerable<Dict> BuildHalf(MapIntent intent)
    {
        switch (intent.Build?.ModeFor(intent) ?? BuildModes.Void)
        {
            case BuildModes.Never:
                yield break;
            case BuildModes.Only:
                foreach (var (material, i) in intent.Build!.Materials.Select((material, i) => (material, i)))
                {
                    var (name, damage) = Named(material);
                    yield return Item(i < CoverSlots.Length ? CoverSlots[i] : 31 + i - CoverSlots.Length, name,
                                      amount: CoverStack, damage: damage);
                }
                yield break;
            default:
                // The corpus norm is a substitution, not an addition: a destroy map's kit carries whatever
                // pickaxe its own destroyables/cores need in place of the iron one, not both (MG18).
                yield return Item(2, DestroyKitPairing.RequiredPickaxe(intent), unbreakable: true, enchantments: "efficiency:1");
                yield return Item(3, "iron axe", unbreakable: true, enchantments: "efficiency:1");
                yield return Item(4, "wood", amount: 64);
                yield return Item(5, "stained clay", amount: 32, teamColor: true);
                yield return Item(7, "water bucket");
                yield return Item(29, "shears", unbreakable: true);
                yield return Item(30, "iron spade", unbreakable: true);
                yield break;
        }
    }

    /// <summary>The hotbar slots an <c>only</c> board's materials take, between the weapons and the golden apple;
    /// a seventh material onwards goes to the inventory row.</summary>
    private static readonly int[] CoverSlots = [2, 3, 4, 5, 6, 7];

    /// <summary>How many of each material an <c>only</c> board hands out: a full stack, the corpus's commonest
    /// amount for a kit's blocks.</summary>
    public const int CoverStack = 64;

    // A material as PGM's filter names it — `leaves`, or `wool:14` with its data — split into an item's
    // material and damage.
    private static (string Name, int Damage) Named(string material)
    {
        var parts = material.Split(':', 2);
        return (parts[0].Trim(), parts.Length == 2 && int.TryParse(parts[1], out var damage) ? damage : 0);
    }

    /// <summary>How long the spawn kit's damage immunity lasts, in PGM's duration syntax.</summary>
    public const string SpawnResistance = "5s";

    private static Dict Effect(string type, string duration, int amplifier) =>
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
    private static void GenerateSpawns(Dict doc, MapIntent intent)
    {
        foreach (var team in intent.Spawns.Select(sp => IntentNaming.Slug(sp.Team)).Distinct())
            RemoveSpawns(doc, team);   // clear-then-build (idempotent)
        // The shared spawn-protection region + its block rule are rebuilt below; drop any prior copy.
        DocAccess.Regions(doc).Remove("spawns");
        DocAccess.Regions(doc).Remove("spawn-areas");
        DocAccess.Regions(doc).Remove("not-spawns");
        if (doc.GetValueOrDefault("apply_rules") is List<object?> priorRules)
            priorRules.RemoveAll(r => r is Dict d && d.GetValueOrDefault("region") as string is "spawns" or "not-spawns");
        if (doc.GetValueOrDefault("kits") is List<object?> kits)
            kits.RemoveAll(k => k is Dict d && d.GetValueOrDefault("id") as string == "reset-resistance-kit");

        var protIds = new List<string>();
        var stated = new Dictionary<string, int>();
        foreach (var sp in intent.Spawns)
        {
            var slug = IntentNaming.Slug(sp.Team);
            var stem = Stem(slug, stated[slug] = stated.GetValueOrDefault(slug) + 1);
            var pointId = $"{stem}-point";
            RegionEditor.CreateRegion(doc, new Dict
            {
                ["type"] = "point", ["id"] = pointId, ["category"] = "spawn",
                ["coords"] = new Dict { ["x"] = sp.Point.X, ["y"] = sp.Point.Y, ["z"] = sp.Point.Z },
            });
            SpawnEditor.AddSpawnLink(doc, new Dict
            {
                ["region_id"] = pointId, ["team"] = IntentNaming.TeamId(sp.Team), ["kit"] = SpawnKitId, ["yaw"] = sp.Yaw,
            });

            if (sp.Protection.Count > 0)
            {
                // One protection rect is the region itself; several union into it (the buildable-area pattern).
                var protId = stem;
                ZoneWriter.Region(doc, protId, "spawn", sp.Protection);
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
    private static void GenerateObserver(Dict doc, MapIntent intent)
    {
        DocAccess.Regions(doc).Remove(ObserverRegionId);
        doc.Remove("observer_spawn");

        var o = intent.Observer ?? SynthesizeObserver(intent.Spawns);
        if (o is null) return;   // no spawns and no explicit observer → not a playable map anyway

        RegionEditor.CreateRegion(doc, new Dict
        {
            ["type"] = "point", ["id"] = ObserverRegionId, ["category"] = "observer_spawn",
            ["coords"] = new Dict { ["x"] = o.Point.X, ["y"] = o.Point.Y, ["z"] = o.Point.Z },
        });
        SpawnEditor.SetObserverSpawn(doc, new Dict { ["region_id"] = ObserverRegionId, ["yaw"] = o.Yaw });
    }

    private static ObserverIntent? SynthesizeObserver(List<SpawnIntent> spawns)
    {
        if (spawns.Count == 0) return null;
        double sx = 0, sy = 0, sz = 0;
        foreach (var s in spawns) { sx += s.Point.X; sy += s.Point.Y; sz += s.Point.Z; }
        var n = spawns.Count;
        return new ObserverIntent { Point = new Pt(Math.Round(sx / n, 1), Math.Round(sy / n, 1), Math.Round(sz / n, 1)) };
    }

    // ── cleanup / helpers ──────────────────────────────────────────────────────────────

    /// <summary>The id a team's <paramref name="ordinal"/>-th spawn's regions are named from: its protection is
    /// the stem and its point the stem with <c>-point</c>. A team's first spawn is <c>{team}-spawn</c>, and every
    /// further one numbers the stem (<c>{team}-spawn2</c>), because <c>{team}-spawn-N</c> names the rectangles
    /// of the first one's protection.</summary>
    private static string Stem(string slug, int ordinal) => ordinal == 1 ? $"{slug}-spawn" : $"{slug}-spawn{ordinal}";

    /// <summary>Clear every spawn a team's earlier generation wrote, however many it stated.</summary>
    private static void RemoveSpawns(Dict doc, string slug)
    {
        var regions = DocAccess.Regions(doc);
        var stems = regions.Keys
            .Where(id => id.StartsWith($"{slug}-spawn") && id.EndsWith("-point"))
            .Select(id => id[..^"-point".Length])
            .Where(stem => stem == Stem(slug, 1) || IsNumberedStem(slug, stem))
            .Append(Stem(slug, 1)).Distinct().ToList();
        foreach (var stem in stems) RemoveSpawn(doc, slug, stem);
    }

    /// <summary>True for <c>{team}-spawnN</c>, N all digits: a team's second spawn on.</summary>
    private static bool IsNumberedStem(string slug, string stem)
    {
        var tail = stem[$"{slug}-spawn".Length..];
        return tail.Length > 0 && tail.All(char.IsDigit);
    }

    private static void RemoveSpawn(Dict doc, string slug, string stem)
    {
        var pointId = $"{stem}-point";
        var protId = stem;
        var regions = DocAccess.Regions(doc);
        regions.Remove(pointId);
        regions.Remove(protId);
        // multi-rect protection lives in numbered children ({slug}-spawn-1…) under the union
        foreach (var k in regions.Keys.Where(k => IsNumberedChild(protId, k)).ToList()) regions.Remove(k);
        DocAccess.Filters(doc).Remove($"only-{slug}");
        if (doc.GetValueOrDefault("spawns") is List<object?> spawns)
            spawns.RemoveAll(s => s is Dict d && DocAccess.SpawnRegionIds(d).Contains(pointId));
        if (doc.GetValueOrDefault("apply_rules") is List<object?> rules)
            rules.RemoveAll(r => r is Dict d && d.GetValueOrDefault("region") as string == protId);
    }

    // True for a union member id "{prefix}-N" (N all digits) — the numbered rect children of a multi-rect region.
    private static bool IsNumberedChild(string prefix, string id)
    {
        if (!id.StartsWith($"{prefix}-")) return false;
        var tail = id[(prefix.Length + 1)..];
        return tail.Length > 0 && tail.All(char.IsDigit);
    }
}
