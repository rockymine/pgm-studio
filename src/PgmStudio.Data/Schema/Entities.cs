using LinqToDB.Mapping;

namespace PgmStudio.Data.Schema;

// linq2db row mappings for the hybrid schema (see PgmStudio.Migrations M0001_InitialSchema).
// `*Json` columns hold serialized JSON strings; `*Key` columns hold PGM string ids (unique per map).

[Table("map")]
public sealed class MapRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("slug"), NotNull] public string Slug { get; set; } = "";
    [Column("name"), NotNull] public string Name { get; set; } = "";
    [Column("version")] public string? Version { get; set; }
    [Column("gamemode")] public string? Gamemode { get; set; }
    [Column("objective")] public string? Objective { get; set; }
    [Column("max_build_height")] public double? MaxBuildHeight { get; set; }
    // Progress: sketch | configure | edit (see Vocabulary.MapProgress). Drives the staged dashboard.
    [Column("progress"), NotNull] public string Progress { get; set; } = "edit";
    // For a map authored from a generator candidate: the source `plan` row id (provenance).
    [Column("plan_source_id")] public long? PlanSourceId { get; set; }
    /// <summary>Whether an agent made the map, which keeps it to the admins and its owner.</summary>
    [Column("agent_made"), NotNull] public bool AgentMade { get; set; }
    [Column("created_at")] public DateTime CreatedAt { get; set; }
    [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    /// <summary>Which version of this map's document the row holds — bumped by every write that replaces it,
    /// answered as an <c>ETag</c>, and what an <c>If-Match</c> is checked against. Not
    /// <see cref="Version"/>, which is the version string PGM reads.</summary>
    [Column("revision"), NotNull] public long Revision { get; set; } = 1;
    /// <summary>The Minecraft uuid of the person who originated this map, or null where it was originated with
    /// nobody signed in. The owner may always edit the map, whoever its credited authors are.</summary>
    [Column("owner_uuid")] public string? OwnerUuid { get; set; }
}

/// <summary>An admin's level for one rule (M0065): whether a finding citing it stops the work. A rule with no row
/// does what the configuration, or its code, says.</summary>
[Table("rule_level")]
public sealed class RuleLevelRow
{
    [PrimaryKey, Column("rule")] public string Rule { get; set; } = "";
    [Column("level"), NotNull] public string Level { get; set; } = "";
    /// <summary>The name of who set it; <c>local</c> on an open studio.</summary>
    [Column("set_by"), NotNull] public string SetBy { get; set; } = "";
    [Column("set_at"), NotNull] public DateTime SetAt { get; set; }
}

/// <summary>One person on the studio's whitelist: the Minecraft account they are credited under and the role
/// that decides what they may write.</summary>
[Table("studio_user")]
public sealed class StudioUserRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("uuid"), NotNull] public string Uuid { get; set; } = "";
    [Column("name"), NotNull] public string Name { get; set; } = "";
    [Column("role"), NotNull] public string Role { get; set; } = "";
    [Column("created_at"), NotNull] public DateTime CreatedAt { get; set; }
    /// <summary>The Discord account that signs in as this person, or null until an invitation binds one.</summary>
    [Column("discord_id")] public string? DiscordId { get; set; }
    /// <summary>The Discord name the person last signed in with, which an admin recognises them by.</summary>
    [Column("discord_name")] public string? DiscordName { get; set; }
    /// <summary>The SHA-256 of the open invitation's code, or null where none is open.</summary>
    [Column("invite_hash")] public string? InviteHash { get; set; }
    [Column("invite_expires_at")] public DateTime? InviteExpiresAt { get; set; }
}

/// <summary>A token a caller without a browser signs in with, acting as the person on the whitelist it was
/// issued for (M0046). Only the SHA-256 of the token is kept; the token itself is shown once, when it is
/// issued.</summary>
[Table("studio_token")]
public sealed class StudioTokenRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    /// <summary>The Minecraft uuid of the person the token acts as.</summary>
    [Column("user_uuid"), NotNull] public string UserUuid { get; set; } = "";
    [Column("hash"), NotNull] public string Hash { get; set; } = "";
    /// <summary>What its holder calls it — the agent or the machine it was issued for.</summary>
    [Column("label"), NotNull] public string Label { get; set; } = "";
    [Column("created_at"), NotNull] public DateTime CreatedAt { get; set; }
    [Column("last_used_at")] public DateTime? LastUsedAt { get; set; }
    /// <summary>Whether the token may read and answer map notes, which only an admin's token carries (M0048).</summary>
    [Column("notes"), NotNull] public bool Notes { get; set; }
}

/// <summary>A note on a map, pinned to the place it is about (M0048). It names its map by slug, so it outlives
/// the map row being replaced by a rebuild. <c>anchor_json</c> is the anchor as the wire carries it;
/// <c>view_key</c> is the gallery view it was written on, for the notes a picture shows.</summary>
[Table("map_note")]
public sealed class MapNoteRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_slug"), NotNull] public string MapSlug { get; set; } = "";
    [Column("anchor_kind"), NotNull] public string AnchorKind { get; set; } = "";
    [Column("anchor_json"), NotNull] public string AnchorJson { get; set; } = "";
    [Column("view_key")] public string? ViewKey { get; set; }
    [Column("status"), NotNull] public string Status { get; set; } = "";
    [Column("created_at"), NotNull] public DateTime CreatedAt { get; set; }
    [Column("updated_at"), NotNull] public DateTime UpdatedAt { get; set; }
}

/// <summary>One message in a note's thread (M0048): who wrote it, with which token where it was one, at which
/// of the map's changes (M0053), and the picture it carries by hash.</summary>
[Table("map_note_message")]
public sealed class MapNoteMessageRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("note_id"), NotNull] public long NoteId { get; set; }
    [Column("author_uuid")] public string? AuthorUuid { get; set; }
    [Column("author_name"), NotNull] public string AuthorName { get; set; } = "";
    [Column("token_label")] public string? TokenLabel { get; set; }
    [Column("body"), NotNull] public string Body { get; set; } = "";
    [Column("change_number"), NotNull] public long Change { get; set; }
    [Column("picture")] public string? Picture { get; set; }
    [Column("mark_json")] public string? MarkJson { get; set; }
    [Column("created_at"), NotNull] public DateTime CreatedAt { get; set; }
}

/// <summary>How far one reader has read one note's thread (M0080): the newest message they have seen.</summary>
[Table("map_note_read")]
public sealed class MapNoteReadRow
{
    [PrimaryKey, Column("note_id")] public long NoteId { get; set; }
    [PrimaryKey, Column("reader")] public string Reader { get; set; } = "";
    [Column("last_message_id"), NotNull] public long LastMessageId { get; set; }
}

/// <summary>One board of the composed-board library (M0047, M0083): what the composer made for a size band, a
/// symmetry, a cell and a seed under one composer version. <c>wools</c> holds the wool families between commas
/// (<c>,i,l,</c>) so a filter can ask for each; <c>card_json</c> is the rest of the card, its fired hard terms,
/// costliest soft terms and land spend. The board itself is the sketch a map is made from — its layout and its
/// intent — and <c>svg</c> the picture of the pieces the composer laid.</summary>
[Table("composed_board")]
public sealed class ComposedBoardRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("composer_version"), NotNull] public string ComposerVersion { get; set; } = "";
    [Column("band"), NotNull] public string Band { get; set; } = "";
    [Column("symmetry"), NotNull] public string Symmetry { get; set; } = "";
    [Column("cell"), NotNull] public int Cell { get; set; }
    [Column("seed"), NotNull] public ulong Seed { get; set; }
    [Column("score"), NotNull] public double Score { get; set; }
    [Column("wool_count"), NotNull] public int WoolCount { get; set; }
    [Column("wools"), NotNull] public string Wools { get; set; } = "";
    [Column("hub"), NotNull] public string Hub { get; set; } = "";
    [Column("frontline"), NotNull] public string Frontline { get; set; } = "";
    [Column("card_json"), NotNull] public string CardJson { get; set; } = "";
    [Column("layout_json"), NotNull] public string LayoutJson { get; set; } = "";
    [Column("intent_json"), NotNull] public string IntentJson { get; set; } = "";
    [Column("svg"), NotNull] public string Svg { get; set; } = "";
    [Column("created_at"), NotNull] public DateTime CreatedAt { get; set; }
}

