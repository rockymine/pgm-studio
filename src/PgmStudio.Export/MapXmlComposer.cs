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
    /// <summary>The <c>&lt;include&gt;</c> ids the map's XML names: those the document carries, and for an intent
    /// map the standard ones the composition adds.</summary>
    public static IReadOnlyList<string> Includes(Dict doc, bool isIntent)
    {
        var mx = Deserializer.FromDict(doc);
        if (isIntent)
        {
            MapStandards.Apply(mx, null);
            WaterLaneGenerator.EnsureInclude(mx);
        }
        return mx.Includes;
    }

    /// <summary>The map's XML. <paramref name="worldBlocks"/> is every block id the map's world holds, which
    /// an intent map's <c>itemremove</c> lists the drops that build nothing
    /// (<see cref="BlockDrops.NonBuilding(IEnumerable{int})"/>), so a player who breaks through the scenery does
    /// not walk off with it; null where the world was never censused.</summary>
    public static string Compose(Dict doc, bool isIntent, IReadOnlyCollection<int>? worldBlocks,
        IReadOnlyList<(string Type, int X, int Y, int Z)> resources,
        IReadOnlyList<(int MinX, int MinZ, int MaxX, int MaxZ)>? renewableCubes = null)
    {
        var mx = Deserializer.FromDict(doc);
        if (isIntent)
        {
            MapStandards.Apply(mx, worldBlocks is null ? null : BlockDrops.NonBuilding(worldBlocks));
            WaterLaneGenerator.EnsureInclude(mx);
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
