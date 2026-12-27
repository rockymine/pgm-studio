using PgmStudio.Vocabulary;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using PgmStudio.Geom;

namespace PgmStudio.Pgm;

/// <summary>North-level PGM map.xml parser.</summary>
public sealed partial class MapParser
{
    private readonly XElement _root;
    private readonly IncludeLibrary? _includes;
    private readonly RegionParser _regionParser = new();
    private readonly FilterParser _filterParser = new();

    private MapParser(XElement root, IncludeLibrary? includes = null) => (_root, _includes) = (root, includes);

    /// <summary>
    /// Parse a <c>map.xml</c>. With no <paramref name="includes"/> library the map is read exactly as it is
    /// written, and whatever its <c>&lt;include&gt;</c> references define stays outside the document
    /// (<see cref="MapXml.Includes"/> records them; the export's <c>ED5</c> check complains).
    ///
    /// <para>With a library, the fragments are spliced in first, so the result describes the map <b>as the
    /// server plays it</b> rather than as its author wrote it. That is an <b>analysis</b> read and must not be
    /// re-exported: the include references are still recorded and still emitted, so writing a resolved map back
    /// out would emit the fragments' content inline <i>and</i> reference them again. Export parses without a
    /// library, which is the default.</para>
    /// </summary>
    public static MapXml Parse(string xmlPath, IncludeLibrary? includes = null)
    {
        var doc = XDocument.Load(xmlPath, LoadOptions.None);
        return new MapParser(doc.Root!, includes).ParseInternal();
    }

    /// <inheritdoc cref="Parse(string, IncludeLibrary?)"/>
    public static MapXml ParseXmlString(string xml, IncludeLibrary? includes = null)
    {
        var doc = XDocument.Parse(xml, LoadOptions.None);
        return new MapParser(doc.Root!, includes).ParseInternal();
    }

    // The studio targets PGM's id-based regions/filters/kits, introduced in proto 1.4.0, and reads
    // pre-"flattening" (pre-1.13) numeric-block worlds.
    private static readonly Version MinProto = new(1, 4, 0);
    private static readonly Version FirstModernServer = new(1, 13, 0);   // the 1.13 block-id "flattening"

    // PGM's objective modules: the root elements whose module adds a non-auxiliary gamemode when it parses.
    private static readonly Dictionary<string, string> ObjectiveModules = new()
    {
        ["wools"] = "CTW",
        ["destroyables"] = "DTM",
        ["cores"] = "DTC",
        ["control-points"] = "CP/KOTH",
        ["king"] = "KOTH",
        ["payloads"] = "Payload",
        ["flags"] = "CTF",
        ["score"] = "TDM",
    };

    // The subset we actually read. A listed-but-unread module is an objective the map would lose on
    // round-trip with no error, so its presence rejects the map instead. `control-points` and `king` are
    // one PGM module under two spellings and arrive together; `payloads` is the third spelling and does
    // not, because a payload is a furnace minecart players push around the board and none of the geometry
    // that describes one is read.
    private static readonly HashSet<string> ParsedObjectiveModules =
        ["wools", "destroyables", "cores", "control-points", "king", "score", "flags"];

    // Reject maps outside the supported range up front rather than silently mis-parsing them: the
    // positional format below proto 1.4.0 (anonymous teams, no region/filter ids), modern worlds whose
    // 1.13+ palette chunks the Anvil reader cannot decode, and maps whose objective we cannot represent.
    private void EnsureSupported()
    {
        var protoText = _root.Attribute("proto")?.Value;
        if (protoText is null || !Version.TryParse(protoText, out var proto))
            throw new UnsupportedMapException(protoText is null
                ? "the map states no `proto`"
                : $"`proto` '{protoText}' is not a version");
        if (proto < MinProto)
            throw new UnsupportedMapException(
                $"`proto` {protoText} is less than {MinProto}");

        var serverText = _root.Attribute("min-server-version")?.Value;
        if (serverText is not null && Version.TryParse(serverText, out var server) && server >= FirstModernServer)
            throw new UnsupportedMapException(
                $"`min-server-version` {serverText} is at least {FirstModernServer}");

        EnsureObjectivesReadable();
        EnsureRegionsReadable();
    }

    /// <summary>PGM region types the parser does not read. A region the parser drops leaves the rule that names
    /// it with no region, and a rule with no region is read as applying everywhere — so an unread region is
    /// not a smaller map, it is a wrong one, and it is refused here instead.</summary>
    private static readonly string[] UnreadRegionTypes = ["resize"];

    private void EnsureRegionsReadable()
    {
        var unread = _root.Descendants().Select(e => e.Name.LocalName)
            .Where(UnreadRegionTypes.Contains).Distinct().ToList();
        if (unread.Count == 0) return;
        throw new UnsupportedMapException(
            $"the map uses region {string.Join(", ", unread)}, which the studio does not read");
    }

    // An objective module we do not read would be dropped in silence: the map parses, exports, and plays
    // without its goal. Reject it instead — the objective is the map.
    private void EnsureObjectivesReadable()
    {
        var unread = _root.Elements()
            .Select(e => e.Name.LocalName)
            .Where(t => ObjectiveModules.ContainsKey(t) && !ParsedObjectiveModules.Contains(t))
            .Distinct()
            .Select(t => $"`{t}`")
            .ToList();
        // A score box is read, but the items one redeems are not: a box that pays for them would export as a
        // box that pays for nothing, so the gate looks one level into <score> for them.
        if (_root.Elements("score").SelectMany(s => s.Elements("box")).Any(box => box.Element("redeemables") is not null))
            unread.Add("`redeemables` of a score `box`");
        if (unread.Count == 0) return;

        throw new UnsupportedMapException(
            $"the map states goal {string.Join(", ", unread)}, which the studio does not read");
    }

    private MapXml ParseInternal()
    {
        // The supported-range gates read the map's OWN body, before any fragment is spliced. A module arriving
        // from an include is not at risk of being lost on round-trip — the export re-emits the reference, and
        // the server resolves it again — so the unread-objective gate, which exists to stop exactly that silent
        // loss, has nothing to catch there. Gating after the splice would reject 82 corpus maps that today
        // parse and re-export perfectly.
        EnsureSupported();

        // The referenced ids are recorded before splicing removes the elements, so a resolved map still knows
        // (and still re-emits) what it pulled in.
        var referenced = ParseIncludes();
        var resolved = _includes?.Splice(_root) ?? [];

        ResolveVariants(_root);
        ResolveConstants(_root);

        var data = new MapXml
        {
            Name = GetText("name", ""),
            Version = GetText("version", ""),
            DeclaredGamemode = GetTextList("gamemode"),
            Objective = GetText("objective", ""),
            Created = GetText("created", ""),
            Phase = GetText("phase", ""),
            Authors = ParseAuthors(),
            Teams = ParseTeams(),
            Kits = ParseKits(),
        };
        (data.Spawns, data.ObserverSpawn) = ParseSpawns();

        // EVERY <filters>/<regions> block, not the first. A map written by hand has one of each, but a
        // resolved one has the fragments' blocks beside its own, and reading only the first would silently
        // drop whichever lost the race — the map's own, when a fragment was spliced ahead of it. Both parsers
        // accumulate into one registry, so repeated blocks merge the way PGM merges them, and apply rules
        // concatenate in document order because PGM stops at the first rule that decides.
        data.Filters = _filterParser.Registry();
        foreach (var filtersElem in _root.Elements("filters"))
            data.Filters = _filterParser.ParseFiltersElem(filtersElem);

        data.Regions = _regionParser.Registry();
        foreach (var regionsElem in _root.Elements("regions"))
        {
            var (regions, applyRules) = _regionParser.ParseRegionsElem(regionsElem);
            data.Regions = regions;
            data.ApplyRules.AddRange(applyRules);
        }

        ResolveSpawnRegions(data);

        data.Wools = ParseWools(data.Regions);
        data.Modes = ParseModes();
        data.Destroyables = ParseDestroyables();
        data.Cores = ParseCores();
        data.ControlPoints = ParseControlPoints();
        (data.Flags, data.FlagPosts, data.FlagNets) = ParseFlags();
        data.Portals = ParsePortals();
        data.Damage = ParseDamage();
        data.Score = ParseScore();
        data.TimeLimit = ParseTimeLimit();
        (data.Respawn, data.Respawns) = ParseRespawns();
        data.Blitz = ParseBlitz();
        data.Rage = _root.Element("rage") is not null;
        data.ItemKeep = ParseMaterials("itemkeep", "item");
        data.ItemRemove = ParseMaterials("itemremove", "item");
        data.ToolRepair = ParseMaterials("toolrepair", "tool");
        data.HungerDepletion = _root.Elements("hunger").Elements("depletion").Select(e => Xml.Text(e).Trim()).LastOrDefault();
        data.Players = ParsePlayers();
        data.DisabledDamage = ParseDisabledDamage();
        data.Rules = [.. _root.Elements("rules").Elements("rule").Select(rule => Xml.Text(rule).Trim()).Where(rule => rule.Length > 0)];
        data.Timelock = _root.Elements("timelock").Concat(_root.Elements("world").Elements("timelock")).Select(lockAt => Xml.Text(lockAt).Trim()).LastOrDefault();
        data.TimeSet = _root.Elements("world").Elements("timeset").Select(time => Xml.Text(time).Trim()).LastOrDefault();
        data.KillRewards = ParseKillRewards(data.Kits);
        // After the variants and constants are resolved, because the gate reads the shop content itself and
        // the corpus writes whole categories inside an <if variant>.
        EnsureShopsReadable();
        data.Shops = ParseShops();
        data.Shopkeepers = ParseShopkeepers();
        data.Spawners = ParseSpawners();
        data.Renewables = ParseRenewables();
        data.BlockDropRules = ParseBlockDropRules();
        data.MaxBuildHeight = ParseMaxBuildHeight();
        data.Includes = referenced;
        data.ResolvedIncludes = [.. resolved];
        data.Fills = ParseFills();
        data.Constants = _constants;
        return data;
    }

