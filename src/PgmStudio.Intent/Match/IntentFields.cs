using PgmStudio.Vocabulary;

namespace PgmStudio.Intent;

/// <summary>The checked fields of an intent; a copy the symmetry makes is not asked again.</summary>
public static class IntentFields
{
    private const string Document = "intent";
    private const string Map = "the map";

    /// <summary>The fields an intent is held to when it is written.</summary>
    public static IReadOnlyList<FieldRow<MapIntent>> Rows { get; } =
    [
        Stated("spawns", "spawn", ExportRules.NoSpawn, Severity.Refusal, intent => intent.Spawns.Count > 0 || intent.IsFreeForAll),
        new FieldRow<MapIntent, object?>(Document, "teams or spawns", "team or spawn beside its starting points", ExportRules.StartsWithTeams, Severity.Refusal,
            new NothingBesideStarts(), intent => Teamed(intent)),
        new FieldRow<MapIntent, object?>(Document, "wools, destroyables, cores, flags or scoreBoxes", "goal of a team beside its starting points",
            ExportRules.TeamGoalWithoutTeams, Severity.Refusal, new NothingBesideStarts(), intent => TeamGoals(intent)),
        Stated("wools, destroyables, cores, controlPoints, flags, scoreBoxes or killPoints",
            "wool, monument, core, control point, flag, score box or points for a kill",
            ObjectiveRules.NoObjective, Severity.Complaint, HasObjective),
        new FieldRow<MapIntent, string?>(Document, "wools[].color", "colour", ObjectiveRules.UnknownColor, Severity.Refusal,
            new WordOf(WoolColors.All, WoolColors.IsColor), intent => Wools(intent, "color", wool => wool.Color)),
        new FieldRow<MapIntent, string?>(Document, "destroyables[].style", "form", ObjectiveRules.UnknownStyle, Severity.Refusal,
            new WordOf(DestroyableStyles.All, DestroyableStyles.IsKnown), intent => Monuments(intent, "style", string? (goal) => goal.Style)),
        new FieldRow<MapIntent, object?>(Document, "destroyables[].size", "size", ObjectiveRules.SizeWithoutSide, Severity.Refusal,
            new AnyValue(), intent => Monuments(intent, "size", object? (goal) => goal.Size, IsBlock), MustState: true),
        new FieldRow<MapIntent, double?>(Document, "destroyables[].size", "shortest side", ObjectiveRules.SizeWithoutSide, Severity.Refusal,
            new NumberIn("blocks", Least: 1), intent => Monuments(intent, "size", double? (goal) =>
                goal.Size is { } size ? Math.Min(size.Width, Math.Min(size.Height, size.Depth)) : null)),
        new FieldRow<MapIntent, double?>(Document, "cores[].lava", "lava footprint", ObjectiveRules.SizeWithoutSide, Severity.Refusal,
            new NumberIn("blocks", Least: 1), intent => Cores(intent, "lava", core => core.Lava)),
        new FieldRow<MapIntent, double?>(Document, "cores[].lavaHeight", "lava height", ObjectiveRules.SizeWithoutSide, Severity.Refusal,
            new NumberIn("blocks", Least: 1), intent => Cores(intent, "lavaHeight", core => core.LavaHeight)),
        new FieldRow<MapIntent, object?>(Document, "structures.walls[]", "wool to stand before", LayoutRules.WallWithoutWool, Severity.Complaint,
            new AnyValue(), intent => (intent.Structures?.Walls ?? []).Select((wall, at) => (wall, at))
                .Where(entry => IntentCheck.Authored(entry.wall.Stamp))
                .Select(entry => new FieldPlace<object?>($"structures.walls[{entry.at}]", intent.Wools is { Count: > 0 } wools ? wools : null,
                    $"approach wall '{entry.wall.Id}'", [entry.wall.Id])), MustState: true),
    ];

    /// <summary>The authors of a map, asked where the observer stand names them.</summary>
    public static FieldRow<MapIntent> Author { get; } =
        Stated("meta.authors", "author", ExportRules.NoAuthor, Severity.Complaint,
            intent => intent.Meta?.Authors.Any(author => !string.IsNullOrWhiteSpace(author.Name)) == true, ["observer"]);

    private static bool HasObjective(MapIntent intent) =>
        intent.Wools is { Count: > 0 } || intent.Destroyables is { Count: > 0 } || intent.Cores is { Count: > 0 }
        || intent.ControlPoints is { Count: > 0 } || intent.Flags is { Count: > 0 } || intent.ScoreBoxes is { Count: > 0 }
        || intent.KillPoints > 0;

    private static IEnumerable<FieldPlace<object?>> Teamed(MapIntent intent) =>
        Beside(intent, [("teams", intent.Teams?.Count ?? 0), ("spawns", intent.Spawns.Count)]);

    private static IEnumerable<FieldPlace<object?>> TeamGoals(MapIntent intent) => Beside(intent,
    [
        ("wools", intent.Wools?.Count ?? 0), ("destroyables", intent.Destroyables?.Count ?? 0), ("cores", intent.Cores?.Count ?? 0),
        ("flags", intent.Flags?.Count(flag => flag.Owned) ?? 0), ("scoreBoxes", intent.ScoreBoxes?.Count(box => box.Team.Length > 0) ?? 0),
    ]);

    private static IEnumerable<FieldPlace<object?>> Beside(MapIntent intent, IEnumerable<(string Field, int Count)> stated) =>
        intent.IsFreeForAll
            ? stated.Where(one => one.Count > 0).Select(one => new FieldPlace<object?>(one.Field, one.Count, Map))
            : [];

    private static bool IsBlock(DestroyableIntent goal) =>
        DestroyableStyles.TryParse(goal.Style, out var form) && form == DestroyableStyle.Block;

    private static FieldRow<MapIntent> Stated(string field, string noun, string rule, Severity verdict, Func<MapIntent, bool> stated,
        IReadOnlyList<string>? subjects = null) =>
        new FieldRow<MapIntent, object?>(Document, field, noun, rule, verdict, new AnyValue(),
            intent => [new(field.Split(',')[0], stated(intent) ? intent : null, Map, subjects)], MustState: true);

    private static IEnumerable<FieldPlace<string?>> Wools(MapIntent intent, string field, Func<WoolIntent, string?> read) =>
        (intent.Wools ?? []).Select((wool, at) => (wool, at)).Where(entry => IntentCheck.Authored(entry.wool.Stamp))
            .Select(entry => new FieldPlace<string?>($"wools[{entry.at}].{field}", read(entry.wool), $"wool '{entry.wool.Id}'", [entry.wool.Id]));

    private static IEnumerable<FieldPlace<TValue>> Monuments<TValue>(MapIntent intent, string field, Func<DestroyableIntent, TValue> read,
        Func<DestroyableIntent, bool>? of = null) =>
        (intent.Destroyables ?? []).Select((goal, at) => (goal, at))
            .Where(entry => IntentCheck.Authored(entry.goal.Stamp) && of?.Invoke(entry.goal) != false)
            .Select(entry => new FieldPlace<TValue>($"destroyables[{entry.at}].{field}", read(entry.goal), $"monument '{entry.goal.Id}'", [entry.goal.Id]));

    private static IEnumerable<FieldPlace<double?>> Cores(MapIntent intent, string field, Func<CoreIntent, double?> read) =>
        (intent.Cores ?? []).Select((core, at) => (core, at)).Where(entry => IntentCheck.Authored(entry.core.Stamp))
            .Select(entry => new FieldPlace<double?>($"cores[{entry.at}].{field}", read(entry.core), $"core '{entry.core.Id}'", [entry.core.Id]));
}
