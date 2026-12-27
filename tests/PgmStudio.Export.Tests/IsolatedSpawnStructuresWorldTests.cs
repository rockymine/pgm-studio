using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Walls;
using PgmStudio.Build;
using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using System.Text.Json;
using PgmStudio.Export;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Minecraft;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Lay;

namespace PgmStudio.Export.Tests;

/// <summary>
/// End-to-end structure stamping (docs/generator/rules-history.md ST1–ST4): builds the isolated-spawn sketch
/// fixture into a world and reads block ids back to confirm each directive landed — a wool-room bedrock column, the
/// entrance redstone row + torches, the renewable iron cube, and the approach wall rising to approach+4. The
/// fixture's <see cref="StructureIntent"/> supplies the coordinates, so the assertions track the seed geometry.
/// </summary>
public sealed class IsolatedSpawnStructuresWorldTests
{
    private static string SeedPath(string file)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "tests", "fixtures", "boards", file)))
            dir = dir.Parent;
        if (dir is null) throw new FileNotFoundException(file + " not found above " + AppContext.BaseDirectory);
        return Path.Combine(dir.FullName, "tests", "fixtures", "boards", file);
    }

    /// <summary>The Y an iron cube rests at: the surface across its footprint, as the stamper resolves it —
    /// probing one column of a footprint disagrees across the symmetry orbit.</summary>
    private static int IronBase(IronResolution iron, IReadOnlyDictionary<Column, int> surface)
        => GroundTops.Highest(surface,
            Columns.Of(new ColumnRect(iron.MinX, iron.MinZ, iron.MinX + iron.Size, iron.MinZ + iron.Size)), 1);

    /// <summary>The first spawn-side renewable iron placement of the built intent (WX8).</summary>
    private static IronResolution SpawnIron(MapIntent resolved)
        => resolved.Spawns.SelectMany(s => RoomFraming.SpawnRoom(s, HouseStyle.Spawn).Iron).First(i => i.Placeable);

    private static (VoxelWorld World, MapIntent Resolved, IReadOnlyDictionary<Column, int> Surface) Build()
    {
        var layoutJson = File.ReadAllText(SeedPath("isolated-spawn.layout.json"));
        var intent = JsonSerializer.Deserialize<MapIntent>(File.ReadAllText(SeedPath("isolated-spawn.intent.json")), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var built = WorldBuilder.Build(layoutJson, intent);
        var surface = TerrainBuilder.Build(SketchRasterizer.RasterizeColumns(layoutJson)).SurfaceTop;
        return (built.World, built.Intent, surface);
    }

    [Test]
    public async Task All_three_structure_kinds_land_in_the_built_world()
    {
        var (w, resolved, surface) = Build();
        var s = resolved.Structures!;
        int Surf(int x, int z) => surface.GetValueOrDefault((x, z), 1);

        // ST1 — the entrance redstone: torch at each end, wire between, on the surface.
        var line = s.RedstoneLines[0];
        await Assert.That(w.GetBlock(line.X1, Surf(line.X1, line.Z1), line.Z1).Id).IsEqualTo(Blocks.RedstoneTorch);
        await Assert.That(w.GetBlock(line.X2, Surf(line.X2, line.Z2), line.Z2).Id).IsEqualTo(Blocks.RedstoneTorch);
        var midX = (line.X1 + line.X2) / 2;
        var midZ = (line.Z1 + line.Z2) / 2;
        await Assert.That(w.GetBlock(midX, Surf(midX, midZ), midZ).Id).IsEqualTo(Blocks.RedstoneWire);

        // ST2/ST3 — the spawn's renewable iron cube (WX8) rests beside the room on the surface its
        // footprint spans, clear of the shell.
        var iron = SpawnIron(resolved);
        int ibase = IronBase(iron, surface);
        await Assert.That(w.GetBlock(iron.MinX, ibase, iron.MinZ).Id).IsEqualTo(Blocks.IronBlock);
        await Assert.That(w.GetBlock(iron.MinX + iron.Size - 1, ibase + iron.Size - 1, iron.MinZ + iron.Size - 1).Id)
            .IsEqualTo(Blocks.IronBlock);

        // ST4 — the approach wall rises to its top bedrock course over the highest ground it crosses (not the
        // plan tier's TopY), with nothing above it, and its chest stands on the ground beside it.
        var wall = s.Walls[0];
        var cells = wall.Cells().ToList();
        var (wx, wz) = cells[0];
        var top = WallSite.WallTop(surface, cells, wall.TopY);
        var highestGround = cells.Select(cell => Surf(cell.X, cell.Z)).Max();
        await Assert.That(top).IsEqualTo(highestGround + RoomFrames.WallCourses - 1);
        await Assert.That(w.GetBlock(wx, 0, wz).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(w.GetBlock(wx, top, wz).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(w.GetBlock(wx, top + 1, wz).Id).IsEqualTo(Blocks.Air);
        var chest = s.Chests[0];
        await Assert.That(cells).DoesNotContain((chest.X, chest.Z));
        await Assert.That(w.GetBlock(chest.X, Surf(chest.X, chest.Z), chest.Z).Id).IsEqualTo(Blocks.Chest);
    }

    [Test]
    public async Task Renewable_iron_cube_survives_the_anvil_round_trip()
    {
        var (world, resolved, surface) = Build();
        var iron = SpawnIron(resolved);
        var (ix, iz) = (iron.MinX, iron.MinZ);
        int ibase = IronBase(iron, surface);

        var dir = Path.Combine(Path.GetTempPath(), "isostruct_" + Guid.NewGuid().ToString("N"));
        try
        {
            AnvilRegionWriter.Write(world, dir);
            var read = new Dictionary<(int, int, int), (int Id, int Data)>();
            foreach (var mca in Directory.GetFiles(dir, "*.mca"))
                foreach (var ch in AnvilRegion.ReadChunks(mca))
                    foreach (var b in AnvilRegion.Blocks(ch))
                        read[(b.X, b.Y, b.Z)] = (b.Id, b.Data);

            read.TryGetValue((ix, ibase, iz), out var block);
            await Assert.That(block.Id).IsEqualTo(Blocks.IronBlock);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
