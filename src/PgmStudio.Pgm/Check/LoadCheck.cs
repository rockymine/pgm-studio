using System.Xml.Linq;
using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm;

/// <summary>Whether PGM loads a finished <c>map.xml</c>, asked field by field (<see cref="LoadTable"/>) and then of several fields
/// together.</summary>
public static class LoadCheck
{
    /// <summary>Everything PGM refuses in the map.</summary>
    public static Findings Of(FinishedMap map) => new(
    [
        .. FieldCheck.Of(LoadTable.Rows, map), .. SharedIds(map), .. RepeatedWools(map), .. Spawns(map), .. Children(map),
        .. Halves(map), .. Uses(map), .. Exclusions(map), .. Modes(map), .. Pulses(map), .. Slots(map),
    ]);

    private static IEnumerable<Finding> SharedIds(FinishedMap map) =>
        map.Root.Elements().Where(part => part.Name.LocalName is not ("include" or "constants" or "shops"))
            .Descendants().Where(element => FinishedMap.Id(element).Length > 0 && !FinishedMap.IsReference(element))
            .GroupBy(FinishedMap.Id).Where(same => same.Count() > 1)
            .Select(same => Fault(LoadRules.SharedId, same.First(),
                $"{FinishedMap.InWords(same.First())} has the id of {Other(same.ElementAt(1))}",
                $"the ID '{same.Key}' is already in use by a different feature"));

    private static string Other(XElement element) => $"another part of the map, a {element.Name.LocalName}";

    private static IEnumerable<Finding> RepeatedWools(FinishedMap map) =>
        map.At("wools/wool").GroupBy(wool => (Team: Xml.Get(wool, "team"), Color: PgmText.Word(Xml.Get(wool, "color"))))
            .Where(same => same.Count() > 1)
            .Select(same => Fault(ObjectiveRules.OneMonumentPerTeam, same.First(),
                $"{FinishedMap.InWords(same.First())} has {same.Count()} monuments", "the ID is already in use by a different feature"));

    private static IEnumerable<Finding> Spawns(FinishedMap map)
    {
        var defaults = map.At("spawns/default").Count();
        if (defaults == 0 && !map.HasIncludes)
            yield return Fault(LoadRules.MissingPart, null, "the map has no spawn for observers", "map must have a single default spawn");
        if (defaults > 1)
            yield return Fault(LoadRules.ExcludingParts, null, $"the map has {defaults} spawns for observers", "cannot have multiple default spawns");
        foreach (var spawn in map.At("spawns/default").Concat(map.At("spawns/spawn")))
            if (!Has(spawn, "region") && spawn.Element("region") is null && spawn.Element("regions") is null)
                yield return Fault(LoadRules.MissingPart, spawn, $"{FinishedMap.InWords(spawn)} has no `region`",
                    "all spawn regions must be enclosed inside <regions>, or use region attribute");
    }

    private static IEnumerable<Finding> Children(FinishedMap map)
    {
        foreach (var (tag, least, answer) in new[]
                 {
                     ("intersect", 1, "Intersect must have at least one region"),
                     ("complement", 2, "Complement requires at least 2 regions"),
                 })
            foreach (var region in map.At($"//{tag}").Where(region => region.Elements().Count() < least))
                yield return Fault(EditRules.Inapplicable, region,
                    $"{FinishedMap.InWords(region)} has {Wording.Count(region.Elements().Count(), "region")}", answer);

        foreach (var filter in new[] { "not", "deny", "allow" }.SelectMany(tag => map.At($"//{tag}")).Where(filter => filter.Elements().Count() != 1))
            yield return Fault(EditRules.Inapplicable, filter,
                $"{FinishedMap.InWords(filter)} has {Wording.Count(filter.Elements().Count(), "filter")} in it and takes 1", "expected a child filter");
    }