[Table("author")]
public sealed class AuthorRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("uuid"), NotNull] public string Uuid { get; set; } = "";
    [Column("role"), NotNull] public string Role { get; set; } = "";
    [Column("contribution")] public string? Contribution { get; set; }
    [Column("name")] public string? Name { get; set; }
}

[Table("team")]
public sealed class TeamRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("team_key"), NotNull] public string TeamKey { get; set; } = "";
    [Column("name"), NotNull] public string Name { get; set; } = "";
    [Column("color"), NotNull] public string Color { get; set; } = "";
    [Column("dye_color"), NotNull] public string DyeColor { get; set; } = "";
    [Column("max_players"), NotNull] public int MaxPlayers { get; set; }
    [Column("min_players"), NotNull] public int MinPlayers { get; set; }
}

[Table("kit")]
public sealed class KitRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("kit_key"), NotNull] public string KitKey { get; set; } = "";
    [Column("force")] public bool? Force { get; set; }
    [Column("clear")] public bool? Clear { get; set; }
    [Column("effects_json")] public string? EffectsJson { get; set; }   // [{type,duration,amplifier}]
    [Column("max_health")] public double? MaxHealth { get; set; }        // NULL = the kit states none
    /// <summary>What the kit states that the studio does not read (M0093): <c>{attributes: {name: value},
    /// elements: [xml]}</c>, carried and written back as stated. NULL where it states nothing else.</summary>
    [Column("carried_json")] public string? CarriedJson { get; set; }
}

// An item of a kit: the slot, and the stack in it. The stack is one JSON object rather than a column per
// attribute because an ItemSpec is one statement with nineteen parts, nothing queries inside it, and a
// shop icon stores the identical object (see `shop.categories_json`) — a second column layout for the same
// type is how the two would come to disagree about what an item is.
[Table("kit_item")]
public sealed class KitItemRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("kit_id"), NotNull] public long KitId { get; set; }
    [Column("slot")] public int? Slot { get; set; }
    [Column("spec_json"), NotNull] public string SpecJson { get; set; } = "{}";
}

[Table("kit_armor")]
public sealed class KitArmorRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("kit_id"), NotNull] public long KitId { get; set; }
    [Column("slot_name"), NotNull] public string SlotName { get; set; } = "";
    [Column("spec_json"), NotNull] public string SpecJson { get; set; } = "{}";
}

[Table("region")]
public sealed class RegionRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("region_key"), NotNull] public string RegionKey { get; set; } = "";
    [Column("type"), NotNull] public string Type { get; set; } = "";
    [Column("bounds_json")] public string? BoundsJson { get; set; }
    [Column("coords_json")] public string? CoordsJson { get; set; }
    [Column("child_ref_ids_json")] public string? ChildRefIdsJson { get; set; }
    [Column("source_id")] public string? SourceId { get; set; }
}

[Table("filter")]
public sealed class FilterRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("filter_key"), NotNull] public string FilterKey { get; set; } = "";
    [Column("type"), NotNull] public string Type { get; set; } = "";
    [Column("child_ref_ids_json")] public string? ChildRefIdsJson { get; set; }
    [Column("child_key")] public string? ChildKey { get; set; }
    [Column("region_key")] public string? RegionKey { get; set; }
    [Column("params_json")] public string? ParamsJson { get; set; }
}

[Table("wool")]
public sealed class WoolRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("wool_key"), NotNull] public string WoolKey { get; set; } = "";
    [Column("color"), NotNull] public string Color { get; set; } = "";
    [Column("location_json")] public string? LocationJson { get; set; }
    [Column("wool_room_region_key")] public string? WoolRoomRegionKey { get; set; }
    [Column("team")] public string? Team { get; set; }
}

[Table("monument")]
public sealed class MonumentRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("wool_id"), NotNull] public long WoolId { get; set; }
    [Column("monument_key"), NotNull] public string MonumentKey { get; set; } = "";
    [Column("team"), NotNull] public string Team { get; set; } = "";
    [Column("location_json")] public string? LocationJson { get; set; }
    [Column("monument_region_key")] public string? MonumentRegionKey { get; set; }
}

// The DTM/DTC objectives hang off map_id, not off wool: a destroyable has no wool, and MonumentRow's
// wool_id FK would make one unrepresentable. "Monument" here always means the CTW wool monument.
[Table("destroyable")]
public sealed class DestroyableRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("destroyable_key"), NotNull] public string DestroyableKey { get; set; } = "";
    [Column("name"), NotNull] public string Name { get; set; } = "";
    [Column("owner"), NotNull] public string Owner { get; set; } = "";
    [Column("region_key")] public string? RegionKey { get; set; }
    [Column("materials"), NotNull] public string Materials { get; set; } = "";
    [Column("completion")] public double? Completion { get; set; }
    [Column("show"), NotNull] public bool Show { get; set; } = true;
    [Column("mode_changes"), NotNull] public bool ModeChanges { get; set; }
    [Column("modes_json")] public string? ModesJson { get; set; }
}

[Table("core")]
public sealed class CoreRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("core_key"), NotNull] public string CoreKey { get; set; } = "";
    [Column("name")] public string? Name { get; set; }
    [Column("owner"), NotNull] public string Owner { get; set; } = "";
    [Column("region_key")] public string? RegionKey { get; set; }
    [Column("material")] public string? Material { get; set; }
    [Column("leak")] public int? Leak { get; set; }
    [Column("mode_changes"), NotNull] public bool ModeChanges { get; set; }
    [Column("modes_json")] public string? ModesJson { get; set; }
}

// A CP/KotH point. Every knob is nullable and stays NULL when the map did not state one, because the
// default PGM then applies depends on `element` — filling one in would store a different map.
[Table("control_point")]
public sealed class ControlPointRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("control_point_key"), NotNull] public string ControlPointKey { get; set; } = "";
    [Column("name")] public string? Name { get; set; }
    [Column("element"), NotNull] public string Element { get; set; } = "";   // control-points | king
    [Column("capture_region_key")] public string? CaptureRegionKey { get; set; }
    [Column("progress_region_key")] public string? ProgressRegionKey { get; set; }
    [Column("owner_region_key")] public string? OwnerRegionKey { get; set; }
    [Column("visual_materials_key")] public string? VisualMaterialsKey { get; set; }
    [Column("initial_owner")] public string? InitialOwner { get; set; }
    [Column("capture_time")] public string? CaptureTime { get; set; }
    [Column("capture_rule")] public string? CaptureRule { get; set; }
    [Column("capture_filter_key")] public string? CaptureFilterKey { get; set; }
    [Column("player_filter_key")] public string? PlayerFilterKey { get; set; }
    [Column("incremental")] public bool? Incremental { get; set; }
    [Column("recovery")] public double? Recovery { get; set; }
    [Column("decay")] public double? Decay { get; set; }
    [Column("owned_decay")] public double? OwnedDecay { get; set; }
    [Column("contested")] public double? Contested { get; set; }
    [Column("time_multiplier")] public double? TimeMultiplier { get; set; }
    [Column("neutral_state")] public bool? NeutralState { get; set; }
    [Column("permanent"), NotNull] public bool Permanent { get; set; }
    [Column("points")] public double? Points { get; set; }
    [Column("owner_points")] public double? OwnerPoints { get; set; }
    [Column("points_growth")] public double? PointsGrowth { get; set; }
    [Column("show_progress")] public bool? ShowProgress { get; set; }
    [Column("required")] public bool? Required { get; set; }
    [Column("show"), NotNull] public bool Show { get; set; } = true;
}

