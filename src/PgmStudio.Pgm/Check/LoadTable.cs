using System.Xml.Linq;
using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm;

/// <summary>What PGM asks of each part of a finished <c>map.xml</c>, one row per field.</summary>
public static class LoadTable
{
    private static readonly Asked Duration = Reads("duration", "a duration such as 30s, 5m or oo", PgmText.IsDuration);
    private static readonly Asked Number = Reads("number", "a number", PgmText.IsNumber);
    private static readonly Asked Whole = Reads("number", "a whole number", PgmText.IsWhole);
    private static readonly Asked Vector = Reads("place", "three numbers with commas between them", PgmText.IsVector);
    private static readonly Asked Offset = Reads("offset", "three numbers with commas between them", PgmText.IsOffset);
    private static readonly Asked Dye = Reads("colour", "one of the 16 dye colours", PgmText.IsDye);
    private static readonly Asked ChatColor = Reads("colour", "a chat colour", PgmText.IsChatColor);
    private static readonly Asked AnyText = Reads("text", "a text", _ => true);
    private static readonly Asked Uuid = Reads("uuid", "the uuid of a player", PgmText.IsUuid);

    private static readonly Asked Team = Names("team", map => map.Teams);
    private static readonly Asked Region = Names("region", map => map.RegionIds);
    private static readonly Asked Filter = Names("filter", map => map.FilterIds);
    private static readonly Asked Kit = Names("kit", map => map.Kits);
    private static readonly Asked Mode = Names("mode", map => map.Modes);
    private static readonly Asked Post = Names("post", map => map.Posts);
    private static readonly Asked Flag = Names("flag", map => map.Flags);

    private static readonly string[] ApplyFilters =
        ["enter", "leave", "block", "block-place", "block-break", "block-physics", "block-place-against", "use", "filter"];

    private static readonly string[] Causes =
    [
        "world", "living", "mob", "player", "punch", "trample", "mine", "melee", "projectile", "potion", "explosion",
        "combustion", "fall", "gravity", "void", "squash", "suffocation", "drowning", "starvation", "lightning",
        "cactus", "thorns",
    ];

