using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Authoring;

/// <summary>Writes the include that speeds up the attackers' pickaxe near the enemy's goals, with the constants it reads.</summary>
public static class EfficiencyInclude
{
    /// <summary>The most goals of one team the include can name.</summary>
    public const int MaxGoals = 3;

    /// <summary>When the pickaxe gains a level: from 10 minutes on, every 5 minutes.</summary>
    public const string Preset = "every-5m";

    /// <summary>Adds the include where the intent names it and it covers every goal of the map.</summary>
    public static void Ensure(MapXml map, MapIntent? intent)
    {
        if (intent?.LongMatch != LongMatchEndings.EfficiencyVariables || map.Teams.Count != 2) return;
        var goals = map.Destroyables.Select(goal => (goal.Owner, goal.RegionId)).Concat(map.Cores.Select(core => (core.Owner, core.RegionId))).ToList();
        var taken = map.Teams.Select(team => goals.Where(goal => goal.Owner != team.Id).Select(goal => goal.RegionId).ToList()).ToList();
        if (goals.Count == 0 || taken.Any(regions => regions.Count > MaxGoals)) return;
        var tool = SpawnKit.Of(intent) is { } kit ? DestroyKitPairing.PickaxeOf(kit) : DestroyKitPairing.RequiredPickaxe(intent);
        if (tool is null) return;

        if (!map.Includes.Contains(LongMatchEndings.EfficiencyVariables)) map.Includes.Add(LongMatchEndings.EfficiencyVariables);
        map.Constants["eff.modes-preset"] = Preset;
        map.Constants["eff.efficiency-tool"] = tool;
        for (var team = 0; team < map.Teams.Count; team++)
        {
            map.Constants[$"eff.team-{team + 1}"] = map.Teams[team].Id;
            for (var goal = 0; goal < taken[team].Count; goal++) map.Constants[$"eff.t{team + 1}-m{goal + 1}-region"] = taken[team][goal];
        }
    }
}
