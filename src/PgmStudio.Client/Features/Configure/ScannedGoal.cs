using System.Text.Json.Nodes;
using PgmStudio.Geom;

namespace PgmStudio.Client.Features.Configure;

using Ctx = AuthoringContext;

/// <summary>A goal the world scan proposes and an author confirms: a core or a monument, defended by one team.</summary>
public abstract class ScannedGoal
{
    public string Owner = "";
    public string Name = "";
    public double AnchorX, AnchorY, AnchorZ;

    /// <summary>Whether the intent stated no height for the goal, which leaves it unstated on a save.</summary>
    public bool Unstated;

    /// <summary>Blocks of air between the ground and the goal.</summary>
    public int Over;

    /// <summary>The course a goal stated <c>at</c> stands at, or null where it stands over the ground.</summary>
    public int? At;

    /// <summary>The blocks of the goal, or null until the world build places it.</summary>
    public BlockCuboid? Volume;

    /// <summary>Take the fields every goal states from its entry of the intent.</summary>
    internal void Read(JsonObject entry, int defaultHeight)
    {
        var box = entry["box"] as JsonObject;
        (Owner, Name) = (Ctx.S(entry, "owner"), Ctx.S(entry, "name"));
        (AnchorX, AnchorZ) = (Ctx.D(entry, "x"), Ctx.D(entry, "z"));
        var height = entry["height"] as JsonObject;
        Over = Ctx.I(height, "over", defaultHeight);
        At = height?["at"]?.GetValue<int>();
        Unstated = height is null;
        Volume = box is null ? null
            : new BlockCuboid(Ctx.I(box, "minX"), Ctx.I(box, "minY"), Ctx.I(box, "minZ"),
                              Ctx.I(box, "maxX"), Ctx.I(box, "maxY"), Ctx.I(box, "maxZ"));
    }

    /// <summary>Rewrite a slice of the intent, each goal onto the entry of its owner and anchor column.</summary>
    /// <param name="stateOwn">Writes the fields only this kind of goal states.</param>
    internal static void Write<TGoal>(JsonObject intent, string slice, IEnumerable<TGoal> goals, Action<TGoal, JsonObject> stateOwn)
        where TGoal : ScannedGoal
    {
        var carry = IntentSlice.Carrier(intent, slice, entry => Key(Ctx.S(entry, "owner"), Ctx.D(entry, "x"), Ctx.D(entry, "z")));

        intent[slice] = new JsonArray(goals.Select(goal =>
        {
            var entry = carry(Key(goal.Owner, goal.AnchorX, goal.AnchorZ));
            entry["owner"] = goal.Owner;
            entry["name"] = goal.Name;
            (entry["x"], entry["z"]) = (goal.AnchorX, goal.AnchorZ);
            entry.Remove("height");
            if (!goal.Unstated)
                entry["height"] = goal.At is { } course ? new JsonObject { ["at"] = course } : new JsonObject { ["over"] = goal.Over };
            stateOwn(goal, entry);
            entry["box"] = goal.Volume is { } box
                ? new JsonObject
                {
                    ["minX"] = box.MinX, ["minY"] = box.MinY, ["minZ"] = box.MinZ,
                    ["maxX"] = box.MaxX, ["maxY"] = box.MaxY, ["maxZ"] = box.MaxZ,
                }
                : null;
            return (JsonNode)entry;
        }).ToArray());
    }

    private static string Key(string owner, double x, double z) => $"{owner}|{Math.Floor(x)}|{Math.Floor(z)}";
}