    /// <summary>The rows, in the order PGM's own modules are listed in <c>map.xml</c>.</summary>
    public static readonly IReadOnlyList<FieldRow<FinishedMap>> Rows =
    [
        .. Row("version", Text, Reads("version", "a version such as 1.0.0", PgmText.IsVersion), must: true),
        .. Row("created", Text, Reads("date", "a date such as 2026-12-22", PgmText.IsDate)),
        .. Row("phase", Text, Word("phase", "development", "staging", "production")),
        .. Row("authors/author", "uuid", Uuid),
        .. Row("contributors/contributor", "uuid", Uuid),

        .. Row("teams/team", Text, Reads("name", "a name other than obs", name => !name.Equals("obs", StringComparison.OrdinalIgnoreCase)), must: true),
        .. Row("teams/team", "color", ChatColor),
        .. Row("teams/team", "dye-color", Dye),
        .. Row("teams/team", "max", Whole, must: true),

        .. Row("spawns/default", "kit", Kit),
        .. Row("spawns/spawn", "team", Team),
        .. Row("spawns/spawn", "kit", Kit),

        .. Row("kits/kit/effect", "duration", Duration),

        .. Row("wools/wool", "team", Team, must: true),
        .. Row("wools/wool", "color", Dye, must: true),
        .. Row("wools/wool", "location", Vector, must: true),
        .. Row("wools/wool", "monument", Region, must: true),

        .. Row("modes/mode", "after", Duration, must: true),
        .. Row("modes/mode", "show-before", Duration),
        .. Row("modes/mode", "filter", Filter),

        .. Row("destroyables/destroyable", "name", null, must: true),
        .. Row("destroyables/destroyable", "owner", Team, must: true),
        .. Row("destroyables/destroyable", "materials", AnyText, must: true),
        .. Row("destroyables/destroyable", "region", Region, must: true),
        .. Row("destroyables/destroyable", "modes", Mode, several: true),

        .. Row("cores/core", "team", Team, must: true),
        .. Row("cores/core", "region", Region, must: true),
        .. Row("cores/core", "modes", Mode, several: true),

        .. Point("control-points/control-point"),
        .. Point("king/hills/hill"),

        .. Row("flags/flag", "owner", Team),
        .. Row("flags/flag", "color", Dye),
        .. Row("flags/flag", "post", Post, must: true),
        .. Each("flags/flag", Pgm.Flag.KitFields, Kit),
        .. Each("flags/flag", ["scoreboard-filter", "pickup-filter", "capture-filter", "drop-filter"], Filter),
        .. Each("flags/flag", ["points", "points-rate"], Number),
        .. Row("//post", "owner", Team),
        .. Row("//post", "fallback", Post),
        .. Each("//post", ["recover-time", "respawn-time"], Duration),
        .. Each("//post", ["respawn-speed", "points-rate"], Number),
        .. Each("//post", ["pickup-filter", "respawn-filter"], Filter),
        .. Row("//net", "region", Region, must: true),
        .. Row("//net", "owner", Team),
        .. Row("//net", "post", Post),
        .. Row("//net", "location", Vector),
        .. Row("//net", "flags", Flag, several: true),
        .. Row("//net", "rescue", Flag, several: true),
        .. Each("//net", ["capture-filter", "respawn-filter"], Filter),

        .. Row("portals/portal", "destination", Region),
        .. Row("portals/portal", "region", Region),
        .. Each("portals/portal", ["filter", "observers", "forward", "reverse", "transit"], Filter),

        .. Row("score", "scoreboard-filter", Filter),
        .. Row("score/box", "region", Region, must: true),
        .. Row("score/box", "filter", Filter),
        .. Row("time", Text, Duration, must: true),
        .. Each("time", ["overtime", "max-overtime", "end-overtime"], Duration),
        .. Row("respawn", "delay", Duration),
        .. Row("respawns/respawn", "delay", Duration),
        .. Row("respawns/respawn", "filter", Filter),
        .. Each("blitz", ["filter", "scoreboard-filter", "join-filter"], Filter),
        .. Row("kill-rewards/kill-reward", "kit", Kit),
        .. Row("kill-rewards/kill-reward", "filter", Filter),

        .. Row("//filter", "id", Filter),
        .. Row("//team", Text, Team),
        .. Row("//time", Text, Duration, must: true),
        .. Row("//cause", Text, Word("cause", Causes)),
        .. Row("//after", "duration", Duration, must: true),
        .. Row("//after", "filter", Filter),
        .. Row("//pulse", "duration", Duration, must: true),
        .. Row("//pulse", "period", Duration, must: true),
        .. Row("//pulse", "filter", Filter),
        .. Row("//blocks", "region", Region, must: true),
        .. Row("//offset", "vector", Offset, must: true),
        .. Row("//completed", Text, AnyText, must: true),
        .. new[] { "//flag-carried", "//flag-dropped", "//flag-returned", "//flag-captured", "//carrying-flag" }
            .SelectMany(path => Row(path, Text, Flag, must: true)),

        .. Row("//region", "id", Region),
        .. Row("//cylinder", "height", AnyText, must: true),
        .. Row("//mirror", "region", Region),
        .. Row("//translate", "region", Region),
        .. Row("regions/apply", "region", Region),
        .. Each("regions/apply", ApplyFilters, Filter),
        .. Each("regions/apply", ["kit", "lend-kit"], Kit),
        .. Row("regions/apply", "velocity", Offset),

        .. Row("spawners/spawner", "spawn-region", Region, must: true),
        .. Row("spawners/spawner", "player-region", Region),
        .. Row("spawners/spawner", "delay", Duration),
        .. Row("renewables/renewable", "region", Region, must: true),
        .. Each("renewables/renewable", ["renew-filter", "replace-filter"], Filter),
        .. Row("block-drops/rule", "region", Region),
        .. Row("block-drops/rule", "filter", Filter),
    ];

    private const string Text = "";

