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
    /// <summary>What a hand-placed destroyable starts as, served by <c>GET /destroyable-suggestions</c>.</summary>
    public sealed record Defaults(string Recipe, string Materials, int Over,
                                  IReadOnlyList<string> Recipes, IReadOnlyList<string> MaterialOptions)
    {
        /// <summary>What the step shows before the route answers. Named as <c>DestroyableDefaultsDto</c>
        /// names them, so the two halves of one answer cannot drift apart.</summary>
        public static readonly Defaults Empty =
            new("", "obsidian", 4, [], DestroyableMaterials.All);
    }

    public sealed class Destroyable : ScannedGoal
    {
        public string Recipe = Defaults.Empty.Recipe;
        /// <summary>Null counts the block the recipe holds most of.</summary>
        public string? Materials;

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
            if (goal.Recipe.Length > 0) entry["recipe"] = goal.Recipe;
            else entry.Remove("recipe");
            if (goal.Materials is { Length: > 0 } counted) entry["materials"] = counted;
            else entry.Remove("materials");
        });

    private static Destroyable DestroyableOf(JsonObject entry)
    {
        var goal = new Destroyable();
        if (Ctx.S(entry, "recipe") is { Length: > 0 } recipe) goal.Recipe = recipe;
        if (Ctx.S(entry, "materials") is { Length: > 0 } materials) goal.Materials = materials;
        goal.Read(entry, Defaults.Empty.Over);
        return goal;
    }
}
