using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Prepared;
using PgmStudio.Analysis.Region;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Playability;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Which columns of a map a player may edit, and what makes each one editable — the same shape of pass as
/// traversability, over the same grid, answering <see cref="EditZone"/> per column.
///
/// <para><b>PGM's own resolution, followed rather than approximated.</b> A block edit walks the map's
/// region-filter applications in priority order and stops at the <b>first</b> one whose region holds the
/// block and whose filter does not abstain; nothing matching leaves the edit standing. So the order is
/// document order, the first answer wins, and a map grants building by not forbidding it.</para>
///
/// <para><b>Place and break are two walks, not one.</b> They are separate scopes to PGM
/// (<c>block</c> names both, <c>block-place</c> and <c>block-break</c> one each), and the difference is
/// exactly where the interesting faults live: a canopy hanging over the void is unplaceable-on and, where
/// the map carved the exception for it, still breakable. A column is judged by the more permissive of the
/// two, because a player who can do either can edit it.</para>
///
/// <para><b>Void is a question about the column, not about the rule.</b> PGM's <c>&lt;void/&gt;</c> matches a
/// block with only air below it — literally <c>y == 0 || air at (x, 0, z)</c> — so a void filter answers
/// differently per column and needs the Y=0 layer to read at all. Without a scan there is no such layer and
/// <see cref="Result.HasY0"/> is false, which is a fact about the map's state rather than a verdict on it.</para>
/// </summary>
public static class Editability
{
    /// <summary>The three attributes an apply rule states a block filter under. <c>block</c> is both scopes;
    /// the other two are one each, which is what lets a map deny placing over the void while leaving what
    /// already hangs there breakable.</summary>
    private const string BlockBoth = "block", BlockPlace = "block_place", BlockBreak = "block_break";

    /// <summary>What a filter says about one column: nothing (the walk goes on), yes, no, or "yes for
    /// somebody" — a material or team filter, which permits without settling who.</summary>
    private enum Say { Abstain, Allow, Deny, Conditional }

    /// <summary>A block rule's filter, read once: what kind of thing it is and whether it is inverted. The
    /// polarity is kept because <c>&lt;void/&gt;</c> and <c>not(void)</c> are opposite answers to the same
    /// question and collapsing them loses which one the map wrote.</summary>
    private readonly record struct Verdict(string Kind, bool Negated);

    /// <summary>The pass's answer: the grid it read, one <see cref="EditZone"/> byte per column, and the two
    /// facts a caller needs beside it.
    ///
    /// <para><b>IsVoid</b> — whether each column is void to PGM, meaning no block at y=0. It is the question a
    /// void filter asks and the one a placement over nothing has to answer. Meaningless where <b>HasY0</b> is
    /// false, since without a scan there is no layer to read it from.</para>
    ///
    /// <para><b>Bridges</b> — whether a player may build across each column: the <b>place</b> walk alone,
    /// because a bridge is placed, and a column only breaking is permitted on carries none. Placing counts
    /// where the map granted it or where a conditional filter permits somebody.</para></summary>
    public sealed record Result(
        int MinX, int MinZ, int MaxX, int MaxZ, int Width, int Height,
        byte[] Zone, bool[] IsVoid, bool[] Bridges, Dictionary<string, int> Counts, bool HasY0, bool[] Breaks,
        bool[] Places)
    {
        /// <summary>Whether a block may be placed in the column at a world cell over ground PGM does not read
        /// as void — which is where a player lays a block into a pool of lava to cross it. Unlike
        /// <see cref="Bridgeable"/> it needs no grant: the column's own ground is the permission. False off the
        /// grid, over the void, and where no y=0 layer was read.</summary>
        public bool PlaceableOverGroundAt((int X, int Z) cell)
        {
            int ix = cell.X - MinX, iz = cell.Z - MinZ;
            if (!HasY0 || ix < 0 || iz < 0 || ix >= Width || iz >= Height) return false;
            var i = iz * Width + ix;
            return Places[i] && !IsVoid[i];
        }

        /// <summary>Whether a player may break blocks in the column at a world cell — the break walk allows
        /// it, abstains, or answers conditionally, which is a filter some player passes. False off the grid.
        /// </summary>
        public bool BreakableAt((int X, int Z) cell)
        {
            int ix = cell.X - MinX, iz = cell.Z - MinZ;
            return ix >= 0 && iz >= 0 && ix < Width && iz < Height && Breaks[iz * Width + ix];
        }

        /// <summary>Whether the column holding a world position is void. Null off the grid, which is a
        /// position outside the analysed box rather than one over nothing.</summary>
        public bool? VoidAt(double x, double z)
        {
            int ix = (int)Math.Floor(x) - MinX, iz = (int)Math.Floor(z) - MinZ;
            if (!HasY0 || ix < 0 || iz < 0 || ix >= Width || iz >= Height) return null;
            return IsVoid[iz * Width + ix];
        }

        /// <summary>Whether the column at index <paramref name="i"/> is one a player may build across — a
        /// block may be placed there, by something the map granted rather than by ground that is already
        /// there. Bridging ungranted ground would let a walk cross void nobody may bridge.</summary>
        public bool Bridgeable(int i) => Bridges[i];

        /// <summary>Every column a player may build across, in world cells — the one answer to which void
        /// columns a board opens to bridging, which the walk and the reach picture both take.</summary>
        public IEnumerable<(int X, int Z)> BridgeableCells()
        {
            for (var i = 0; i < Bridges.Length; i++)
                if (Bridges[i]) yield return (MinX + i % Width, MinZ + i / Width);
        }

        /// <summary>Every cell nobody may edit.</summary>
        public IEnumerable<(int X, int Z)> SealedCells()
        {
            var closed = EditZone.IndexOf(EditZone.Sealed);
            return Enumerable.Range(0, Zone.Length).Where(i => Zone[i] == closed).Select(i => (MinX + (i % Width), MinZ + (i / Width)));
        }

        public string ZoneAt(int i) => EditZone.All[Zone[i]];
    }

