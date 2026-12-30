using PgmStudio.World;

namespace PgmStudio.Pgm.Authoring;

/// <summary>
/// The standard boilerplate that nearly every corpus map carries but the intent generator doesn't author by
/// hand: keep-on-death / drop-on-death item rules derived from the spawn kit, the shared golden-apple
/// kill-reward include, hunger depletion off, and what a destroy objective drops. Applied to a generated map
/// <b>at export</b> (not persisted), so corpus-map exports — which have their own hand-authored versions we
/// don't round-trip — are left untouched.
///
/// <para><b>None of it is about what a map is played for.</b> A kit's armour is dropped and its loadout kept
/// whether the map's goal is carried or broken, and hunger is off on all three; the one part that reads the
/// objectives at all — <see cref="DestroyDrops"/> — reads them to answer a question every map is asked and
/// most answer with nothing. So the standards are the map's, not the gamemode's, which is what the name
/// says.</para>
///
/// <para>Derivation (grounded in the corpus, N=199): <b>itemkeep</b> = every non-armor kit item (keep your
/// loadout + blocks + golden apple), <b>toolrepair</b> = the kit's tools/weapons, <b>itemremove</b> = the
/// kit's armor (the kit re-applies team-coloured armor, so it's dropped rather than kept) plus the clutter the
/// world's own blocks break into, and every material a destroy objective ever is.</para>
/// </summary>
public static class MapStandards
{
    /// <summary>The shared kill-reward include (golden apple on kill) defined on the server — present in
    /// ~97% of corpus maps.</summary>
    public const string KillRewardInclude = "gapple-kill-reward";

    // A durable tool/weapon, identified by the material's last word (e.g. "iron sword" → sword).
    private static readonly HashSet<string> ToolWords =
        new() { "sword", "bow", "pickaxe", "axe", "spade", "shovel", "shears", "hoe", "rod" };

    private static bool IsTool(string material)
    {
        var parts = material.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 0 && ToolWords.Contains(parts[^1]);
    }

    /// <inheritdoc cref="Apply(MapXml, IReadOnlyCollection{string}?)"/>
    public static void Apply(MapXml m) => Apply(m, null);

