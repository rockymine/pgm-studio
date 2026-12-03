using System.Text;
using PgmStudio.Minecraft.Anvil;

namespace PgmStudio.Export;

/// <summary>A built world written as the directory a PGM server is handed: <c>map.xml</c>, <c>map.png</c> where
/// there is a picture, <c>level.dat</c>, and <c>region/</c> with the <c>r.x.z.mca</c> files and the two sidecars
/// beside them — <c>provenance.json</c>, which pass laid each column, and <c>dressing-report.json</c>, every prop
/// that did not land, written only when one dropped. One writer for every caller: the export endpoint zips the
/// folder it writes, and a board script keeps it.</summary>
public static class WorldFolder
{
    /// <summary>Write <paramref name="built"/> and its <paramref name="xml"/> into <paramref name="directory"/>,
    /// which is created if it is missing. The world's region files replace any already there.</summary>
    public static void Write(string directory, string levelName, string xml, BuiltWorld built, byte[]? picture,
                             long writtenAtMs)
    {
        Directory.CreateDirectory(directory);
        var regionDir = Path.Combine(directory, "region");
        AnvilRegionWriter.Write(built.World, regionDir);
        WorldProvenanceFile.Write(built.Provenance, regionDir);
        DressingReportFile.Write(built.Declines, regionDir);
        LevelDatWriter.Write(directory, levelName, built.SpawnX, built.SpawnY, built.SpawnZ, writtenAtMs);
        File.WriteAllBytes(Path.Combine(directory, "map.xml"), Encoding.UTF8.GetBytes(xml));
        if (picture is not null) File.WriteAllBytes(Path.Combine(directory, "map.png"), picture);
    }
}
