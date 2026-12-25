using PgmStudio.Geom;
using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm;

using Dict = Dictionary<string, object?>;

/// <summary>Which columns of a map a player may place and break blocks in, read from the block rules of its document.</summary>
public static class Editability
{
    private const string BlockBoth = "block", BlockPlace = "block_place", BlockBreak = "block_break";

    private enum Say { Abstain, Allow, Deny, Conditional }

    private readonly record struct Verdict(string Kind, bool Negated);

    /// <summary>The answer for every column of a grid, listed as <see cref="ColumnRect.IndexOf"/> counts them.</summary>
    /// <param name="MinX">The first column's x.</param>
    /// <param name="MinZ">The first row's z.</param>
    /// <param name="MaxX">One past the last column's x.</param>
    /// <param name="MaxZ">One past the last row's z.</param>
    /// <param name="Width">The columns in a row.</param>
    /// <param name="Height">The rows.</param>
    /// <param name="Zone">Each column's place in <see cref="EditZone.All"/>.</param>
    /// <param name="IsVoid">Whether each column has no block at y=0, or only the water of a build area.</param>
    /// <param name="Bridges">Whether a player may build across each column.</param>
    /// <param name="Counts">How many columns each zone word holds.</param>
    /// <param name="HasY0">Whether the y=0 layer was read.</param>
    /// <param name="Breaks">Whether some player may break a block in each column.</param>
    /// <param name="Places">Whether some player may place a block in each column.</param>
    /// <param name="Water">The columns void but for the water of a build area, or null.</param>
    public sealed record Result(
        int MinX, int MinZ, int MaxX, int MaxZ, int Width, int Height,
        byte[] Zone, bool[] IsVoid, bool[] Bridges, Dictionary<string, int> Counts, bool HasY0, bool[] Breaks,
        bool[] Places, Columns? Water = null)
    {
        /// <summary>The columns the answer covers.</summary>
        public ColumnRect Over => new(MinX, MinZ, MaxX, MaxZ);

        /// <summary>Whether a block may be placed in a column with a block at y=0; false off the grid.</summary>
        public bool PlaceableOverGroundAt(Column cell) =>
            HasY0 && Over.Contains(cell) && Over.IndexOf(cell) is var i && Places[i] && !(IsVoid[i] && Water?.Contains(cell) != true);

        /// <summary>Whether some player may break blocks in a column; false off the grid.</summary>
        public bool BreakableAt(Column cell) => Over.Contains(cell) && Breaks[Over.IndexOf(cell)];

        /// <summary>Whether the column holding a point is void; null off the grid or without a y=0 layer.</summary>
        public bool? VoidAt(double x, double z) =>
            HasY0 && Column.Holding(x, z) is var column && Over.Contains(column) ? IsVoid[Over.IndexOf(column)] : null;

        /// <summary>Whether the void filter reads a column as void; null as <see cref="VoidAt"/> is.</summary>
        public bool? FilteredVoidAt(double x, double z) => VoidAt(x, z) is { } isVoid ? isVoid && Water?.Contains(Column.Holding(x, z)) != true : null;

        /// <summary>Whether a player may build across the column at an index.</summary>
        public bool Bridgeable(int i) => Bridges[i];

        /// <summary>Every column a player may build across.</summary>
        public IEnumerable<Column> BridgeableCells()
        {
            for (var i = 0; i < Bridges.Length; i++)
                if (Bridges[i]) yield return Over.At(i);
        }

        /// <summary>Every column without a block at y=0 that no player may edit.</summary>
        public Columns SealedVoid() => Columns.Where(Over, column => Over.IndexOf(column) is var i && IsVoid[i] && ZoneAt(i) == EditZone.Sealed);

        /// <summary>The grid as the reading of the middle build zone takes it.</summary>
        public ZoneFront.Grid Front => new(MinX, MinZ, Width, Height, IsVoid, Bridges);

        /// <summary>The zone word of the column at an index.</summary>
        public string ZoneAt(int i) => EditZone.All[Zone[i]];
    }

