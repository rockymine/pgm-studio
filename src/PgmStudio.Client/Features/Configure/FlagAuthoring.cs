using System.Text.Json.Nodes;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Features.Configure;

using Ctx = AuthoringContext;

// The flag slice (intent.flags) the Flags phase authors: a flag is a name, the team defending it or nobody, a
// colour, the posts it stands at — the first is where it starts, and PGM loads it only where a banner stands
// there — and what carrying it does to the carrier. A flag nobody owns is King of the Flag's and pays while
// carried; a team's flag is Capture the Flag's, takes its team's colour and is captured in another team's net.
// Everything else a flag in PGM can say is the generator's convention (docs/pgm/flags.md §7).
public static class FlagAuthoring
{
    /// <summary>The numbers a flag takes when the author states none. Served by <c>GET /flag-suggestions</c> so
    /// the one definition (<c>ObjectiveDefaults</c>) is not copied here.</summary>
    public sealed record Defaults(double PointsRate, string Carrier, int CarrierHearts)
    {
        public static readonly Defaults Empty = new(1, FlagCarriers.Lowered, 6);
    }

    public sealed class Post
    {
        public string Name = "";
        /// <summary>Where the flag stands: the block a banner is in, at its centre.</summary>
        public double X, Y, Z;
        public double? Turn;
        /// <summary>The entry as it was read, whose height and layer are written back as they stood.</summary>
        public JsonObject Stated = new();
    }

    public sealed class Flag
    {
        public string Name = "";
        /// <summary>The team defending it; empty for a flag nobody owns.</summary>
        public string Team = "";
        /// <summary>The banner's dye; empty on a team's flag, which takes its team's colour.</summary>
        public string Color = "white";
        public List<Post> Posts = new();
        public double PointsRate;
        public string Carrier = FlagCarriers.Lowered;
        public int CarrierHearts;
        /// <summary>On a team's flag, when its team may capture (<see cref="FlagCaptures"/>).</summary>
        public string Capture = FlagCaptures.Anytime;
    }

    /// <summary>The block a post stands its flag in.</summary>
    public static (int X, int Y, int Z) Block(Post post)
        => Geom.Column.BlockHolding(post.X, post.Y, post.Z);

    public static List<Flag> ParseFlags(JsonObject intent, Defaults defaults)
    {
        var flags = new List<Flag>();
        if (intent["flags"] is not JsonArray arr) return flags;
        foreach (var f in arr.OfType<JsonObject>())
        {
            var team = Ctx.S(f, "team");
            var flag = new Flag
            {
                Name = Ctx.S(f, "name"),
                Team = team,
                Color = Ctx.S(f, "color") is { Length: > 0 } color ? color : team.Length > 0 ? "" : "white",
                PointsRate = f["pointsRate"] is null ? defaults.PointsRate : Ctx.D(f, "pointsRate"),
                Carrier = Ctx.S(f, "carrier") is { Length: > 0 } carrier ? carrier
                    : team.Length > 0 ? FlagCarriers.None : defaults.Carrier,
                CarrierHearts = Ctx.I(f, "carrierHearts", defaults.CarrierHearts),
                Capture = Ctx.S(f, "capture") is { Length: > 0 } capture ? capture : FlagCaptures.Anytime,
            };
            foreach (var p in (f["posts"] as JsonArray ?? []).OfType<JsonObject>())
            {
                flag.Posts.Add(new Post
                {
                    Stated = (JsonObject)p.DeepClone(),
                    Name = Ctx.S(p, "name"),
                    X = Ctx.D(p, "x"), Y = Ctx.D(p["height"] as JsonObject, "at"), Z = Ctx.D(p, "z"),
                    Turn = p["turn"] is null ? null : Ctx.D(p, "turn"),
                });
            }
            flags.Add(flag);
        }
        return flags;
    }

    public static void WriteFlags(JsonObject intent, IEnumerable<Flag> flags)
    {
        // A flag's name is its identity: keys any entry the compiler or a driver wrote ride onto the rewrite.
        var carry = IntentSlice.Carrier(intent, "flags", entry => Ctx.S(entry, "name"));
        intent["flags"] = new JsonArray(flags.Select(flag =>
        {
            var o = carry(flag.Name);
            o["name"] = flag.Name;
            // A team's flag takes its team's colour and pays nothing while carried, so it states neither.
            if (flag.Team.Length > 0) o["team"] = flag.Team; else o.Remove("team");
            if (flag.Color.Length > 0) o["color"] = flag.Color; else o.Remove("color");
            if (flag.Team.Length > 0) o.Remove("pointsRate"); else o["pointsRate"] = flag.PointsRate;
            o["carrier"] = flag.Carrier;
            o["carrierHearts"] = flag.CarrierHearts;
            if (flag.Team.Length > 0) o["capture"] = flag.Capture; else o.Remove("capture");
            o["posts"] = new JsonArray(flag.Posts.Select(post =>
            {
                var p = (JsonObject)post.Stated.DeepClone();
                p["name"] = post.Name;
                (p["x"], p["z"]) = (post.X, post.Z);
                if (post.Turn is { } turn) p["turn"] = turn; else p.Remove("turn");
                return (JsonNode)p;
            }).ToArray());
            return (JsonNode)o;
        }).ToArray());
    }
}
