using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Build.Paint;
using PgmStudio.Vocabulary;
using PgmStudio.Tests;
namespace PgmStudio.Build.Tests;

/// <summary>The sidecar that lets a recorded provenance survive a round trip through disk — written
/// beside the region files a build writes, read back by anything reading that same directory later.</summary>
public sealed class WorldProvenanceFileTests
{
    private static string TempDir() => Path.Combine(Path.GetTempPath(), $"provenance-{Guid.NewGuid():N}");

    [Test]
    public async Task A_region_with_no_sidecar_reads_back_null()
    {
        var dir = TempDir();
        Directory.CreateDirectory(dir);
        try { await Assert.That(WorldProvenanceFile.TryRead(dir)).IsNull(); }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_written_record_reads_back_every_owner()
    {
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            written.LayRect(-2, -2, 2, 2, 0, 5);
            written.LayRect(0, 0, 1, 1, 0, 5, RecordFixtures.Built);   // overwrites the middle of the rect above
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir);
            await Assert.That(read).IsNotNull();
            await Assert.That(read!.StackAt(-2, -2).LastOrDefault().Piece.OfTheGround).IsTrue();
            await Assert.That(read.StackAt(0, 0).LastOrDefault().Piece.Built).IsTrue();
            await Assert.That(read.StackAt(1, 1).LastOrDefault().Piece.Built).IsTrue();
            await Assert.That(read.StackAt(2, 2).LastOrDefault().Piece.OfTheGround).IsTrue();
            await Assert.That(read.StackAt(9, 9)).IsEmpty();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task Non_contiguous_runs_on_one_row_read_back_distinctly()
    {
        // Two separate Structure runs on the same Z with a Ground gap between them — the encoder has to
        // start a new run rather than bridging the gap.
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            written.LayRect(0, 0, 10, 0, 0, 5);
            written.LayRect(0, 0, 1, 0, 0, 5, RecordFixtures.Built);
            written.LayRect(7, 0, 8, 0, 0, 5, RecordFixtures.Built);
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.StackAt(0, 0).LastOrDefault().Piece.Built).IsTrue();
            await Assert.That(read.StackAt(1, 0).LastOrDefault().Piece.Built).IsTrue();
            await Assert.That(read.StackAt(4, 0).LastOrDefault().Piece.OfTheGround).IsTrue();
            await Assert.That(read.StackAt(7, 0).LastOrDefault().Piece.Built).IsTrue();
            await Assert.That(read.StackAt(8, 0).LastOrDefault().Piece.Built).IsTrue();
            await Assert.That(read.StackAt(10, 0).LastOrDefault().Piece.OfTheGround).IsTrue();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task Write_creates_the_region_directory_if_it_does_not_exist_yet()
    {
        var dir = TempDir();
        try
        {
            WorldProvenanceFile.Write(new WorldProvenance(), dir);
            await Assert.That(Directory.Exists(dir)).IsTrue();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_written_owner_reads_back_unchanged()
    {
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            written.LayRect(0, 0, 3, 0, 0, 5, new PieceId("house", "d-h1", 0));
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.StackAt(0, 0).LastOrDefault().Piece).IsEqualTo(new PieceId("house", "d-h1", 0));
            await Assert.That(read.StackAt(3, 0).LastOrDefault().Piece).IsEqualTo(new PieceId("house", "d-h1", 0));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task Two_owners_touching_on_one_row_read_back_as_two_distinct_runs()
    {
        // Adjacent columns, both Structure, different owners — the encoder has to break the run on the
        // owner change even though the layer never changes, or the two claims read back fused.
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            written.LayRect(0, 0, 4, 0, 0, 5, new PieceId("house", "d-h1", 0));
            written.LayRect(5, 0, 9, 0, 0, 5, new PieceId("house", "d-h2", 0));
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.StackAt(4, 0).LastOrDefault().Piece).IsEqualTo(new PieceId("house", "d-h1", 0));
            await Assert.That(read.StackAt(5, 0).LastOrDefault().Piece).IsEqualTo(new PieceId("house", "d-h2", 0));
            await Assert.That(read.StackAt(4, 0).LastOrDefault().Piece.Built).IsTrue();
            await Assert.That(read.StackAt(5, 0).LastOrDefault().Piece.Built).IsTrue();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task The_blocks_a_step_removed_read_back_and_stay_unowned()
    {
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            written.Lay(0, 0, 0, 5);
            written.AddStep(new BuildStep(BuildStages.Caves, BuildOperations.Change, new PieceId(PieceKinds.Carve, "cave", 0))
                { Removed = [new StepPart(null, new Dictionary<Column, CourseSet> { [(0, 0)] = CourseSet.Span(2, 3) })] });
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.Steps[1].Removed.Single().Columns[(0, 0)]).IsEqualTo(CourseSet.Span(2, 3));
            await Assert.That(read.BlockAt(0, 2, 0)).IsNull();
            await Assert.That(read.StackAt(0, 0).Single().Courses).IsEqualTo(CourseSet.Span(0, 1).Union(CourseSet.Span(4, 5)));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task The_block_of_a_part_reads_back_and_a_part_that_names_none_reads_back_without()
    {
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            var columns = new Dictionary<Column, CourseSet> { [(0, 0)] = CourseSet.Span(0, 2) };
            written.AddStep(new BuildStep(BuildStages.Ground, BuildOperations.Lay, new PieceId(PieceKinds.Ground, "ground", 0))
                { Laid = [new StepPart(null, columns) { Block = (35, 14) }, new StepPart("old", columns)] });
            WorldProvenanceFile.Write(written, dir);

            var laid = WorldProvenanceFile.TryRead(dir)!.Steps.Single().Laid;

            await Assert.That(laid[0].Block).IsEqualTo((35, 14));
            await Assert.That(laid[1].Block).IsNull();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_sidecar_from_before_the_owner_table_falls_back_to_null_instead_of_throwing()
    {
        // An earlier shape: a bare JSON array of runs, with no {owners, runs} wrapper at all. Deserializing
        // it as the current object shape fails to convert rather than returning null on its own, so TryRead has
        // to catch that itself — the file's own doc comment promises exactly this fallback.
        var dir = TempDir();
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "provenance.json"),
                """[{"Z":0,"MinX":0,"MaxX":5,"structure":true}]""");

            await Assert.That(WorldProvenanceFile.TryRead(dir)).IsNull();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_sidecar_whose_steps_name_no_operation_reads_back_null()
    {
        var dir = TempDir();
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "provenance.json"),
                """{"pieces":[{"kind":"wall","unit":"w","image":0}],"steps":[{"stage":"structures","kind":"structures","blocks":[]}]}""");

            await Assert.That(WorldProvenanceFile.TryRead(dir)).IsNull();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_sidecar_missing_the_steps_field_falls_back_to_null_instead_of_throwing()
    {
        var dir = TempDir();
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "provenance.json"), "{}");

            await Assert.That(WorldProvenanceFile.TryRead(dir)).IsNull();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_sidecar_that_is_not_json_at_all_falls_back_to_null_instead_of_throwing()
    {
        var dir = TempDir();
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "provenance.json"), "not json");

