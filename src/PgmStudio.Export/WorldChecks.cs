using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Dressing;
using PgmStudio.Minecraft.Painting;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>Checks of a built world (<see cref="CheckStation.World"/>): what the world the export writes holds,
/// asked of the world and its resolved intent rather than of the documents it was built from.</summary>
public static class WorldChecks
{
    /// <summary><b><c>OB17</c>, <c>OB24</c>, <c>OB30</c>, <c>OB31</c> — every objective stands on the ground the build laid</b>,
    /// as <see cref="MapExportComposer.CheckGoalPlacement"/> answers it. First, because nothing after it means
    /// anything about a goal over the void.</summary>
    [Check(CheckStation.World, Gate = "objective placement", Order = 0)]
    public static IEnumerable<Finding> ObjectivesStandOnGround(BuiltWorld built) =>
        built.Columns is { } columns ? MapExportComposer.CheckGoalPlacement(columns, built.ResolvedIntent, built.Shells) : Findings.None;

    /// <summary><b><c>OB37</c>, <c>OB38</c> — every monument and core floats over the world as built</b>, as
    /// <see cref="MapExportComposer.CheckGoalsFloat"/> answers it.</summary>
    [Check(CheckStation.World, Gate = "objectives do not float", Order = 1)]
    public static IEnumerable<Finding> ObjectivesFloat(BuiltWorld built) =>
        MapExportComposer.CheckGoalsFloat(built.World, built.ResolvedIntent);

    /// <summary><b><c>DR-TOUCH</c> — no two standing trees share a block or touch by a face</b>, asked of every
    /// tree the dressing pass landed.</summary>
    [Check(CheckStation.World, Gate = "trees stand apart", Order = 3)]
    public static IEnumerable<Finding> TreesStandApart(BuiltWorld built) =>
        TreeClaims.Meetings(built.Dressing.TreeOutlines).Select(meeting => new Finding(DressingRules.TreesTouch,
            $"tree '{meeting.First.Owner.Unit}' at ({meeting.First.Anchor.X}, {meeting.First.Anchor.Z}) and tree "
            + $"'{meeting.Second.Owner.Unit}' at ({meeting.Second.Anchor.X}, {meeting.Second.Anchor.Z}) meet at "
            + $"({meeting.At.X}, {meeting.At.Y}, {meeting.At.Z}), a shared block or one beside the other by a face",
            Severity.Complaint, Field: "dressing.props",
            Subjects: [.. new[] { meeting.First.Owner.Unit, meeting.Second.Owner.Unit }.Distinct()]));

    /// <summary><b><c>DR-INSIDE</c> — no stroke's material lies inside a building</b>: every course the build
    /// record's routes still pave, under a house the record says owns the column and inside the outer ring of that
    /// house's footprint. The outer ring is the edge, where a stroke may meet the house.</summary>
    [Check(CheckStation.World, Gate = "a stroke stays out of a building", Order = 4)]
    public static IEnumerable<Finding> StrokesStayOutOfBuildings(BuiltWorld built)
    {
        var provenance = built.Provenance;
        foreach (var route in provenance.Routes)
            foreach (var (x, _, z) in route.Paved)
            {
                if (provenance.PassAt(x, z) != ProvenancePass.Structure
                    || provenance.OwnerAt(x, z) is not { Kind: PropKinds.House } house) continue;
                if (Cells.N4((x, z)).Any(side => provenance.OwnerAt(side.Item1, side.Item2) != house)) continue;
                yield return new Finding(DressingRules.StrokeInBuilding,
                    $"stroke '{route.Owner.Unit}' lays its material at ({x}, {z}) inside building '{house.Unit}'",
                    Severity.Complaint, Field: "dressing.props", Subjects: [route.Owner.Unit, house.Unit]);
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
}