    /// <summary>What a block filter is, as far as a column-level read can tell: <c>never</c>, <c>allow</c>,
    /// a void test, or something conditional. <paramref name="negated"/> comes back true through an odd
    /// number of <c>not</c> wrappers; a <c>deny</c> wrapper is folded into <c>never</c>'s answer for the case
    /// it matches and abstains otherwise, which is handled by the caller.</summary>
    private static Verdict Classify(string value, Dict filters, HashSet<string>? seen = null, bool negated = false)
    {
        seen ??= [];
        if (string.IsNullOrEmpty(value) || seen.Contains(value)) return new("other", negated);
        if (value == "never") return new("never", negated);
        if (value is "always" or "allow") return new("allow", negated);
        // An inline expression the serializer wrote rather than a named filter: deny(void) is the corpus
        // idiom for "no bridging out there", and it denies over void and abstains everywhere else.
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
            // A <deny> answers only where its filter matches, so one that cannot match a player placing a
            // block — ice forming, a material, an explosion — lets that placement through to the next rule.
            return MatchesPlacement(child, filters, []) switch
            {
                false => new("abstain", negated),
                true => new("never", negated),
                null => new("other", negated),
            };
        }
        if (type == "allow") return Classify(child, filters, next, negated);
        // A filter that holds only for a cause other than a player, such as blocks the world renews, never
        // lets a player place, so to a player it is never.
        if (OnlyAnotherCause(value, filters, [])) return new("never", negated);
        if (type is "any" or "all" or "one")
        {
            var kinds = MapDoc.AsList(filter.GetValueOrDefault("children"))
                .Select(c => Classify(c as string ?? "", filters, next, negated)).ToList();
            if (kinds.Count == 0) return new("other", negated);
            // A composite is the void test only when every term is that same test; one that merely holds a
            // void term is conditional, because the other terms are what answer the columns it does not. The
            // corpus break filter — any(all(leaves|log, void), not(void)) — is exactly that shape, and
            // reading it as a plain void denial is what hides the exception it exists to carve.
            if (kinds.All(k => k.Kind == "void" && k.Negated == kinds[0].Negated)) return kinds[0];
            if (kinds.All(k => k.Kind == "never")) return new("never", negated);
        }
        return new("other", negated);
    }

    /// <summary>Whether a filter matches a player placing a block: false for a material or any cause but a
    /// player's, true for that cause, and null where it turns on who places, or on anything else a column
    /// read cannot see.</summary>
    private static bool? MatchesPlacement(string value, Dict filters, HashSet<string> seen)
    {
        if (value == "never") return false;
        if (value is "always" or "allow") return true;
        if (!seen.Add(value) || filters.GetValueOrDefault(value) is not Dict filter) return null;
        var children = MapDoc.AsList(filter.GetValueOrDefault("children")).Select(c => MatchesPlacement(c as string ?? "", filters, seen)).ToList();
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

    /// <summary>Whether a filter holds only for a cause other than a player's: a cause filter naming another
    /// cause, an <c>all</c> with such a term, or an <c>any</c> whose every term is one.</summary>
    private static bool OnlyAnotherCause(string value, Dict filters, HashSet<string> seen)
    {
        if (!seen.Add(value) || filters.GetValueOrDefault(value) is not Dict filter) return false;
        var children = MapDoc.AsList(filter.GetValueOrDefault("children")).Select(c => c as string ?? "").ToList();
        return (filter.GetValueOrDefault("type") as string) switch
        {
            "cause" => (filter.GetValueOrDefault("cause") as string)?.ToLowerInvariant() is not ("player" or "living"),
            "all" => children.Any(c => OnlyAnotherCause(c, filters, seen)),
            "any" => children.Count > 0 && children.All(c => OnlyAnotherCause(c, filters, [.. seen])),
            _ => false,
        };
    }

    /// <summary>What one rule's filter says about one column, given whether that column is void.</summary>
    private static Say SayFor(Verdict verdict, bool isVoid) => verdict.Kind switch
    {
        "never" => verdict.Negated ? Say.Allow : Say.Deny,
        "allow" => verdict.Negated ? Say.Deny : Say.Allow,
        // not(void): allow on ground, deny over void — and the reverse through another negation.
        "void" => (isVoid ^ verdict.Negated) ? Say.Allow : Say.Deny,
        // deny(void): deny over void, abstain on ground, because <deny> answers nothing when it does not match.
        "deny-void" => isVoid ? Say.Deny : Say.Abstain,
        "abstain" => Say.Abstain,
        _ => Say.Conditional,
    };

    public static (int minX, int minZ, int maxX, int maxZ) RegionBbox(Dict data, int margin)
    {
        var xs = new List<double>();
        var zs = new List<double>();
        foreach (var region in MapDoc.AsDict(data.GetValueOrDefault("regions")).Values.OfType<Dict>())
        {
            if (MapDoc.AsDict(region.GetValueOrDefault("bounds_2d")) is { Count: > 0 } bounds)
            {
                var low = MapDoc.AsDict(bounds.GetValueOrDefault("min"));
                var high = MapDoc.AsDict(bounds.GetValueOrDefault("max"));
                if (MapDoc.Num(low.GetValueOrDefault("x")) is { } lowX && MapDoc.Num(low.GetValueOrDefault("z")) is { } lowZ
                    && MapDoc.Num(high.GetValueOrDefault("x")) is { } highX && MapDoc.Num(high.GetValueOrDefault("z")) is { } highZ)
                { xs.Add(lowX); xs.Add(highX); zs.Add(lowZ); zs.Add(highZ); }
            }
        }
        if (xs.Count == 0) return (-64, -64, 64, 64);
        return ((int)xs.Min() - margin, (int)zs.Min() - margin, (int)xs.Max() + margin, (int)zs.Max() + margin);
    }

    /// <summary>The edit zones and bridgeable columns of a map document over a grid. <paramref name="y0Columns"/>
    /// is every column PGM's void filter reads as not void; <paramref name="floorMarks"/> is the part of it
    /// that holds a floor mark rather than ground — the columns a void rule's region leaves open to building
    /// across. <paramref name="occupied"/> is every column a block stands in: a void column outside it holds
    /// nothing to break, so a break rule cannot make it editable.</summary>
    public static Result Compute(Dict data, HashSet<(int, int)>? y0Columns,
        (int minX, int minZ, int maxX, int maxZ)? bbox = null, int margin = 16,
        IReadOnlySet<(int, int)>? floorMarks = null, IReadOnlySet<(int, int)>? occupied = null)
    {
        var regions = MapDoc.AsDict(data.GetValueOrDefault("regions"));
        var filters = MapDoc.AsDict(data.GetValueOrDefault("filters"));
        var rules = MapDoc.AsList(data.GetValueOrDefault("apply_rules")).OfType<Dict>().ToList();

        var (minX, minZ, maxX, maxZ) = bbox ?? RegionBbox(data, margin);
        int nx = maxX - minX, nz = maxZ - minZ;
        var cells = nx * nz;
        var boundsD = ((double)minX, (double)minZ, (double)maxX, (double)maxZ);

        var hasY0 = y0Columns is not null;
        var isVoid = new bool[cells];
        if (hasY0)
        {
            Array.Fill(isVoid, true);                    // void everywhere…
            foreach (var (x, z) in y0Columns!)           // …except columns with a Y=0 block
            {
                int ix = x - minX, iz = z - minZ;
                if (ix >= 0 && ix < nx && iz >= 0 && iz < nz) isVoid[iz * nx + ix] = false;
            }
        }
        var isMark = new bool[cells];
        foreach (var (x, z) in floorMarks ?? new HashSet<(int, int)>())
        {
            int ix = x - minX, iz = z - minZ;
            if (ix >= 0 && ix < nx && iz >= 0 && iz < nz) isMark[iz * nx + ix] = true;
        }
        // An empty void column: nothing in it to break, whatever a break rule would let through.
        var empty = new bool[cells];
        if (hasY0 && occupied is not null)
        {
            for (var i = 0; i < cells; i++) empty[i] = isVoid[i];
            foreach (var (x, z) in occupied)
            {
                int ix = x - minX, iz = z - minZ;
                if (ix >= 0 && ix < nx && iz >= 0 && iz < nz) empty[iz * nx + ix] = false;
            }
        }

        // Two walks per column — place and break — each stopping at the first rule that answers. A rule
        // grants the ground it explicitly names; `granted` records that so a build zone can be told from
        // ground that is merely nobody's business.
        var place = new Say[cells];
        var breakage = new Say[cells];
        var granted = new bool[cells];
        var qualified = new bool[cells];

        bool[]? Mask(object? reference)
        {
            if (reference is null) { var everywhere = new bool[cells]; Array.Fill(everywhere, true); return everywhere; }
            return RegionMask(reference, regions, boundsD, minX, minZ, nx, nz);
        }

        foreach (var rule in rules)
        {
            var inRegion = Mask(rule.GetValueOrDefault("region"));
            if (inRegion is null) continue;

            foreach (var attribute in (ReadOnlySpan<string>)[BlockBoth, BlockPlace, BlockBreak])
            {
                if (rule.GetValueOrDefault(attribute) is not string stated || stated.Length == 0) continue;
                var touchesPlace = attribute is BlockBoth or BlockPlace;
                var touchesBreak = attribute is BlockBoth or BlockBreak;

                // "you may only edit what is inside region X" — a permission with a spatial condition rather
                // than a filter, so the gate's own footprint is the grant and everything else is refused.
                if (regions.ContainsKey(stated))
                {
                    var gate = Mask(stated);
                    if (gate is null) continue;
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
                // A void rule states the build zone as its own complement: "you may not edit the void OUT
                // THERE" is how a map says "the zone is IN HERE", so the ground the rule does not cover is the
                // grant. Inside it, a floor mark the rule passes because it is not void may still be built across —
                // a map marking its build area with a y=0 sheet or block-36 markers marks it that way.
                var statesVoid = verdict.Kind is "void" or "deny-void";
                // A never rule over everything but an area states that area as the build zone the same way.
                var statesZone = statesVoid
                    || (touchesPlace && verdict is { Kind: "never", Negated: false } && Unbounded(rule.GetValueOrDefault("region"), regions));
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
        var openIndex = (byte)EditZone.IndexOf(EditZone.BuildZone);
        var groundIndex = (byte)EditZone.IndexOf(EditZone.Ground);
        var filteredIndex = (byte)EditZone.IndexOf(EditZone.Filtered);
        var sealedIndex = (byte)EditZone.IndexOf(EditZone.Sealed);
        for (var i = 0; i < cells; i++)
        {
            if (empty[i]) breakage[i] = Say.Deny;
            // The more permissive of the two scopes decides: a player who can break here can edit here.
            var open = place[i] is Say.Allow or Say.Abstain || breakage[i] is Say.Allow or Say.Abstain;
            var conditional = place[i] == Say.Conditional || breakage[i] == Say.Conditional;
            zone[i] = open ? (granted[i] ? openIndex : groundIndex)
                    : conditional ? filteredIndex
                    : sealedIndex;
        }

        // A bridge is placed, so the place walk alone says where one may stand.
        var bridges = new bool[cells];
        for (var i = 0; i < cells; i++)
            bridges[i] = place[i] == Say.Conditional
                         || (place[i] is Say.Allow or Say.Abstain && (granted[i] || qualified[i]));

        var counts = EditZone.All.ToDictionary(word => word, word => zone.Count(z => z == EditZone.IndexOf(word)));
        var breaks = new bool[cells];
        var places = new bool[cells];
        for (var i = 0; i < cells; i++)
        {
            breaks[i] = breakage[i] != Say.Deny;
            places[i] = place[i] != Say.Deny;
        }
        return new Result(minX, minZ, maxX, maxZ, nx, nz, zone, isVoid, bridges, counts, hasY0, breaks, places);
    }

    /// <summary>Whether the map's block rules let a block of <paramref name="material"/> be placed in, or
    /// broken out of, the column at <paramref name="cell"/>, read the way PGM reads one change: the rules in
    /// document order, the first that does not abstain deciding, a material filter tested against this
    /// material. True where the first answer allows or none answers, false where it denies, null where it
    /// turns on who makes the change (a team, a cause).</summary>
    public static bool? Lets(Dict data, (int X, int Z) cell, bool isVoid, bool place, string material)
    {
        var regions = MapDoc.AsDict(data.GetValueOrDefault("regions"));
        var filters = MapDoc.AsDict(data.GetValueOrDefault("filters"));
        var (minX, minZ, maxX, maxZ) = RegionBbox(data, 16);
        var bounds = ((double)Math.Min(minX, cell.X - 1), (double)Math.Min(minZ, cell.Z - 1),
            (double)Math.Max(maxX, cell.X + 2), (double)Math.Max(maxZ, cell.Z + 2));
        bool Covers(object? reference) =>
            reference is null || RegionMask(reference, regions, bounds, cell.X, cell.Z, 1, 1) is [true];

        foreach (var rule in MapDoc.AsList(data.GetValueOrDefault("apply_rules")).OfType<Dict>())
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

    /// <summary>A filter's answer to one block change, as PGM composes it: <c>all</c> denies on any denial and
    /// allows on any allowance, <c>any</c> the reverse, <c>not</c> inverts what answered, <c>deny</c> and
    /// <c>allow</c> answer only when their filter allows. A filter on who makes the change answers
    /// <see cref="Say.Conditional"/>, and so does every composite it decides.</summary>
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
            // An inline expression the serializer kept as written: deny(x), allow(x), not(x).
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
                var answers = MapDoc.AsList(filter.GetValueOrDefault("children"))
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

    /// <summary>A material as a block names it: the name in lower case with spaces, and the data value where
    /// one is written.</summary>
    private static (string Name, string? Data) Named(string material)
    {
        var parts = material.Trim().ToLowerInvariant().Replace('_', ' ').Split(':', 2);
        return (parts[0].Trim(), parts.Length > 1 ? parts[1].Trim() : null);
    }

    /// <summary>Record a rule's answer for one column, first answer winning. Only an abstention leaves the
    /// walk open, which is PGM's own rule: the first application that does not abstain settles the edit.</summary>
    private static void Settle(Say[] walk, int i, Say say)
    {
        if (say != Say.Abstain && walk[i] == Say.Abstain) walk[i] = say;
    }

    /// <summary>One region's footprint over a grid, as a cell mask — the rasterization every apply-rule reader
    /// shares, so an enter rule and a block rule cannot disagree about which cells a region covers. Null where
    /// the reference resolves to no geometry.</summary>
    /// <summary>Whether a region is everything but some area: a <c>negative</c>, a <c>complement</c> of an
    /// unbounded region, or a union holding one.</summary>
    private static bool Unbounded(object? reference, Dict regions, int depth = 0)
    {
        var region = RegionGeometry2d.Resolve(reference, regions);
        if (region is null || depth > 16) return false;
        var children = MapDoc.AsList(region.GetValueOrDefault("children"));
        return (region.GetValueOrDefault("type") as string) switch
        {
            "negative" or "everywhere" => true,
            "complement" => children.Count > 0 && Unbounded(children[0], regions, depth + 1),
            "union" => children.Any(child => Unbounded(child, regions, depth + 1)),
            _ => false,
        };
    }

    internal static bool[]? RegionMask(object? reference, Dict regions,
        (double, double, double, double) bounds, int minX, int minZ, int nx, int nz)
    {
        var region = RegionGeometry2d.Resolve(reference, regions);
        var geometry = RegionGeometry2d.ToGeometry(region, bounds, regions);
        if (geometry is null || geometry.IsEmpty) return null;
        var prepared = PreparedGeometryFactory.Prepare(geometry);
        var mask = new bool[nx * nz];
        for (var iz = 0; iz < nz; iz++)
        for (var ix = 0; ix < nx; ix++)
            mask[iz * nx + ix] = prepared.CoversCell(minX + ix, minZ + iz);
        return mask;
    }
}
