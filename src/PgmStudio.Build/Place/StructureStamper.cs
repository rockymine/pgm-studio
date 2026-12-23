using PgmStudio.World;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Dressing;
using PgmStudio.Intent;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build;

/// <summary>Lays the foundation a room stands on and the bedrock round an enclosure.</summary>
public static class StructureStamper
{
    /// <summary>Raises the ground under <paramref name="footprint"/> to its highest column in stone, empty columns left out.</summary>
    public static void StampFoundation(
        VoxelWorld world, IReadOnlyDictionary<(int X, int Z), int> surfaceTop, ColumnRect footprint, WorldProvenance record, PieceId piece)
    {
        var frame = new Frame(footprint.Centre);
        var floor = Level(surfaceTop, footprint) - 1;
        Placer.Place(world, record, Foundation(surfaceTop, footprint, frame, floor), new Placement(frame, new Height.Absolute(floor)), piece);
    }

    /// <summary>The stone that raises every column to the footprint's highest ground, in <paramref name="frame"/> with y 0 at <paramref name="floor"/>.</summary>
    public static Stamp Foundation(IReadOnlyDictionary<(int X, int Z), int> surfaceTop, ColumnRect footprint, Frame frame, int floor) =>
        new([StampPart.Of(StampParts.Foundation, FoundationTops(surfaceTop, footprint)
            .SelectMany(top => Enumerable.Range(surfaceTop[top.Key], Math.Max(0, top.Value - surfaceTop[top.Key]))
                .Select(y => (Local: frame.ToLocal(top.Key), Y: y))).Select(block => (block.Local.X, block.Y - floor, block.Local.Z)), Blocks.Stone)]);

    /// <summary>The level each column of <paramref name="footprint"/> with ground reaches once its foundation is laid.</summary>
    public static Dictionary<(int X, int Z), int> FoundationTops(IReadOnlyDictionary<(int X, int Z), int> surfaceTop, ColumnRect footprint)
    {
        var level = Level(surfaceTop, footprint);
        return footprint.Cells().Select(cell => (cell.X, cell.Z)).Where(surfaceTop.ContainsKey).ToDictionary(cell => cell, _ => level);
    }

    private static int Level(IReadOnlyDictionary<(int X, int Z), int> surfaceTop, ColumnRect footprint) =>
        Math.Max(1, GroundTops.Highest(surfaceTop, footprint.Cells(), 1));

    /// <summary>The bedrock of an enclosure's <paramref name="runs"/>, in <paramref name="frame"/> with y 0 at <paramref name="floor"/>.</summary>
    public static Stamp EnclosureRim(IEnumerable<ColumnSegment> runs, Frame frame, int floor) =>
        new([StampPart.Of("rim", runs.Select(run => (run, Local: frame.ToLocal(run.Cell))).SelectMany(at =>
            Enumerable.Range(Math.Max(at.run.YFloor, 0), Math.Max(0, Math.Min(at.run.YTop, VoxelWorld.MaxHeight) - Math.Max(at.run.YFloor, 0)))
                .Select(y => (at.Local.X, y - floor, at.Local.Z))), Blocks.Bedrock)]);
}
