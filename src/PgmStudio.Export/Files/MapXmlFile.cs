using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;

/// <summary>Writes the <c>map.xml</c> of a map document, with the standard parts a map drawn from an intent gets.</summary>
public static class MapXmlFile
{
    /// <summary>The includes the export writes into an authored map by itself.</summary>
    public static IReadOnlyList<string> WrittenIncludes { get; } =
        [MapStandards.KillRewardInclude, WaterLaneGenerator.LaneId, LongMatchEndings.EfficiencyVariables];

    /// <summary>The include ids the map's XML names, an intent map's standard ones among them.</summary>
    public static IReadOnlyList<string> Includes(Dict doc, bool isIntent, MapIntent? intent)
    {
        var mx = Deserializer.FromDict(doc);
        if (isIntent)
        {
            MapStandards.Apply(mx, null);
            WaterLaneGenerator.EnsureInclude(mx);
            EfficiencyInclude.Ensure(mx, intent);
        }
        return mx.Includes;
    }

    /// <summary>Writes the map's XML, removing the drops of <paramref name="worldBlocks"/> that build nothing.</summary>
    public static string Write(Dict doc, bool isIntent, MapIntent? intent, IReadOnlyCollection<int>? worldBlocks,
        IReadOnlyList<(string Type, int X, int Y, int Z)> resources,
        IReadOnlyList<ColumnRect>? renewableCubes = null)
    {
        var mx = Deserializer.FromDict(doc);
        if (isIntent)
        {
            MapStandards.Apply(mx, worldBlocks is null ? null : Blocks.NonBuildingDrops(worldBlocks));
            WaterLaneGenerator.EnsureInclude(mx);
            EfficiencyInclude.Ensure(mx, intent);
            // Both renewable passes find ore living in a spawn and neither can see the other's, so the
            // spawns' block protection is stated once over the union — see SpawnOreProtection.
            var spawnOre = new List<SpawnOreProtection.Ore>(ResourceRenewables.Apply(mx, resources));
            if (renewableCubes is { Count: > 0 })
                foreach (var ore in StructureRenewables.Apply(mx, renewableCubes))
                    if (!spawnOre.Contains(ore)) spawnOre.Add(ore);
            SpawnOreProtection.State(mx, spawnOre);

            // The not-build-area void rule must decide last (PGM stops at the first applicator).
            var voidRules = mx.ApplyRules.Where(r => r.RegionId == "not-build-area").ToList();
            if (voidRules.Count > 0)
            {
                mx.ApplyRules.RemoveAll(r => r.RegionId == "not-build-area");
                mx.ApplyRules.AddRange(voidRules);
            }
        }
        return XmlWriter.ToXml(mx);
    }
}
