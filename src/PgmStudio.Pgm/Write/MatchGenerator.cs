using System.Globalization;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Authoring;

using PgmStudio.Pgm.Editing;
using Dict = Dictionary<string, object?>;
using PgmStudio.Intent;

/// <summary>Writes how the match ends and how the dead come back, leaving each rule the intent leaves null.</summary>
public static class MatchGenerator
{
    /// <summary>The region under the kill height, and the portal on it.</summary>
    public const string KillHeightRegion = "kill-height";

    /// <summary>Where the kill height drops a player: under the world's floor, where the void kills.</summary>
    public const int VoidY = -64;

    public static void Apply(Dict doc, MapIntent intent, Standing? standing = null)
    {
        if (intent.TimeLimit is { } time) doc.SetOrRemove("time", time.Duration.Length == 0 ? null : TimeLimit(time));
        else if (!doc.ContainsKey("time") && MatchEnd.Of(intent, ScoreGenerator.Laid(intent, standing ?? Standing.Stated(intent))).Clock is { } clock)
            doc["time"] = new Dict { ["duration"] = clock };
        if (intent.Respawn is { } respawn) doc.SetOrRemove("respawn", Respawn(respawn) is { Count: > 0 } stated ? stated : null);
        if (intent.Lives is { } lives) doc.SetOrRemove("blitz", lives > 0 ? new Dict { ["lives"] = (long)lives } : null);
        if (intent.Rage is { } rage) doc.SetOrRemove("rage", rage ? true : null);
        if (intent.FallDamage is { } falls) FallDamage(doc, falls);
        KillHeight(doc, intent.KillHeight);
    }

    private static void FallDamage(Dict doc, bool hurts)
    {
        var disabled = DocAccess.ListOf(doc, "disabled_damage").Where(entry => entry is not Dict damage || damage.GetValueOrDefault("cause") as string != "fall").ToList();
        if (!hurts) disabled.Add(new Dict { ["cause"] = "fall" });
        doc.SetOrRemove("disabled_damage", disabled.Count > 0 ? disabled : null);
    }

    private static Dict TimeLimit(TimeLimitIntent time)
    {
        var t = new Dict { ["duration"] = time.Duration };
        if (time.Result != TimeResults.Default) t["result"] = time.Result;
        return t;
    }

    private static Dict Respawn(RespawnIntent respawn)
    {
        var r = new Dict();
        if (respawn.Delay.Length > 0) r["delay"] = respawn.Delay;
        if (respawn.Auto) r["auto"] = true;
        if (respawn.Spectate) r["spectate"] = true;
        return r;
    }

    // A player below the height is moved to the void's depth, keeping where they were across the board, and dies
    // there with what they carry; an observer flies on.
    private static void KillHeight(Dict doc, int? height)
    {
        var regions = DocAccess.Regions(doc);
        regions.Remove(KillHeightRegion);
        if (doc.GetValueOrDefault("portals") is List<object?> portals)
            portals.RemoveAll(portal => portal is Dict d && d.GetValueOrDefault("region") as string == KillHeightRegion);
        if (height is not { } y) return;

        regions[KillHeightRegion] = Serializer.RegionToDict(new Region { Id = KillHeightRegion, Type = "below", HalfY = y });
        ObjectiveRegion.List(doc, "portals").Add(new Dict
        {
            ["region"] = KillHeightRegion,
            ["y"] = "@" + VoidY.ToString(CultureInfo.InvariantCulture),
            ["sound"] = false,
            ["observers"] = "never",
        });
    }
}
