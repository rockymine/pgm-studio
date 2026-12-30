using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>Reads an intent as it is posted, and refuses one that cannot be stored.</summary>
public static class StatedIntent
{
    /// <summary>The intent a body states, or null where it states none or cannot be read.</summary>
    public static MapIntent? Read(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return Bound(json); }
        catch (JsonException) { return null; }
    }

    /// <summary>What keeps a body from being read as an intent, or null; its fields are named under <paramref name="member"/>.</summary>
    public static Finding? Unreadable(string json, string member = "") =>
        DocumentBinding.Unbindable(member, json, body => Bound(body));

    /// <summary>What keeps an intent from being stored: a name, a house, a wall, a region or an id, or null.</summary>
    /// <param name="intent">The intent as read.</param>
    /// <param name="member">The member it is posted under, or empty.</param>
    public static Refusal? Refused(MapIntent intent, string member = "") =>
        Unnamable(intent, member) ?? Unbuildable(intent, member)
        ?? (PlayIds.Duplicates(intent, member).ToList() is { Count: > 0 } twice ? new Refusal(409, "id taken", twice) : null);

    private static MapIntent? Bound(string json) => JsonSerializer.Deserialize<MapIntent>(json, JsonSerializerOptions.Web);

    private static Refusal? Unnamable(MapIntent intent, string member)
    {
        var prefix = member.Length == 0 ? "" : member + ".";
        if (intent.Meta is not { } meta) return null;
        List<Finding> refused = [];
        foreach (var (people, role) in new[] { (meta.Authors, "authors"), (meta.Contributors, "contributors") })
        {
            for (var at = 0; at < people.Count; at++)
            {
                var stated = people[at].Name.Trim();
                if (AuthorNames.Refuse(stated) is { } failed)
                    refused.Add(new Finding(RequestRules.Unreadable,
                        $"name '{stated}' in the {role} of the game settings {failed}",
                        Field: $"{prefix}meta.{role}[{at}].name"));
            }
        }
        return refused.Count == 0 ? null : new Refusal(400, "not a name", refused);
    }

    private static Refusal? Unbuildable(MapIntent intent, string member)
    {
        var prefix = member.Length == 0 ? "" : member + ".";
        var rooms = intent.Spawns.Select((spawn, at) => (spawn.House, Field: $"{prefix}spawns[{at}].house"))
            .Concat((intent.Wools ?? []).Select((wool, at) => (wool.House, Field: $"{prefix}wools[{at}].house")));
        var refused = new List<Finding>();
        foreach (var (house, field) in rooms)
        {
            if (house is null) continue;
            if (house.Wings.Count == 0)
                refused.Add(new Finding(RequestRules.Unreadable, $"`{field}.wings` holds no wing", Field: $"{field}.wings"));
            for (var at = 0; at < house.Wings.Count; at++)
                if (house.Wings[at].Corners is not { Count: 2 } corners || corners.Any(corner => corner.Length != 2))
                    refused.Add(new Finding(RequestRules.Unreadable,
                        $"wing {at} of `{field}` is not two corners with an x and a z each", Field: $"{field}.wings[{at}]"));
            foreach (var (cells, list) in new[] { (house.Chests, "chests"), (house.Monuments, "monuments") })
                for (var at = 0; at < (cells?.Count ?? 0); at++)
                    if (cells![at] is not { Length: 2 })
                        refused.Add(new Finding(RequestRules.Unreadable,
                            $"cell {at} of `{field}.{list}` is not an x and a z", Field: $"{field}.{list}[{at}]"));
            refused.AddRange(HousePaintFields.Refused(house.Paint, $"{field}.paint"));
            if (house.Style is not { ValueKind: JsonValueKind.Object } own) continue;
            var node = JsonNode.Parse(own.GetRawText());
            if (HouseStyleJson.Unreadable(node, $"{field}.style") is { } unreadable)
                refused.Add(new Finding(RequestRules.Unreadable, $"`{unreadable.Field}` {unreadable.Detail}", Field: unreadable.Field));
            else refused.AddRange(HouseStyleValidation.Check(HouseStyleJson.Deserialize(own.GetRawText()))
                .Under($"{field}.style").Refusals);
        }
        if (refused.Count > 0) return new Refusal(400, "not a house", refused);
        var shops = intent.Shops ?? [];
        for (var at = 0; at < shops.Count; at++)
            if (shops[at].Keeper is { } keeper && (keeper.X is null) != (keeper.Z is null))
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"the keeper of shop {at} states one of `x` and `z` and takes both or neither",
                    Field: $"{prefix}shops[{at}].keeper"));
        if (refused.Count > 0) return new Refusal(400, "not a keeper", refused);
        var wools = intent.Wools ?? [];
        for (var at = 0; at < wools.Count; at++)
            for (var seat = 0; seat < wools[at].Monuments.Count; seat++)
                if ((wools[at].Monuments[seat].X is null) != (wools[at].Monuments[seat].Z is null))
                    refused.Add(new Finding(RequestRules.Unreadable,
                        $"monument {seat} of wool {at} states one of `x` and `z` and takes both or neither",
                        Field: $"{prefix}wools[{at}].monuments[{seat}]"));
        if (refused.Count > 0) return new Refusal(400, "not a monument", refused);
        for (var at = 0; at < intent.Chests.Count; at++)
            if (intent.Chests[at].Turn is not (0 or 90 or 180 or 270))
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"the chest {at} states a `turn` of {intent.Chests[at].Turn}, which is 0, 90, 180 or 270",
                    Field: $"{prefix}chests[{at}].turn"));
        if (refused.Count > 0) return new Refusal(400, "not a chest", refused);
        var holders = intent.Observer?.SignHolders ?? [];
        for (var at = 0; at < holders.Count; at++)
            if (holders[at].Turn is not (0 or 90 or 180 or 270))
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"sign holder {at} states a `turn` of {holders[at].Turn}, which is 0, 90, 180 or 270",
                    Field: $"{prefix}observer.signHolders[{at}].turn"));
        if (refused.Count > 0) return new Refusal(400, "not a sign holder", refused);
        if (intent.Observer?.Head is { } head && !ContentsCheck.IsPicture(head))
            refused.Add(new Finding(RequestRules.Unreadable,
                "the observer's `head` is not the hash of a picture on Minecraft's texture server",
                Field: $"{prefix}observer.head"));
        if (refused.Count > 0) return new Refusal(400, "not a head", refused);
        var flags = intent.Flags ?? [];
        for (var at = 0; at < flags.Count; at++)
            for (var over = 0; over < (flags[at].Patterns?.Count ?? 0); over++)
                if (ContentsCheck.Fault(flags[at].Patterns![over]) is var (tail, problem))
                    refused.Add(new Finding(RequestRules.Unreadable,
                        $"pattern {over} of flag {at} {problem}", Field: $"{prefix}flags[{at}].patterns[{over}]{tail}"));
        if (refused.Count > 0) return new Refusal(400, "not a banner pattern", refused);
        var walls = intent.Walls;
        for (var at = 0; at < walls.Count; at++)
            if (walls[at].Points is not { Length: >= 2 } corners || corners.Any(corner => corner is not { Length: 2 }))
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"wall {at} of `{prefix}walls` is not two or more `points`, each an x and a z",
                    Field: $"{prefix}walls[{at}].points"));
        if (refused.Count > 0) return new Refusal(400, "not a wall", refused);
        foreach (var (rings, field) in RegionsOf(intent, prefix))
            for (var at = 0; at < rings.Count; at++)
                if (rings[at]?.Points is not { Length: >= 3 } corners || corners.Any(corner => corner is not { Length: 2 }))
                    refused.Add(new Finding(RequestRules.Unreadable,
                        $"ring {at} of `{field}` is not three or more `points`, each an x and a z", Field: $"{field}[{at}].points"));
        return refused.Count == 0 ? null : new Refusal(400, "not a region", refused);
    }

    private static IEnumerable<(IReadOnlyList<RegionRing> Rings, string Field)> RegionsOf(MapIntent intent, string prefix) =>
    [
        .. intent.Spawns.Select((spawn, at) => (spawn.Protection, $"{prefix}spawns[{at}].protection")),
        .. (intent.Wools ?? []).Select((wool, at) => (wool.Protection, $"{prefix}wools[{at}].protection")),
        .. (intent.Zones ?? []).Select((zone, at) => (zone.Area, $"{prefix}zones[{at}].area")),
        (intent.Build?.Areas ?? [], $"{prefix}build.areas"),
        (intent.Build?.Holes ?? [], $"{prefix}build.holes"),
        (intent.WaterLanes?.Rects ?? [], $"{prefix}waterLanes.rects"),
    ];

}