// The <score> module, at most one row per map. A map with no row declared no element, which is the map on
// which nothing scores at all — not one whose limit happens to be unset.
[Table("map_score")]
public sealed class ScoreRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("initial")] public int? Initial { get; set; }
    [Column("score_limit")] public int? Limit { get; set; }
    [Column("enforce_limit")] public bool? EnforceLimit { get; set; }
    [Column("kills")] public int? Kills { get; set; }
    [Column("deaths")] public int? Deaths { get; set; }
    [Column("mercy")] public int? Mercy { get; set; }
    [Column("mercy_min")] public int? MercyMin { get; set; }
    [Column("display")] public string? Display { get; set; }
    [Column("scoreboard_filter_key")] public string? ScoreboardFilterKey { get; set; }
    [Column("king"), NotNull] public bool King { get; set; }
}

/// <summary>A flag, a post declared beside the flags, or a net declared beside them (M0069): the whole
/// statement as one JSON document in the map document's shape.</summary>
[Table("flag")]
public sealed class FlagRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("spec_json"), NotNull] public string SpecJson { get; set; } = "{}";
}

[Table("flag_post")]
public sealed class FlagPostRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("spec_json"), NotNull] public string SpecJson { get; set; } = "{}";
}

[Table("flag_net")]
public sealed class FlagNetRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("spec_json"), NotNull] public string SpecJson { get; set; } = "{}";
}

/// <summary>A portal (M0072): the whole statement as one JSON document in the map document's shape.</summary>
[Table("portal")]
public sealed class PortalRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("spec_json"), NotNull] public string SpecJson { get; set; } = "{}";
}

/// <summary>A map's damage module (M0073), one JSON document in the map document's shape.</summary>
[Table("damage")]
public sealed class DamageRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("spec_json"), NotNull] public string SpecJson { get; set; } = "{}";
}

/// <summary>A map's match rules (M0074) — its time limit, respawn rules, blitz, rage and kill rewards — as one
/// JSON document holding the map document's keys for them.</summary>
[Table("match_rules")]
public sealed class MatchRulesRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("spec_json"), NotNull] public string SpecJson { get; set; } = "{}";
}

/// <summary>A score box (M0072), one JSON document in the map document's shape.</summary>
[Table("score_box")]
public sealed class ScoreBoxRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("spec_json"), NotNull] public string SpecJson { get; set; } = "{}";
}

// A shop and the whole tree under it. The categories are one JSON document rather than two more tables:
// a category has no life outside its shop and an icon none outside its category, nothing queries into
// either, and the studio's UI does not edit them.
[Table("shop")]
public sealed class ShopRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("shop_key"), NotNull] public string ShopKey { get; set; } = "";
    [Column("name")] public string? Name { get; set; }
    [Column("categories_json"), NotNull] public string CategoriesJson { get; set; } = "[]";
}

// A shopkeeper. `shop_key` is a reference and deliberately NOT a foreign key: a map may take its shops from
// an <include> the studio reads without splicing, so a keeper naming a shop no row holds is a whole map.
// Location and region are alternatives — the two forms PGM's point provider takes — and `yaw` is null where
// the map stated no facing.
[Table("shopkeeper")]
public sealed class ShopkeeperRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("shop_key"), NotNull] public string ShopKey { get; set; } = "";
    [Column("name")] public string? Name { get; set; }
    [Column("mob")] public string? Mob { get; set; }             // NULL = PGM's villager
    [Column("location_json")] public string? LocationJson { get; set; }
    [Column("region_key")] public string? RegionKey { get; set; }
    [Column("yaw")] public double? Yaw { get; set; }
}

[Table("mode")]
public sealed class ModeRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("mode_key"), NotNull] public string ModeKey { get; set; } = "";
    [Column("name")] public string? Name { get; set; }
    [Column("after"), NotNull] public string After { get; set; } = "";
    [Column("material")] public string? Material { get; set; }
    [Column("show_before")] public string? ShowBefore { get; set; }
    [Column("filter_key")] public string? FilterKey { get; set; }
    [Column("action_key")] public string? ActionKey { get; set; }
}

[Table("spawn")]
public sealed class SpawnRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("is_observer"), NotNull] public bool IsObserver { get; set; }
    [Column("team"), NotNull] public string Team { get; set; } = "";
    [Column("kit")] public string? Kit { get; set; }
    [Column("regions_json"), NotNull] public string RegionsJson { get; set; } = "[]";   // [{region, yaw}]
    [Column("region_json")] public string? RegionJson { get; set; }
}

[Table("map_spawner")]
public sealed class MapSpawnerRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("spawn_region_key")] public string? SpawnRegionKey { get; set; }
    [Column("player_region_key")] public string? PlayerRegionKey { get; set; }
    [Column("delay")] public string? Delay { get; set; }
    [Column("max_entities")] public int? MaxEntities { get; set; }
    [Column("items_json")] public string? ItemsJson { get; set; }
}

[Table("renewable")]
public sealed class RenewableRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("region_key")] public string? RegionKey { get; set; }
    [Column("rate")] public double? Rate { get; set; }
    [Column("renew_filter")] public string? RenewFilter { get; set; }
    [Column("replace_filter")] public string? ReplaceFilter { get; set; }
    [Column("grow")] public bool? Grow { get; set; }
}

[Table("block_drop_rule")]
public sealed class BlockDropRuleRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("region_key")] public string? RegionKey { get; set; }
    [Column("filter_key")] public string? FilterKey { get; set; }
    [Column("replacement")] public string? Replacement { get; set; }
    [Column("wrong_tool")] public bool? WrongTool { get; set; }
    [Column("items_json")] public string? ItemsJson { get; set; }
}

[Table("apply_rule")]
public sealed class ApplyRuleRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("rule_key")] public string? RuleKey { get; set; }
    [Column("region_key")] public string? RegionKey { get; set; }
    [Column("events_json")] public string? EventsJson { get; set; }
}

[Table("wool_block")]
public sealed class WoolBlockRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("world_x"), NotNull] public int WorldX { get; set; }
    [Column("world_z"), NotNull] public int WorldZ { get; set; }
    [Column("world_y"), NotNull] public int WorldY { get; set; }
    [Column("color"), NotNull] public string Color { get; set; } = "";
}

[Table("resource_block")]
public sealed class ResourceBlockRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("world_x"), NotNull] public int WorldX { get; set; }
    [Column("world_z"), NotNull] public int WorldZ { get; set; }
    [Column("world_y"), NotNull] public int WorldY { get; set; }
    [Column("resource_type"), NotNull] public string ResourceType { get; set; } = "";
}

[Table("chest_item")]
public sealed class ChestItemRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("world_x"), NotNull] public int WorldX { get; set; }
    [Column("world_z"), NotNull] public int WorldZ { get; set; }
    [Column("world_y"), NotNull] public int WorldY { get; set; }
    [Column("chest_type"), NotNull] public string ChestType { get; set; } = "";
    [Column("slot"), NotNull] public int Slot { get; set; }
    [Column("item_id"), NotNull] public string ItemId { get; set; } = "";
    [Column("item_damage"), NotNull] public int ItemDamage { get; set; }
    [Column("count"), NotNull] public int Count { get; set; }
}

[Table("spawner_block")]
public sealed class SpawnerBlockRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("world_x"), NotNull] public int WorldX { get; set; }
    [Column("world_z"), NotNull] public int WorldZ { get; set; }
    [Column("world_y"), NotNull] public int WorldY { get; set; }
    [Column("entity_id")] public string? EntityId { get; set; }
    [Column("spawns_wool")] public bool? SpawnsWool { get; set; }
    [Column("spawn_item_id")] public string? SpawnItemId { get; set; }
    [Column("spawn_item_damage")] public int? SpawnItemDamage { get; set; }
    [Column("spawn_count")] public int? SpawnCount { get; set; }
    [Column("spawn_range")] public int? SpawnRange { get; set; }
    [Column("min_spawn_delay")] public int? MinSpawnDelay { get; set; }
    [Column("max_spawn_delay")] public int? MaxSpawnDelay { get; set; }
    [Column("required_player_range")] public int? RequiredPlayerRange { get; set; }
    [Column("max_nearby_entities")] public int? MaxNearbyEntities { get; set; }
}

