using System.Text.Json.Nodes;

namespace PgmStudio.Client.Features.Configure;

using Ctx = AuthoringContext;
using PgmStudio.Client.Components;

// The core slice (intent.cores) the two Cores steps (Objectives / Casing) share, the wool slice's shape with
// a smaller model: a core is defended by one team and breached by every other, so there is nothing to map
// per capturing team — no monuments, no colour, no room. What a wool spends four steps on, a core states in
// an anchor and six casing numbers.
//
// The BOX is the field that decides whether anything is emitted at all. CoreGenerator writes the core's
// <region> straight from it (OB8) and skips a core that has none, so an imported world's confirmed
// suggestion carries the casing volume the detector measured. A plan-authored core has no box until the
// world-export path stamps it, which is why the box rides through untouched instead of being invented here.
public static class CoreAuthoring
{
    /// <summary>The casing numbers the generator defaults when a field is unauthored. Served by
    /// <c>GET /core-suggestions</c> so the one definition (<c>ObjectiveDefaults</c>) is not copied here.</summary>
    public sealed record Defaults(int Lava, int LavaHeight, int Float, int Leak)
    {
        public static readonly Defaults Empty = new(3, 3, 6, 5);
    }

    /// <summary>The offered lava footprint a scanned casing is nearest to. A map the studio did not build
    /// carries whatever its own author made; an authored core is chosen from the four on offer, so a
    /// detection is read back as the one it fits rather than kept as a size nothing can now state.</summary>
    public static int NearestLava(int casingSize, int shell) => Math.Clamp(casingSize - 2 * Math.Max(1, shell), 2, 5);

    /// <summary>The same for its courses. An open casing gave up its cap, so the same lava stands under one
    /// less block of obsidian.</summary>
    public static int NearestLavaHeight(int casingHeight, int shell, bool openTop) =>
        Math.Clamp(casingHeight - (openTop ? 1 : 2) * Math.Max(1, shell), 2, 5);

    public sealed class Core : ScannedGoal
    {
        /// <summary>The lava's footprint and its courses — the two numbers an author states. The casing is
        /// derived from them, so a shell with nothing inside it cannot be written down.</summary>
        public int Lava, LavaHeight;
        public int Leak;
        public bool OpenTop;
        /// <summary>Enclosed lava blocks the detector counted — evidence for the author, never persisted.
        /// A count, not the footprint <see cref="Lava"/> states.</summary>
        public int LavaBlocks;

        /// <summary>The obsidian the stated interior implies.</summary>
        public int Size => CoreCasing.Of(Lava, LavaHeight, OpenTop).Size;
        public int Height => CoreCasing.Of(Lava, LavaHeight, OpenTop).Height;

        /// <summary>How many blocks players must dig under the casing before its lava can leak (DC2).</summary>
        public int DigDepth => CoreDig.Depth(Leak, Float);
    }

    public static List<Core> ParseCores(JsonObject intent) =>
        [.. (intent["cores"] as JsonArray ?? []).OfType<JsonObject>().Select(CoreOf)];

    public static void WriteCores(JsonObject intent, IEnumerable<Core> cores) =>
        ScannedGoal.Write(intent, "cores", cores, (core, entry) =>
        {
            entry["lava"] = core.Lava;
            entry["lavaHeight"] = core.LavaHeight;
            entry["float"] = core.Float;
            entry["leak"] = core.Leak;
            entry["openTop"] = core.OpenTop;
        });

    private static Core CoreOf(JsonObject entry)
    {
        var core = new Core
        {
            Lava = Ctx.I(entry, "lava", Defaults.Empty.Lava),
            LavaHeight = Ctx.I(entry, "lavaHeight", Defaults.Empty.LavaHeight),
            Leak = Ctx.I(entry, "leak", Defaults.Empty.Leak),
            OpenTop = Ctx.B(entry, "openTop"),
        };
        core.Read(entry, Defaults.Empty.Float);
        return core;
    }
}
