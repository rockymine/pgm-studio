using PgmStudio.Build.Builder;
using System.Text.Json;
using PgmStudio.Export;
using PgmStudio.Minecraft;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Stamping;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Export.Tests;

/// <summary>
/// Drives the board fixtures (<c>tests/fixtures/boards/</c>) through the export
/// pipeline — rasterize → <see cref="WorldBuilder"/> → world — and asserts the world invariants the
/// live end-to-end run checks: islands are bedrock-floored, spawn/wool cubes rest on the terrain surface
/// (their 2×2 markers sit at the authored anchor), and the observer stand floats at the authored Y.
/// Expectations are derived from the seed's own intent, so the test survives geometry edits to the seed.
/// </summary>
public sealed class BaseSeedWorldTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static (string Layout, MapIntent Intent) LoadSeed(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "tests", "fixtures", "boards", $"{name}.layout.json")))
            dir = dir.Parent;
        if (dir is null) throw new FileNotFoundException($"{name} seed files not found above " + AppContext.BaseDirectory);
        var seeds = Path.Combine(dir.FullName, "tests", "fixtures", "boards");
        var layout = File.ReadAllText(Path.Combine(seeds, $"{name}.layout.json"));
        var intent = JsonSerializer.Deserialize<MapIntent>(File.ReadAllText(Path.Combine(seeds, $"{name}.intent.json")), Web)!;
        return (ProjectedLayout.Of(layout, intent), intent);
    }

    private static int Snap(double v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);

    [Test]
    [Arguments("two-teams-one-wool")]
    [Arguments("four-teams-quarter-turn")]
    [Arguments("two-teams-two-wools")]
    public async Task Seed_builds_a_world_with_the_expected_structure_invariants(string seed)
    {
        var (layout, intent) = LoadSeed(seed);
        var built = WorldBuilder.Build(layout, intent);
        var w = built.World;

        // Surface top per column, recomputed the same way the builder does.
        var surface = TerrainBuilder.Build(SketchRasterizer.RasterizeColumns(layout)).SurfaceTop;
        int Surf(int x, int z) => surface.GetValueOrDefault((x, z), 1);

        // Each spawn: on a real island (surface > the bedrock fallback), bedrock floor at y0, and the 2×2 wool
        // marker at the anchor. The pad sits one below the surface top, because a room's floor course replaces
        // the ground's own top block rather than standing on it — so a player walks in level, not up a step.
        foreach (var s in intent.Spawns)
        {
            int ax = Snap(s.Point.X), az = Snap(s.Point.Z), fy = Surf(ax, az);
            await Assert.That(fy).IsGreaterThan(1);
            await Assert.That(w.GetBlock(ax, 0, az).Id).IsEqualTo(Blocks.Bedrock);
            await Assert.That(w.GetBlock(ax, fy - 1, az).Id).IsEqualTo(Blocks.Wool);     // 2×2 marker, sunk in
            await Assert.That(w.GetBlock(ax, fy - 2, az).Id).IsNotEqualTo(Blocks.Air);   // ground under it
        }

        // Each wool room: same — the pad sunk into the platform, ground under it.
        foreach (var wl in intent.Wools!)
        {
            int ax = Snap(wl.Spawn.X), az = Snap(wl.Spawn.Z), fy = Surf(ax, az);
            await Assert.That(w.GetBlock(ax, fy - 1, az).Id).IsEqualTo(Blocks.Wool);
            await Assert.That(w.GetBlock(ax, fy - 2, az).Id).IsNotEqualTo(Blocks.Air);
        }

        // Observer stand: bedrock at the authored (floating) Y, air directly below (it floats).
        var ob = intent.Observer!;
        int ox = Snap(ob.Point.X), oz = Snap(ob.Point.Z), pf = Math.Max(1, Snap(ob.Point.Y));
        await Assert.That(w.GetBlock(ox, pf, oz).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(w.GetBlock(ox, pf - 1, oz).Id).IsEqualTo(Blocks.Air);

        // Spawns stand on whole blocks, and every wool gets its capturers' monuments.
        await Assert.That(built.Intent.Spawns.Select(built.Standing.PointOf).All(at => at.X == Math.Round(at.X))).IsTrue();
        await Assert.That(built.Intent.Wools!.All(x => built.Standing.MonumentsOf(x).Count > 0)).IsTrue();

        // Auto-derived regions encase the 8×8 cubes: protection / room cover the anchor ± 4 footprint.
        foreach (var s in built.Intent.Spawns)
        {
            int ax = Snap(s.Point.X), az = Snap(s.Point.Z);
            var r = built.Standing.ProtectionOf(s).Single();
            await Assert.That(r.Bounds.MinX <= ax - 4 && r.Bounds.MaxX >= ax + 4 && r.Bounds.MinZ <= az - 4 && r.Bounds.MaxZ >= az + 4).IsTrue();
        }
        foreach (var wl in built.Intent.Wools!)
        {
            int wx = Snap(wl.Spawn.X), wz = Snap(wl.Spawn.Z);
            var r = built.Standing.ProtectionOf(wl).Single();
            await Assert.That(r.Bounds.MinX <= wx - 4 && r.Bounds.MaxX >= wx + 4 && r.Bounds.MinZ <= wz - 4 && r.Bounds.MaxZ >= wz + 4).IsTrue();
        }
    }

    [Test]
    [Arguments("two-teams-one-wool")]
    [Arguments("four-teams-quarter-turn")]
    [Arguments("two-teams-two-wools")]
    public async Task Seed_world_round_trips_through_anvil(string seed)
    {
        var (layout, intent) = LoadSeed(seed);
        var built = WorldBuilder.Build(layout, intent);

        var dir = Path.Combine(Path.GetTempPath(), "seedworld_" + Guid.NewGuid().ToString("N"));
        try
        {
            AnvilRegionWriter.Write(built.World, dir);

            var read = new Dictionary<(int, int, int), (int Id, int Data)>();
            foreach (var mca in Directory.GetFiles(dir, "*.mca"))
                foreach (var ch in AnvilRegion.ReadChunks(mca))
                    foreach (var b in AnvilRegion.Blocks(ch))
                        read[(b.X, b.Y, b.Z)] = (b.Id, b.Data);

            (int Id, int Data) At(int x, int y, int z) => read.GetValueOrDefault((x, y, z), (0, 0));

            var surface = TerrainBuilder.Build(SketchRasterizer.RasterizeColumns(layout)).SurfaceTop;

            // A spawn marker and the observer floor must survive the region-file serialisation.
            var s = intent.Spawns[0];
            int ax = Snap(s.Point.X), az = Snap(s.Point.Z), fy = surface.GetValueOrDefault((ax, az), 1);
            await Assert.That(At(ax, fy - 1, az).Id).IsEqualTo(Blocks.Wool);
            await Assert.That(At(ax, 0, az).Id).IsEqualTo(Blocks.Bedrock);

            var ob = intent.Observer!;
            await Assert.That(At(Snap(ob.Point.X), Math.Max(1, Snap(ob.Point.Y)), Snap(ob.Point.Z)).Id).IsEqualTo(Blocks.Bedrock);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