    /// <summary>Whether a rule of the document decides placing a block by whether its column is void.</summary>
    public static bool StatesVoid(Dict data)
    {
        var filters = DocAccess.DictOf(data, "filters");
        return DocAccess.ListOf(data, "apply_rules").OfType<Dict>()
            .SelectMany(rule => new[] { rule.GetValueOrDefault(BlockBoth), rule.GetValueOrDefault(BlockPlace) }).OfType<string>()
            .Any(stated => Classify(stated, filters).Kind is "void" or "deny-void");
    }

    private static Verdict Classify(string value, Dict filters, HashSet<string>? seen = null, bool negated = false)
    {
        seen ??= [];
        if (string.IsNullOrEmpty(value) || seen.Contains(value)) return new("other", negated);
        if (value == "never") return new("never", negated);
        if (value is "always" or "allow") return new("allow", negated);
        if (value == "deny(void)") return new("deny-void", negated);
        if (value.Contains("void") && !filters.ContainsKey(value)) return new("void", !negated);

        if (filters.GetValueOrDefault(value) is not Dict filter) return new("other", negated);
        var type = filter.GetValueOrDefault("type") as string;
        if (type == "void") return new("void", negated);
        if (type == "never") return new("never", negated);

        var next = new HashSet<string>(seen) { value };
        var child = filter.GetValueOrDefault("child") as string ?? "";
        if (type == "not") return Classify(child, filters, next, !negated);
        if (type == "deny")
        {
            var inner = Classify(child, filters, next, negated);
            if (inner.Kind == "void" && !inner.Negated) return new("deny-void", negated);
            // PGM's deny answers only where its filter matches.
            return MatchesPlacement(child, filters, []) switch
            {
                false => new("abstain", negated),
                true => new("never", negated),
                null => new("other", negated),
            };
        }
        if (type == "allow") return Classify(child, filters, next, negated);
        if (OnlyAnotherCause(value, filters, [])) return new("never", negated);
        if (type is "any" or "all" or "one")
        {
            var kinds = DocAccess.ListOf(filter, "children")
                .Select(c => Classify(c as string ?? "", filters, next, negated)).ToList();
            if (kinds.Count == 0) return new("other", negated);
            if (kinds.All(k => k.Kind == "void" && k.Negated == kinds[0].Negated)) return kinds[0];
            if (kinds.All(k => k.Kind == "never")) return new("never", negated);
        }
        return new("other", negated);
    }

    // Whether PGM matches the filter for a player placing a block; null where a column cannot tell.
    private static bool? MatchesPlacement(string value, Dict filters, HashSet<string> seen)
    {
        if (value == "never") return false;
        if (value is "always" or "allow") return true;
        if (!seen.Add(value) || filters.GetValueOrDefault(value) is not Dict filter) return null;
        var children = DocAccess.ListOf(filter, "children").Select(c => MatchesPlacement(c as string ?? "", filters, seen)).ToList();
        return (filter.GetValueOrDefault("type") as string) switch
        {
            "material" => false,
            "cause" => (filter.GetValueOrDefault("cause") as string)?.ToLowerInvariant() is "player" or "living",
            "not" => !MatchesPlacement(filter.GetValueOrDefault("child") as string ?? "", filters, seen),
            "all" => children.Any(c => c == false) ? false : children.All(c => c == true) ? true : null,
            "any" => children.Any(c => c == true) ? true : children.All(c => c == false) ? false : null,
            _ => null,
        };
    }

    // Whether PGM matches the filter only for a cause other than a player.
    private static bool OnlyAnotherCause(string value, Dict filters, HashSet<string> seen)
    {
        if (!seen.Add(value) || filters.GetValueOrDefault(value) is not Dict filter) return false;
        var children = DocAccess.ListOf(filter, "children").Select(c => c as string ?? "").ToList();
        return (filter.GetValueOrDefault("type") as string) switch
        {
            "cause" => (filter.GetValueOrDefault("cause") as string)?.ToLowerInvariant() is not ("player" or "living"),
            "all" => children.Any(c => OnlyAnotherCause(c, filters, seen)),
            "any" => children.Count > 0 && children.All(c => OnlyAnotherCause(c, filters, [.. seen])),
            _ => false,
        };
    }

