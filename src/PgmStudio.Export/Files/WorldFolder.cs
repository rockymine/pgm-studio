using PgmStudio.Build.Builder;
using System.Text;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Export;

/// <summary>Writes a built world as the directory a PGM server loads.</summary>
public static class WorldFolder
{
    /// <summary>Write <paramref name="built"/> and its <paramref name="xml"/> into <paramref name="directory"/>,
    /// which is created if it is missing. The world's region files replace any already there.</summary>
    public static void Write(string directory, string levelName, string xml, BuiltWorld built, byte[]? picture,
                             long writtenAtMs)
    {
        WriteWorld(directory, levelName, built.World, (built.SpawnX, built.SpawnY, built.SpawnZ), writtenAtMs);
        var regionDir = Path.Combine(directory, "region");
        WorldProvenanceFile.Write(built.Provenance, regionDir);
        DressingReportFile.Write(built.Declines, regionDir);
        File.WriteAllBytes(Path.Combine(directory, "map.xml"), Encoding.UTF8.GetBytes(xml));
        if (picture is not null) File.WriteAllBytes(Path.Combine(directory, "map.png"), picture);
    }

    /// <summary>Write the blocks of <paramref name="world"/> alone — <c>level.dat</c> with its spawn and the
    /// region files — into <paramref name="directory"/>: a world a server opens and a player walks, with no map
    /// played on it, such as a map built at several of its stages (<see cref="StagedWorld"/>).</summary>
    public static void WriteWorld(string directory, string levelName, VoxelWorld world,
                                  BlockPlace spawn, long writtenAtMs)
    {
        Directory.CreateDirectory(directory);
        AnvilRegionWriter.Write(world, Path.Combine(directory, "region"));
        LevelDatWriter.Write(directory, levelName, spawn.X, spawn.Y, spawn.Z, writtenAtMs);
    }
}