            await Assert.That(WorldProvenanceFile.TryRead(dir)).IsNull();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task Every_owner_string_is_written_once_regardless_of_how_many_runs_repeat_it()
    {
        // A id-table encoding: the same owner claimed on two separate rows costs the string once, not once
        // per run — the sidecar's own size discipline.
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            written.LayRect(0, 0, 2, 0, 0, 5, new PieceId("house", "d-h1", 0));
            written.LayRect(0, 5, 2, 5, 0, 5, new PieceId("house", "d-h1", 0));   // same owner, a distant row
            WorldProvenanceFile.Write(written, dir);

            var json = File.ReadAllText(Path.Combine(dir, "provenance.json"));
            // The unit is written once into the id table however many runs carry it, which is the whole
            // point of the table — two distant rows of one building cost one entry, not two.
            var occurrences = System.Text.RegularExpressions.Regex.Matches(json, "d-h1").Count;
            await Assert.That(occurrences).IsEqualTo(1);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_column_owned_by_several_pieces_stacked_reads_back_with_every_course()
    {
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            var rock = new PieceId(PieceKinds.Boulder, "rock", 0);
            var crown = new PieceId(PieceKinds.Tree, "oak", 0);
            written.Lay(4, 4, 30, 32, rock);
            written.Lay(crown, new Dictionary<Column, CourseSet> { [(4, 4)] = CourseSet.Span(35, 36).With(38) });
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.StackAt(4, 4).ToList()).IsEquivalentTo(new[]
            {
                new ColumnPiece(rock, CourseSet.Span(30, 32)),
                new ColumnPiece(crown, CourseSet.Span(35, 36).With(38)),
            }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
            await Assert.That(read.StackAt(4, 4).LastOrDefault().Piece).IsEqualTo(crown);
            await Assert.That(read.ColumnsOf([rock]).Single().Cells.ToList()).IsEquivalentTo(new Column[] { (4, 4) });
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task Every_step_reads_back_in_order_with_all_it_did_to_the_blocks()
    {
        var dir = TempDir();
        try
        {
            var broken = CourseSet.Span(0, 2).Union(CourseSet.Span(5, 6)).With(9);
            var lane = new PieceId(PieceKinds.Shape, "lane", 0);
            BuildStep[] steps =
            [
                new(BuildStages.Ground, BuildOperations.Lay, lane)
                {
                    Laid = [new StepPart("floor", new Dictionary<Column, CourseSet> { [(0, 0)] = broken, [(1, 0)] = CourseSet.Span(0, 9) }),
                            new StepPart("roof", RecordFixtures.Courses([(0, 0)], 20, 20))],
                },
                new(BuildStages.Ground, BuildOperations.Change, new PieceId(PieceKinds.Modifier, "dip", 0))
                    { Removed = [new StepPart("door", new Dictionary<Column, CourseSet> { [(1, 0)] = CourseSet.Span(7, 9).With(4) })] },
                new(BuildStages.Paint, BuildOperations.Paint, new PieceId(PieceKinds.Paint, "meadow", 0))
                    { Coloured = [new StepPart("surface", RecordFixtures.Courses([(0, 0)], 20, 20)), new StepPart("fill", RecordFixtures.Courses([(1, 0)], 1, 3))] },
            ];
            var written = new WorldProvenance();
            foreach (var step in steps) written.AddStep(step);
            WorldProvenanceFile.Write(written, dir);

            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.Steps.Select(Told)).IsEquivalentTo(written.Steps.Select(Told), TUnit.Assertions.Enums.CollectionOrdering.Matching);
            await Assert.That(read.BlockAt(0, 20, 0)!.Value.Name).IsEqualTo("shape:lane#0 roof, paint:meadow#0 surface");
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    private static string Told(BuildStep step)
    {
        static string Columns(IReadOnlyDictionary<Column, CourseSet> columns) =>
            string.Join(" ", columns.OrderBy(column => column.Key).Select(column => $"{column.Key}={string.Join(",", column.Value.Courses())}"));
        static string Parts(IReadOnlyList<StepPart> parts) => string.Join("; ", parts.Select(part => $"{part.Name}: {Columns(part.Columns)}"));
        return $"{step.Index} {step.Stage} {step.Operation} {step.Piece} laid {Parts(step.Laid)} coloured {Parts(step.Coloured)} removed {Parts(step.Removed)}";
    }

    [Test]
    public async Task What_a_piece_does_where_blocks_stand_reads_back()
    {
        var dir = TempDir();
        try
        {
            var written = new WorldProvenance();
            foreach (var (unit, writes) in new[] { ("oak", Writes.Yield), ("ash", Writes.Replace) })
                written.List(new Piece(new PieceId(PieceKinds.Tree, unit, 0), new Placement(new Frame((0, 0)), Height.OnGround, writes)));
            written.Lay(0, 0, 0, 5);
            WorldProvenanceFile.Write(written, dir);

            await Assert.That(WorldProvenanceFile.TryRead(dir)!.Pieces).IsEquivalentTo(written.Pieces);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