    private sealed record Asked(string Noun, FieldTakes<string?> Takes, string Rule, string Answer,
        Func<FinishedMap, IReadOnlyCollection<string>>? Ids = null);

    private static Asked Reads(string noun, string expected, Func<string, bool> reads) =>
        new(noun, new TextThat(expected, reads), LoadRules.UnreadableValue, $"PGM does not read the {noun}");

    private static Asked Word(string noun, params string[] words) =>
        new(noun, new WordOf(words, text => words.Contains(PgmText.Word(text))), LoadRules.UnreadableValue, $"PGM does not read the {noun}");

    private static Asked Names(string noun, Func<FinishedMap, IReadOnlyCollection<string>> ids) =>
        new(noun, new StatedId(), EditRules.UnresolvedReference, $"PGM answers \"unknown {noun}\"", ids);

    private static IEnumerable<FieldRow<FinishedMap>> Row(string path, string field, Asked? asked, bool must = false, bool several = false)
    {
        var name = $"{Dotted(path)}[]{(field.Length == 0 ? "" : $".{field}")}";
        if (must)
            yield return new FieldRow<FinishedMap, object?>("map", name, field.Length == 0 ? "text" : $"`{field}`", LoadRules.MissingPart,
                Severity.Refusal, new AnyValue(), map => Places<object?>(map, path, field, element => [asked is null && Value(element, field) is "" ? field : Value(element, field) ?? (object?)element.Element(field)]),
                MustState: true, Reason: "PGM requires it");
        if (asked is { Ids: null })
            yield return new FieldRow<FinishedMap, string?>("map", name, field.Length == 0 ? asked.Noun : $"`{field}`", asked.Rule,
                Severity.Refusal, asked.Takes, map => Places<string?>(map, path, field, element => [Value(element, field) is { } text && text.Contains("${") ? null : Value(element, field)]), Reason: asked.Answer);
        else if (asked is not null)
            yield return new FieldRow<FinishedMap, string?>("map", name, asked.Noun, asked.Rule, Severity.Refusal, asked.Takes,
                map => map.HasIncludes ? [] : Places(map, path, field, element => Named(element, field, several)), Ids: asked.Ids, Reason: asked.Answer);
    }

    private static IEnumerable<FieldRow<FinishedMap>> Each(string path, string[] fields, Asked asked) =>
        fields.SelectMany(field => Row(path, field, asked));

    private static IEnumerable<FieldRow<FinishedMap>> Point(string path) =>
    [
        .. Row(path, "capture-region", Region, must: true),
        .. Each(path, ["progress-display-region", "owner-display-region"], Region),
        .. Row(path, "initial-owner", Team),
        .. Row(path, "capture-time", Duration),
        .. Row(path, "capture-rule", Word("capture rule", "exclusive", "majority", "lead")),
        .. Each(path, ["capture-filter", "player-filter", "visual-materials"], Filter),
        .. Each(path, ["recovery", "decay", "owned-decay", "contested", "time-multiplier", "points", "owner-points", "points-growth"], Number),
    ];

    private static IEnumerable<FieldPlace<TValue>> Places<TValue>(
        FinishedMap map, string path, string field, Func<XElement, IEnumerable<TValue>> read) =>
        map.At(path).SelectMany((element, at) => read(element).Select(value => new FieldPlace<TValue>(
            $"{Dotted(path)}[{at}]{(field.Length == 0 ? "" : $".{field}")}", value, FinishedMap.InWords(element),
            FinishedMap.Id(element) is { Length: > 0 } id ? [id] : null)));

    private static string? Value(XElement element, string field) =>
        field.Length == 0 ? Xml.Text(element).Trim() : Xml.GetOrNull(element, field)?.Trim();

    private static IEnumerable<string?> Named(XElement element, string field, bool several) =>
        Value(element, field) is not { } text || text.Contains('(') || text.Contains('=') ? []
            : several ? text.Split(' ', StringSplitOptions.RemoveEmptyEntries) : [text];

    private static string Dotted(string path) => path.TrimStart('/').Replace('/', '.');
}
