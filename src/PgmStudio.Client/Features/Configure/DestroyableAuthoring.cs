using System.Text.Json.Nodes;

namespace PgmStudio.Client.Features.Configure;

using Ctx = AuthoringContext;
using PgmStudio.Vocabulary;

// The destroyable slice (intent.destroyables) the Destroyables phase edits — the core slice's shape with the
// casing swapped for the three knobs a DTM goal actually has: what shape it is, what it is built of, and how
// far it floats over the ground solved under its anchor. A destroyable is defended by one team and broken by
// every other, so like a core there is nothing to map per attacking team: no monuments, no colour, no room.
//
// The BOX decides whether the goal's <region> comes from the world or from the build. DestroyableGenerator
// emits it verbatim (OB8) so the blocks and the region that scopes them are the one box the stamper used; a
// confirmed suggestion carries the mass the detector measured, and a plan-authored destroyable has none until
// the world-export path stamps one, which is why it rides through untouched rather than being invented here.
public static class DestroyableAuthoring
{
    /// <summary>What the generator starts a hand-placed destroyable as. Served by
    /// <c>GET /destroyable-suggestions</c> so <c>ObjectiveDefaults</c> is the one definition rather than a
    /// copy on this side of the wire.</summary>
    public sealed record Defaults(string Style, string Materials, int Float,
                                  IReadOnlyList<string> StyleOptions, IReadOnlyList<string> MaterialOptions)
    {
        /// <summary>What the step shows before the route answers. Named as <c>DestroyableDefaultsDto</c>
        /// names them, so the two halves of one answer cannot drift apart.</summary>
        public static readonly Defaults Empty =
            new("pillar-3", "obsidian", 4,
                DestroyableStyles.All, DestroyableMaterials.All);
    }

    public sealed class Destroyable : ScannedGoal
    {
        public string Style = Defaults.Empty.Style;
        public string Materials = Defaults.Empty.Materials;

        /// <summary>Why the scan proposed it, carried so the row that offered it can still say so after it is
        /// accepted. Null for one placed by hand.</summary>
        public int? SameNearby;
        public int? Elevation;
        public int? Blocks;

        /// <summary>Whether this came off the scan rather than the author's own click. A proposal is right
        /// about two times in three, so the step marks which is which.</summary>
        public bool Detected => SameNearby is not null;
    }

    public static List<Destroyable> Parse(JsonObject intent) =>
        [.. (intent["destroyables"] as JsonArray ?? []).OfType<JsonObject>().Select(DestroyableOf)];

    public static void Write(JsonObject intent, IEnumerable<Destroyable> destroyables) =>
        ScannedGoal.Write(intent, "destroyables", destroyables, (goal, entry) =>
        {
            entry["style"] = goal.Style;
            entry["materials"] = goal.Materials;
            entry["float"] = goal.Float;
        });

    private static Destroyable DestroyableOf(JsonObject entry)
    {
        var goal = new Destroyable();
        if (Ctx.S(entry, "style") is { Length: > 0 } style) goal.Style = style;
        if (Ctx.S(entry, "materials") is { Length: > 0 } materials) goal.Materials = materials;
        goal.Read(entry, Defaults.Empty.Float);
        return goal;
    }
}