    private static Say SayFor(Verdict verdict, bool isVoid) => verdict.Kind switch
    {
        "never" => verdict.Negated ? Say.Allow : Say.Deny,
        "allow" => verdict.Negated ? Say.Deny : Say.Allow,
        "void" => (isVoid ^ verdict.Negated) ? Say.Allow : Say.Deny,
        "deny-void" => isVoid ? Say.Deny : Say.Abstain,
        "abstain" => Say.Abstain,
        _ => Say.Conditional,
    };

    /// <summary>How far from the origin a document without a bounded region is read.</summary>
    public const int EmptyReach = 64;

    /// <summary>The columns round every region of the document that states finite bounds.</summary>
    /// <param name="data">The map document.</param>
    /// <param name="margin">The blocks added on every side.</param>
    /// <returns>The columns, or 128 by 128 round the origin without one.</returns>
    public static ColumnRect RegionBbox(Dict data, int margin)
    {
        var bounds = DocAccess.DictOf(data, "regions").Values.OfType<Dict>()
            .Select(region => RegionFootprint.Bounds(DocAccess.DictOf(region, "bounds_2d"))).OfType<Rectangle>().ToList();
        if (bounds.Count == 0) return new ColumnRect(0, 0, 0, 0).Grown(EmptyReach);
        var around = Rectangle.Around(bounds);
        return new ColumnRect((int)around.MinX, (int)around.MinZ, (int)around.MaxX, (int)around.MaxZ).Grown(margin);
    }