    private static IEnumerable<Finding> Halves(FinishedMap map)
    {
        foreach (var region in map.At("//half").Concat(map.At("//mirror")))
            if (Xml.Coords3(Xml.Get(region, "normal")).All(part => part is 0))
                yield return Fault(LoadRules.UnreadableValue, region, $"{FinishedMap.InWords(region)} has a `normal` of length 0",
                    "normal must have a non-zero length");
        foreach (var region in map.At("//above").Concat(map.At("//below")))
            if (!Has(region, "x") && !Has(region, "y") && !Has(region, "z"))
                yield return Fault(LoadRules.MissingPart, region, $"{FinishedMap.InWords(region)} has no `x`, `y` or `z`",
                    "expected at least one of x, y, or z attributes");
    }

    private static IEnumerable<Finding> Uses(FinishedMap map)
    {
        (string Path, string Field)[] counted =
        [
            ("destroyables/destroyable", "region"), ("cores/core", "region"), ("//blocks", "region"),
            .. from path in new[] { "control-points/control-point", "king/hills/hill" }
               from field in new[] { "progress-display-region", "owner-display-region" }
               select (path, field),
        ];
        foreach (var (path, field) in counted)
            foreach (var element in map.At(path))
                if (Property(map, element, field) is { Count: > 0 } regions && !regions.All(region => HasEnd(map, region)))
                    yield return Fault(LoadRules.UnusableRegion, element,
                        $"{FinishedMap.InWords(element)} has a `{field}` without an end on every side", "cannot enumerate blocks in region");

        foreach (var (owner, region) in PointRegions(map))
            if (!GivesPoint(map, region))
                yield return Fault(LoadRules.UnusableRegion, owner,
                    $"{FinishedMap.InWords(owner)} has a {region.Name.LocalName} as its region, which PGM cannot pick a point in",
                    $"cannot generate random points in region type {region.Name.LocalName}");
    }

    private static IEnumerable<(XElement Owner, XElement Region)> PointRegions(FinishedMap map)
    {
        foreach (var spawn in map.At("spawns/default").Concat(map.At("spawns/spawn")))
        {
            foreach (var region in Property(map, spawn, "region")) yield return (spawn, region);
            foreach (var region in spawn.Elements("regions").Elements())
                foreach (var one in region.Name.LocalName == "union" ? region.Elements().SelectMany(Stated) : Stated(region))
                    yield return (spawn, one);
        }
        foreach (var post in map.At("//post"))
            foreach (var region in post.Elements().Where(child => child.Name.LocalName is not "post").SelectMany(Stated))
                yield return (post, region);
        foreach (var spawner in map.At("spawners/spawner"))
            foreach (var region in Property(map, spawner, "spawn-region")) yield return (spawner, region);

        IEnumerable<XElement> Stated(XElement region) =>
            FinishedMap.IsRegion(region) ? [region] : map.Region(FinishedMap.Id(region)) is { } named ? [named] : [];
    }

    private static List<XElement> Property(FinishedMap map, XElement element, string field) =>
        Xml.GetOrNull(element, field) is { } id ? (map.Region(id) is { } named ? [named] : [])
            : [.. element.Elements(field).Elements().Concat(element.Elements(field).Where(child => !child.HasElements))
                .Select(child => FinishedMap.IsRegion(child) ? child : map.Region(FinishedMap.Id(child))).OfType<XElement>()];

    private static List<XElement> Members(FinishedMap map, XElement region) =>
        [.. new[] { map.Region(Xml.Get(region, "region")) }
            .Concat(region.Elements().Select(child => FinishedMap.IsRegion(child) ? child : map.Region(FinishedMap.Id(child)))).OfType<XElement>()];

    private static readonly string[] SizeFields = ["min", "max", "base", "origin", "radius", "height"];

    private static bool HasEnd(FinishedMap map, XElement region) => region.Name.LocalName switch
    {
        "block" or "point" or "nowhere" or "empty" => true,
        "cuboid" or "cylinder" or "sphere" => !SizeFields.Any(side => Xml.Get(region, side).Split(',').Any(PgmText.IsInfinite)),
        "union" or "translate" or "mirror" => Members(map, region).All(member => HasEnd(map, member)),
        "intersect" => Members(map, region).Any(member => HasEnd(map, member)),
        "complement" => Members(map, region) is not [var first, ..] || HasEnd(map, first),
        _ => false,
    };

