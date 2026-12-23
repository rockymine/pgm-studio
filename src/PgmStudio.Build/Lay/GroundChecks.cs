using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Build.Reading;
using PgmStudio.World;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Build.Lay;

/// <summary>Checks of a ground stage (<see cref="CheckStation.Ground"/>): what one stage of a sketch ground's
/// history did, asked once per stage of the stage and the record as it left it. Every one is a complaint, since
/// the ground is built whatever a stage did.</summary>
public static class GroundChecks
{
    /// <summary>What every check of the station raises of <paramref name="stage"/>, in their order.</summary>
    public static IEnumerable<Finding> Of(GroundStage stage) =>
        [.. CutsOnlyWhatItReads(stage), .. RecordAgreesWithColumns(stage), .. StaysOnTheLand(stage)];

    /// <summary><b><c>GS1</c> — a stage cuts only ground of a stage it reads</b> (<see cref="GroundStage.Reads"/>):
    /// one finding per stage whose ground was cut, with how many columns and the first.</summary>
    [Check(CheckStation.Ground, Gate = "a stage cuts only ground it reads", Order = 0)]
    public static IEnumerable<Finding> CutsOnlyWhatItReads(GroundStage stage)
    {
        var unread = stage.Cut
            .SelectMany(cut => cut.Value.Where(laidBy => !stage.Reads(laidBy, cut.Key)).Select(laidBy => (Cell: cut.Key, LaidBy: laidBy)))
            .GroupBy(cut => cut.LaidBy.Name, StringComparer.Ordinal);
        foreach (var group in unread.OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            var cells = group.Select(cut => cut.Cell).OrderBy(cell => cell.Z).ThenBy(cell => cell.X).ToList();
            var removed = stage.Step.Removed[cells[0]];
            yield return new Finding(GroundRules.CutsUnread,
                $"stage '{stage.Step.Name}' cuts {cells.Count} {Columns(cells.Count)} of the ground stage '{group.Key}' laid, "
                + $"which it does not read, first at ({cells[0].X}, {cells[0].Z}) over courses {removed.Lowest} to {removed.Highest}",
                Severity: null, Field: FieldOf(stage), Subjects: [UnitOf(stage.Step), UnitOf(group.First().LaidBy)],
                Measured: new Measurement(cells.Count, High: 0)) { Blocks = FoundBlocks.Of([.. cells.Select(cell => (cell.X, stage.Step.Removed[cell].Lowest, cell.Z))]) };
        }
    }

    /// <summary><b><c>GS2</c> — the record and the columns agree</b>: asked of the last stage, every column of the
    /// built ground the history is replayed in has its top course where the history leaves it, and each has the other's
    /// columns. One finding, with how many columns and the first.</summary>
    [Check(CheckStation.Ground, Gate = "the record and the columns agree", Order = 1)]
    public static IEnumerable<Finding> RecordAgreesWithColumns(GroundStage stage)
    {
        if (stage is not { Record: { } record, Columns: { } columns }) yield break;
        var built = SketchRasterizer.Courses(columns);
        var apart = built.Keys.Union(record.Keys)
            .Where(cell => !built.TryGetValue(cell, out var stands) || !record.TryGetValue(cell, out var filed)
                           || stands.Highest != filed.Highest)
            .OrderBy(cell => cell.Z).ThenBy(cell => cell.X).ToList();
        if (apart.Count == 0) yield break;

        var first = apart[0];
        string Top(IReadOnlyDictionary<(int X, int Z), CourseSet> courses) =>
            courses.TryGetValue(first, out var laid) ? $"its top course at y {laid.Highest}" : "nothing";
        yield return new Finding(GroundRules.RecordDisagrees,
            $"{apart.Count} {Columns(apart.Count)} of the built ground {(apart.Count == 1 ? "does" : "do")} not stand where the record of "
            + $"the stages leaves {(apart.Count == 1 ? "it" : "them")}, first at ({first.X}, {first.Z}): the ground has {Top(built)} "
            + $"and the record {Top(record)}",
            Severity.Complaint, Field: "layers", Measured: new Measurement(apart.Count, High: 0))
        {
            Blocks = FoundBlocks.Of([.. apart.Select(cell => (cell.X, (built.TryGetValue(cell, out var stands) ? stands : record[cell]).Highest, cell.Z))]),
        };
    }

    /// <summary><b><c>GS3</c> — no run lies off the board's land</b>: every column a stage raised or cut is one the
    /// drawn shapes laid. One finding per stage, with how many columns and the first.</summary>
    [Check(CheckStation.Ground, Gate = "no run lies off the land", Order = 2)]
    public static IEnumerable<Finding> StaysOnTheLand(GroundStage stage)
    {
        var off = stage.Step.Columns.Where(cell => !stage.Land.Contains(cell))
            .OrderBy(cell => cell.Z).ThenBy(cell => cell.X).ToList();
        if (off.Count == 0) yield break;
        CourseSet Moved((int X, int Z) cell) => stage.Step.Courses.GetValueOrDefault(cell).Union(stage.Step.Removed.GetValueOrDefault(cell));
        var moved = Moved(off[0]);
        yield return new Finding(GroundRules.OffTheLand,
            $"stage '{stage.Step.Name}' moves {off.Count} {Columns(off.Count)} the drawn shapes do not cover, first at "
            + $"({off[0].X}, {off[0].Z}) over courses {moved.Lowest} to {moved.Highest}",
            Severity.Complaint, Field: FieldOf(stage), Subjects: [UnitOf(stage.Step)],
            Measured: new Measurement(off.Count, High: 0)) { Blocks = FoundBlocks.Of([.. off.Select(cell => (cell.X, Moved(cell).Lowest, cell.Z))]) };
    }

    private static string Columns(int count) => count == 1 ? "column" : "columns";

    private static string FieldOf(GroundStage stage) => stage.Step.Kind == GroundKinds.Modifier ? "modifiers" : "shapes";

    private static string UnitOf(GroundMove move) => move.Maker?.Unit ?? move.Name;
}