/// <summary>A proposed DTC core (<c>core_candidate</c>) — the ingest output of <c>CoreSuggester.Gather</c>,
/// stored because the world it was read from is discarded straight afterwards. Mirrors
/// <c>CoreSuggestion</c> (PgmStudio.Minecraft) plus its map.</summary>
[Table("core_candidate")]
public sealed class CoreCandidateRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("min_x"), NotNull] public int MinX { get; set; }
    [Column("min_y"), NotNull] public int MinY { get; set; }
    [Column("min_z"), NotNull] public int MinZ { get; set; }
    [Column("max_x"), NotNull] public int MaxX { get; set; }
    [Column("max_y"), NotNull] public int MaxY { get; set; }
    [Column("max_z"), NotNull] public int MaxZ { get; set; }
    [Column("lava_blocks"), NotNull] public int LavaBlocks { get; set; }
    [Column("shell"), NotNull] public int Shell { get; set; }
    [Column("float_blocks"), NotNull] public int FloatBlocks { get; set; }
    [Column("open_top"), NotNull] public bool OpenTop { get; set; }
}

/// <summary>A banner a scanned world holds (<c>flag_candidate</c>, M0071): where a flag could stand.</summary>
[Table("flag_candidate")]
public sealed class FlagCandidateRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("world_x"), NotNull] public int WorldX { get; set; }
    [Column("world_y"), NotNull] public int WorldY { get; set; }
    [Column("world_z"), NotNull] public int WorldZ { get; set; }
    [Column("wall"), NotNull] public bool Wall { get; set; }
    [Column("facing"), NotNull] public int Facing { get; set; }
    [Column("color"), NotNull] public string Color { get; set; } = "";
    [Column("patterns_json"), NotNull] public string PatternsJson { get; set; } = "[]";
}

/// <summary>A proposed destroyable (<c>destroyable_candidate</c>) — the mass's box, what it is made of, and
/// the two neighbourhood readings that proposed it.</summary>
[Table("destroyable_candidate")]
public sealed class DestroyableCandidateRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("min_x"), NotNull] public int MinX { get; set; }
    [Column("min_y"), NotNull] public int MinY { get; set; }
    [Column("min_z"), NotNull] public int MinZ { get; set; }
    [Column("max_x"), NotNull] public int MaxX { get; set; }
    [Column("max_y"), NotNull] public int MaxY { get; set; }
    [Column("max_z"), NotNull] public int MaxZ { get; set; }
    [Column("materials"), NotNull] public string Materials { get; set; } = "";
    [Column("blocks"), NotNull] public int Blocks { get; set; }
    [Column("same_nearby"), NotNull] public int SameNearby { get; set; }
    [Column("elevation"), NotNull] public int Elevation { get; set; }
}

/// <summary>A gathered monument candidate (F9, <c>monument_candidate</c>) — the style-agnostic ingest
/// output of <c>MonumentSuggester.Gather</c>; the authoring <c>Score</c> reads these back per map + box.
/// Mirrors <c>MonumentCandidate</c> (PgmStudio.Minecraft) minus <c>Id</c>/<c>MapId</c>.</summary>
[Table("monument_candidate")]
public sealed class MonumentCandidateRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("cand_x"), NotNull] public int CandX { get; set; }
    [Column("cand_y"), NotNull] public int CandY { get; set; }
    [Column("cand_z"), NotNull] public int CandZ { get; set; }
    [Column("source"), NotNull] public string Source { get; set; } = "";
    [Column("pedestal_id"), NotNull] public int PedestalId { get; set; }
    [Column("pedestal_data"), NotNull] public int PedestalData { get; set; }
    [Column("cap_id"), NotNull] public int CapId { get; set; }
    [Column("cap_data"), NotNull] public int CapData { get; set; }
    [Column("color_hint")] public string? ColorHint { get; set; }
    [Column("sign_x")] public int? SignX { get; set; }
    [Column("sign_y")] public int? SignY { get; set; }
    [Column("sign_z")] public int? SignZ { get; set; }
    [Column("sign_facing")] public int? SignFacing { get; set; }
    [Column("sign_text")] public string? SignText { get; set; }
    [Column("stand_head_color")] public string? StandHeadColor { get; set; }
    [Column("stand_name")] public string? StandName { get; set; }
    [Column("evidence")] public string? Evidence { get; set; }
}

[Table("segment")]
public sealed class SegmentRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("world_x"), NotNull] public int WorldX { get; set; }
    [Column("world_z"), NotNull] public int WorldZ { get; set; }
    [Column("world_y_start"), NotNull] public int WorldYStart { get; set; }
    [Column("world_y_end"), NotNull] public int WorldYEnd { get; set; }
}

/// <summary>A y=0 block no <see cref="SegmentRow"/> holds (M0040): it makes the column not void to PGM's
/// void filter without being ground anyone stands on.</summary>
[Table("floor_mark")]
public sealed class FloorMarkRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("world_x"), NotNull] public int WorldX { get; set; }
    [Column("world_z"), NotNull] public int WorldZ { get; set; }
    [Column("block_id"), NotNull] public int BlockId { get; set; }
}

/// <summary>A run of door blocks standing on solid ground (M0041): solid, so its segment keeps it, and
/// opened by a walk where the map lets players break blocks in its column.</summary>
[Table("door_run")]
public sealed class DoorRunRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("world_x"), NotNull] public int WorldX { get; set; }
    [Column("world_z"), NotNull] public int WorldZ { get; set; }
    [Column("world_y_start"), NotNull] public int WorldYStart { get; set; }
    [Column("world_y_end"), NotNull] public int WorldYEnd { get; set; }
}

/// <summary>A ladder, vine or water run (M0068), as the feet heights a player climbs or swims through in its
/// column — a <c>WalkLift</c>.</summary>
[Table("lift_run")]
public sealed class LiftRunRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("world_x"), NotNull] public int WorldX { get; set; }
    [Column("world_z"), NotNull] public int WorldZ { get; set; }
    [Column("world_y_start"), NotNull] public int WorldYStart { get; set; }
    [Column("world_y_end"), NotNull] public int WorldYEnd { get; set; }
}

[Table("map_artifact")]
public sealed class MapArtifactRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_id"), NotNull] public long MapId { get; set; }
    [Column("kind"), NotNull] public string Kind { get; set; } = "";
    [Column("data"), NotNull] public byte[] Data { get; set; } = [];
    /// <summary>Which version of this artifact the row holds — bumped by every save, answered as an
    /// <c>ETag</c>, and what an <c>If-Match</c> is checked against.</summary>
    [Column("revision"), NotNull] public long Revision { get; set; } = 1;
}