    /// <summary>The answer for every column of a grid, by the first rule in document order that answers.</summary>
    /// <param name="data">The map document.</param>
    /// <param name="y0Columns">Every column with a block at y=0, or null where unread.</param>
    /// <param name="bbox">The grid; null reads round the document's regions.</param>
    /// <param name="margin">The blocks round the regions where no grid is given.</param>
    /// <param name="floorMarks">The columns with a floor mark at y=0.</param>
    /// <param name="occupied">Every column a block stands in, or null where unread.</param>
    /// <param name="water">The columns whose only block at y=0 is the water of a build area, or null.</param>
    public static Result Compute(Dict data, HashSet<Column>? y0Columns,
        ColumnRect? bbox = null, int margin = 16,
        IReadOnlySet<Column>? floorMarks = null, IReadOnlySet<Column>? occupied = null, Columns? water = null)
    {
        var regions = DocAccess.DictOf(data, "regions");
        var filters = DocAccess.DictOf(data, "filters");

        var over = bbox ?? RegionBbox(data, margin);
        var cells = over.Area;

        bool[] Marked(IEnumerable<Column>? columns)
        {
            var held = new bool[cells];
            foreach (var column in columns ?? [])
                if (over.Contains(column)) held[over.IndexOf(column)] = true;
            return held;
        }
        var hasY0 = y0Columns is not null;
        var solid = Marked(y0Columns);
        var isMark = Marked(floorMarks);
        var isOccupied = Marked(occupied);
        var isVoid = new bool[cells];
        for (var i = 0; i < cells; i++) isVoid[i] = hasY0 && !solid[i];

        var place = new Say[cells];
        var breakage = new Say[cells];
        var granted = new bool[cells];
        var qualified = new bool[cells];

        foreach (var rule in DocAccess.ListOf(data, "apply_rules").OfType<Dict>())
        {
            var reference = rule.GetValueOrDefault("region");
            if (Covered(reference, regions, over) is not { } inRegion) continue;

            foreach (var attribute in (ReadOnlySpan<string>)[BlockBoth, BlockPlace, BlockBreak])
            {
                if (rule.GetValueOrDefault(attribute) is not string stated || stated.Length == 0) continue;
                var touchesPlace = attribute is BlockBoth or BlockPlace;
                var touchesBreak = attribute is BlockBoth or BlockBreak;

                // PGM reads a region stated as the filter as allow inside it and deny outside.
                if (regions.ContainsKey(stated))
                {
                    if (Covered(stated, regions, over) is not { } gate) continue;
                    for (var i = 0; i < cells; i++)
                    {
                        if (!inRegion[i]) continue;
                        var say = gate[i] ? Say.Allow : Say.Deny;
                        if (gate[i]) granted[i] = true;
                        if (touchesPlace) Settle(place, i, say);
                        if (touchesBreak) Settle(breakage, i, say);
                    }
                    continue;
                }

                var verdict = Classify(stated, filters, null);
                var statesVoid = verdict.Kind is "void" or "deny-void";
                var statesZone = statesVoid
                    || (touchesPlace && verdict is { Kind: "never", Negated: false } && RegionFootprint.Unbounded(reference, regions));
                for (var i = 0; i < cells; i++)
                {
                    if (!inRegion[i])
                    {
                        if (statesZone) granted[i] = true;
                        continue;
                    }
                    var say = SayFor(verdict, isVoid[i]);
                    if (say == Say.Allow && !statesVoid) granted[i] = true;
                    if (statesVoid && isMark[i]) qualified[i] = true;
                    if (touchesPlace) Settle(place, i, say);
                    if (touchesBreak) Settle(breakage, i, say);
                }
            }
        }

        var zone = new byte[cells];
        var bridges = new bool[cells];
        var breaks = new bool[cells];
        var places = new bool[cells];
        for (var i = 0; i < cells; i++)
        {
            if (isVoid[i] && occupied is not null && !isOccupied[i]) breakage[i] = Say.Deny;
            zone[i] = (byte)EditZone.IndexOf(ZoneOf(place[i], breakage[i], granted[i]));
            bridges[i] = place[i] == Say.Conditional
                         || (place[i] is Say.Allow or Say.Abstain && (granted[i] || qualified[i]));
            breaks[i] = breakage[i] != Say.Deny;
            places[i] = place[i] != Say.Deny;
        }
        var counts = EditZone.All.ToDictionary(word => word, word => zone.Count(z => z == EditZone.IndexOf(word)));
        var unbuilt = water is null ? isVoid : [.. isVoid.Select((empty, i) => empty || water.Contains(over.At(i)))];
        return new Result(over.MinX, over.MinZ, over.MaxX, over.MaxZ, over.Width, over.Depth, zone, unbuilt, bridges, counts, hasY0, breaks, places, water);
    }

    private static string ZoneOf(Say place, Say breakage, bool granted) =>
        place is Say.Allow or Say.Abstain || breakage is Say.Allow or Say.Abstain ? granted ? EditZone.BuildZone : EditZone.Ground
        : place == Say.Conditional || breakage == Say.Conditional ? EditZone.Filtered
        : EditZone.Sealed;

    /// <summary>Whether the block rules let a block of a material be placed in a column or broken out of it.</summary>
    /// <param name="data">The map document.</param>
    /// <param name="cell">The column.</param>
    /// <param name="isVoid">Whether the column has no block at y=0.</param>
    /// <param name="place">True to place the block, false to break it.</param>
    /// <param name="material">The block's material as PGM names it.</param>
    /// <returns>True where no rule refuses, null where it turns on the player.</returns>
    public static bool? Lets(Dict data, Column cell, bool isVoid, bool place, string material)
    {
        var regions = DocAccess.DictOf(data, "regions");
        var filters = DocAccess.DictOf(data, "filters");
        var here = ColumnRect.FromSize(cell.X, cell.Z, 1, 1);
        bool Covers(object? reference) => Covered(reference, regions, here) is [true];

        foreach (var rule in DocAccess.ListOf(data, "apply_rules").OfType<Dict>())
        {
            if (!Covers(rule.GetValueOrDefault("region"))) continue;
            foreach (var attribute in (ReadOnlySpan<string>)[BlockBoth, place ? BlockPlace : BlockBreak])
            {
                if (rule.GetValueOrDefault(attribute) is not string stated || stated.Length == 0) continue;
                var say = regions.ContainsKey(stated)
                    ? (Covers(stated) ? Say.Allow : Say.Deny)
                    : Answer(stated, filters, isVoid, Named(material), 0);
                if (say == Say.Allow) return true;
                if (say == Say.Deny) return false;
                if (say == Say.Conditional) return null;
            }
        }
        return true;
    }

