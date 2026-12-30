using System.Text.Json.Nodes;

namespace PgmStudio.Client.Features.Configure;

using Ctx = AuthoringContext;
using PgmStudio.Client.Components;

// The core slice (intent.cores) the two Cores steps (Objectives / Casing) share, the wool slice's shape with
// a smaller model: a core is defended by one team and breached by every other, so there is nothing to map
// per capturing team — no monuments, no colour, no room. What a wool spends four steps on, a core states in
// an anchor, a recipe and a leak.
//
// The BOX is the field that decides whether anything is emitted at all. CoreGenerator writes the core's
// <region> straight from it (OB8) and skips a core that has none, so an imported world's confirmed
// suggestion carries the casing volume the detector measured. A plan-authored core has no box until the
// world-export path stamps it, which is why the box rides through untouched instead of being invented here.
public static class CoreAuthoring
{
    /// <summary>What a hand-placed core starts as, served by <c>GET /core-suggestions</c>.</summary>
    public sealed record Defaults(string Recipe, int Over, int Leak, IReadOnlyList<string> Recipes)
    {
        public static readonly Defaults Empty = new("", 6, 5, []);
    }

    public sealed class Core : ScannedGoal
    {
        public string Recipe = "";
        public int Leak;
        /// <summary>Enclosed lava blocks the detector counted, never persisted.</summary>
        public int LavaBlocks;
        /// <summary>The courses of the box a drawn or detected casing takes.</summary>
        public int Courses;

        /// <summary>The dig the casing step reads out, where the core states <c>over</c>.</summary>
        public int? DigDepth => At is null ? CoreDig.Depth(Leak, Over) : null;
    }

    public static List<Core> ParseCores(JsonObject intent) =>
        [.. (intent["cores"] as JsonArray ?? []).OfType<JsonObject>().Select(CoreOf)];

    public static void WriteCores(JsonObject intent, IEnumerable<Core> cores) =>
        ScannedGoal.Write(intent, "cores", cores, (core, entry) =>
        {
            if (core.Recipe.Length > 0) entry["recipe"] = core.Recipe;
            else entry.Remove("recipe");
            entry["leak"] = core.Leak;
        });

    private static Core CoreOf(JsonObject entry)
    {
        var core = new Core { Leak = Ctx.I(entry, "leak", Defaults.Empty.Leak) };
        if (Ctx.S(entry, "recipe") is { Length: > 0 } recipe) core.Recipe = recipe;
        core.Read(entry, Defaults.Empty.Over);
        return core;
    }
}