/// <summary>Map symmetry (confirmed in Configure's World phase, docs/tools/configure.md) — promoted from the
/// <c>symmetry_json</c> artifact to a first-class row (one per map). The scalars are what consumers query
/// (orbit, counterpart, team-count, the World step); <c>ModesJson</c> is the irregular candidate list;
/// <c>center_cell</c> and the <c>primary</c> projection are derived on read. <c>ExcludedIslandsJson</c> /
/// <c>DetectionLayer</c> are the authoring World-step inputs (populated by the World step; null for existing maps).</summary>
[Table("symmetry")]
public sealed class SymmetryRow
{
    [PrimaryKey, Column("map_id")] public long MapId { get; set; }
    [Column("status"), NotNull] public string Status { get; set; } = "unconfirmed";  // unconfirmed | confirmed | none
    [Column("center_x")] public double? CenterX { get; set; }
    [Column("center_z")] public double? CenterZ { get; set; }
    [Column("primary_type")] public string? PrimaryType { get; set; }
    [Column("primary_confidence")] public double? PrimaryConfidence { get; set; }
    [Column("primary_user_override"), NotNull] public bool PrimaryUserOverride { get; set; }
    [Column("modes_json"), NotNull] public string ModesJson { get; set; } = "[]";     // [{type,detected,confidence}]
    [Column("excluded_islands_json")] public string? ExcludedIslandsJson { get; set; } // §6b authoring input
    [Column("detection_layer")] public string? DetectionLayer { get; set; }            // §6b: cleanbase|bedrock|y0
    [Column("updated_at")] public DateTime UpdatedAt { get; set; }
}

/// <summary>Well-known <see cref="MapArtifactRow.Kind"/> values.</summary>
public static class ArtifactKind
{
    public const string SurfaceParquet = "surface_parquet";
    public const string IslandsJson = "islands_json";
    // Every block id the scanned world holds, as a sorted JSON array: what the export reads the world's
    // inventory clutter from (BlockDrops). Written by the world scan; a map scanned without it has none.
    public const string WorldBlocksJson = "world_blocks_json";
    // symmetry_json was promoted to the `symmetry` table (M0003).
    public const string MapConfigJson = "map_config_json";
    // Declarative authoring intent for NEW maps (docs/pgm/new-map-authoring.md): the source of
    // truth the generator projects into regions/filters/apply-rules. It lives
    // outside the entity-replace codec, so it survives MapWriter.SaveDocAsync and is never part of the
    // PGM document. Presence of this artifact is what makes a map "intent-authored".
    public const string MapIntentJson = "map_intent_json";
    // Sketch tool authoring source (docs/tools/sketch.md): the drawn layout (setup +
    // shapes + island metadata, the browser's JS-origin blob) for a draft map. Like the intent
    // it lives outside the entity-replace codec. A draft map with this artifact but no
    // layer_parquet is a sketch-in-progress; "finish" rasterizes it into the geometry artifacts (S2e).
    public const string SketchLayoutJson = "sketch_layout_json";
    // The plan a map was planned from (docs/tools/generator.md), kept as read-only history: the cell-grid
    // layout + globals. Like the sketch layout it lives outside the entity-replace codec; the map's
    // plan_source_id links back to the generator `plan` candidate it was authored from.
    public const string PlanJson = "plan_json";
    // The Douglas-Peucker simplified island outlines of an EXISTING map, in the sketch layout format
    // (one "add" polygon per island + a "subtract" per hole). Derived from islands_json — distinct from the
    // authored SketchLayoutJson so it neither re-stages the map to Sketch nor clobbers a real draft sketch.
    public const string IslandSketchJson = "island_sketch_json";
    // Hand-cut lane decompositions gathered with the retired decompose surface (island_sketch outlines
    // cut into role-tagged lane polygons, sketch layout format). Stored data kept; no writer remains.
    public const string LaneDecompositionJson = "lane_decomposition_json";
    // The pictures an author kept of a board from a player's eye (docs/tools/sketch.md, Review): a list of
    // named views. A sidecar rather than a part of the layout, so keeping a picture is not an edit to the
    // board and the world it builds.
    public const string MapViewsJson = "map_views_json";
    // The map's places (docs/tools/sketch.md, Draw's Places step): named shapes stating what the board is for,
    // drawn over its ground and making none. Kept, so every write is a change in the map's history.
    public const string PlacesJson = "map_places_json";
    // The refinement a map's source last stated (docs/tools/flow.md, A map's source): everything its plan
    // cannot, as the source stated it, and `{}` where a source stated none.
    public const string RefinementJson = "refinement_json";

    /// <summary>The documents a map is authored in, whose every write is a change the map keeps
    /// (<see cref="MapChangeRow"/>) and whose revision is the number of the change that last wrote it, each with
    /// the word it is named by on the wire (<see cref="Vocabulary.DocumentNames"/>). The rest are derived from
    /// them or are pictures of the board, and count their own revisions.</summary>
    public static readonly IReadOnlyDictionary<string, string> Kept = new Dictionary<string, string>
    {
        [RefinementJson] = Vocabulary.DocumentNames.Refinement,
        [SketchLayoutJson] = Vocabulary.DocumentNames.Layout,
        [MapIntentJson] = Vocabulary.DocumentNames.Intent,
        [PlacesJson] = Vocabulary.DocumentNames.Places,
    };
}

/// <summary>One write to a map's documents (M0052): its number, which counts up per slug and never repeats,
/// who wrote it, where its documents came from where the writer said, and a note. Keyed by slug, as a note is,
/// so a board rebuilt over its own slug carries on its history.</summary>
[Table("map_change")]
public sealed class MapChangeRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("map_slug"), NotNull] public string MapSlug { get; set; } = "";
    [Column("number"), NotNull] public long Number { get; set; }
    [Column("created_at"), NotNull] public DateTime CreatedAt { get; set; }
    [Column("writer_uuid")] public string? WriterUuid { get; set; }
    [Column("writer_name")] public string? WriterName { get; set; }
    [Column("token_label")] public string? TokenLabel { get; set; }
    [Column("origin_json")] public string? OriginJson { get; set; }
    [Column("note")] public string? Note { get; set; }
    [Column("discarded_json")] public string? DiscardedJson { get; set; }
}

/// <summary>A document a change wrote: its kind and the hash of its bytes in <see cref="DocumentBlobRow"/>.</summary>
[Table("map_change_document")]
public sealed class MapChangeDocumentRow
{
    [PrimaryKey(0), Column("change_id")] public long ChangeId { get; set; }
    [PrimaryKey(1), Column("kind"), NotNull] public string Kind { get; set; } = "";
    [Column("blob_hash"), NotNull] public string BlobHash { get; set; } = "";
}

/// <summary>A document's bytes, kept once under the SHA-256 of what was written and stored gzipped.</summary>
[Table("document_blob")]
public sealed class DocumentBlobRow
{
    [PrimaryKey, Column("hash")] public string Hash { get; set; } = "";
    [Column("data"), NotNull] public byte[] Data { get; set; } = [];
    [Column("length"), NotNull] public long Length { get; set; }
}

/// <summary>The last change number a slug has used. It outlives the map's row and its history, so a map
/// rebuilt or recreated under a slug numbers on from every change the slug ever answered.</summary>
[Table("map_change_sequence")]
public sealed class MapChangeSequenceRow
{
    [PrimaryKey, Column("map_slug")] public string MapSlug { get; set; } = "";
    [Column("last_number"), NotNull] public long LastNumber { get; set; }
}

/// <summary>A persisted layout plan (see M0008_Plan). A standalone corpus row — no map FK. <see cref="Origin"/>
/// is generated | authored | imported; the descriptor columns (<see cref="RequestJson"/>/<see cref="Seed"/>/
/// <see cref="ComposerVersion"/>) are populated only for generated rows. <see cref="ParentId"/> is the
/// fork-provenance back-reference.</summary>
[Table("plan")]
public sealed class PlanRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("name"), NotNull] public string Name { get; set; } = "";
    [Column("origin"), NotNull] public string Origin { get; set; } = "";
    [Column("plan_json"), NotNull] public string PlanJson { get; set; } = "";
    [Column("content_hash"), NotNull] public string ContentHash { get; set; } = "";
    [Column("parent_id")] public long? ParentId { get; set; }
    [Column("request_json")] public string? RequestJson { get; set; }
    [Column("seed")] public ulong? Seed { get; set; }
    [Column("composer_version")] public string? ComposerVersion { get; set; }
    [Column("structure")] public string? Structure { get; set; }   // canonical StructureSummary bucket key (generated rows)
    [Column("created_at")] public DateTime CreatedAt { get; set; }
    [Column("updated_at")] public DateTime UpdatedAt { get; set; }
}