    // <include id="…"/> — the id only. The fragment's body lives in the server's includes directory, so
    // recording the reference is the most that can be known here; what the map means by it stays unread.
    // PGM also splices a `global` include into every map that no map.xml mentions, and that one is invisible
    // from the document too.
    private List<string> ParseIncludes() =>
        [.. _root.Descendants("include")
              .Select(e => Xml.Get(e, "id"))
              .Where(id => id.Length > 0)];

    // <fill> leaves anywhere under <actions>, which nests them under <action> or lists them directly.
    private List<FillAction> ParseFills()
    {
        var actionBlocks = _root.Elements("actions").ToList();
        // <trigger action="id" filter="…"/> fires an action declared elsewhere, so the condition has to be
        // carried back to the fills inside that action rather than read from where they sit.
        var triggerByAction = actionBlocks
            .SelectMany(a => a.Descendants("trigger"))
            .Where(t => Xml.Get(t, "action").Length > 0)
            .GroupBy(t => Xml.Get(t, "action"))
            .ToDictionary(g => g.Key, g => TriggerCondition(g.First()));

        return [.. actionBlocks
            .SelectMany(a => a.Descendants("fill"))
            .Select(f => new FillAction
            {
                Id = Xml.Get(f, "id"),
                RegionId = Xml.Get(f, "region"),
                Material = Xml.Get(f, "material"),
                FilterId = Xml.Get(f, "filter"),
                Trigger = FillTrigger(f, triggerByAction),
            })];
    }

    // The condition a fill runs under, looked up from the outside in: the trigger that encloses it, else the
    // trigger that names the action it sits in. Empty when neither states one in a form read here.
    private static string FillTrigger(XElement fill, IReadOnlyDictionary<string, string> triggerByAction)
    {
        foreach (var ancestor in fill.Ancestors())
        {
            if (ancestor.Name.LocalName == "trigger") return TriggerCondition(ancestor);
            if (ancestor.Name.LocalName == "action" && Xml.Get(ancestor, "id") is { Length: > 0 } actionId)
                return triggerByAction.GetValueOrDefault(actionId, "");
        }
        return "";
    }

    // A trigger states its condition either as a filter reference or as an inline <after duration="…">
    // countdown, and the duration is the more useful of the two when both are present.
    private static string TriggerCondition(XElement trigger)
    {
        if (trigger.Descendants("after").FirstOrDefault() is { } after
            && Xml.Get(after, "duration") is { Length: > 0 } duration) return duration;
        return Xml.Get(trigger, "filter");
    }

    // ── variant / constant preprocessing ────────────────────────────────────────────
    private static void ResolveVariants(XElement element)
    {
        foreach (var child in element.Elements().ToList()) ResolveVariants(child);

        var newChildren = new List<XElement>();
        var changed = false;
        foreach (var child in element.Elements().ToList())
        {
            var tag = child.Name.LocalName;
            if (tag is "if" or "unless")
            {
                changed = true;
                var variants = Xml.Get(child, "variant", "").Split(',').Select(v => v.Trim()).ToHashSet();
                var include = (tag == "if" && variants.Contains("default")) || (tag == "unless" && !variants.Contains("default"));
                if (include) newChildren.AddRange(child.Elements());
            }
            else newChildren.Add(child);
        }
        if (changed)
        {
            foreach (var c in newChildren) c.Remove();
            element.RemoveNodes();
            foreach (var c in newChildren) element.Add(c);
        }
    }

    // The constants declared in the document, id → value, in the order the resolver read them. Retained past
    // substitution: a map that declares a constant it never interpolates is tuning a rule an include owns.
    private Dictionary<string, string> _constants = new(StringComparer.Ordinal);

    private void ResolveConstants(XElement root)
    {
        var constants = new Dictionary<string, string>(StringComparer.Ordinal);
        _constants = constants;
        foreach (var elem in root.Descendants("constant"))
        {
            var cid = Xml.Get(elem, "id", "").Trim();
            if (cid.Length > 0) constants[cid] = Xml.Text(elem).Trim();
        }
        if (constants.Count == 0) return;

        string Sub(string value) => ConstantPattern().Replace(value,
            m => constants.GetValueOrDefault(m.Groups[1].Value, m.Value));

        foreach (var elem in root.DescendantsAndSelf())
            foreach (var attr in elem.Attributes().ToList())
                if (attr.Value.Contains("${"))
                    attr.Value = Sub(attr.Value);
    }

    [GeneratedRegex(@"\$\{([^}]+)\}")]
    private static partial Regex ConstantPattern();

    // ── simple helpers ──────────────────────────────────────────────────────────────
    private string GetText(string tag, string def = "")
    {
        var elem = _root.Elements(tag).FirstOrDefault();
        if (elem is null) return def;
        var t = Xml.Text(elem);
        return t.Length > 0 ? t : def;
    }

    // Every occurrence of a repeated element, not the first — PGM reads <gamemode> this way
    // (MapInfoImpl.parseGamemodes loops root.getChildren("gamemode")), so a corpus map declaring several
    // must keep all of them rather than silently dropping every one after the first.
    private List<string> GetTextList(string tag) =>
        [.. _root.Elements(tag).Select(Xml.Text).Where(t => t.Length > 0)];

    private static string NonEmpty(string s, string def) => string.IsNullOrEmpty(s) ? def : s;

    private static Vec3 Coords3OrZero(string s)
    {
        var c = Xml.Coords3(s);
        return new Vec3(Xml.Or0(c[0]), Xml.Or0(c[1]), Xml.Or0(c[2]));
    }

    // ── sections ────────────────────────────────────────────────────────────────────
    /// <summary>The authors and contributors. A person is an account (<c>uuid</c>) <b>or</b> a pseudonym (the
    /// element's own text) — PGM takes either and requires one, so reading only the uuid dropped every
    /// name-only author a map declared and lost them on round-trip.</summary>
    private List<Author> ParseAuthors()
    {
        var authors = new List<Author>();
        void Read(string blockTag, string itemTag, string role)
        {
            foreach (var elem in (_root.Elements(blockTag).FirstOrDefault()?.Elements(itemTag) ?? []))
            {
                var (uuid, name) = (Xml.Get(elem, "uuid", ""), (elem.Value ?? "").Trim());
                if (uuid.Length == 0 && name.Length == 0) continue;
                authors.Add(new Author
                {
                    Uuid = uuid,
                    Name = name,
                    Role = role,
                    Contribution = Xml.Get(elem, "contribution", ""),
                });
            }
        }
        Read("authors", "author", "author");
        Read("contributors", "contributor", "contributor");
        return authors;
    }

    private List<Team> ParseTeams()
    {
        var teams = new List<Team>();
        var teamsElem = _root.Elements("teams").FirstOrDefault();
        if (teamsElem is null) return teams;
        foreach (var t in teamsElem.Elements("team"))
            teams.Add(new Team
            {
                Id = Xml.Get(t, "id", ""),
                Color = Xml.Get(t, "color", ""),
                MaxPlayers = Xml.IntAttr(t, "max", 0),
                MinPlayers = Xml.IntAttr(t, "min", 0),
                Name = Xml.Text(t),
                DyeColor = Xml.Get(t, "dye-color", ""),
            });
        return teams;
    }

    private List<string> ParseMaterials(string block, string item) =>
        [.. _root.Elements(block).Elements(item).Select(e => Xml.Text(e).Trim()).Where(material => material.Length > 0)];

