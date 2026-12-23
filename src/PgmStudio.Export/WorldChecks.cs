using PgmStudio.Criteria;
using PgmStudio.Build.Builder;
using PgmStudio.Build;
using PgmStudio.Measures;
using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Painting;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Stamping;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Export;

/// <summary>Checks of a built world (<see cref="CheckStation.World"/>), asked of the world and its log.</summary>
public static class WorldChecks
{
    /// <summary>Every wool monument stands on the ground the build laid.</summary>
    [Check(CheckStation.World, Gate = "objective placement", Order = 0)]
    public static IEnumerable<Finding> WoolMonumentsStandOnGround(BuiltWorld built) =>
        built.Columns is { } columns ? MapExportComposer.CheckWoolMonuments(columns, built.Standing) : Findings.None;

    /// <summary><b><c>ST6</c>: every monument has its bedrock plate under solid ground</b>, read back off the built world.</summary>
    [Check(CheckStation.World, Gate = "a monument has its platform", Order = 2)]
    public static IEnumerable<Finding> MonumentsHavePlatforms(BuiltWorld built)
    {
        foreach (var goal in built.Intent.Destroyables ?? [])
        {
            if (goal.Grounded || built.Standing.BoxOf(goal) is not { } box) continue;
            var laid = built.Provenance.BlocksOf(goal.Stamp, StampParts.Plate).Keys.ToList();
            var (middleX, middleZ) = (laid.Count > 0 ? ColumnRect.Around(laid) : box.Footprint).Centre;
            var plate = StructureStamper.Platform(middleX, middleZ, box.MinY - goal.Float);
            var bare = new List<(int X, int Z)>();
            for (var x = plate.MinX; x < plate.MaxX; x++)
            for (var z = plate.MinZ; z < plate.MaxZ; z++)
                if (plate.MinY < 0 || built.World.GetBlock(x, plate.MinY, z).Id != Blocks.Bedrock) bare.Add((x, z));
            var hollow = new List<(int X, int Y, int Z)>();
            for (var x = box.MinX; x < box.MaxX; x++)
            for (var z = box.MinZ; z < box.MaxZ; z++)
            for (var y = Math.Max(0, plate.MinY + 1); y < box.MinY - goal.Float; y++)
                if (built.World.GetBlock(x, y, z).Id is var id && (id == Blocks.Air || Blocks.Is(id, BlockTag.Liquid))) hollow.Add((x, y, z));

            var name = goal.GoalName;
            if (bare.Count > 0)
                yield return new Finding(LayoutRules.MonumentPlatform,
                    $"monument '{name}' has {bare.Count} of the {plate.Width * plate.Depth} blocks of its plate at y "
                    + $"{plate.MinY} without bedrock, first at ({bare[0].X}, {plate.MinY}, {bare[0].Z})",
                    Severity: null, Field: "destroyables", Subjects: [name],
                    Measured: new Measurement(bare.Count, High: 0)) { Blocks = FoundBlocks.Of([.. bare.Select(cell => (cell.X, plate.MinY, cell.Z))]) };
            if (hollow.Count > 0)
                yield return new Finding(LayoutRules.MonumentPlatform,
                    $"monument '{name}' stands on ground thinner than {StructureStamper.PlatformDepth + 1} courses over its plate: "
                    + $"{Wording.Count(hollow.Count, "block")} of air or fluid under it, first at ({hollow[0].X}, {hollow[0].Y}, {hollow[0].Z})",
                    Severity: null, Field: "destroyables", Subjects: [name],
                    Measured: new Measurement(hollow.Count, High: 0)) { Blocks = FoundBlocks.Of(hollow) };
        }
    }

    /// <summary><b><c>DR-CUT</c> — a building or a boulder stands whole</b>: every block its stamp sets is in the
    /// finished world as stated, at every image, whatever came after it. One finding per image that lacks a block,
    /// with how many and the first.</summary>
    [Check(CheckStation.World, Gate = "a building or a boulder stands whole", Order = 9)]
    public static IEnumerable<Finding> PropsStandWhole(BuiltWorld built)
    {
        foreach (var stamp in built.Dressing.WholeStamps)
        {
            var missing = stamp.Missing(built.World).ToList();
            if (missing.Count == 0) continue;
            var kind = stamp.Owner.Kind == PieceKinds.House ? "building" : stamp.Owner.Kind;
            yield return new Finding(DressingRules.PropCut,
                $"{kind} '{stamp.Owner.Unit}' has {Wording.Count(missing.Count, "block", "blocks")} of its "
                + $"{stamp.Blocks.Count} missing against its stamp, first at ({missing[0].X}, {missing[0].Y}, {missing[0].Z})",
                Severity: null, Field: "dressing.props", Subjects: [stamp.Owner.Unit]) { Blocks = FoundBlocks.Of([.. missing.Select(block => (block.X, block.Y, block.Z))]) };
        }
    }

    /// <summary>Whether PGM reads the column at (<paramref name="x"/>, <paramref name="z"/>) as void: nothing
    /// stands at y 0. Block 36 there counts as standing, since PGM remembers it after taking it out on
    /// load.</summary>
    public static bool OverTheVoid(VoxelWorld world, int x, int z) => world.GetBlock(x, 0, z).Id == Blocks.Air;