/// <summary>Well-known <see cref="PlanRow.Origin"/> values.</summary>
public static class PlanOrigin
{
    public const string Generated = "generated";
    public const string Authored = "authored";
    public const string Imported = "imported";
}

/// <summary>A reusable terrain-paint <see cref="Style"/> — one named material recipe (see M0011). <see cref="Kind"/>
/// is the material discriminator (<c>MaterialKind</c>); <see cref="Params"/> is one serialized
/// <c>TerrainMaterial</c>, the polymorphic subtree kept in the leaf. The unit a library is browsed and reused by.</summary>
[Table("style")]
public sealed class StyleRow : ILibraryRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("name"), NotNull] public string Name { get; set; } = "";
    /// <summary>The seed folder entry this row holds, or null for an author's row.</summary>
    [Column("seed_key")] public string? SeedKey { get; set; }
    /// <summary>The account that made the row, which alone may change it besides an admin; null for a seeded row
    /// and for a row stored before rows recorded their maker.</summary>
    [Column("owner_uuid")] public string? OwnerUuid { get; set; }
    [Column("kind"), NotNull] public string Kind { get; set; } = "";
    [Column("params_json"), NotNull] public string Params { get; set; } = "";
    [Column("created_at")] public DateTime CreatedAt { get; set; }
}

/// <summary>One named biome field (see M0032) — its kind and the serialized <c>BiomeField</c> under it. Shaped
/// like a <see cref="StyleRow"/> because it is the same kind of thing: one recipe, named once and reused.</summary>
[Table("biome_pattern")]
public sealed class BiomePatternRow : ILibraryRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("name"), NotNull] public string Name { get; set; } = "";
    /// <summary>The seed folder entry this row holds, or null for an author's row.</summary>
    [Column("seed_key")] public string? SeedKey { get; set; }
    /// <summary>The account that made the row, which alone may change it besides an admin; null for a seeded row
    /// and for a row stored before rows recorded their maker.</summary>
    [Column("owner_uuid")] public string? OwnerUuid { get; set; }
    [Column("kind"), NotNull] public string Kind { get; set; } = "";
    [Column("params_json"), NotNull] public string Params { get; set; } = "";
    [Column("created_at")] public DateTime CreatedAt { get; set; }
}

/// <summary>A terrain-paint theme's geometry knobs (see M0011). The per-bucket materials live in
/// <see cref="ThemeBucketRow"/> — a theme is a composition of styles, not a monolith.</summary>
[Table("theme")]
public sealed class ThemeRow : ILibraryRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("name"), NotNull] public string Name { get; set; } = "";
    /// <summary>The seed folder entry this row holds, or null for an author's row.</summary>
    [Column("seed_key")] public string? SeedKey { get; set; }
    /// <summary>The account that made the row, which alone may change it besides an admin; null for a seeded row
    /// and for a row stored before rows recorded their maker.</summary>
    [Column("owner_uuid")] public string? OwnerUuid { get; set; }
    [Column("bedrock_relative")] public bool BedrockRelative { get; set; }
    [Column("bedrock_value")] public int BedrockValue { get; set; }
    [Column("rim_edges"), NotNull] public string RimEdges { get; set; } = "drop";   // void | drop | boundary
    [Column("wall_on_terrain_faces")] public bool WallOnTerrainFaces { get; set; }
    [Column("created_at")] public DateTime CreatedAt { get; set; }
}

/// <summary>One bucket binding of a <see cref="ThemeRow"/> (see M0011): the themeable bucket
/// (<c>ThemeBuckets</c>), what fills it, and the bucket's depth (rim/surface) and toggle. What fills it is one
/// block written in place (<see cref="BlockId"/>, <see cref="BlockData"/>, <see cref="BlockLaid"/>) or a
/// <see cref="StyleRow"/> pattern, never both. Neither binds nothing: the bucket keeps the built-in material
/// and the row is carried for its depth and toggle alone, which is how a theme stores "no rim".
/// Unique per (theme, bucket); cascades with its theme, restricts its style.</summary>
[Table("theme_bucket")]
public sealed class ThemeBucketRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("theme_id"), NotNull] public long ThemeId { get; set; }
    [Column("bucket"), NotNull] public string Bucket { get; set; } = "";
    [Column("style_id")] public long? StyleId { get; set; }
    [Column("block_id")] public int? BlockId { get; set; }
    [Column("block_data")] public int BlockData { get; set; }
    [Column("block_laid")] public bool BlockLaid { get; set; }
    [Column("depth")] public int Depth { get; set; }
    [Column("enabled")] public bool Enabled { get; set; }
    /// <summary>The surface's depth by slope, as JSON <c>[{"below", "depth"}, …]</c>; null takes <see cref="Depth"/>.</summary>
    [Column("soil")] public string? Soil { get; set; }
}

/// <summary>A room shell's finish (see M0012): the per-part extents plus the knobs that are not materials —
/// the eave, the roof hole, and the door. The materials live in <see cref="RoomStyleBandRow"/>, because a
/// shell's part is a stack of them rather than one.</summary>
[Table("room_style")]
public sealed class RoomStyleRow : ILibraryRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("name"), NotNull] public string Name { get; set; } = "";
    /// <summary>The seed folder entry this row holds, or null for an author's row.</summary>
    [Column("seed_key")] public string? SeedKey { get; set; }
    /// <summary>The account that made the row, which alone may change it besides an admin; null for a seeded row
    /// and for a row stored before rows recorded their maker.</summary>
    [Column("owner_uuid")] public string? OwnerUuid { get; set; }
    [Column("floor_depth")] public int FloorDepth { get; set; } = 1;
    [Column("wall_height")] public int WallHeight { get; set; } = 7;
    [Column("roof_form"), NotNull] public string RoofForm { get; set; } = "flat";
    [Column("pitch")] public int Pitch { get; set; } = 1;
    [Column("overhang")] public int Overhang { get; set; }
    [Column("roof_hole")] public bool RoofHole { get; set; } = true;
    [Column("ridge_cap")] public bool RidgeCap { get; set; }

    // The storeys stacked inside (M0017). One is the building every row was before there were storeys;
    // storey_clear 0 defers to wall_height, so a single-storey row is untouched by either column.
    [Column("storey_count")] public int StoreyCount { get; set; } = 1;
    [Column("storey_clear")] public int StoreyClear { get; set; }
    [Column("door"), NotNull] public string Door { get; set; } = "stained-glass-pane";
    [Column("door_width")] public int? DoorWidth { get; set; }   // null: the default the doorway takes (M0095)
    [Column("door_height")] public int DoorHeight { get; set; } = 3;

    // The floor's top course in plan (M0016): how wide the ring hugging the walls is and how far in the
    // centred plate starts. Their materials are bands bound to the border/field/inlay parts, so only the
    // two distances are columns.
    [Column("border_width")] public int BorderWidth { get; set; } = 1;
    [Column("inlay_inset")] public int InlayInset { get; set; } = 2;

    // The windows (M0016). The block is an id rather than a bound style because its metadata is geometry.
    [Column("window_form"), NotNull] public string WindowForm { get; set; } = "none";
    [Column("window_block")] public int WindowBlock { get; set; } = 102;
    [Column("window_data")] public int WindowData { get; set; }
    [Column("window_sill")] public int WindowSill { get; set; } = 2;
    [Column("window_width")] public int WindowWidth { get; set; } = 2;
    [Column("window_height")] public int WindowHeight { get; set; } = 2;
    [Column("window_spacing")] public int WindowSpacing { get; set; } = 3;

    // The porch (M0016). Depth 0 is no porch at all, which is why it needs no flag of its own.
    [Column("porch_depth")] public int PorchDepth { get; set; }
    [Column("porch_inset")] public int PorchInset { get; set; }
    [Column("front"), NotNull] public string Front { get; set; } = "front";   // the wall the door faces; front = the building's own
    [Column("footprint"), NotNull] public string Footprint { get; set; } = "8x8";   // the shell its card is drawn on (M0096)
    [Column("porch_edge"), NotNull] public string PorchEdge { get; set; } = "front";
    [Column("porch_roof"), NotNull] public string PorchRoof { get; set; } = "gable";
    [Column("porch_rail_block")] public int PorchRailBlock { get; set; } = 85;

    // The part styles this house is composed from (M0018). Each is optional and each, when bound, takes over
    // from the columns above that describe the same part — so an unbound house is exactly the building its own
    // columns always described, and no row had to be migrated to gain the level.
    [Column("beam_block")] public int BeamBlock { get; set; } = -1;
    [Column("beam_data")] public int BeamData { get; set; }
    [Column("beam_reach")] public int BeamReach { get; set; } = 1;
    [Column("roof_slab")] public int RoofSlab { get; set; } = -1;
    [Column("roof_slab_data")] public int RoofSlabData { get; set; }
    [Column("roof_stair")] public int RoofStair { get; set; } = -1;
    [Column("roof_wear")] public double RoofWear { get; set; }
    [Column("gable_window_form"), NotNull] public string GableWindowForm { get; set; } = "none";
    [Column("gable_window_block")] public int GableWindowBlock { get; set; } = 102;
    [Column("gable_window_data")] public int GableWindowData { get; set; }
    [Column("gable_window_sill")] public int GableWindowSill { get; set; } = 1;
    [Column("gable_window_width")] public int GableWindowWidth { get; set; } = 1;
    [Column("gable_window_height")] public int GableWindowHeight { get; set; } = 1;
    [Column("door_head_form"), NotNull] public string DoorHeadForm { get; set; } = "none";
    [Column("door_head_block")] public int DoorHeadBlock { get; set; } = 53;
    [Column("door_head_fill"), NotNull] public string DoorHeadFill { get; set; } = "upperSlab";
    [Column("door_head_fill_block")] public int DoorHeadFillBlock { get; set; } = 126;
    [Column("door_head_fill_data")] public int DoorHeadFillData { get; set; }
    [Column("window_host_block")] public int WindowHostBlock { get; set; } = -1;
    [Column("window_host_data")] public int WindowHostData { get; set; }
    [Column("roof_style_id")] public long? RoofStyleId { get; set; }
    [Column("porch_style_id")] public long? PorchStyleId { get; set; }

    [Column("created_at")] public DateTime CreatedAt { get; set; }
}

