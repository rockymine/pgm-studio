using PgmStudio.Minecraft.Palette;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Export;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Composes a PGM <c>map.xml</c> string from a map document: <c>Deserializer.FromDict</c> →
/// <c>MapXml</c> → <c>XmlWriter.ToXml</c>. Intent-authored maps additionally get the standard
/// boilerplate (<see cref="MapStandards"/>), spawn-ore renewables (<see cref="ResourceRenewables"/>), and
/// the not-build-area void apply-rule ordered last. Shared by the XML and world-export endpoints.
/// </summary>
public static class MapXmlComposer
{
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
    public static string Compose(Dict doc, bool isIntent, MapIntent? intent, IReadOnlyCollection<int>? worldBlocks,
        IReadOnlyList<(string Type, int X, int Y, int Z)> resources,
        IReadOnlyList<(int MinX, int MinZ, int MaxX, int MaxZ)>? renewableCubes = null)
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