    private static bool GivesPoint(FinishedMap map, XElement region) => region.Name.LocalName switch
    {
        "block" or "point" or "cuboid" or "cylinder" => true,
        "translate" or "mirror" => Members(map, region) is not [var only] || GivesPoint(map, only),
        _ => false,
    };

    private static IEnumerable<Finding> Exclusions(FinishedMap map)
    {
        (string Path, string One, string[] Others, string Answer)[] pairs =
        [
            ("destroyables/destroyable", "mode-changes", ["modes"], "cannot combine modes and mode-changes"),
            ("cores/core", "mode-changes", ["modes"], "cannot combine modes and mode-changes"),
            ("//post", "respawn-time", ["respawn-speed"], "post cannot have both respawn-time and respawn-speed"),
            ("control-points/control-point", "incremental", ["decay", "recovery", "owned-decay"], "cannot combine this attribute with incremental"),
            ("king/hills/hill", "incremental", ["decay", "recovery", "owned-decay"], "cannot combine this attribute with incremental"),
        ];
        foreach (var (path, one, others, answer) in pairs)
            foreach (var element in map.At(path).Where(element => Has(element, one)))
                foreach (var other in others.Where(other => Has(element, other)))
                    yield return Fault(LoadRules.ExcludingParts, element,
                        $"{FinishedMap.InWords(element)} has both `{one}` and `{other}`", answer);

        foreach (var point in map.At("control-points/control-point").Concat(map.At("king/hills/hill")))
        {
            var neutral = Xml.GetOrNull(point, "neutral-state") is { } stated ? stated == "true" : point.Name.LocalName == "hill";
            if (!neutral && Coord.Parse(Xml.Get(point, "owned-decay", "0")) > 0)
                yield return Fault(LoadRules.ExcludingParts, point,
                    $"{FinishedMap.InWords(point)} has `owned-decay` and no neutral state", "this attribute requires a neutral state");
        }
    }

    private static IEnumerable<Finding> Modes(FinishedMap map) =>
        map.At("modes/mode").Where(mode => !Has(mode, "material") && !(Has(mode, "name") && Has(mode, "action")))
            .Select(mode => Fault(LoadRules.MissingPart, mode, $"{FinishedMap.InWords(mode)} has no `material`",
                "expected either 'material', or 'name' & 'action'"));

    private static IEnumerable<Finding> Pulses(FinishedMap map) =>
        map.At("//pulse").Where(pulse => PgmText.Ticks(Xml.Get(pulse, "duration")) is { } on && PgmText.Ticks(Xml.Get(pulse, "period")) is { } every
                && (on <= 0 || on >= every))
            .Select(pulse => Fault(LoadRules.UnreadableValue, pulse,
                $"{FinishedMap.InWords(pulse)} is on for {Xml.Get(pulse, "duration")} of every {Xml.Get(pulse, "period")}",
                "duration in ticks must be smaller than period in ticks"));

    private static IEnumerable<Finding> Slots(FinishedMap map) =>
        from kit in map.Root.Descendants("kit")
        from same in kit.Elements("item").Where(item => Has(item, "slot")).GroupBy(item => Xml.Get(item, "slot"))
        where same.Count() > 1
        select Fault(LoadRules.ExcludingParts, kit, $"{FinishedMap.InWords(kit)} has {same.Count()} items in slot {same.Key}",
            $"kit already has an item in slot.{same.Key}");

    private static bool Has(XElement element, string field) => Xml.GetOrNull(element, field) is not null;

    private static Finding Fault(string rule, XElement? element, string said, string answer) =>
        new(rule, $"{said}: PGM answers \"{answer}\"", Field: element?.Parent?.Name.LocalName,
            Subjects: element is not null && FinishedMap.Id(element) is { Length: > 0 } id ? [id] : null);
}