    /// <summary><b><c>EZ6</c> — bedrock lies under ground, never under void</b>: every column of the world whose
    /// blocks are bedrock from y 0 up and air over them, one finding per patch of such columns. A column an
    /// approach wall stands in is the wall's own bedrock and is not asked.</summary>
    [Check(CheckStation.World, Gate = "bedrock lies under ground", Order = 6)]
    public static IEnumerable<Finding> BedrockLiesUnderGround(BuiltWorld built)
    {
        var world = built.World;
        var walls = (built.Intent.Structures?.Walls ?? []).SelectMany(wall => wall.Cells()).ToHashSet();
        var bare = new List<(int X, int Z)>();
        foreach (var (chunkX, chunkZ) in world.ChunkCoords)
            for (var x = chunkX * 16; x < chunkX * 16 + 16; x++)
                for (var z = chunkZ * 16; z < chunkZ * 16 + 16; z++)
                    if (world.GetBlock(x, 0, z).Id == Blocks.Bedrock && OnlyBedrock(world, x, z) && !walls.Contains((x, z)))
                        bare.Add((x, z));
        foreach (var patch in Columns.Of(bare.Select(cell => (Column)cell)).Components())
        {
            var box = patch.Bounds;
            yield return new Finding(EditZoneRules.BedrockUnderVoid,
                $"{patch.Count} columns from ({box.MinX}, {box.MinZ}) to ({box.MaxX - 1}, {box.MaxZ - 1}) hold bedrock at y 0 "
                + $"and nothing over it, first at ({patch.First().X}, 0, {patch.First().Z})",
                Severity.Complaint) { Blocks = FoundBlocks.Of([.. patch.Select(cell => (cell.X, 0, cell.Z))]) };
        }

        static bool OnlyBedrock(VoxelWorld world, int x, int z)
        {
            for (var y = 1; y < VoxelWorld.MaxHeight; y++)
                if (world.GetBlock(x, y, z).Id is not (Blocks.Air or Blocks.Bedrock)) return false;
            return true;
        }
    }

    /// <summary><b><c>EZ7</c> — ground over the void is marked at y 0</b>: every column of ground the build laid
    /// that PGM reads as void, one finding per layer, named by the lowest run of ground in the column. A column
    /// under the roof of an enclosure is not asked: its void is the section's own.</summary>
    [Check(CheckStation.World, Gate = "ground over the void is marked", Order = 7)]
    public static IEnumerable<Finding> GroundOverTheVoidIsMarked(BuiltWorld built)
    {
        var made = built.ThingLayers ?? new HashSet<string>();
        var enclosed = (built.Enclosures ?? []).SelectMany(enclosure => enclosure.Roofed).ToHashSet();
        var floating = (built.Columns ?? [])
            .Where(run => !made.Contains(run.Layer) && !enclosed.Contains(run.Cell))
            .GroupBy(run => run.Cell)
            .Where(cell => OverTheVoid(built.World, cell.Key.X, cell.Key.Z))
            .Select(cell => (cell.Key, cell.MinBy(run => run.YFloor)))
            .GroupBy(entry => entry.Item2.Layer, StringComparer.Ordinal)
            .OrderBy(layer => layer.Key, StringComparer.Ordinal);
        foreach (var layer in floating)
        {
            var cells = layer.OrderBy(entry => entry.Key.X).ThenBy(entry => entry.Key.Z).ToList();
            var first = cells[0];
            yield return new Finding(EditZoneRules.UnmarkedIsland,
                $"layer '{layer.Key}' has {cells.Count} columns of ground with nothing at y 0 under them, first at "
                + $"({first.Key.X}, 0, {first.Key.Z}) under ground from y {first.Item2.YFloor}",
                Severity.Complaint, Subjects: [layer.Key]) { Blocks = FoundBlocks.Of([.. cells.Select(entry => (entry.Key.X, entry.Item2.YFloor, entry.Key.Z))]) };
        }
    }


    /// <summary><b><c>ST13</c> — an underground section is enclosed in bedrock</b>: every block of each
    /// enclosure's bedrock ring over the height of its hall and every block of its roof's slab is bedrock, and
    /// no block of its fill over that height is air, read off the world as built. An entry's passage is the one
    /// way through.</summary>
    [Check(CheckStation.World, Gate = "an underground section is enclosed in bedrock", Order = 11)]
    public static IEnumerable<Finding> EnclosuresStandInBedrock(BuiltWorld built)
    {
        foreach (var enclosure in (built.Enclosures ?? []).Where(enclosure => enclosure.Through is null))
        {
            var lowest = enclosure.Floor.Values.Min();
            var bare = new List<(int X, int Y, int Z)>();
            var open = new List<(int X, int Y, int Z)>();
            foreach (var cell in enclosure.Bedrock)
                for (var y = lowest; y < enclosure.RoofY; y++)
                    if (built.World.GetBlock(cell.X, y, cell.Z).Id != Blocks.Bedrock) bare.Add((cell.X, y, cell.Z));
            foreach (var cell in enclosure.Roofed)
                if (built.World.GetBlock(cell.X, enclosure.RoofYAt(cell), cell.Z).Id != Blocks.Bedrock) bare.Add((cell.X, enclosure.RoofYAt(cell), cell.Z));
            foreach (var cell in enclosure.Fill)
                for (var y = lowest; y < enclosure.RoofY; y++)
                    if (built.World.GetBlock(cell.X, y, cell.Z).Id == Blocks.Air) open.Add((cell.X, y, cell.Z));
            if (bare.Count == 0 && open.Count == 0) continue;

            var found = bare.Concat(open).OrderBy(block => block.X).ThenBy(block => block.Z).ThenBy(block => block.Y).ToList();
            var first = found[0];
            yield return new Finding(LayoutRules.EnclosureNotBedrock,
                $"enclosure '{enclosure.Id}' has {bare.Count} blocks of its bedrock ring and roof slab without bedrock and "
                + $"{open.Count} blocks of its fill open between y {lowest} and y {enclosure.RoofY}, first at "
                + $"({first.X}, {first.Y}, {first.Z})",
                Severity.Complaint, Subjects: [enclosure.Id], Measured: new Measurement(found.Count, High: 0)) { Blocks = FoundBlocks.Of(found) };
        }
    }
}