/// <summary>Everything above the eave (M0018): which form the roof takes, how steeply it climbs, how far it
/// oversails and whether it carries a hole or a capped ridge. Its materials — the roof body, the verge and
/// the gable face — are bands in <see cref="RoofStyleBandRow"/>.</summary>
[Table("roof_style")]
public sealed class RoofStyleRow : ILibraryRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("name"), NotNull] public string Name { get; set; } = "";
    /// <summary>The seed folder entry this row holds, or null for an author's row.</summary>
    [Column("seed_key")] public string? SeedKey { get; set; }
    /// <summary>The account that made the row, which alone may change it besides an admin; null for a seeded row
    /// and for a row stored before rows recorded their maker.</summary>
    [Column("owner_uuid")] public string? OwnerUuid { get; set; }
    [Column("form"), NotNull] public string Form { get; set; } = "gable";
    [Column("roof_slab")] public int RoofSlab { get; set; } = -1;
    [Column("roof_slab_data")] public int RoofSlabData { get; set; }
    [Column("roof_stair")] public int RoofStair { get; set; } = -1;
    [Column("roof_wear")] public double RoofWear { get; set; }
    [Column("pitch")] public int Pitch { get; set; } = 1;
    [Column("overhang")] public int Overhang { get; set; } = 1;
    [Column("roof_hole")] public bool RoofHole { get; set; }
    [Column("ridge_cap")] public bool RidgeCap { get; set; }
    [Column("created_at")] public DateTime CreatedAt { get; set; }
}

/// <summary>One room (M0018): the air a player stands in, the windows through its walls and how its own floor
/// is divided in plan. Its materials — the wall stack, the corner posts and the three floor zones — are
/// bands in <see cref="StoreyStyleBandRow"/>. A house stacks these through
/// <see cref="RoomStyleStoreyRow"/>.</summary>
[Table("storey_style")]
public sealed class StoreyStyleRow : ILibraryRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("name"), NotNull] public string Name { get; set; } = "";
    /// <summary>The seed folder entry this row holds, or null for an author's row.</summary>
    [Column("seed_key")] public string? SeedKey { get; set; }
    /// <summary>The account that made the row, which alone may change it besides an admin; null for a seeded row
    /// and for a row stored before rows recorded their maker.</summary>
    [Column("owner_uuid")] public string? OwnerUuid { get; set; }
    [Column("clear")] public int Clear { get; set; } = 3;
    [Column("border_width")] public int BorderWidth { get; set; } = 1;
    [Column("inlay_inset")] public int InlayInset { get; set; } = 2;
    [Column("window_form"), NotNull] public string WindowForm { get; set; } = "none";
    [Column("window_block")] public int WindowBlock { get; set; } = 102;
    [Column("window_data")] public int WindowData { get; set; }
    [Column("window_sill")] public int WindowSill { get; set; } = 2;
    [Column("window_width")] public int WindowWidth { get; set; } = 2;
    [Column("window_height")] public int WindowHeight { get; set; } = 2;
    [Column("window_spacing")] public int WindowSpacing { get; set; } = 3;
    [Column("window_host_block")] public int WindowHostBlock { get; set; } = -1;
    [Column("window_host_data")] public int WindowHostData { get; set; }
    [Column("created_at")] public DateTime CreatedAt { get; set; }
}

/// <summary>The strip of footprint the walls give up (M0018): how deep, how far in from each end, which wall,
/// what the canopy over it is shaped like and what the rail along its open edges is made of. No band table —
/// a porch stands on the house's own floor and under a canopy in the roof's own material, so what is left to
/// it is its shape.</summary>
[Table("porch_style")]
public sealed class PorchStyleRow : ILibraryRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("name"), NotNull] public string Name { get; set; } = "";
    /// <summary>The seed folder entry this row holds, or null for an author's row.</summary>
    [Column("seed_key")] public string? SeedKey { get; set; }
    /// <summary>The account that made the row, which alone may change it besides an admin; null for a seeded row
    /// and for a row stored before rows recorded their maker.</summary>
    [Column("owner_uuid")] public string? OwnerUuid { get; set; }
    [Column("depth")] public int Depth { get; set; } = 2;
    [Column("inset")] public int Inset { get; set; }
    [Column("edge"), NotNull] public string Edge { get; set; } = "front";
    [Column("roof_form"), NotNull] public string RoofForm { get; set; } = "gable";
    [Column("rail_block")] public int RailBlock { get; set; } = 85;
    [Column("created_at")] public DateTime CreatedAt { get; set; }
}