    /// <summary>Sets the standard item and tool rules, the kill reward include and hunger off, replacing the lists.</summary>
    /// <param name="m">The map, changed in place.</param>
    /// <param name="clutter">Drops no kit hands out, added to <c>itemremove</c>.</param>
    public static void Apply(MapXml m, IReadOnlyCollection<string>? clutter)
    {
        var spawned = m.Spawns.Select(spawn => spawn.Kit).FirstOrDefault(id => id.Length > 0);
        if ((m.Kits.FirstOrDefault(kit => kit.Id == spawned) ?? m.Kits.FirstOrDefault()) is { } kit)
        {
            // The spawn kit's build blocks are the stacked items (wood, the team-coloured accent block);
            // tools/weapons/consumables come as a single item. Keep the WHOLE loadout on death — single items
            // AND blocks (docs/pgm/template.xml keeps `wood` + `stained clay` in <itemkeep>); farming *placed*
            // blocks is prevented by the block-drops chance=0 rule below, not by removing them on death (which
            // would leave players without building material). Only the team armour is dropped — the kit
            // re-applies it — so <itemremove> is just the armour (+ the terrain drops added later).
            var keep = kit.Items.Where(i => !BuiltWith.Is(i.Item.Material)).Select(i => i.Item.Material)
                .Where(s => s.Length > 0 && !(m.Rage && s == "arrow")).ToList();
            var blocks = kit.Items.Where(i => BuiltWith.Is(i.Item.Material)).Select(i => i.Item.Material).Distinct().ToList();
            m.ItemKeep = keep.Concat(blocks).Distinct().ToList();
            m.ToolRepair = keep.Where(IsTool).Distinct().ToList();
            m.ItemRemove = kit.Armor.Select(a => a.Item.Material).Concat(m.Rage ? ["arrow"] : [])
                .Where(s => s.Length > 0).Distinct().ToList();

            // The place-and-break trick: a kit block breaks into nothing (a single drop at chance 0 replaces
            // its natural drop), so players can't mine fresh building material off what they place.
            if (blocks.Count > 0)
                m.BlockDropRules.Add(new BlockDropRule
                {
                    FilterMaterials = blocks,
                    Items = [new BlockDropItem { Material = blocks[0], Chance = 0.0 }],
                });

            // Default kill-reward: a stack of building blocks per kill (the kit's blocks — wood + the
            // team-coloured block) on top of the golden-apple include. Amounts match the corpus norm
            // (~24 blocks across ~2 items: a neutral block at 16, a team-coloured one at 8).
            var rewardItems = kit.Items
                .Where(i => BuiltWith.Is(i.Item.Material))
                .Select(i => new ItemSpec
                {
                    Material = i.Item.Material, Damage = i.Item.Damage, TeamColor = i.Item.TeamColor,
                    Amount = i.Item.TeamColor ? 8 : 16,
                })
                .ToList();
            if (m.Rage) rewardItems.Add(new ItemSpec { Material = "arrow", Amount = 1 });
            if (rewardItems.Count > 0) m.KillRewards = [new KillReward { Items = rewardItems }];
        }
        if (clutter is { Count: > 0 })
            m.ItemRemove = m.ItemRemove.Concat(clutter.Where(item => !m.ItemKeep.Contains(item))).Distinct().ToList();
        m.ItemRemove = m.ItemRemove.Concat(DestroyDrops(m)).Distinct().ToList();
        if (!m.Rage && !m.Includes.Contains(KillRewardInclude)) m.Includes.Insert(0, KillRewardInclude);
        m.HungerDepletion = "off";
    }

    /// <summary>Every material a destroy objective <b>ever is</b> — what each monument and core starts as, and
    /// what every rung of the mode ladder turns it into — so none of it survives being broken as an item.
    ///
    /// <para><b>This is what stops a monument being rebuilt, and it is the only thing that can stop a core
    /// being plugged.</b> Breaking obsidian with the diamond pick a destroy kit hands out drops obsidian, and
    /// PGM lets the owning team place it back (<c>repairable</c> defaults true); a core has no
    /// <c>repairable</c> at all, and a block put back into its casing passes every check PGM makes. Cancelling
    /// the item at its spawn is upstream of both: the block never becomes something anyone can pick up.</para>
    ///
    /// <para>The corpus is near-unanimous. 309 of the 313 DTM/DTC maps in <c>CommunityMaps</c> and
    /// <c>PublicMaps</c> carry an <c>&lt;item-remove&gt;</c>, 202 of them list obsidian, and 190 list every
    /// material their objectives ever are — the ladder's included, which is why this reads the modes and not
    /// just the starting block. <c>alpine_mining_ii</c> removes obsidian, beacon and coal block and states
    /// <c>repairable="false"</c> besides.</para></summary>
    private static IEnumerable<string> DestroyDrops(MapXml m)
    {
        foreach (var destroyable in m.Destroyables)
            foreach (var material in destroyable.Materials.Split([';', ','], StringSplitOptions.RemoveEmptyEntries))
                if (Named(material) is { } name) yield return name;

        // A core states no material when it is obsidian, which is what CoreModule falls back to.
        foreach (var core in m.Cores)
            yield return Named(core.Material) ?? "obsidian";

        foreach (var mode in m.Modes)
            if (Named(mode.Material) is { } name) yield return name;
    }

    /// <summary>A match pattern as the item name it removes: the block, without the data nibble a
    /// <c>&lt;item&gt;</c> does not need to name a dropped stack. Empty and whitespace answer null.</summary>
    private static string? Named(string material)
    {
        var name = material.Split(':')[0].Trim();
        return name.Length > 0 ? name : null;
    }
}
