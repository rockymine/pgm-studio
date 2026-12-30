using System.Text.Json.Nodes;
using PgmStudio.Client.Models;

namespace PgmStudio.Client.Features.Configure;

using Ctx = AuthoringContext;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

// The wool slice (intent.wools) the four Wools steps (Objectives / Spawn / Monuments / Room) share: each
// parses it on init, mutates its part, writes it back and marks dirty. A wool's supply is a spawner unless the
// spawn step finds a chest of its colour in its room and the author keeps it. The teams / symmetry / islands every
// step reads first live in AuthoringContext, which the core steps read too. Positions follow the confirmed
// symmetry (orbit), exactly like spawns/protection. A wool stating no colour is its owner's colour, which is
// what the export writes, so the steps read and match it as that colour.
public static class WoolAuthoring
{
    public sealed class Monument
    {
        public string Team = "";
        public double X, Y, Z;
        // False for a monument that states no column and takes a seat in the spawn.
        public bool Placed = true;
        public JsonNode? Height;
    }

    public sealed class Wool
    {
        public string Owner = "";
        public string Color = "";
        public double SpawnX, SpawnY, SpawnZ;
        public JsonNode? SpawnHeight;
        // What the attackers take it from (a WoolSupplies word); null where no step has stated it yet, which the
        // studio reads as a spawner.
        public string? Supply;
        // The room footprint as a union of rectangles (empty = no room yet). For an authored wool these are
        // the drawn pieces; for an orbit copy they're derived from its authored partner.
        public List<Rectangle> Rooms = new();
        public List<Monument> Monuments = new();

        public bool HasRoom => Rooms.Count > 0;
    }

    // ── the wool slice ──────────────────────────────────────────────────────────────────
    public static List<Wool> ParseWools(JsonObject intent)
    {
        var wools = new List<Wool>();
        if (intent["wools"] is not JsonArray arr) return wools;
        var teams = Ctx.LoadTeams(intent);
        foreach (var w in arr.OfType<JsonObject>())
        {
            var sp = w["spawn"] as JsonObject;
            var wool = new Wool
            {
                Owner = Ctx.S(w, "owner"),
                Color = ColorOf(w, teams),
                SpawnX = Ctx.D(sp, "x"), SpawnY = CourseOf(sp), SpawnZ = Ctx.D(sp, "z"),
                SpawnHeight = sp?["height"]?.DeepClone(),
                Supply = w["supply"]?.GetValue<string>(),
            };
            wool.Rooms.AddRange(Ctx.BoundsOf(w["protection"]));
            if (w["monuments"] is JsonArray ms)
                foreach (var m in ms.OfType<JsonObject>())
                {
                    // One monument for each capturing team (OB32): a second stated for a team is the one the
                    // step never showed, so the first is kept and the next save states the wool as shown.
                    var team = Ctx.S(m, "team");
                    if (wool.Monuments.Any(kept => kept.Team == team)) continue;
                    wool.Monuments.Add(new Monument
                    {
                        Team = team, X = Ctx.D(m, "x"), Y = CourseOf(m), Z = Ctx.D(m, "z"),
                        Placed = m["x"] is not null, Height = m["height"]?.DeepClone(),
                    });
                }
            wools.Add(wool);
        }
        return wools;
    }

    public static void WriteWools(JsonObject intent, IEnumerable<Wool> wools)
    {
        // Colour is the wool's identity across all four steps, so it is what a rewritten entry is matched on.
        // The four steps between them model owner / colour / spawn / monuments / room and nothing else; the
        // plan compiler's `piece` and `entries` (which size the stamped cage and cut its doors) ride through
        // on the entry being replaced rather than being dropped by a from-scratch rebuild (IntentSlice).
        var teams = Ctx.LoadTeams(intent);
        var carry = IntentSlice.Carrier(intent, "wools", w => ColorOf(w, teams));

        intent["wools"] = new JsonArray(wools.Select(w =>
        {
            var o = carry(w.Color);
            o["owner"] = w.Owner;
            o["color"] = w.Color;
            o["spawn"] = Stated(new JsonObject { ["x"] = w.SpawnX, ["z"] = w.SpawnZ }, w.SpawnHeight);
            if (w.Supply is { } supply) o["supply"] = supply;
            o["monuments"] = new JsonArray(w.Monuments.Select(m => (JsonNode)(m.Placed
                ? Stated(new JsonObject { ["team"] = m.Team, ["x"] = m.X, ["z"] = m.Z }, m.Height)
                : new JsonObject { ["team"] = m.Team })).ToArray());
            o["protection"] = Ctx.RegionOver(o["protection"], w.Rooms);
            return (JsonNode)o;
        }).ToArray());
    }

    /// <summary>The height a column takes where its course is <paramref name="y"/>: none on a sketched map that
    /// stated none, whose ground and rooms set it.</summary>
    public static JsonNode? HeightAt(JsonNode? stated, bool sketched, double y) =>
        sketched && stated?["at"] is null ? stated?.DeepClone() : new JsonObject { ["at"] = (int)Math.Floor(y) };

    private static double CourseOf(JsonObject? placed) => Ctx.D(placed?["height"] as JsonObject, "at");

    private static JsonObject Stated(JsonObject entry, JsonNode? height)
    {
        if (height is not null) entry["height"] = height.DeepClone();
        return entry;
    }

    // ── colour helpers ────────────────────────────────────────────────────────────────
    /// <summary>The colour a stated wool is: its own, else its owner team's.</summary>
    public static string ColorOf(JsonObject wool, IEnumerable<Ctx.Team> teams)
    {
        var stated = NormColor(Ctx.S(wool, "color"));
        if (stated.Length > 0) return stated;
        var owner = Ctx.S(wool, "owner");
        return NormColor(teams.FirstOrDefault(team => team.Id == owner)?.Color);
    }

    public static string Hex(string color) => GameColors.DyeHex(color);

    /// <summary>A dye colour as a person reads it, in sentence case: <c>light_blue</c> is "Light blue".</summary>
    public static string Name(string? color)
    {
        var norm = NormColor(color);
        var label = GameColors.DyeColors.FirstOrDefault(dye => NormColor(dye.Value) == norm).Label;
        if (string.IsNullOrEmpty(label)) label = norm.Replace('_', ' ');
        return Wording.Capitalised(label.ToLowerInvariant());
    }

    public static string NormColor(string? c) => (c ?? "").Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');
}
