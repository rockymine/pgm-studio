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
    /// <summary>Every objective stands on the ground the build laid.</summary>
    [Check(CheckStation.World, Gate = "objective placement", Order = 0)]
    public static IEnumerable<Finding> ObjectivesStandOnGround(BuiltWorld built) =>
        built.Columns is { } columns ? MapExportComposer.CheckGoalPlacement(columns, built.Standing) : Findings.None;

    /// <summary>Every monument and core stands over ground or a build region (<c>OB38</c>).</summary>
    [Check(CheckStation.World, Gate = "objectives do not float", Order = 1)]
    public static IEnumerable<Finding> ObjectivesFloat(BuiltWorld built) =>
        MapExportComposer.CheckGoalsFloat(built.World, built.Standing);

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
                    Measured: new Measurement(bare.Count, High: 0));
            if (hollow.Count > 0)
                yield return new Finding(LayoutRules.MonumentPlatform,
                    $"monument '{name}' stands on ground thinner than {StructureStamper.PlatformDepth + 1} courses over its plate: "
                    + $"{Wording.Count(hollow.Count, "block")} of air or fluid under it, first at ({hollow[0].X}, {hollow[0].Y}, {hollow[0].Z})",
                    Severity: null, Field: "destroyables", Subjects: [name],
                    Measured: new Measurement(hollow.Count, High: 0));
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
                Severity: null, Field: "dressing.props", Subjects: [stamp.Owner.Unit]);
        }
    }

    /// <summary><b><c>PT6</c> — snow lies on the ground</b>: no snow rests on a block of a standing tree, and no column
    /// of snow over the board's ground is more than <see cref="TerrainThemeRules.SnowColumnMost"/> blocks high.</summary>
    [Check(CheckStation.World, Gate = "snow lies on the ground", Order = 5)]
    public static IEnumerable<Finding> SnowLiesOnGround(BuiltWorld built)
    {
        var world = built.World;
        foreach (var tree in built.Dressing.TreeOutlines)
        {
            var own = tree.Blocks.ToHashSet();
            foreach (var (x, y, z) in tree.Blocks)
                if (!own.Contains((x, y + 1, z)) && IsSnow(world.GetBlock(x, y + 1, z).Id))
                {
                    yield return new Finding(TerrainThemeRules.SnowOffGround,
                        $"snow at ({x}, {y + 1}, {z}) rests on tree '{tree.Owner.Unit}'",
                        Severity.Complaint, Field: "dressing.props", Subjects: [tree.Owner.Unit]);
                    break;
                }
        }

        var columns = 0;
        (int X, int Y, int Z, int Run) first = default;
        foreach (var (x, z) in built.Surface.Keys.OrderBy(cell => cell.X).ThenBy(cell => cell.Z))
        {
            var run = 0;
            var tallest = (Low: 0, Run: 0);
            for (var y = 0; y < VoxelWorld.MaxHeight; y++)
            {
                run = IsSnow(world.GetBlock(x, y, z).Id) ? run + 1 : 0;
                if (run > tallest.Run) tallest = (y - run + 1, run);
            }
            if (tallest.Run <= TerrainThemeRules.SnowColumnMost) continue;
            if (columns++ == 0) first = (x, tallest.Low, z, tallest.Run);
        }
        if (columns > 0)
            yield return new Finding(TerrainThemeRules.SnowOffGround,
                $"snow stands more than {TerrainThemeRules.SnowColumnMost} blocks high on {columns} "
                + $"column{(columns == 1 ? "" : "s")}, first at ({first.X}, {first.Y}, {first.Z}) where it is {first.Run} blocks high",
                Severity.Complaint);
    }

    private static bool IsSnow(int blockId) => blockId is Blocks.SnowLayer or Blocks.SnowBlock;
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
                Severity.Complaint);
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
            var first = layer.OrderBy(entry => entry.Key.X).ThenBy(entry => entry.Key.Z).First();
            yield return new Finding(EditZoneRules.UnmarkedIsland,
                $"layer '{layer.Key}' has {layer.Count()} columns of ground with nothing at y 0 under them, first at "
                + $"({first.Key.X}, 0, {first.Key.Z}) under ground from y {first.Item2.YFloor}",
                Severity.Complaint, Subjects: [layer.Key]);
        }
    }

    /// <summary>The four steps from a cell to the cells sharing a side with it.</summary>
    private static readonly IReadOnlyList<(int X, int Z)> Sides = Column.Steps(Neighbours.Four);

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

            var first = bare.Concat(open).OrderBy(block => block.X).ThenBy(block => block.Z).ThenBy(block => block.Y).First();
            yield return new Finding(LayoutRules.EnclosureNotBedrock,
                $"enclosure '{enclosure.Id}' has {bare.Count} blocks of its bedrock ring and roof slab without bedrock and "
                + $"{open.Count} blocks of its fill open between y {lowest} and y {enclosure.RoofY}, first at "
                + $"({first.X}, {first.Y}, {first.Z})",
                Severity.Complaint, Subjects: [enclosure.Id], Measured: new Measurement(bare.Count + open.Count, High: 0));
        }
    }

    /// <summary><b><c>ST14</c> — the bedrock of an underground section carries 1 to 2 blocks of other material</b>:
    /// at the course under the roof, no block of the surround sharing a side with the hall or a passage is
    /// bedrock, every block of it further than 2 from them is, and over every block of the roof's slab lies a
    /// block that is neither air nor bedrock.</summary>
    [Check(CheckStation.World, Gate = "the bedrock of an underground section is lined and covered", Order = 12)]
    public static IEnumerable<Finding> EnclosuresAreLinedAndCovered(BuiltWorld built)
    {
        foreach (var enclosure in (built.Enclosures ?? []).Where(enclosure => enclosure.Through is null))
        {
            var course = enclosure.RoofY - 1;
            var inside = enclosure.Hall.Concat(enclosure.Entries.SelectMany(entry => entry.Passage.Keys)).ToHashSet();
            bool Within((int X, int Z) cell, int reach)
            {
                for (var dx = -reach; dx <= reach; dx++)
                for (var dz = -reach; dz <= reach; dz++)
                    if (inside.Contains((cell.X + dx, cell.Z + dz))) return true;
                return false;
            }

            var wrong = new List<(int X, int Z, bool Bare)>();
            foreach (var cell in enclosure.Fill.Concat(enclosure.Bedrock))
            {
                var bedrock = built.World.GetBlock(cell.X, course, cell.Z).Id == Blocks.Bedrock;
                if (bedrock && Sides.Any(step => inside.Contains((cell.X + step.X, cell.Z + step.Z)))) wrong.Add((cell.X, cell.Z, true));
                else if (!bedrock && !Within(cell, EnclosureLimits.Fill.Lowest)) wrong.Add((cell.X, cell.Z, false));
            }
            var uncovered = enclosure.Roofed
                .Where(cell => built.World.GetBlock(cell.X, enclosure.RoofYAt(cell) + 1, cell.Z).Id is Blocks.Air or Blocks.Bedrock)
                .OrderBy(cell => cell.X).ThenBy(cell => cell.Z).ToList();
            if (wrong.Count == 0 && uncovered.Count == 0) continue;

            var where = wrong.Count > 0
                ? wrong.OrderBy(block => block.X).ThenBy(block => block.Z).Select(block =>
                    $"({block.X}, {course}, {block.Z}) with {(block.Bare ? "none" : $"more than {EnclosureLimits.Fill.Lowest}")}").First()
                : $"({uncovered[0].X}, {enclosure.RoofYAt(uncovered[0]) + 1}, {uncovered[0].Z}) with nothing over the slab";
            yield return new Finding(LayoutRules.EnclosureLining,
                $"enclosure '{enclosure.Id}' has {wrong.Count} places where its bedrock does not stand behind 1 or "
                + $"{EnclosureLimits.Fill.Lowest} blocks of other material and {uncovered.Count} blocks of its roof slab with no "
                + $"block of other material over them, first at {where}",
                Severity.Complaint, Subjects: [enclosure.Id], Measured: new Measurement(wrong.Count + uncovered.Count, High: 0));
        }
    }
}