/// <summary>A tree recipe (M0030, M0035): which of the two trees it is, and the fields that form reads. A
/// placement names it once it has been pulled into a map's dressing registry — the row is the library's copy,
/// the registry entry the map's, so editing the row cannot rebuild a shipped map's groves.</summary>
[Table("tree_style")]
public sealed class TreeStyleRow : ILibraryRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("name"), NotNull] public string Name { get; set; } = "";
    /// <summary>The seed folder entry this row holds, or null for an author's row.</summary>
    [Column("seed_key")] public string? SeedKey { get; set; }
    /// <summary>The account that made the row, which alone may change it besides an admin; null for a seeded row
    /// and for a row stored before rows recorded their maker.</summary>
    [Column("owner_uuid")] public string? OwnerUuid { get; set; }
    [Column("form"), NotNull] public string Form { get; set; } = "template";
    /// <summary>Template only — the species it grows as; null on a copied tree, which is made of its body.</summary>
    [Column("species")] public string? Species { get; set; } = "oak";
    [Column("height")] public double Height { get; set; } = 12;
    /// <summary>Copied only — the tree's blocks as the recipe's own JSON (<c>[[x, y, z, id, data], …]</c>,
    /// M0031). Empty on a template, which builds its own from its species.</summary>
    [Column("body"), NotNull] public string Body { get; set; } = "";
    /// <summary>Copied only — where the body was cut (M0039): the world directory, the foot's world
    /// coordinates and the time, written by the cutter. Null on a template.</summary>
    [Column("cut_world")] public string? CutWorld { get; set; }
    [Column("cut_x")] public int? CutX { get; set; }
    [Column("cut_y")] public int? CutY { get; set; }
    [Column("cut_z")] public int? CutZ { get; set; }
    [Column("cut_at")] public DateTime? CutAt { get; set; }
    /// <summary>Copied only — who built the tree in the world it was cut from (M0045), as a Minecraft name.
    /// Null where the cutter was not told.</summary>
    [Column("cut_builder")] public string? CutBuilder { get; set; }
    [Column("created_at")] public DateTime CreatedAt { get; set; }
}

/// <summary>A boulder recipe (M0030). <c>rock</c> is a terrain material's own JSON, the way every other
/// material in the library is stored, so an erratic may be cut from any of the fourteen kinds.</summary>
[Table("boulder_style")]
public sealed class BoulderStyleRow : ILibraryRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("name"), NotNull] public string Name { get; set; } = "";
    /// <summary>The seed folder entry this row holds, or null for an author's row.</summary>
    [Column("seed_key")] public string? SeedKey { get; set; }
    /// <summary>The account that made the row, which alone may change it besides an admin; null for a seeded row
    /// and for a row stored before rows recorded their maker.</summary>
    [Column("owner_uuid")] public string? OwnerUuid { get; set; }
    [Column("form"), NotNull] public string Form { get; set; } = "round";
    [Column("size")] public double Size { get; set; } = 4;
    /// <summary>The rock's width against its form's own (M0106).</summary>
    [Column("width")] public double Width { get; set; } = 1;
    /// <summary>The rock's height against its form's own (M0106).</summary>
    [Column("height")] public double Height { get; set; } = 1;
    [Column("mossy")] public bool Mossy { get; set; } = true;
    [Column("rock"), NotNull] public string Rock { get; set; } = "{\"kind\":\"solid\",\"id\":1,\"data\":0}";
    [Column("created_at")] public DateTime CreatedAt { get; set; }
}

/// <summary>One band of a <see cref="RoofStyleRow"/>'s part (M0018) — <c>roof</c>, <c>verge</c> or
/// <c>gable</c>. <see cref="RoomStyleBandRow"/>'s shape exactly — a band is one block or one pattern; its
/// own table so it keeps a real foreign key to the roof it belongs to and dies with it.</summary>
[Table("roof_style_band")]
public sealed class RoofStyleBandRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("roof_style_id"), NotNull] public long RoofStyleId { get; set; }
    [Column("part"), NotNull] public string Part { get; set; } = "";
    [Column("ordinal")] public int Ordinal { get; set; }
    [Column("style_id")] public long? StyleId { get; set; }
    [Column("block_id")] public int? BlockId { get; set; }
    [Column("block_data")] public int BlockData { get; set; }
    [Column("block_laid")] public bool BlockLaid { get; set; }
    [Column("thickness")] public int Thickness { get; set; } = 1;
}

/// <summary>One band of a <see cref="StoreyStyleRow"/>'s part (M0018) — <c>wall</c>, <c>post</c>,
/// <c>field</c>, <c>border</c> or <c>inlay</c>.</summary>
[Table("storey_style_band")]
public sealed class StoreyStyleBandRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("storey_style_id"), NotNull] public long StoreyStyleId { get; set; }
    [Column("part"), NotNull] public string Part { get; set; } = "";
    [Column("ordinal")] public int Ordinal { get; set; }
    [Column("style_id")] public long? StyleId { get; set; }
    [Column("block_id")] public int? BlockId { get; set; }
    [Column("block_data")] public int BlockData { get; set; }
    [Column("block_laid")] public bool BlockLaid { get; set; }
    [Column("thickness")] public int Thickness { get; set; } = 1;
}

/// <summary>One storey of a house (M0018): which <see cref="StoreyStyleRow"/> fills it and where in the stack
/// it sits, <see cref="Ordinal"/> 0 being the ground. <see cref="Clear"/> overrides the storey style's own
/// where it is set, so one preset is a tall ground floor in one house and an ordinary room in another without
/// a second row of it. Unique per (room style, ordinal); cascades with its house, restricts its storey
/// style.</summary>
[Table("room_style_storey")]
public sealed class RoomStyleStoreyRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("room_style_id"), NotNull] public long RoomStyleId { get; set; }
    [Column("ordinal")] public int Ordinal { get; set; }
    [Column("storey_style_id"), NotNull] public long StoreyStyleId { get; set; }
    [Column("clear")] public int Clear { get; set; }
}

/// <summary>One band of a <see cref="RoomStyleRow"/>'s part (see M0012): which part, where in that part's
/// stack (<see cref="Ordinal"/> 0 = nearest the part's own base), what it is laid in, and how many courses it
/// runs. What it is laid in is one block written in place (<see cref="BlockId"/>, <see cref="BlockData"/>, and
/// <see cref="BlockLaid"/> for a log lying along the run) or a <see cref="StyleRow"/> pattern, never both.
/// Unique per (room style, part, ordinal); cascades with its room style, restricts its style.</summary>
[Table("room_style_band")]
public sealed class RoomStyleBandRow
{
    [PrimaryKey, Identity, Column("id")] public long Id { get; set; }
    [Column("room_style_id"), NotNull] public long RoomStyleId { get; set; }
    [Column("part"), NotNull] public string Part { get; set; } = "";
    [Column("ordinal")] public int Ordinal { get; set; }
    [Column("style_id")] public long? StyleId { get; set; }
    [Column("block_id")] public int? BlockId { get; set; }
    [Column("block_data")] public int BlockData { get; set; }
    [Column("block_laid")] public bool BlockLaid { get; set; }
    [Column("thickness")] public int Thickness { get; set; } = 1;
}

// The well-known values of style.kind, theme_bucket.bucket, the three *_band.part columns and the roof-form
// columns are PgmStudio.Contracts' MaterialKind, ThemeBuckets, RoomParts and RoofForms; room_style.door is
// PgmStudio.Domain's DoorMaterials. They are not restated here: the same strings have to satisfy the column,
// the wire and the client's editor, and a second copy next to the column is exactly how they would come to
// disagree.

/// <summary>A player a lookup has already resolved (M0028) — the uuid the <c>map.xml</c> stores, the name it
/// was resolved from or to, and when. Kept so the same handful of people an author types are not asked of
/// Mojang on every intent write.</summary>
[Table("minecraft_player")]
public sealed class MinecraftPlayerRow
{
    [PrimaryKey, Column("uuid"), NotNull] public string Uuid { get; set; } = "";
    [Column("name"), NotNull] public string Name { get; set; } = "";
    [Column("fetched_at")] public DateTime FetchedAt { get; set; }
    /// <summary>The skin Mojang's texture server answered for this player, or null until it is asked.</summary>
    [Column("skin_png")] public byte[]? SkinPng { get; set; }
    [Column("skin_fetched_at")] public DateTime? SkinFetchedAt { get; set; }
}

/// <summary>A library row: whether the seed folder states it, and who made it if a person did.</summary>
public interface ILibraryRow
{
    /// <summary>The seed folder's key for a built-in row, or null for a row a person made.</summary>
    string? SeedKey { get; }

    /// <summary>The account that made the row, or null where nothing recorded one.</summary>
    string? OwnerUuid { get; set; }
}