    // Whether each column lies in a rule's region; PGM reads a rule without one as everywhere. Null where no column does.
    private static bool[]? Covered(object? reference, Dict regions, ColumnRect over)
    {
        var held = reference is null ? Columns.Of(over) : RegionFootprint.Of(reference, regions, over);
        if (held is null or { IsEmpty: true }) return null;
        var covered = new bool[over.Area];
        foreach (var column in held) covered[over.IndexOf(column)] = true;
        return covered;
    }

    // A filter's answer to one block change, composed as PGM composes it.
    private static Say Answer(string value, Dict filters, bool isVoid, (string Name, string? Data) material, int depth)
    {
        if (depth > 32 || string.IsNullOrEmpty(value)) return Say.Conditional;
        switch (value)
        {
            case "never": return Say.Deny;
            case "always" or "allow": return Say.Allow;
            case "void": return isVoid ? Say.Allow : Say.Deny;
        }
        if (filters.GetValueOrDefault(value) is not Dict filter)
        {
            // PGM's inline filter form, such as deny(x).
            var open = value.IndexOf('(');
            if (open <= 0 || !value.EndsWith(')')) return Say.Conditional;
            var inner = Answer(value[(open + 1)..^1], filters, isVoid, material, depth + 1);
            return Wrap(value[..open], inner);
        }
        var type = filter.GetValueOrDefault("type") as string;
        switch (type)
        {
            case "never": return Say.Deny;
            case "always": return Say.Allow;
            case "void": return isVoid ? Say.Allow : Say.Deny;
            case "material":
                var stated = Named(filter.GetValueOrDefault("material") as string ?? "");
                if (stated.Name != material.Name) return Say.Deny;
                return stated.Data is null || stated.Data == material.Data ? Say.Allow
                    : material.Data is null ? Say.Conditional : Say.Deny;
            case "not" or "deny" or "allow":
                return Wrap(type, Answer(filter.GetValueOrDefault("child") as string ?? "", filters, isVoid, material, depth + 1));
            case "all" or "any":
                var answers = DocAccess.ListOf(filter, "children")
                    .Select(child => Answer(child as string ?? "", filters, isVoid, material, depth + 1)).ToList();
                var (decides, other) = type == "all" ? (Say.Deny, Say.Allow) : (Say.Allow, Say.Deny);
                if (answers.Contains(decides)) return decides;
                if (answers.Contains(Say.Conditional)) return Say.Conditional;
                return answers.Contains(other) ? other : Say.Abstain;
            default:
                return Say.Conditional;
        }
    }

    private static Say Wrap(string wrapper, Say inner) => (wrapper, inner) switch
    {
        (_, Say.Conditional) => Say.Conditional,
        ("not", Say.Allow) => Say.Deny,
        ("not", Say.Deny) => Say.Allow,
        ("deny", Say.Allow) => Say.Deny,
        ("allow", Say.Allow) => Say.Allow,
        ("not" or "deny" or "allow", _) => Say.Abstain,
        _ => Say.Conditional,
    };

    // PGM's material form, a name and an optional data value after a colon.
    private static (string Name, string? Data) Named(string material)
    {
        var parts = material.Trim().ToLowerInvariant().Replace('_', ' ').Split(':', 2);
        return (parts[0].Trim(), parts.Length > 1 ? parts[1].Trim() : null);
    }

    // PGM keeps the first answer that does not abstain.
    private static void Settle(Say[] walk, int i, Say say)
    {
        if (say != Say.Abstain && walk[i] == Say.Abstain) walk[i] = say;
    }
}