    private PlayerLimits? ParsePlayers()
    {
        if (_root.Element("players") is not { } players) return null;
        int? Number(string name) => int.TryParse(Xml.Get(players, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;
        return new PlayerLimits
        {
            Min = Number("min"), Max = Number("max"), MaxOverfill = Number("max-overfill"),
            Colors = Stated(players, "colors"), ShowNameTags = Stated(players, "show-name-tags"),
        };
    }

    private List<DisabledDamage> ParseDisabledDamage() =>
        [.. _root.Elements("disabledamage").Elements("damage").Select(damage => new DisabledDamage
        {
            Cause = Xml.Text(damage).Trim(),
            Ally = Stated(damage, "ally"), Self = Stated(damage, "self"),
            Enemy = Stated(damage, "enemy"), Other = Stated(damage, "other"),
        })];

    private static bool? Stated(XElement element, string name) =>
        element.Attribute(name) is null ? null : Xml.BoolAttr(element, name);

    /// <summary>The kit elements the studio reads into <see cref="Kit"/>'s own fields; every other one is
    /// carried.</summary>
    private static readonly HashSet<string> ReadKitElements =
        ["item", "helmet", "chestplate", "leggings", "boots", "effect", "clear", "max-health"];

    private List<Kit> ParseKits() =>
        [.. _root.Elements("kits").SelectMany(block => block.Elements("kit"))
            .Select(kitElem => ParseKit(kitElem, Xml.Get(kitElem, "id", "")))
            .OfType<Kit>()];

    /// <summary>One kit under <paramref name="kitId"/>; null where it has no id or states nothing the studio
    /// reads.</summary>
    private static Kit? ParseKit(XElement kitElem, string kitId)
    {
        if (kitId.Length == 0) return null;

        var items = new List<KitItem>();
        foreach (var itemElem in kitElem.Elements("item"))
        {
            var item = ParseItemSpec(itemElem);
            if (item.Material.Length == 0) continue;
            if (Xml.GetOrNull(itemElem, "slot") is not { } stated) items.Add(new KitItem { Item = item });
            else if (int.TryParse(stated, NumberStyles.Integer, CultureInfo.InvariantCulture, out var slot)) items.Add(new KitItem { Slot = slot, Item = item });
        }

        var armor = new List<KitArmor>();
        foreach (var slotName in new[] { "helmet", "chestplate", "leggings", "boots" })
        {
            var armorElem = kitElem.Elements(slotName).FirstOrDefault();
            if (armorElem is null) continue;
            var piece = ParseItemSpec(armorElem);
            if (piece.Material.Length == 0) continue;
            armor.Add(new KitArmor { SlotName = slotName, Item = piece });
        }

        // The kit's OWN effects: what the player gains for being given the kit, which is a different
        // subject from the effects a potion item in it carries (those are on the item).
        var effects = ParsePotionEffects(kitElem);

        var clear = kitElem.Element("clear") is not null;
        var maxHealth = kitElem.Element("max-health") is { } health
            && double.TryParse(Xml.Text(health).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var hp) ? hp : (double?)null;

        // Everything else a kit states is carried as written, so the map is written back as it plays.
        var attributes = kitElem.Attributes()
            .Where(attribute => attribute.Name.LocalName is not ("id" or "force"))
            .ToDictionary(attribute => attribute.Name.LocalName, attribute => attribute.Value);
        var elements = kitElem.Elements()
            .Where(child => !ReadKitElements.Contains(child.Name.LocalName))
            .Select(child => child.ToString(SaveOptions.DisableFormatting))
            .ToList();
        if (!clear && items.Count == 0 && armor.Count == 0 && effects.Count == 0 && maxHealth is null
            && attributes.Count == 0 && elements.Count == 0) return null;
        return new Kit
        {
            Id = kitId, Force = Xml.BoolAttr(kitElem, "force"), Clear = clear, Items = items, Armor = armor,
            Effects = effects, MaxHealth = maxHealth, CarriedAttributes = attributes, CarriedElements = elements,
        };
    }

    /// <summary>
    /// What a kill pays: every <c>&lt;kill-reward&gt;</c> under either spelling, in or out of a group
    /// (<c>docs/pgm/match.md</c>). A kit written inside a reward joins <paramref name="kits"/>; a childless
    /// <c>&lt;kit id&gt;</c> there is a reference, as PGM reads one.
    /// </summary>
    private List<KillReward> ParseKillRewards(List<Kit> kits) =>
    [
        .. Xml.FlattenSpellings(_root, ["kill-rewards", "killrewards"], ["kill-reward", "killreward"]).Select((leaf, i) =>
        {
            var key = $"__kill_reward_{i}";
            var reward = new KillReward
            {
                Items = [.. leaf.Element.Elements("item").Select(ParseItemSpec).Where(item => item.Material.Length > 0)],
                FilterId = FilterProperty(leaf, "filter", $"{key}_filter"),
                KitId = leaf.Get("kit"),
                Action = leaf.Get("action"),
                VictimAction = leaf.Get("victim-action"),
            };
            if (leaf.Element.Element("kit") is { } kitElem)
            {
                var id = Xml.Get(kitElem, "id");
                var reference = kitElem.Attribute("parent") is null && kitElem.Attribute("parents") is null && !kitElem.HasElements;
                if (!reference && ParseKit(kitElem, id.Length > 0 ? id : $"{key}_kit") is { } kit)
                {
                    kits.Add(kit);
                    id = kit.Id;
                }
                reward.KitId = reference || kits.Any(k => k.Id == id) ? id : "";
            }
            return reward;
        }),
    ];

    // PGM's item flags, each hidden by writing show-<word>="false" and shown by default.
    private static readonly string[] ItemFlagWords =
        ["attributes", "enchantments", "unbreakable", "can-destroy", "can-place-on", "other"];

    // The material-matcher children that name a whole class of blocks rather than one material. PGM treats
    // all-materials and all-items as one thing and material and item as another, so each pair collapses to
    // the first spelling and the writer emits that.
    private static readonly Dictionary<string, string> MatcherWords = new()
    {
        ["all-materials"] = "all-materials", ["all-items"] = "all-materials", ["all-blocks"] = "all-blocks",
    };

    /// <summary>
    /// One item stack off whatever element carries it — a kit item, a kit's armour piece, a shop category's
    /// icon or a shop icon. One reader, because the stack is one statement wherever it is written
    /// (<see cref="ItemSpec"/>); what differs between the four is the element around it.
    /// <para>The material is taken from the attribute first and the element's own text second, which is
    /// PGM's order and what lets <c>&lt;item&gt;gold ingot&lt;/item&gt;</c> and
    /// <c>&lt;item material="gold ingot"/&gt;</c> both be a stack.</para>
    /// </summary>
    private static ItemSpec ParseItemSpec(XElement e)
    {
        var spec = new ItemSpec
        {
            Material = (Xml.GetOrNull(e, "material") ?? Xml.Text(e)).Trim(),
            Amount = Xml.IntAttr(e, "amount", 1),
            Damage = Xml.IntAttr(e, "damage", 0),
            Name = Xml.Get(e, "name"),
            Lore = Xml.Get(e, "lore"),
            Color = Xml.Get(e, "color"),
            Enchantments = CollectEnchantments(e),
            StoredEnchantments = CollectEnchantments(e, "stored-"),
            Unbreakable = Xml.BoolAttr(e, "unbreakable"),
            TeamColor = Xml.BoolAttr(e, "team-color"),
            PreventSharing = Xml.BoolAttr(e, "prevent-sharing"),
            Locked = Xml.BoolAttr(e, "locked"),
            Projectile = Xml.Get(e, "projectile"),
            Consumable = Xml.Get(e, "consumable"),
            Effects = ParsePotionEffects(e),
            CanPlaceOn = MaterialMatcher(e, "can-place-on"),
            CanDestroy = MaterialMatcher(e, "can-destroy"),
        };
        foreach (var word in ItemFlagWords)
            if (Xml.GetOrNull(e, $"show-{word}") is { } raw && !Xml.BoolAttr(e, $"show-{word}", true)) spec.Hidden.Add(word);
        foreach (var attr in e.Elements("attribute"))
            spec.Attributes.Add(new ItemAttribute
            {
                Attribute = Xml.Text(attr).Trim(),
                Operation = Xml.Get(attr, "operation"),
                Amount = double.TryParse(Xml.Get(attr, "amount", "0"), NumberStyles.Float, CultureInfo.InvariantCulture, out var amount) ? amount : 0,
            });
        return spec;
    }

    // <effect duration=… amplifier=…>type</effect> children, direct only: a kit's are the kit's and an
    // item's are the item's, and neither inherits the other's.
    private static List<PotionEffect> ParsePotionEffects(XElement e)
    {
        var effects = new List<PotionEffect>();
        foreach (var effElem in e.Elements("effect"))
        {
            var type = Xml.Text(effElem).Trim();
            if (type.Length == 0) continue;
            effects.Add(new PotionEffect { Type = type, Duration = Xml.Get(effElem, "duration"), Amplifier = Xml.IntAttr(effElem, "amplifier", 0) });
        }
        return effects;
    }

    // A material matcher child (<can-place-on>, <can-destroy>): each entry is a material pattern, or one of
    // the words naming a whole class (MatcherWords). An unrecognised child is left out here and refuses the
    // map where the element is a shop's (EnsureShopsReadable).
    private static List<string> MaterialMatcher(XElement e, string name)
    {
        var words = new List<string>();
        foreach (var wrapper in e.Elements(name))
            foreach (var child in wrapper.Elements())
            {
                var tag = child.Name.LocalName;
                if (MatcherWords.TryGetValue(tag, out var word)) words.Add(word);
                else if (tag is "material" or "item" && Xml.Text(child).Trim() is { Length: > 0 } material) words.Add(material);
            }
        return words;
    }

    /// <summary>
    /// The enchantments an element states, in either spelling, as a comma-joined <c>name:level</c> list.
    /// PGM reads a <c>;</c>-separated attribute and repeated child elements and merges them, under a prefix
    /// that is empty for what is applied to the item and <c>stored-</c> for what an enchanted book holds.
    /// </summary>
    private static string CollectEnchantments(XElement elem, string prefix = "")
    {
        var parts = new List<string>();
        var attr = Xml.Get(elem, $"{prefix}enchantment", "").Trim();
        if (attr.Length > 0)
            foreach (var rawToken in attr.Split(';'))
            {
                var token = rawToken.Trim();
                if (token.Length == 0) continue;
                string name; int level;
                var idx = token.LastIndexOf(':');
                if (idx >= 0)
                {
                    name = token[..idx].Trim().Replace(' ', '_');
                    level = int.TryParse(token[(idx + 1)..].Trim(), out var lv) ? lv : 1;
                }
                else { name = token.Replace(' ', '_'); level = 1; }
                parts.Add($"{name}:{level}");
            }
        foreach (var child in elem.Elements($"{prefix}enchantment"))
        {
            var name = Xml.Text(child).Trim().Replace(' ', '_');
            var level = int.TryParse(Xml.Get(child, "level", "1"), out var lv) ? lv : 1;
            if (name.Length > 0) parts.Add($"{name}:{level}");
        }
        return string.Join(",", parts);
    }

    private (List<Spawn>, Spawn?) ParseSpawns()
    {
        var spawns = new List<Spawn>();
        Spawn? observer = null;
        var syntheticIds = new HashSet<string>();
        foreach (var spawnsElem in _root.Elements("spawns"))
        {
            var inherited = new SpawnInheritance(Xml.Get(spawnsElem, "kit", ""), StatedYaw(spawnsElem, 0.0),
                Xml.BoolAttr(spawnsElem, "spread"), Xml.BoolAttr(spawnsElem, "safe"));
            var (spawnElems, defaultElem) = CollectSpawnElements(spawnsElem, inherited);
            foreach (var (spawnElem, spawnInheritance) in spawnElems)
                spawns.Add(ParseSpawnElement(spawnElem, spawnInheritance, syntheticIds));
            if (observer is null && defaultElem is { } observerElem)
                observer = ParseSpawnElement(observerElem.Element, observerElem.Inherited, syntheticIds);
        }
        return (spawns, observer);
    }

    private readonly record struct SpawnInheritance(string Kit, double Yaw, bool Spread, bool Safe);

    private (List<(XElement Element, SpawnInheritance Inherited)>, (XElement Element, SpawnInheritance Inherited)?) CollectSpawnElements(
        XElement parent, SpawnInheritance inherited)
    {
        var results = new List<(XElement, SpawnInheritance)>();
        (XElement, SpawnInheritance)? defaultElem = null;
        foreach (var child in parent.Elements())
        {
            switch (child.Name.LocalName)
            {
                case "spawn": results.Add((child, inherited)); break;
                case "default": defaultElem ??= (child, inherited); break;
                case "spawns":
                    var nestedInheritance = new SpawnInheritance(
                        NonEmpty(Xml.Get(child, "kit", ""), inherited.Kit), StatedYaw(child, inherited.Yaw),
                        Xml.BoolAttr(child, "spread", inherited.Spread), Xml.BoolAttr(child, "safe", inherited.Safe));
                    var (nested, nestedDefault) = CollectSpawnElements(child, nestedInheritance);
                    results.AddRange(nested);
                    defaultElem ??= nestedDefault;
                    break;
            }
        }
        return (results, defaultElem);
    }

    private Spawn ParseSpawnElement(XElement elem, SpawnInheritance inherited, HashSet<string> syntheticIds)
    {
        var team = Xml.Get(elem, "team", "");
        var yaw = StatedYaw(elem, inherited.Yaw);
        var syntheticBase = team.Length > 0 ? $"__spawn_{team}" : "__observer_spawn";
        string NextSyntheticId()
        {
            var id = FreeName.For(syntheticBase, syntheticIds);
            syntheticIds.Add(id);
            return id;
        }

        var regions = new List<SpawnRegion>();
        if (Xml.Get(elem, "region", "") is { Length: > 0 } reference)
            regions.Add(new SpawnRegion { Region = new Region { Type = "reference", RefId = reference }, Yaw = yaw });
        foreach (var wrapper in elem.Elements("region"))
            if (_regionParser.ParseSpawnRegion(wrapper, NextSyntheticId()) is { } region)
                regions.Add(new SpawnRegion { Region = region, Yaw = StatedYaw(wrapper, yaw) });
        foreach (var block in elem.Elements("regions"))
        {
            var blockYaw = StatedYaw(block, yaw);
            foreach (var child in block.Elements())
            {
                var childYaw = StatedYaw(child, blockYaw);
                foreach (var region in _regionParser.ParseSpawnRegionsChild(child, NextSyntheticId()))
                    regions.Add(new SpawnRegion { Region = region, Yaw = childYaw });
            }
        }

        return new Spawn
        {
            Team = team, Kit = NonEmpty(Xml.Get(elem, "kit", ""), inherited.Kit), Regions = regions,
            Spread = Xml.BoolAttr(elem, "spread", inherited.Spread), Safe = Xml.BoolAttr(elem, "safe", inherited.Safe),
        };
    }

    private static double StatedYaw(XElement elem, double inherited) =>
        double.TryParse(Xml.Get(elem, "yaw", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var yaw) ? yaw : inherited;

    private void ResolveSpawnRegions(MapXml data)
    {
        foreach (var spawn in data.Spawns.Append(data.ObserverSpawn).OfType<Spawn>())
            foreach (var place in spawn.Regions)
                if (place.Region is { Type: "reference" } reference)
                    place.Region = _regionParser.ResolveReference(reference.RefId ?? "") ?? place.Region;
    }

    private List<Wool> ParseWools(Dictionary<string, Region> regions)
    {
        var wools = new List<Wool>();
        foreach (var wool in Xml.Flatten(_root, "wools", "wool"))
        {
            var (monument, monumentRegionId) = ResolveMonument(wool, regions);
            wools.Add(new Wool
            {
                Team = wool.Get("team"),
                Color = wool.Get("color"),
                Location = Coords3OrZero(wool.Get("location", "0,0,0")),
                Monument = monument,
                MonumentRegionId = monumentRegionId,
            });
        }
        return wools;
    }

    private (Vec3, string?) ResolveMonument(InheritedElement wool, Dictionary<string, Region> regions)
    {
        foreach (var path in new[] { ("monument", "block"), ("monument", "point") })
        {
            var child = wool.Element.Elements(path.Item1).FirstOrDefault()?.Elements(path.Item2).FirstOrDefault();
            // A block states its vector as an attribute or as text; a point only as text, which is what PGM's
            // own two parsers read (RegionParser.parseBlock / parsePoint).
            var stated = child is null ? "" : path.Item2 == "block" ? Xml.BlockVector(child) : Xml.Text(child);
            if (stated.Length > 0) return (Coords3OrZero(stated), null);
        }
        var monumentRef = wool.GetOrNull("monument");
        if (monumentRef is not null && monumentRef.Length > 0
            && BlockOf(monumentRef, regions, []) is { } referenced)
            return (referenced.At, monumentRef);
        return (new Vec3(0, 0, 0), null);
    }

    private static (Vec3 At, bool IsBlock)? BlockOf(string regionId, Dictionary<string, Region> regions, HashSet<string> seen)
    {
        // A region may name itself through a chain; the set stops a cycle rather than the stack doing it.
        if (!seen.Add(regionId) || regions.GetValueOrDefault(regionId) is not { } region) return null;

        switch (region.Type)
        {
            case "block" or "point":
                return (new Vec3(Xml.Or0(region.PosX), Xml.Or0(region.PosY), Xml.Or0(region.PosZ)), region.Type == "block");

            case "union" or "intersect" or "complement":
                foreach (var child in region.Children ?? [])
                    if (BlockOf(child, regions, seen) is { } found) return found;
                return null;

            // PGM applies the same formula in `MirroredRegion.transform`; a plane tilted out of the upright answers nothing here.
            case "mirror" when region.SourceId is { Length: > 0 } mirrored && Xml.Or0(region.NormalY) == 0:
            {
                if (BlockOf(mirrored, regions, seen) is not { } source) return null;
                var plane = new HalfPlane(Xml.Or0(region.OriginX), Xml.Or0(region.OriginZ),
                    Xml.Or0(region.NormalX), Xml.Or0(region.NormalZ));
                return (Mirrored(source.At, plane, source.IsBlock), source.IsBlock);
            }

            case "translate" when region.SourceId is { Length: > 0 } moved:
                if (BlockOf(moved, regions, seen) is not { } origin) return null;
                return (origin.At + new Vec3(Xml.Or0(region.OffsetX), Xml.Or0(region.OffsetY), Xml.Or0(region.OffsetZ)), origin.IsBlock);

            default:
                return null;
        }
    }

    // A block is mirrored by its centre, where PGM tests it; a point is mirrored as it stands.
    private static Vec3 Mirrored(Vec3 at, HalfPlane plane, bool isBlock)
    {
        if (!isBlock)
        {
            var (x, z) = plane.Image(at.X, at.Z);
            return new Vec3(x, at.Y, z);
        }
        var centre = Column.Holding(at.X, at.Z).Centre;
        var (imageX, imageZ) = plane.Image(centre[0], centre[1]);
        var image = Column.Holding(imageX, imageZ);
        return new Vec3(image.X, at.Y, image.Z);
    }

    // ── destroyables (DTM) + objective modes ────────────────────────────────────────
    // Both are id-keyed features referenced by `modes="a b"`, so modes parse first.
    private List<ObjectiveMode> ParseModes()
    {
        var modes = new List<ObjectiveMode>();
        var used = StatedIds();
        foreach (var mode in Xml.Flatten(_root, "modes", "mode"))
        {
            var name = mode.Get("name");
            var material = mode.Get("material");
            // PGM auto-generates an id from the name (or the material, when unnamed) whenever the XML omits
            // one. Generate the same way so `modes="…"` always resolves against a key we hold.
            var id = mode.Get("id");
            if (id.Length == 0) id = FreeName.For($"mode-{Slug(name.Length > 0 ? name : material)}", used);
            used.Add(id);

            modes.Add(new ObjectiveMode
            {
                Id = id,
                Name = name,
                After = mode.Get("after"),
                Material = material,
                // `boss-bar="false"` is PGM's way of spelling "no countdown", i.e. show-before = 0.
                ShowBefore = mode.Bool("boss-bar", true) ? mode.Get("show-before") : "0s",
                FilterId = mode.Get("filter"),
                ActionId = mode.Get("action"),
            });
        }
        return modes;
    }

    private List<Destroyable> ParseDestroyables()
    {
        var destroyables = new List<Destroyable>();
        var used = StatedIds();
        foreach (var d in Xml.Flatten(_root, "destroyables", "destroyable"))
        {
            var name = d.Get("name");
            var owner = d.Get("owner");
            var id = d.Get("id");
            if (id.Length == 0) id = FreeName.For(Slug($"{owner}-{name}"), used);
            used.Add(id);

            var (modeChanges, modes) = ParseModeMembership(d);
            destroyables.Add(new Destroyable
            {
                Id = id,
                Name = name,
                Owner = owner,
                RegionId = ResolveObjectiveRegion(d, $"__destroyable_{id}") ?? "",
                // PGM accepts either spelling, preferring the plural.
                Materials = NonEmpty(d.Get("materials"), d.Get("material")),
                Completion = ParsePercent(d.GetOrNull("completion")),
                Show = d.Bool("show", true),
                // PGM's own default (DestroyableModule: `parseBool("repairable").orTrue()`), so an imported
                // map reads as the map it is.
                Repairable = d.Bool("repairable", true),
                ModeChanges = modeChanges,
                Modes = modes,
            });
        }
        return destroyables;
    }

    private List<Core> ParseCores()
    {
        var cores = new List<Core>();
        var used = StatedIds();
        foreach (var c in Xml.Flatten(_root, "cores", "core"))
        {
            var name = c.Get("name");
            var owner = c.Get("team");   // PGM spells the owner `team` here (OB1)
            var id = c.Get("id");
            if (id.Length == 0) id = FreeName.For(Slug($"{owner}-{NonEmpty(name, "core")}"), used);
            used.Add(id);

            var (modeChanges, modes) = ParseModeMembership(c);
            cores.Add(new Core
            {
                Id = id,
                Name = name,
                Owner = owner,
                RegionId = ResolveObjectiveRegion(c, $"__core_{id}") ?? "",
                Material = c.Get("material"),
                Leak = int.TryParse(c.Get("leak"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var leak) ? leak : null,
                ModeChanges = modeChanges,
                Modes = modes,
            });
        }
        return cores;
    }

    /// <summary>
    /// The CP/KotH objectives. One PGM parser builds both spellings, so one method reads both: the element
    /// a point was written as chooses the defaults PGM will apply and is carried on the record rather than
    /// baked into its fields, because a hill and a point disagree about nearly every default and
    /// materialising either here would change the map on round-trip.
    /// <para>Attributes cascade from the outermost element inward — <c>&lt;king&gt;</c> to
    /// <c>&lt;hills&gt;</c> to <c>&lt;hill&gt;</c> — which is how the corpus writes the shared tuning once,
    /// and <c>&lt;king&gt;&lt;hill/&gt;&lt;/king&gt;</c> with no <c>&lt;hills&gt;</c> is the same map.</para>
    /// <para>PGM names an unnamed point "Hill", "Hill 2", … off one counter running across the whole
    /// document. That is left to PGM: an empty name here is a name the map did not state, and inventing one
    /// would write a name the author never chose into the export.</para>
    /// </summary>
    // ── shops ──────────────────────────────────────────────────────────────────────
    // What a shop element may hold, by the element it hangs off. PGM reads exactly these; a child outside
    // the set is something it would act on and this reader would drop, so it refuses the map instead.
    private static readonly string[] ItemChildren =
        ["payment", "effect", "enchantment", "stored-enchantment", "attribute", "can-place-on", "can-destroy"];

    private static readonly Dictionary<string, string[]> ShopChildren = new()
    {
        ["shop"] = ["category"],
        // A category element IS an item — PGM reads the icon's stack off it — so it carries an item's own
        // children as well as the icons under it.
        ["category"] = [.. ItemChildren, "item"],
        ["item"] = ItemChildren,
        ["payment"] = [],
    };

    // Item attributes PGM acts on and this reader does not carry: the grenade behaviour, the modern
    // component syntax, the legacy potion list, the class-picker tag, and the four that turn an element into
    // a written book, a player head, a firework or a banner instead of a plain stack.
    private static readonly string[] UnreadItemAttributes =
        ["grenade", "grenade-power", "grenade-fire", "grenade-destroy", "class-menu", "components", "potions",
         "skin", "uuid", "title", "power", "base-color"];

    /// <summary>
    /// Refuse a map whose shops state something this reader cannot carry, rather than exporting the shop
    /// with the statement quietly missing. A shop is not an objective — a map keeps its goal either way —
    /// but on the 15 corpus maps whose blocks are all bought, a dropped icon is a map that cannot be played,
    /// which is the same silent failure <see cref="EnsureObjectivesReadable"/> exists against.
    /// </summary>
    private void EnsureShopsReadable()
    {
        var refused = new List<string>();
        foreach (var shop in Xml.Flatten(_root, "shops", "shop").Select(leaf => leaf.Element))
        {
            if (Xml.Get(shop, "id").Trim().Length == 0) refused.Add("a `shop` with no `id`");
            Check(shop, "shop");
            foreach (var category in shop.Elements("category"))
            {
                Check(category, "category");
                CheckItem(category, "category");
                foreach (var icon in category.Elements("item")) { Check(icon, "item"); CheckItem(icon, "item"); }
            }
        }
        foreach (var keeper in Xml.Flatten(_root, "shopkeepers", "shopkeeper"))
            if (KeeperLocation(keeper) is null)
                refused.Add("a `shopkeeper` whose `location` is not coordinates or one region");

        if (refused.Count == 0) return;
        throw new UnsupportedMapException(
            $"the map states {string.Join(", ", refused.Distinct())}, which the studio does not read");

        void Check(XElement e, string kind)
        {
            foreach (var child in e.Elements())
                if (!ShopChildren[kind].Contains(child.Name.LocalName))
                    refused.Add($"`{child.Name.LocalName}` in a `{kind}`");
        }

        void CheckItem(XElement e, string kind)
        {
            foreach (var name in UnreadItemAttributes)
                if (e.Attribute(name) is not null) refused.Add($"`{name}` on a `{kind}`");
            foreach (var payment in e.Elements("payment")) Check(payment, "payment");
        }
    }

    /// <summary>
    /// The <c>&lt;shops&gt;</c> catalogue. Attributes cascade through nested containers the way every other
    /// group's do, and a shop's own element carries nothing but its id and its title — everything a player
    /// sees is on the categories and the icons under it.
    /// </summary>
    private List<Shop> ParseShops()
    {
        var shops = new List<Shop>();
        foreach (var leaf in Xml.Flatten(_root, "shops", "shop"))
        {
            var shop = new Shop { Id = leaf.Get("id").Trim(), Name = leaf.Get("name") };
            foreach (var categoryElem in leaf.Element.Elements("category"))
            {
                var category = new ShopCategory
                {
                    Id = Xml.Get(categoryElem, "id").Trim(),
                    // The category element IS its icon: PGM reads the stack off the same element the id
                    // sits on, so there is no inner element to look into.
                    Icon = ParseItemSpec(categoryElem),
                    FilterId = Xml.Get(categoryElem, "filter"),
                };
                foreach (var iconElem in categoryElem.Elements("item")) category.Icons.Add(ParseShopIcon(iconElem));
                shop.Categories.Add(category);
            }
            shops.Add(shop);
        }
        return shops;
    }

    /// <summary>
    /// One purchasable. Its price is stated either as <c>&lt;payment&gt;</c> children or, for the single-
    /// currency case, on the icon element itself — PGM falls back to reading the icon as a payment when it
    /// carries no payment child, so a bare <c>price</c>/<c>currency</c> pair is one payment.
    /// <para><c>color</c> is read as the payment's rather than the item's, which is PGM's own reading for
    /// every stack that is not leather armour (<see cref="ShopPayment.Color"/>).</para>
    /// </summary>
    private static ShopIcon ParseShopIcon(XElement e)
    {
        var icon = new ShopIcon
        {
            Item = ParseItemSpec(e),
            FilterId = Xml.Get(e, "filter"),
            ActionId = NonEmpty(Xml.Get(e, "action"), Xml.Get(e, "kit")),
        };
        icon.Item.Color = "";       // the icon's colour is its price's, not the stack's
        foreach (var payment in e.Elements("payment")) icon.Payments.Add(ParsePayment(payment));
        if (icon.Payments.Count == 0 && (Xml.GetOrNull(e, "price") is not null || Xml.GetOrNull(e, "currency") is not null))
            icon.Payments.Add(ParsePayment(e));
        return icon;
    }

    private static ShopPayment ParsePayment(XElement e) => new()
    {
        Price = Xml.IntAttr(e, "price", 0),
        Currency = Xml.Get(e, "currency"),
        Color = Xml.Get(e, "color"),
    };

    /// <summary>
    /// The <c>&lt;shopkeepers&gt;</c> block. Every keeper is one entity PGM spawns itself, so the whole of
    /// one is its shop, its label, its mob and where it stands — and the shop is <b>not</b> resolved against
    /// <see cref="MapXml.Shops"/>, because 15 corpus maps take theirs from an include this reader does not
    /// splice.
    /// </summary>
    private List<Shopkeeper> ParseShopkeepers()
    {
        var keepers = new List<Shopkeeper>();
        foreach (var leaf in Xml.Flatten(_root, "shopkeepers", "shopkeeper"))
        {
            if (KeeperLocation(leaf) is not { } where) continue;
            var (location, regionId, yaw) = where;
            keepers.Add(new Shopkeeper
            {
                ShopId = leaf.Get("shop"), Name = leaf.Get("name"), Mob = leaf.Get("mob"),
                Location = location, RegionId = regionId, Yaw = yaw,
            });
        }
        return keepers;
    }

    /// <summary>
    /// Where a keeper stands, in the two forms the corpus writes: coordinates as the element's own text or
    /// inside a <c>&lt;point&gt;</c>, and a reference to a region to stand in. Null is a keeper stating
    /// something else — several children, an inline region, a text that is not a vector — which refuses the
    /// map rather than placing the entity at the origin.
    /// <para>The facing rides on whichever element states it, nearest first: PGM's point attributes descend
    /// from the keeper into the child, so a yaw on the child overrides the keeper's and one on the keeper
    /// reaches a child that states none.</para>
    /// </summary>
    private static (Vec3? Location, string RegionId, double? Yaw)? KeeperLocation(InheritedElement leaf)
    {
        var children = leaf.Element.Elements().ToList();
        var inherited = leaf.DoubleOrNull("yaw");
        if (children.Count == 0)
            return Vector(Xml.Text(leaf.Element)) is { } here ? (here, "", inherited) : null;
        if (children.Count > 1) return null;

        var child = children[0];
        var yaw = double.TryParse(Xml.Get(child, "yaw"), NumberStyles.Float, CultureInfo.InvariantCulture, out var own) ? own : inherited;
        return child.Name.LocalName switch
        {
            "point" when Vector(Xml.Text(child)) is { } there => (there, "", yaw),
            "region" when Xml.Get(child, "id").Trim() is { Length: > 0 } reference => (null, reference, yaw),
            _ => null,
        };

        static Vec3? Vector(string raw)
        {
            var parts = raw.Split(',');
            if (parts.Length != 3) return null;
            var read = parts.Select(part => double.TryParse(part.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : (double?)null).ToList();
            return read.Any(v => v is null) ? null : new Vec3(read[0]!.Value, read[1]!.Value, read[2]!.Value);
        }
    }

    private List<ControlPoint> ParseControlPoints()
    {
        var points = new List<ControlPoint>();
        var used = StatedIds();

        foreach (var (leaf, element) in ControlPointLeaves())
        {
            var name = leaf.Get("name");
            var id = leaf.Get("id");
            if (id.Length == 0) id = FreeName.For(Slug(NonEmpty(name, "hill")), used);
            used.Add(id);

            points.Add(new ControlPoint
            {
                Id = id,
                Name = name,
                Element = element,
                // PGM takes each region as an attribute naming one or as a child element wrapping the
                // geometry, under either of two spellings, and refuses a leaf declaring both.
                CaptureRegionId = ResolveRegionProperty(leaf, $"__cp_{id}_capture", "capture-region", "capture"),
                ProgressRegionId = ResolveRegionProperty(leaf, $"__cp_{id}_progress", "progress-display-region", "progress"),
                OwnerRegionId = ResolveRegionProperty(leaf, $"__cp_{id}_owner", "owner-display-region", "captured"),
                VisualMaterialsFilterId = leaf.Get("visual-materials"),

                InitialOwner = leaf.Get("initial-owner"),
                CaptureTime = leaf.Get("capture-time"),
                CaptureRule = leaf.Get("capture-rule"),
                CaptureFilterId = leaf.Get("capture-filter"),
                PlayerFilterId = leaf.Get("player-filter"),

                Incremental = leaf.BoolOrNull("incremental"),
                Recovery = FirstNumber(leaf, "recovery", "recovery-rate"),
                Decay = FirstNumber(leaf, "decay", "decay-rate"),
                OwnedDecay = FirstNumber(leaf, "owned-decay", "owned-decay-rate"),
                Contested = FirstNumber(leaf, "contested", "contested-rate"),

                TimeMultiplier = leaf.DoubleOrNull("time-multiplier"),
                NeutralState = leaf.BoolOrNull("neutral-state"),
                Permanent = leaf.Bool("permanent"),

                Points = leaf.DoubleOrNull("points"),
                OwnerPoints = leaf.DoubleOrNull("owner-points"),
                PointsGrowth = leaf.DoubleOrNull("points-growth"),

                ShowProgress = leaf.BoolOrNull("show-progress"),
                Required = leaf.BoolOrNull("required"),
                Show = leaf.Bool("show", true),
            });
        }
        return points;
    }

    /// <summary>
    /// The <c>&lt;flags&gt;</c> module, read the way PGM reads it: the posts declared beside the flags, then the
    /// flags, then the nets beside them, each flattened out of nested <c>&lt;flags&gt;</c> groups with the
    /// groups' attributes cascading down (<c>docs/pgm/flags.md</c>).
    /// </summary>
    private (List<Flag> Flags, List<FlagPost> Posts, List<FlagNet> Nets) ParseFlags()
    {
        var posts = Xml.Flatten(_root, "flags", "post").Select((leaf, i) => ParseFlagPost(leaf, $"__flagpost_{i}")).ToList();

        var flags = new List<Flag>();
        foreach (var (leaf, i) in Xml.Flatten(_root, "flags", "flag").Select((leaf, i) => (leaf, i)))
        {
            var key = $"__flag_{i}";
            foreach (var kit in Flag.KitFields)
                if (leaf.Element.Element(kit) is not null)
                    throw new UnsupportedMapException($"a flag defines its `{kit}` inline rather than naming a kit");

            var postElement = leaf.Element.Elements().FirstOrDefault(child => child.Name.LocalName is "post" or "posts");
            var flag = new Flag
            {
                Id = leaf.Get("id"),
                Name = leaf.Get("name"),
                Color = leaf.Get("color"),
                Owner = leaf.Get("owner"),
                Required = leaf.BoolOrNull("required"),
                ShowOptions = leaf.Attributes.Where(a => a.Key == "show" || a.Key.StartsWith("show-", StringComparison.Ordinal)
                        && a.Key != "show-respawn-on-pickup")
                    .ToDictionary(a => a.Key, a => a.Value, StringComparer.Ordinal),
                ScoreboardFilterId = FilterProperty(leaf, "scoreboard-filter", $"{key}_scoreboard"),
                Points = leaf.DoubleOrNull("points"),
                PointsRate = leaf.DoubleOrNull("points-rate"),
                PickupFilterId = FilterProperty(leaf, "pickup-filter", $"{key}_pickup"),
                CaptureFilterId = FilterProperty(leaf, "capture-filter", $"{key}_capture"),
                DropFilterId = FilterProperty(leaf, "drop-filter", $"{key}_drop"),
                PickupKitId = leaf.Get("pickup-kit"),
                DropKitId = leaf.Get("drop-kit"),
                CarryKitId = leaf.Get("carry-kit"),
                Shared = leaf.BoolOrNull("shared"),
                CarryMessage = TextProperty(leaf, "carry-message"),
                ShowRespawnOnPickup = leaf.BoolOrNull("show-respawn-on-pickup"),
                AllowManualDrop = leaf.BoolOrNull("allow-manual-drop"),
                DropOnWater = leaf.BoolOrNull("drop-on-water"),
                Beam = leaf.BoolOrNull("beam"),
                FlagProximityMetric = leaf.Get("flag-proximity-metric"),
                FlagProximityHorizontal = leaf.BoolOrNull("flag-proximity-horizontal"),
                NetProximityMetric = leaf.Get("net-proximity-metric"),
                NetProximityHorizontal = leaf.BoolOrNull("net-proximity-horizontal"),
                // A post written inside the flag stands alone: it inherits nothing from the flag or its groups.
                Post = postElement is null ? null : ParseFlagPost(new InheritedElement(postElement, Own(postElement)), $"{key}_post"),
            };
            if (flag.Post is null) flag.PostId = leaf.Get("post");
            flag.Nets = [.. leaf.Element.Elements("net").Select((net, n) =>
                ParseFlagNet(new InheritedElement(net, Own(net)), $"{key}_net_{n}"))];
            flags.Add(flag);
        }

        var nets = Xml.Flatten(_root, "flags", "net").Select((leaf, i) => ParseFlagNet(leaf, $"__flagnet_{i}")).ToList();
        return (flags, posts, nets);
    }

    /// <summary>One post. A post holding <c>&lt;post&gt;</c> children is composite, and each child inherits
    /// the composite's attributes; any other post is single, and is a point written as its text or the regions
    /// its child elements state, one place per child.</summary>
    private FlagPost ParseFlagPost(InheritedElement leaf, string key)
    {
        var post = new FlagPost
        {
            Id = leaf.Get("id"),
            Name = leaf.Get("name"),
            Owner = leaf.Get("owner"),
            Sequential = leaf.BoolOrNull("sequential"),
            Permanent = leaf.BoolOrNull("permanent"),
            PointsRate = leaf.DoubleOrNull("points-rate"),
            PickupFilterId = FilterProperty(leaf, "pickup-filter", $"{key}_pickup"),
            RespawnFilterId = FilterProperty(leaf, "respawn-filter", $"{key}_respawn"),
            RecoverTime = leaf.GetOrNull("recover-time") ?? leaf.Get("return-time"),
            RespawnTime = leaf.Get("respawn-time"),
            RespawnSpeed = leaf.DoubleOrNull("respawn-speed"),
            Yaw = leaf.Get("yaw"),
            Pitch = leaf.Get("pitch"),
        };

        var children = leaf.Element.Elements("post").ToList();
        if (children.Count > 0)
        {
            post.Fallback = leaf.Get("fallback");
            post.Posts = [.. children.Select((child, i) => ParseFlagPost(
                new InheritedElement(child, Inherit(leaf.Attributes, child)), $"{key}_{i}"))];
            return post;
        }

        var text = Xml.Text(leaf.Element).Trim();
        if (text.Length > 0 && Xml.Coords3(text) is [{ } x, { } y, { } z]) post.Point = new Vec3(x, y, z);
        foreach (var (child, i) in leaf.Element.Elements()
                     .Where(child => child.Name.LocalName is not ("pickup-filter" or "respawn-filter"))
                     .Select((child, i) => (child, i)))
            if (_regionParser.ParseRegionProperty(new XElement("region", child), $"{key}_at_{i}") is { Id.Length: > 0 } region)
                post.RegionIds.Add(region.Id);
        return post;
    }

    private FlagNet ParseFlagNet(InheritedElement leaf, string key) => new()
    {
        Id = leaf.Get("id"),
        RegionId = ResolveRegionProperty(leaf, $"{key}_region", "region"),
        Owner = leaf.Get("owner"),
        Points = leaf.DoubleOrNull("points"),
        Sticky = leaf.BoolOrNull("sticky"),
        CaptureFilterId = FilterProperty(leaf, "capture-filter", $"{key}_capture"),
        RespawnFilterId = FilterProperty(leaf, "respawn-filter", $"{key}_respawn"),
        RespawnTogether = leaf.BoolOrNull("respawn-together"),
        RespawnMessage = TextProperty(leaf, "respawn-message"),
        DenyMessage = TextProperty(leaf, "deny-message"),
        Location = leaf.Get("location"),
        PostId = leaf.Get("post"),
        Flags = Words(leaf.GetOrNull("flags") ?? leaf.Get("flag")),
        Rescue = Words(leaf.GetOrNull("rescue") ?? leaf.Get("return")),
    };

    /// <summary>
    /// The <c>&lt;portals&gt;</c> module, flattened as PGM flattens it: a group's attributes are every portal's
    /// under it. A region and a destination are a reference or a child wrapping the shape, and each filter an
    /// attribute or a child (<c>docs/pgm/portals.md</c>).
    /// </summary>
    private List<Portal> ParsePortals() =>
    [
        .. Xml.Flatten(_root, "portals", "portal").Select((leaf, i) => new Portal
        {
            Id = leaf.Get("id"),
            RegionId = ResolveRegionProperty(leaf, $"__portal_{i}_region", "region"),
            DestinationId = ResolveRegionProperty(leaf, $"__portal_{i}_destination", "destination"),
            X = leaf.Get("x"), Y = leaf.Get("y"), Z = leaf.Get("z"),
            Yaw = leaf.Get("yaw"), Pitch = leaf.Get("pitch"),
            FilterId = FilterProperty(leaf, "filter", $"__portal_{i}_filter"),
            ObserversFilterId = FilterProperty(leaf, "observers", $"__portal_{i}_observers"),
            ForwardFilterId = FilterProperty(leaf, "forward", $"__portal_{i}_forward"),
            ReverseFilterId = FilterProperty(leaf, "reverse", $"__portal_{i}_reverse"),
            TransitFilterId = FilterProperty(leaf, "transit", $"__portal_{i}_transit"),
            Bidirectional = leaf.BoolOrNull("bidirectional"),
            Sound = leaf.BoolOrNull("sound"),
            Smooth = leaf.BoolOrNull("smooth"),
            Protect = leaf.BoolOrNull("protect"),
        }),
    ];

    /// <summary>
    /// The <c>&lt;damage&gt;</c> module: every child of every <c>&lt;damage&gt;</c> element is a filter, read in
    /// order, and the last element stating an action wins it, as PGM reads them (<c>docs/pgm/damage.md</c>).
    /// </summary>
    private DamageConfig? ParseDamage()
    {
        var elements = _root.Elements("damage").ToList();
        if (elements.Count == 0) return null;
        var damage = new DamageConfig();
        foreach (var e in elements)
        {
            damage.AttackerAction = NonEmpty(Xml.Get(e, "attacker-action"), damage.AttackerAction);
            damage.VictimAction = NonEmpty(Xml.Get(e, "victim-action"), damage.VictimAction);
            foreach (var child in e.Elements())
                if (_filterParser.ParseFilterElement(child, $"__damage_{damage.FilterIds.Count}") is { Length: > 0 } id)
                    damage.FilterIds.Add(id);
        }
        return damage;
    }

    /// <summary>
    /// The <c>&lt;time&gt;</c> limit: the root element, or on an older map the one inside <c>&lt;score&gt;</c> or
    /// <c>&lt;blitz&gt;</c>, which PGM reads as the same limit (<c>docs/pgm/match.md</c>).
    /// </summary>
    private TimeLimit? ParseTimeLimit()
    {
        var e = _root.Element("time")
            ?? _root.Elements("score").Select(s => s.Element("time")).OfType<XElement>().FirstOrDefault()
            ?? _root.Elements("blitz").Select(b => b.Element("time")).OfType<XElement>().FirstOrDefault();
        if (e is null) return null;
        return new TimeLimit
        {
            Id = Xml.Get(e, "id"),
            Duration = Xml.Text(e).Trim(),
            Result = Xml.Get(e, "result"),
            Overtime = Xml.Get(e, "overtime"),
            MaxOvertime = Xml.Get(e, "max-overtime"),
            EndOvertime = Xml.Get(e, "end-overtime"),
            Show = BoolProperty(e, "show"),
        };
    }

    /// <summary>
    /// The respawn rules: the map's own, every root <c>&lt;respawn&gt;</c> merged in order with the legacy
    /// <c>&lt;autorespawn/&gt;</c>, and the filtered ones under <c>&lt;respawns&gt;</c> flattened as PGM flattens
    /// them (<c>docs/pgm/match.md</c>).
    /// </summary>
    private (RespawnRule? Own, List<RespawnRule> Filtered) ParseRespawns()
    {
        var filtered = Xml.Flatten(_root, "respawns", "respawn")
            .Select((leaf, i) => ReadRespawn(leaf, new RespawnRule(), $"__respawn_{i}"))
            .ToList();

        RespawnRule? own = null;
        foreach (var e in _root.Elements("respawn"))
            own = ReadRespawn(new InheritedElement(e, Own(e)), own ?? new RespawnRule(), "");
        if (_root.Element("autorespawn") is not null) (own ??= new RespawnRule()).Auto ??= true;
        return (own, filtered);
    }

    private RespawnRule ReadRespawn(InheritedElement leaf, RespawnRule rule, string filterKey)
    {
        rule.Delay = NonEmpty(leaf.Get("delay"), rule.Delay);
        rule.Auto = leaf.BoolOrNull("auto") ?? rule.Auto;
        rule.Blackout = leaf.BoolOrNull("blackout") ?? rule.Blackout;
        rule.Spectate = leaf.BoolOrNull("spectate") ?? rule.Spectate;
        rule.Bed = leaf.BoolOrNull("bed") ?? rule.Bed;
        rule.Message = NonEmpty(TextProperty(leaf, "message"), rule.Message);
        if (filterKey.Length > 0) rule.FilterId = FilterProperty(leaf, "filter", filterKey);
        return rule;
    }

    /// <summary>
    /// The <c>&lt;blitz&gt;</c> module. PGM reads every element and keeps the last one's statement whole, so the
    /// last is the one read (<c>docs/pgm/match.md</c>).
    /// </summary>
    private BlitzConfig? ParseBlitz()
    {
        if (_root.Elements("blitz").LastOrDefault() is not { } e) return null;
        var leaf = new InheritedElement(e, Own(e));
        return new BlitzConfig
        {
            Lives = IntProperty(e, "lives"),
            // A child only: PGM reads no attribute of this name.
            BroadcastLives = e.Element("broadcastLives") is { } broadcast ? BoolText(Xml.Text(broadcast)) : null,
            Lightning = BoolProperty(e, "lightning"),
            FilterId = FilterProperty(leaf, "filter", "__blitz_filter"),
            ScoreboardFilterId = FilterProperty(leaf, "scoreboard-filter", "__blitz_scoreboard"),
            JoinFilterId = FilterProperty(leaf, "join-filter", "__blitz_join"),
        };
    }

    private static List<string> Words(string raw) => [.. raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)];

    /// <summary>An element's own attributes, inheriting nothing.</summary>
    private static Dictionary<string, string> Own(XElement e) =>
        e.Attributes().ToDictionary(a => a.Name.LocalName, a => a.Value, StringComparer.Ordinal);

    /// <summary>A child post's attributes over the ones its composite sees, the child's own winning. The
    /// composite's id and fallback name the composite and are not handed down.</summary>
    private static Dictionary<string, string> Inherit(IReadOnlyDictionary<string, string> parent, XElement child)
    {
        var attributes = new Dictionary<string, string>(
            parent.Where(a => a.Key is not ("id" or "fallback")), StringComparer.Ordinal);
        foreach (var a in child.Attributes()) attributes[a.Name.LocalName] = a.Value;
        return attributes;
    }

    /// <summary>A filter property as an attribute naming one, or as a child element wrapping one, which is
    /// registered under <paramref name="syntheticId"/> when it carries no id of its own.</summary>
    private string FilterProperty(InheritedElement e, string name, string syntheticId)
    {
        if (e.Element.Element(name) is { } wrapper) return _filterParser.ParseFilterProperty(wrapper, syntheticId);
        return e.Get(name);
    }

    /// <summary>A message as an attribute or as a child element's text.</summary>
    private static string TextProperty(InheritedElement e, string name)
        => e.Element.Element(name) is { } child ? Xml.Text(child).Trim() : e.Get(name);

    // <control-point> leaves first and <hill> leaves after, which is the order PGM parses them in and
    // therefore the order its shared name counter runs in.
    private IEnumerable<(InheritedElement Leaf, ControlPointElement Element)> ControlPointLeaves()
    {
        foreach (var leaf in Xml.Flatten(_root, "control-points", "control-point"))
            yield return (leaf, ControlPointElement.ControlPoints);
        foreach (var king in _root.Elements("king"))
            foreach (var leaf in Xml.FlattenUnder(king, "hills", "hill"))
                yield return (leaf, ControlPointElement.King);
    }

    // PGM accepts either spelling of a rate and reads whichever the map wrote; declaring both is the
    // author's contradiction and the first listed is the one PGM's alias order takes.
    private static double? FirstNumber(InheritedElement e, params string[] names)
    {
        foreach (var n in names) if (e.DoubleOrNull(n) is { } v) return v;
        return null;
    }

    /// <summary>
    /// A region property under either of PGM's two spellings, as an <c>id</c> attribute or as a child
    /// element wrapping the geometry. The child form is the union of everything inside it, the same way an
    /// objective's <c>&lt;region&gt;</c> wrapper is.
    /// </summary>
    private string ResolveRegionProperty(InheritedElement e, string syntheticId, params string[] names)
    {
        foreach (var name in names)
        {
            if (e.Element.Elements(name).FirstOrDefault() is { } wrapper)
                return _regionParser.ParseRegionProperty(wrapper, syntheticId)?.Id ?? "";
            // The attribute is read off the cascade, so a group naming one region for every leaf works.
            if (e.GetOrNull(name) is { Length: > 0 } reference) return reference;
        }
        return "";
    }

    /// <summary>
    /// The <c>&lt;score&gt;</c> module. PGM reads every <c>&lt;score&gt;</c> child of the root in order and
    /// lets each overwrite what the last said, so the merge here is the same: the last statement of a field
    /// wins, and a field nobody states stays unset.
    /// <para>Returns <c>null</c> for a document with no such element, because that is a map on which PGM
    /// builds no score module at all — not one whose score is zero.</para>
    /// </summary>
    private ScoreConfig? ParseScore()
    {
        var elements = _root.Elements("score").ToList();
        if (elements.Count == 0) return null;

        var score = new ScoreConfig();
        foreach (var e in elements)
        {
            // PGM's fluent parser reads a property from an attribute or a same-named child and refuses
            // both, so each of these is one value written either way.
            score.Initial = IntProperty(e, "initial") ?? score.Initial;
            score.Limit = IntProperty(e, "limit") ?? score.Limit;
            score.EnforceLimit = BoolProperty(e, "enforce-limit") ?? score.EnforceLimit;
            // kills and deaths are child-only.
            score.Kills = ChildInt(e, "kills") ?? score.Kills;
            score.Deaths = ChildInt(e, "deaths") ?? score.Deaths;
            if (e.Elements("mercy").FirstOrDefault() is { } mercy)
            {
                score.Mercy = ParseInt(Xml.Text(mercy)) ?? score.Mercy;
                score.MercyMin = ParseInt(Xml.Get(mercy, "min")) ?? score.MercyMin;
            }
            score.Display = NonEmpty(Xml.Get(e, "display"), score.Display);
            score.ScoreboardFilterId = NonEmpty(Xml.Get(e, "scoreboard-filter"), score.ScoreboardFilterId);
            if (e.Elements("king").Any()) score.King = true;
            foreach (var box in e.Elements("box"))
            {
                var key = $"__scorebox_{score.Boxes.Count}";
                var leaf = new InheritedElement(box, Own(box));
                score.Boxes.Add(new ScoreBox
                {
                    RegionId = ResolveRegionProperty(leaf, $"{key}_region", "region"),
                    Points = ParseInt(Xml.GetOrNull(box, "points") ?? Xml.GetOrNull(box, "value")),
                    FilterId = FilterProperty(leaf, "filter", $"{key}_filter"),
                    Silent = leaf.BoolOrNull("silent"),
                });
            }
        }
        return score;
    }

    private static int? IntProperty(XElement e, string name) => ParseInt(Xml.Get(e, name)) ?? ChildInt(e, name);
    private static int? ChildInt(XElement e, string name) =>
        e.Elements(name).FirstOrDefault() is { } child ? ParseInt(Xml.Text(child)) : null;

    private static bool? BoolProperty(XElement e, string name)
    {
        var raw = Xml.GetOrNull(e, name) ?? (e.Elements(name).FirstOrDefault() is { } c ? Xml.Text(c) : null);
        return raw is null ? null : BoolText(raw);
    }

    private static bool BoolText(string raw) => raw.Trim().ToLowerInvariant() is "true" or "1" or "yes" or "on";

    private static int? ParseInt(string? raw) =>
        int.TryParse((raw ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;

    // Mode membership is a tri-state, not a list: `modes="a b"` is a specific set, `mode-changes="true"`
    // means every mode (modelled as no set rather than an enumerated one), and neither means no modes.
    // Declaring both is contradictory and PGM rejects it.
    private static (bool modeChanges, List<string>? modes) ParseModeMembership(InheritedElement e)
    {
        var modeChanges = e.Bool("mode-changes");
        var listed = e.Get("modes").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        if (modeChanges && listed.Count > 0)
            throw new UnsupportedMapException(
                $"`{e.Element.Name.LocalName}` states both `modes` and `mode-changes`");
        return (modeChanges, listed.Count > 0 ? listed : null);
    }

    /// <summary>
    /// Resolve an objective's region property, which PGM spells two ways at our proto floor: a
    /// <c>region="id"</c> attribute, or a <c>&lt;region&gt;</c> child wrapping the geometry. The wrapper is
    /// the union of its own <c>region=</c> reference and every nested region, so a multi-shape wrapper
    /// registers a synthetic union rather than silently keeping only the first shape. The bare-geometry
    /// form (a <c>&lt;cuboid&gt;</c> straight under the leaf) is legacy and cannot occur above proto 1.3.6.
    /// </summary>
    private string? ResolveObjectiveRegion(InheritedElement e, string syntheticId)
    {
        var wrapper = e.Element.Elements("region").FirstOrDefault();
        if (wrapper is null) return e.GetOrNull("region");
        return _regionParser.ParseRegionProperty(wrapper, syntheticId)?.Id;
    }

    // PGM's parsePercent strips any '%' and divides by 100 — so `completion="90"` and `completion="90%"`
    // both mean 0.9, and `completion="0.8"` means 0.8%, not 80%. Store the fraction.
    private static double? ParsePercent(string? raw)
    {
        if (raw is null) return null;
        var text = raw.Replace("%", "").Trim();
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var percent) ? percent / 100.0 : null;
    }

    private static string Slug(string value)
    {
        // Strip PGM's `-prefixed colour codes, then lowercase and hyphenate runs of whitespace. Trailing
        // separators are trimmed because a name is routinely absent or explicitly empty, which would
        // otherwise leave a dangling hyphen in the generated key.
        var stripped = ColorCode().Replace(value, "");
        var slug = WhitespaceRun().Replace(stripped.Trim().ToLowerInvariant(), "-").Trim('-');
        return slug.Length > 0 ? slug : "unnamed";
    }

    private HashSet<string> StatedIds() =>
        [.. _root.Descendants().Select(element => Xml.Get(element, "id")).Where(id => id.Length > 0)];

    [GeneratedRegex(@"[`§].")]
    private static partial Regex ColorCode();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRun();

    private List<Spawner> ParseSpawners()
    {
        var spawners = new List<Spawner>();
        var index = 0;
        foreach (var elem in _root.Descendants("spawners").SelectMany(s => s.Elements("spawner")))
        {
            // PGM takes each region as an attribute naming one or as a child element holding it.
            string RegionOf(string name) =>
                Xml.Get(elem, name, "").Trim() is { Length: > 0 } named ? named
                : elem.Element(name) is { } wrapper ? _regionParser.ParseRegionProperty(wrapper, $"__spawner_{index}_{name}")?.Id ?? ""
                : "";
            var spawnRegion = RegionOf("spawn-region");
            var playerRegion = RegionOf("player-region");
            index++;
            if (spawnRegion.Length == 0 || playerRegion.Length == 0) continue;

            var maxEntitiesStr = Xml.Get(elem, "max-entities", "");
            int? maxEntities = maxEntitiesStr.All(char.IsDigit) && maxEntitiesStr.Length > 0 ? int.Parse(maxEntitiesStr) : null;

            var items = new List<SpawnerItem>();
            foreach (var itemElem in elem.Elements("item"))
            {
                var material = Xml.Get(itemElem, "material", "").Trim();
                var dmgOk = int.TryParse(Xml.Get(itemElem, "damage", "0"), out var damage);
                var amtOk = int.TryParse(Xml.Get(itemElem, "amount", "1"), out var amount);
                items.Add(new SpawnerItem { Material = material, Damage = dmgOk ? damage : 0, Amount = amtOk ? amount : 1 });
            }
            spawners.Add(new Spawner { SpawnRegion = spawnRegion, PlayerRegion = playerRegion, Delay = Xml.Get(elem, "delay", ""), MaxEntities = maxEntities, Items = items });
        }
        return spawners;
    }

    private List<Renewable> ParseRenewables()
    {
        var renewables = new List<Renewable>();
        foreach (var elem in _root.Descendants("renewables").SelectMany(s => s.Elements("renewable")))
        {
            var regionId = Xml.Get(elem, "region", "").Trim();
            if (regionId.Length == 0) continue;
            var rate = double.TryParse(Xml.Get(elem, "rate", "1.0"), NumberStyles.Float, CultureInfo.InvariantCulture, out var rt) ? rt : 1.0;
            renewables.Add(new Renewable
            {
                RegionId = regionId, Rate = rate,
                RenewFilter = Xml.Get(elem, "renew-filter", "").Trim(),
                ReplaceFilter = Xml.Get(elem, "replace-filter", "").Trim(),
                Grow = Xml.Get(elem, "grow", "false").Trim().ToLowerInvariant() == "true",
            });
        }
        return renewables;
    }

    private List<BlockDropRule> ParseBlockDropRules()
    {
        var rules = new List<BlockDropRule>();
        foreach (var elem in _root.Descendants("block-drops").SelectMany(s => s.Elements("rule")))
        {
            var replacementElem = elem.Elements("replacement").FirstOrDefault();
            var replacement = replacementElem is not null ? Xml.Text(replacementElem).Trim() : "";

            var items = new List<BlockDropItem>();
            var dropsElem = elem.Elements("drops").FirstOrDefault();
            if (dropsElem is not null)
                foreach (var itemElem in dropsElem.Elements("item"))
                {
                    var material = Xml.Get(itemElem, "material", "").Trim();
                    if (material.Length == 0) continue;
                    var dmgOk = int.TryParse(Xml.Get(itemElem, "damage", "0"), out var damage);
                    var amtOk = int.TryParse(Xml.Get(itemElem, "amount", "1"), out var amount);
                    var chOk = double.TryParse(Xml.Get(itemElem, "chance", "1.0"), NumberStyles.Float, CultureInfo.InvariantCulture, out var chance);
                    var allOk = dmgOk && amtOk && chOk;
                    items.Add(new BlockDropItem { Material = material, Damage = allOk ? damage : 0, Amount = allOk ? amount : 1, Chance = allOk ? chance : 1.0 });
                }

            rules.Add(new BlockDropRule
            {
                RegionId = Xml.Get(elem, "region", "").Trim(),
                FilterId = Xml.Get(elem, "filter", "").Trim(),
                Replacement = replacement,
                WrongTool = Xml.Get(elem, "wrong-tool", "false").Trim().ToLowerInvariant() == "true",
                Items = items,
            });
        }
        return rules;
    }

    private int? ParseMaxBuildHeight()
    {
        var elem = _root.Elements("maxbuildheight").FirstOrDefault();
        if (elem is null) return null;
        var t = Xml.Text(elem).Trim();
        return int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;
    }
}
